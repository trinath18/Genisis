using Genisis.Api.Common;
using Genisis.Api.Plans;
using Genisis.Api.Worksheet.Adjustment;
using Genisis.Api.Worksheet.Engine;

namespace Genisis.Api.Tests;

/// <summary>The rules follow the payor where the test payors have new codes, and stay as they are everywhere else.</summary>
public class PayorCodesTests
{
    [Fact]
    public void Without_the_setting_a_code_is_its_own()
    {
        using var _ = PayorCodes.Use(false);
        Assert.Equal("AX", PayorCodes.Original(" ax "));
        Assert.Equal("XA", PayorCodes.Original("XA"));
        Assert.Equal("", PayorCodes.Original(null));
    }

    [Fact]
    public void With_the_setting_the_codes_of_a_pair_change_places()
    {
        using var _ = PayorCodes.Use(true);
        Assert.Equal(("AX", "XA", "GL", "LG", "XL"),
            (PayorCodes.Original("XA"), PayorCodes.Original("AX"), PayorCodes.Original("LG"), PayorCodes.Original("GL"), PayorCodes.Original("XL")));
    }

    [Theory]
    [InlineData(false, "AX", true)]
    [InlineData(false, "XA", false)]
    [InlineData(true, "XA", true)]
    [InlineData(true, "AX", false)]
    public void The_rules_of_payor_AX_follow_the_payor(bool renamed, string code, bool applies)
    {
        using var _ = PayorCodes.Use(renamed);
        Assert.Equal(applies, FinalLgRules.NeedsTakeOverCheck(code, new DateTime(2026, 1, 1), new DateTime(2026, 6, 1)));
        Assert.Equal(applies ? 12 : 0, PlanValidator.ClientPlans(code).Count);
    }

    [Theory]
    [InlineData(false, "TK", "FULL")]
    [InlineData(false, "KT", "100.00")]
    [InlineData(true, "KT", "FULL")]
    [InlineData(true, "TK", "100.00")]
    public void Room_and_board_of_the_non_panel_hospital_follows_payor_TK(bool renamed, string code, string limit)
    {
        using var _ = PayorCodes.Use(renamed);
        var limits = PlanLimitRules.Derive([new PlanBenefit { Code = "101", Claimable = "100" }], 1, 0, new HashSet<int> { PlanLimitRules.RoomAndBoard }, code, PlanLimitRules.NonPanelHospital);
        Assert.Equal(limit, limits[PlanLimitRules.RoomAndBoard]);
    }
}
