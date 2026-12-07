using OpenCvSharp;
using PDFtoImage;
using Sdcb.PaddleInference;
using Sdcb.PaddleOCR;
using Sdcb.PaddleOCR.Models.Local;
using SkiaSharp;

// PDFtoImage marks its calls as for the platforms PDFium runs on; the API runs on Windows and Linux, both of them.
#pragma warning disable CA1416

namespace Genisis.Api.Invoice.BillCapture;

/// <summary>A piece of text OCR found on a page and its box, in pixels of the page as it was read.</summary>
/// <param name="T">The text.</param>
/// <param name="X">Left.</param>
/// <param name="Y">Top.</param>
/// <param name="W">Width.</param>
/// <param name="H">Height.</param>
public record OcrRegion(string T, int X, int Y, int W, int H);

/// <summary>What OCR read on one page.</summary>
/// <param name="Page">The page number, from 1.</param>
/// <param name="Full">Whether the whole page was read; only its top third when it was not a bill page.</param>
/// <param name="Width">The page's width in pixels.</param>
/// <param name="Height">The page's height in pixels.</param>
/// <param name="Regions">The text found.</param>
public record OcrPage(int Page, bool Full, int Width, int Height, List<OcrRegion> Regions);

/// <summary>What OCR read from a file: the pages it looked at.</summary>
/// <param name="PageCount">The pages in the file.</param>
/// <param name="Pages">The pages read, in order.</param>
public record OcrDocument(int PageCount, List<OcrPage> Pages);

/// <summary>Reads the text of a bill's pages (a PDF, or one image).</summary>
public interface IBillOcr
{
    /// <summary>The pages in the file: a PDF's pages, 1 for an image.</summary>
    int PageCount(byte[] file);

    /// <summary>Reads a page (from 1): the whole page, or only its top third (to find out whether it is a bill page).</summary>
    OcrPage Read(byte[] file, int page, bool full);
}

/// <summary>
/// OCR with PaddleOCR (PP-OCRv5, the models bundled with Sdcb.PaddleOCR.Models.Local; Apache-2.0), over pages drawn by PDFium (PDFtoImage; MIT). Everything runs on this server: no file leaves it.
/// One reading at a time: the engine is not thread-safe and uses every core.
/// </summary>
public sealed class PaddleBillOcr : IBillOcr, IDisposable
{
    /// <summary>The resolution pages are drawn at: at 300 every amount of the sample bills was read right (200 dropped a digit); reading time hardly changes.</summary>
    public const int Dpi = 300;

    private readonly Lazy<PaddleOcrAll> engine = new(() =>
        new PaddleOcrAll(LocalFullModels.ChineseV5, PaddleDevice.Mkldnn()) { AllowRotateDetection = false, Enable180Classification = false });

    private readonly object gate = new();

    /// <summary>Whether the file is a PDF (by its first bytes).</summary>
    public static bool IsPdf(byte[] file) => file.Length > 4 && file[0] == '%' && file[1] == 'P' && file[2] == 'D' && file[3] == 'F';

    /// <inheritdoc />
    public int PageCount(byte[] file) => IsPdf(file) ? Conversion.GetPageCount(file) : 1;

    /// <inheritdoc />
    public OcrPage Read(byte[] file, int page, bool full)
    {
        using var mat = Image(file, page);
        var width = mat.Width;
        var height = mat.Height;
        using var area = full ? mat.Clone() : new Mat(mat, new Rect(0, 0, width, Math.Max(1, height / 3)));
        PaddleOcrResult result;
        lock (gate) result = engine.Value.Run(area, 16);
        var regions = result.Regions.Where((r) => !string.IsNullOrWhiteSpace(r.Text)).Select((r) =>
        {
            var box = r.Rect.BoundingRect();
            return new OcrRegion(r.Text.Trim(), box.X, box.Y, box.Width, box.Height);
        }).ToList();
        return new OcrPage(page, full, width, height, regions);
    }

    private static Mat Image(byte[] file, int page)
    {
        if (!IsPdf(file))
        {
            var image = Cv2.ImDecode(file, ImreadModes.Color);
            if (image.Empty()) throw new InvalidDataException("The file is not a PDF or an image this server can read.");
            return image;
        }
        using var bitmap = Conversion.ToImage(file, page - 1, options: new RenderOptions(Dpi: Dpi, BackgroundColor: SKColors.White));
        using var png = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        return Cv2.ImDecode(png.ToArray(), ImreadModes.Color);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (engine.IsValueCreated) engine.Value.Dispose();
    }
}
