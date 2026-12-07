namespace Genisis.Api.Plans;

/// <summary>
/// How many rows a Plan Maintenance list shows: the screen's list-size choice of 500, 1000, 1500 or 2000 rows, or 0 for all of them (up to
/// <see cref="AllCeiling"/>, which is above the size of every table these lists read). Any other value, or none, is the default 500.
/// </summary>
public static class ListSize
{
    /// <summary>The default and smallest list size.</summary>
    public const int Default = 500;

    /// <summary>The value that asks for every row.</summary>
    public const int All = 0;

    /// <summary>The most rows "All" returns.</summary>
    public const int AllCeiling = 100_000;

    /// <summary>The sizes the screen offers besides All.</summary>
    public static readonly IReadOnlyList<int> Steps = [500, 1000, 1500, 2000];

    /// <summary>The number of rows to return for the screen's choice.</summary>
    public static int Resolve(int? max) => max switch
    {
        All => AllCeiling,
        { } m when Steps.Contains(m) => m,
        _ => Default,
    };
}
