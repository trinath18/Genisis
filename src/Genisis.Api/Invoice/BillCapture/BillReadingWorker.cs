using System.Text.Json;
using Genisis.Api.Data;

namespace Genisis.Api.Invoice.BillCapture;

/// <summary>Wakes the reader when a file is uploaded (it also looks every half minute).</summary>
public interface IBillReadingSignal
{
    /// <summary>A file is waiting.</summary>
    void Notify();

    /// <summary>Waits for <see cref="Notify"/> or the time.</summary>
    Task WaitAsync(TimeSpan timeout, CancellationToken cancel);
}

/// <inheritdoc />
public sealed class BillReadingSignal : IBillReadingSignal, IDisposable
{
    private readonly SemaphoreSlim semaphore = new(0, 1);

    /// <inheritdoc />
    public void Notify()
    {
        if (semaphore.CurrentCount == 0)
        {
            try { semaphore.Release(); }
            catch (SemaphoreFullException) { }
        }
    }

    /// <inheritdoc />
    public Task WaitAsync(TimeSpan timeout, CancellationToken cancel) => semaphore.WaitAsync(timeout, cancel);

    /// <inheritdoc />
    public void Dispose() => semaphore.Dispose();
}

/// <summary>How a file's pages are read: which pages are the bill and when to stop.</summary>
public static class BillPages
{
    /// <summary>
    /// Reads the bill's pages: with a page marker, the top third of each page and, when the marker is there, the whole page, stopping after the page with the grand total; without one, every page in
    /// full. <paramref name="progress"/> is told each page looked at.
    /// </summary>
    public static OcrDocument Read(IBillOcr ocr, byte[] file, BillRules rules, Action<int, int>? progress = null, CancellationToken cancel = default)
    {
        var count = ocr.PageCount(file);
        var marker = BillReader.Fold(rules.PageMarker);
        var total = BillReader.Fold(rules.Header.GrandTotal);
        var pages = new List<OcrPage>();
        for (var page = 1; page <= count; page++)
        {
            cancel.ThrowIfCancellationRequested();
            var read = marker.Length == 0 ? ocr.Read(file, page, true) : ocr.Read(file, page, false);
            if (marker.Length > 0 && Has(read, marker)) read = ocr.Read(file, page, true);
            pages.Add(read);
            progress?.Invoke(count, page);
            if (read.Full && marker.Length > 0 && total.Length > 0 && Has(read, total)) break;
        }
        return new OcrDocument(count, pages);
    }

    private static bool Has(OcrPage page, string key) =>
        BillReader.Lines(page).Any((l) => BillReader.Fold(l.Text).Contains(key, StringComparison.Ordinal));
}

/// <summary>
/// Reads the uploaded bills and samples in the background, one at a time, and stores what OCR found. A file left half read when the API stopped is read again when it starts. Turned off with
/// <c>BillCapture:Reader</c> = false (as the tests do).
/// </summary>
public sealed class BillReadingWorker(IServiceScopeFactory scopes, IBillOcr ocr, IBillReadingSignal signal, IConfiguration configuration, TimeProvider clock, ILogger<BillReadingWorker> log)
    : BackgroundService
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!configuration.GetValue("BillCapture:Reader", true)) return;
        await Task.Yield();
        var started = false;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopes.CreateScope();
                var sessions = scope.ServiceProvider.GetRequiredService<IDbSessions>();
                var repository = scope.ServiceProvider.GetRequiredService<IBillCaptureRepository>();
                if (!started)
                {
                    await using (var session = await sessions.OpenAsync()) await repository.ResetRunningAsync(session);
                    started = true;
                }
                ClaimedCapture? capture;
                await using (var session = await sessions.OpenAsync()) capture = await repository.ClaimAsync(session);
                if (capture is null)
                {
                    await signal.WaitAsync(TimeSpan.FromSeconds(30), stoppingToken);
                    continue;
                }
                await ReadAsync(sessions, repository, capture, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception e)
            {
                // The database may not have the tables yet (790_bill_capture.sql not run): try again later.
                log.LogWarning(e, "The bill reader could not reach the bill captures; trying again in a minute");
                await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
            }
        }
    }

    private async Task ReadAsync(IDbSessions sessions, IBillCaptureRepository repository, ClaimedCapture capture, CancellationToken cancel)
    {
        log.LogInformation("Reading bill {CaptureId} ({File})", capture.CaptureId, capture.FileName);
        try
        {
            var rules = BillRules.FromJson(capture.Rules);
            var lastSaved = DateTime.MinValue;
            var document = await Task.Run(() => BillPages.Read(ocr, capture.FileData, rules, (count, read) =>
            {
                if ((DateTime.UtcNow - lastSaved).TotalSeconds < 2 && read < count) return;
                lastSaved = DateTime.UtcNow;
                // On the reading thread: wait for the update, so pages are counted in order.
                var session = sessions.OpenAsync().GetAwaiter().GetResult();
                try { repository.ProgressAsync(session, capture.CaptureId, count, read).GetAwaiter().GetResult(); }
                finally { session.DisposeAsync().AsTask().GetAwaiter().GetResult(); }
            }, cancel), cancel);
            await using var done = await sessions.OpenAsync();
            await repository.FinishAsync(done, capture.CaptureId, "D", null, JsonSerializer.Serialize(document, Json), clock.GetLocalNow().DateTime);
            log.LogInformation("Bill {CaptureId} read: {Pages} of {Count} pages in full", capture.CaptureId, document.Pages.Count((p) => p.Full), document.PageCount);
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception e)
        {
            log.LogError(e, "Bill {CaptureId} could not be read", capture.CaptureId);
            var reason = e is DllNotFoundException or TypeInitializationException or BadImageFormatException
                ? "The OCR engine could not start on this server: " + (e.InnerException ?? e).Message
                : e is InvalidDataException ? e.Message : "The file could not be read: " + e.Message;
            await using var failed = await sessions.OpenAsync();
            await repository.FinishAsync(failed, capture.CaptureId, "F", reason, null, clock.GetLocalNow().DateTime);
        }
    }

    /// <summary>Reads an OCR document as stored.</summary>
    public static OcrDocument? Document(string? json) => string.IsNullOrWhiteSpace(json) ? null : JsonSerializer.Deserialize<OcrDocument>(json, Json);
}
