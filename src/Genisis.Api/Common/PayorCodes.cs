namespace Genisis.Api.Common;

/// <summary>
/// Payor codes in the program's rules. The rules name a payor by its original code (AX, TK, ...). On a database whose 25 test payors were given new codes
/// (deploy/azure/db/masking of Genesis CIS) the setting <c>Payors:RenamedCodes</c> is true, and the codes are translated here. The two codes of a pair changed
/// places there, so the same table works both ways. In every other database a code is its own: XA, for one, is another company in the full database.
/// </summary>
public static class PayorCodes
{
    /// <summary>The setting that says the database has the new codes.</summary>
    public const string Setting = "Payors:RenamedCodes";

    private static readonly Dictionary<string, string> Pairs = Both(
        "AC CA", "AH HA", "AN NA", "AO OA", "AQ QA", "AR RA", "AX XA", "AY YA", "BS SB", "CT TC", "GL LG", "GT TG", "IW WI",
        "MQ QM", "PJ JP", "PN NP", "RW WR", "SE ES", "SI IS", "ST TS", "TA AT", "TK KT", "UB BU", "WK KW");

    private static readonly AsyncLocal<bool?> Scoped = new();
    private static bool configured;

    /// <summary>Whether this database has the new codes.</summary>
    public static bool Renamed => Scoped.Value ?? configured;

    /// <summary>Called once at start-up with the setting.</summary>
    public static void Configure(bool renamed) => configured = renamed;

    /// <summary>Other codes for the current flow only: for tests, which run side by side.</summary>
    public static IDisposable Use(bool renamed)
    {
        var before = Scoped.Value;
        Scoped.Value = renamed;
        return new Restore(before);
    }

    /// <summary>The original code of a code from the database, to compare with the code in a rule; upper case without spaces, "" for none.</summary>
    public static string Original(string? databaseCode) => Swap(databaseCode);

    /// <summary>Whether a code from the database is the payor of a rule.</summary>
    public static bool Is(string? databaseCode, string originalCode) => Original(databaseCode) == originalCode;

    private static string Swap(string? code)
    {
        var c = (code ?? "").Trim().ToUpperInvariant();
        return Renamed && Pairs.TryGetValue(c, out var other) ? other : c;
    }

    private static Dictionary<string, string> Both(params string[] pairs) =>
        pairs.Select(p => p.Split(' ')).SelectMany(p => new[] { (Key: p[0], Value: p[1]), (Key: p[1], Value: p[0]) }).ToDictionary(p => p.Key, p => p.Value);

    private sealed class Restore(bool? before) : IDisposable
    {
        public void Dispose() => Scoped.Value = before;
    }
}
