using System.Data;
using System.Globalization;
using Dapper;
using FluentValidation;
using Genisis.Api.Common;
using Genisis.Api.Data;

namespace Genisis.Api.Maintenance.EntityTables;

/// <summary>A record of a tab as the screen sends it: every field as text, by its key.</summary>
public class EntityRecordRequest
{
    /// <summary>The fields (dates dd/mm/yyyy, amounts as typed, drop-downs by their code).</summary>
    public Dictionary<string, string?> Values { get; set; } = [];
}

/// <summary>The body must hold the values; the tab's own checks (mandatory fields in the desktop's order, lengths, choices) are the service's, as they
/// depend on the tab named in the route.</summary>
public sealed class EntityRecordRequestValidator : RequestValidator<EntityRecordRequest>
{
    /// <summary>Declares the rule.</summary>
    public EntityRecordRequestValidator() => RuleFor(r => r.Values).NotNull().WithMessage("Please enter the record.");
}

/// <summary>An entry of a drop-down.</summary>
public sealed record EntityLookupOption
{
    /// <summary>What is stored.</summary>
    public string Code { get; set; } = "";

    /// <summary>What is shown after the code.</summary>
    public string Name { get; set; } = "";
}

/// <summary>A tab's list, cut at <see cref="EntityTableService.MaxRows"/> rows.</summary>
public sealed record EntitySearchResult(List<Dictionary<string, string?>> Rows, bool Truncated, int Limit);

/// <summary>The outcome of a guarded write: Result (0 done, 1 not found, 2 refused), the code given or kept, and the refusal's message.</summary>
public sealed record EntityWriteResult
{
    /// <summary>0 done, 1 not found, 2 refused.</summary>
    public int Result { get; set; }

    /// <summary>The record's code (generated codes on Add).</summary>
    public string? Code { get; set; }

    /// <summary>Why a delete was refused (the desktop's text).</summary>
    public string? Message { get; set; }
}

/// <summary>Calls the tabs' procedures (genisis.Entity{Procedure}_*, 800_maintenance_entity_tables.sql).</summary>
public interface IEntityTableRepository
{
    /// <summary>A drop-down list.</summary>
    Task<List<EntityLookupOption>> LookupAsync(IDbSession session, string list);

    /// <summary>Rows of a _Search or _Get procedure, every column as text.</summary>
    Task<List<Dictionary<string, string?>>> QueryAsync(IDbSession session, string procedure, DynamicParameters parameters);

    /// <summary>A _Save or _Delete procedure.</summary>
    Task<EntityWriteResult> WriteAsync(IDbSession session, string procedure, DynamicParameters parameters);
}

/// <inheritdoc />
public sealed class EntityTableRepository : IEntityTableRepository
{
    /// <inheritdoc />
    public Task<List<EntityLookupOption>> LookupAsync(IDbSession session, string list) =>
        session.Connection.ProcQueryAsync<EntityLookupOption>("genisis.EntityTables_Lookup", new { list }, session.Transaction);

    /// <inheritdoc />
    public async Task<List<Dictionary<string, string?>>> QueryAsync(IDbSession session, string procedure, DynamicParameters parameters)
    {
        var rows = await session.Connection.QueryAsync(procedure, parameters, session.Transaction, commandType: CommandType.StoredProcedure);
        return rows.Cast<IDictionary<string, object?>>()
            .Select(r => r.ToDictionary(c => c.Key, c => c.Value is null or DBNull ? null : Convert.ToString(c.Value, CultureInfo.InvariantCulture)?.Trim()))
            .ToList();
    }

    /// <inheritdoc />
    public Task<EntityWriteResult> WriteAsync(IDbSession session, string procedure, DynamicParameters parameters) =>
        session.Connection.ProcSingleAsync<EntityWriteResult>(procedure, parameters, session.Transaction);
}

/// <summary>Maintenance > Entity, the tabs of the legacy frmMaintenanceGeneral other than Hospital Info: search, open, add, change and delete, with the
/// desktop's checks and messages (<see cref="EntityTableCatalog"/>).</summary>
public class EntityTableService(IDbSessions sessions, IEntityTableRepository repository, ILogger<EntityTableService> log)
{
    /// <summary>The most rows a list returns.</summary>
    public const int MaxRows = 2000;

    /// <summary>The desktop's message when an added key is taken.</summary>
    public const string Duplicated = "Record Duplicated! Please Change The Corresponding Field";

    /// <summary>The tab, or <see cref="NotFoundException"/>.</summary>
    public static EntityTable Table(string name) => EntityTableCatalog.Find(name) ?? throw new NotFoundException($"There is no Entity tab called {name}.");

    /// <summary>Every list the tabs' drop-downs use.</summary>
    public async Task<Dictionary<string, List<EntityLookupOption>>> GetLookupsAsync()
    {
        await using var session = await sessions.OpenAsync();
        var result = new Dictionary<string, List<EntityLookupOption>>();
        foreach (var list in EntityTableCatalog.Lookups) result[list] = await repository.LookupAsync(session, list);
        return result;
    }

    /// <summary>The records matching the criteria the tab knows (others are ignored; blank ones are not applied).</summary>
    public async Task<EntitySearchResult> SearchAsync(string name, IReadOnlyDictionary<string, string?> criteria)
    {
        var table = Table(name);
        var p = new DynamicParameters();
        foreach (var s in table.Search)
            if (criteria.TryGetValue(s.Key, out var v) && !string.IsNullOrWhiteSpace(v))
            {
                var text = v.Trim().ToUpperInvariant();
                if (text.Contains(" - ", StringComparison.Ordinal)) text = text[..text.IndexOf(" - ", StringComparison.Ordinal)].Trim();
                p.Add(s.Key, s.Exact || s.Choices is not null ? text : Like(text), DbType.String, size: 4000);
            }
        await using var session = await sessions.OpenAsync();
        var rows = await repository.QueryAsync(session, $"genisis.Entity{table.Procedure}_Search", p);
        var truncated = rows.Count > MaxRows;
        return new EntitySearchResult(truncated ? rows.Take(MaxRows).ToList() : rows, truncated, MaxRows);
    }

    /// <summary>One record by its key. Throws <see cref="NotFoundException"/> ("Record not found") when there is none.</summary>
    public async Task<Dictionary<string, string?>> GetAsync(string name, IReadOnlyDictionary<string, string?> keys)
    {
        var table = Table(name);
        await using var session = await sessions.OpenAsync();
        return await GetAsync(session, table, KeyParameters(table, keys));
    }

    /// <summary>Adds (<paramref name="keys"/> null) or changes the record with those keys; returns the saved record. Key fields and the fields the
    /// desktop's Edit locked keep their saved values on a change.</summary>
    public async Task<Dictionary<string, string?>> SaveAsync(string name, IReadOnlyDictionary<string, string?>? keys, IReadOnlyDictionary<string, string?> values, string userCode)
    {
        var table = Table(name);
        var isNew = keys is null;
        var clean = Clean(table, values);
        await using var session = await sessions.BeginAsync();
        if (!isNew)
        {
            var saved = await GetAsync(session, table, KeyParameters(table, keys!));
            foreach (var f in table.Fields.Where(f => f.IsKey || f.FixedOnEdit || f.Generated)) clean[f.Key] = saved.GetValueOrDefault(f.Key);
        }
        var problem = Problem(table, clean, isNew);
        if (problem is not null) throw new BusinessRuleException(problem);

        var p = new DynamicParameters();
        p.Add("isNew", isNew, DbType.Boolean);
        foreach (var f in table.Fields.Where(f => !f.Generated || (!isNew && f.IsKey))) AddTyped(p, f, clean.GetValueOrDefault(f.Key));
        p.Add("user", userCode, DbType.String, size: 4000);
        var result = await repository.WriteAsync(session, $"genisis.Entity{table.Procedure}_Save", p);
        if (result.Result == StoredProcedures.Conflict) throw new BusinessRuleException(Duplicated);
        if (result.Result == StoredProcedures.NotFound) throw new NotFoundException("Record not found. Search again.");

        var stored = new Dictionary<string, string?>(clean);
        var generated = table.KeyFields.FirstOrDefault(f => f.Generated);
        if (generated is not null && result.Code is not null) stored[generated.Key] = result.Code;
        var record = await GetAsync(session, table, KeyParameters(table, stored));
        await session.CommitAsync();
        log.LogInformation("Entity {Table} {Key} {Action} by {User}", table.Name, KeyText(table, record), isNew ? "added" : "changed", userCode);
        return record;
    }

    /// <summary>Deletes the record. Refused (the desktop's "This record cannot be deleted because it is used in ...") while another table uses it.</summary>
    public async Task DeleteAsync(string name, IReadOnlyDictionary<string, string?> keys, string userCode)
    {
        var table = Table(name);
        if (!table.CanDelete) throw new BusinessRuleException($"{table.Title} records cannot be deleted here.");
        var p = KeyParameters(table, keys);
        await using var session = await sessions.BeginAsync();
        var result = await repository.WriteAsync(session, $"genisis.Entity{table.Procedure}_Delete", p);
        if (result.Result == StoredProcedures.NotFound) throw new NotFoundException("Record not found. Search again.");
        if (result.Result == StoredProcedures.Conflict) throw new BusinessRuleException(result.Message ?? "This record cannot be deleted because it is in use!");
        await session.CommitAsync();
        log.LogInformation("Entity {Table} {Key} deleted by {User}", table.Name, string.Join("/", keys.Values), userCode);
    }

    /// <summary>The values as stored: trimmed (blank is null), upper-cased for <see cref="EntityFieldKind.Text"/> (ChkStr), a drop-down by its code.</summary>
    public static Dictionary<string, string?> Clean(EntityTable table, IReadOnlyDictionary<string, string?> values)
    {
        var clean = new Dictionary<string, string?>();
        foreach (var f in table.Fields)
        {
            var v = values.GetValueOrDefault(f.Key)?.Trim();
            if (string.IsNullOrEmpty(v)) { clean[f.Key] = null; continue; }
            // A drop-down's "code - label" is stored as its code (the desktop's Trim(Mid(cbo, 1, n))).
            if (f.Choices is not null && v.Contains(" - ", StringComparison.Ordinal)) v = v[..v.IndexOf(" - ", StringComparison.Ordinal)].Trim();
            clean[f.Key] = f.Kind == EntityFieldKind.Text ? v.ToUpperInvariant() : v;
        }
        return clean;
    }

    /// <summary>The first problem of the record, the desktop's mandatory-field messages first (in the order of the fields), or null.</summary>
    public static string? Problem(EntityTable table, IReadOnlyDictionary<string, string?> values, bool isNew)
    {
        foreach (var f in table.Fields.Where(f => f.Required is not null && !f.Generated))
            if (string.IsNullOrWhiteSpace(values.GetValueOrDefault(f.Key))) return f.Required;
        foreach (var f in table.Fields.Where(f => !f.Generated))
        {
            var v = values.GetValueOrDefault(f.Key);
            if (string.IsNullOrEmpty(v)) continue;
            switch (f.Kind)
            {
                case EntityFieldKind.Date when ParseDate(v) is null:
                    return $"{f.Label}: Invalid Date Format!";
                case EntityFieldKind.Money when ParseMoney(v) is null:
                    return $"{f.Label} must be a number.";
                case EntityFieldKind.Integer when !int.TryParse(v, NumberStyles.None, CultureInfo.InvariantCulture, out _):
                    return $"{f.Label} must be a whole number.";
            }
            if ((f.Kind is EntityFieldKind.Text or EntityFieldKind.PlainText) && v.Length > f.Max) return $"{f.Label} can have at most {f.Max} characters.";
            if (f.Choices is not null && !f.Choices.Any(c => c.Split(" - ")[0] == v)) return $"{f.Label} must be one of {string.Join(", ", f.Choices)}.";
            if (isNew && f.IsKey && !v.All(ch => char.IsLetterOrDigit(ch) || ch is '-' or '_')) return $"{f.Label} can have only letters, digits, - and _.";
        }
        return null;
    }

    /// <summary>A dd/mm/yyyy (or yyyy-mm-dd) date, or null.</summary>
    public static DateTime? ParseDate(string text) =>
        DateTime.TryParseExact(text.Trim(), ["dd/MM/yyyy", "d/M/yyyy", "yyyy-MM-dd"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;

    /// <summary>An amount (commas allowed), or null.</summary>
    public static decimal? ParseMoney(string text) =>
        decimal.TryParse(text.Replace(",", "", StringComparison.Ordinal).Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out var m) ? m : null;

    /// <summary>The search text for LIKE, with its wildcards taken literally.</summary>
    public static string Like(string text) => text.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_").Replace("[", @"\[");

    private static void AddTyped(DynamicParameters p, EntityField f, string? v)
    {
        switch (f.Kind)
        {
            case EntityFieldKind.Date: p.Add(f.Key, v is null ? null : ParseDate(v), DbType.DateTime); break;
            case EntityFieldKind.Money: p.Add(f.Key, v is null ? null : ParseMoney(v), DbType.Currency); break;
            case EntityFieldKind.Integer: p.Add(f.Key, v is null ? null : int.Parse(v, CultureInfo.InvariantCulture), DbType.Int32); break;
            default: p.Add(f.Key, v, DbType.String, size: 4000); break;
        }
    }

    private static DynamicParameters KeyParameters(EntityTable table, IReadOnlyDictionary<string, string?> keys)
    {
        var p = new DynamicParameters();
        foreach (var f in table.KeyFields)
        {
            var v = keys.GetValueOrDefault(f.Key)?.Trim();
            if (string.IsNullOrEmpty(v)) throw new BusinessRuleException("Please search the record");
            if (f.Key == "id")
            {
                if (!int.TryParse(v, NumberStyles.None, CultureInfo.InvariantCulture, out var id)) throw new NotFoundException("Record not found");
                p.Add(f.Key, id, DbType.Int32);
            }
            else p.Add(f.Key, f.Kind == EntityFieldKind.Text ? v.ToUpperInvariant() : v, DbType.String, size: 4000);
        }
        return p;
    }

    private async Task<Dictionary<string, string?>> GetAsync(IDbSession session, EntityTable table, DynamicParameters keys) =>
        (await repository.QueryAsync(session, $"genisis.Entity{table.Procedure}_Get", keys)).FirstOrDefault() ?? throw new NotFoundException("Record not found");

    private static string KeyText(EntityTable table, IReadOnlyDictionary<string, string?> record) =>
        string.Join("/", table.KeyFields.Select(f => record.GetValueOrDefault(f.Key)));
}
