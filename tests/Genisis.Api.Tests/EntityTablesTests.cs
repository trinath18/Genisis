using Dapper;
using Genisis.Api.Common;
using Genisis.Api.Data;
using Genisis.Api.Maintenance.EntityTables;
using Microsoft.Extensions.Logging.Abstractions;

namespace Genisis.Api.Tests;

/// <summary>Maintenance > Entity (frmMaintenanceGeneral) tabs: the catalog, the checks in the desktop's order and the service against a fake repository;
/// the procedures in rolled-back sessions when GENISIS_TEST_MAINDB is set.</summary>
public class EntityTablesTests
{
    private sealed class FakeRepository(int saveResult = 0, int deleteResult = 0, string? deleteMessage = null) : IEntityTableRepository
    {
        public List<string> Calls { get; } = [];

        public Dictionary<string, string?> Record { get; set; } = new() { ["code"] = "ZZ", ["health"] = "S", ["payorGroup"] = "AXA", ["name"] = "SAVED" };

        public Task<List<EntityLookupOption>> LookupAsync(IDbSession session, string list) => Task.FromResult(new List<EntityLookupOption> { new() { Code = list, Name = list } });

        public Task<List<Dictionary<string, string?>>> QueryAsync(IDbSession session, string procedure, DynamicParameters parameters)
        {
            Calls.Add(procedure + " " + string.Join(",", parameters.ParameterNames.Select(n => $"{n}={parameters.Get<object?>(n)}")));
            if (procedure.EndsWith("_Search", StringComparison.Ordinal))
                return Task.FromResult(Enumerable.Range(0, 2005).Select(i => new Dictionary<string, string?> { ["code"] = i.ToString() }).ToList());
            return Task.FromResult(new List<Dictionary<string, string?>> { Record });
        }

        public Task<EntityWriteResult> WriteAsync(IDbSession session, string procedure, DynamicParameters parameters)
        {
            Calls.Add(procedure + " " + string.Join(",", parameters.ParameterNames.Select(n => $"{n}={parameters.Get<object?>(n)}")));
            return Task.FromResult(procedure.EndsWith("_Delete", StringComparison.Ordinal)
                ? new EntityWriteResult { Result = deleteResult, Message = deleteMessage }
                : new EntityWriteResult { Result = saveResult, Code = "T001" });
        }
    }

    private static EntityTableService Service(FakeSessions sessions, FakeRepository repository) => new(sessions, repository, NullLogger<EntityTableService>.Instance);

    private static readonly EntityTable Payor = EntityTableCatalog.Find("payors")!;

    [Fact]
    public void The_catalog_has_every_missing_tab_of_the_desktop_form_with_unique_names()
    {
        Assert.Equal(["Access Fees", "Payor Info", "Payor Branch", "Service Provider", "Hospital Group", "Group Company", "Payor Group", "Clinic Info",
            "Agent Maintenance", "Special Approval", "Invoice Rec. Mode"], EntityTableCatalog.Tables.Select(t => t.Title));
        Assert.Equal(EntityTableCatalog.Tables.Length, EntityTableCatalog.Tables.Select(t => t.Name).Distinct().Count());
        foreach (var t in EntityTableCatalog.Tables)
        {
            Assert.NotEmpty(t.KeyFields);
            foreach (var f in t.Fields.Where(f => f.Lookup is not null)) Assert.Contains(f.Lookup, EntityTableCatalog.Lookups);
        }
    }

    [Fact]
    public void A_payor_is_checked_in_the_desktops_order()
    {
        var v = new Dictionary<string, string?>();
        Assert.Equal("Please Enter Health Type", EntityTableService.Problem(Payor, v, true));
        v["health"] = "S";
        Assert.Equal("Please Enter Payor Code", EntityTableService.Problem(Payor, v, true));
        v["code"] = "ZZ";
        Assert.Equal("Please Enter Payor Group Code", EntityTableService.Problem(Payor, v, true));
        v["payorGroup"] = "AXA";
        Assert.Equal("Please Enter Payor Name", EntityTableService.Problem(Payor, v, true));
        v["name"] = "X";
        Assert.Equal("Please Enter Payor Address", EntityTableService.Problem(Payor, v, true));
        v["address1"] = "A";
        Assert.Null(EntityTableService.Problem(Payor, v, true));
        v["effectiveDate"] = "31/02/2026";
        Assert.Equal("Effective Date: Invalid Date Format!", EntityTableService.Problem(Payor, v, true));
        v["effectiveDate"] = "28/02/2026";
        v["conversion"] = "X";
        Assert.Equal("Conversion must be one of N - No, Y - Yes.", EntityTableService.Problem(Payor, v, true));
        v["conversion"] = "Y";
        v["code"] = "ZZZ";
        Assert.Equal("Payor Code can have at most 2 characters.", EntityTableService.Problem(Payor, v, true));
    }

    [Fact]
    public void Values_are_trimmed_upper_cased_like_ChkStr_and_drop_downs_keep_their_code()
    {
        var clean = EntityTableService.Clean(Payor, new Dictionary<string, string?> { ["name"] = "  axa affin ", ["conversion"] = "Y - Yes", ["address2"] = " " });
        Assert.Equal("AXA AFFIN", clean["name"]);
        Assert.Equal("Y", clean["conversion"]);
        Assert.Null(clean["address2"]);
    }

    [Fact]
    public async Task Adding_calls_the_save_with_typed_parameters_and_commits()
    {
        var sessions = new FakeSessions();
        var repository = new FakeRepository();
        await Service(sessions, repository).SaveAsync("payors", null,
            new Dictionary<string, string?> { ["health"] = "S", ["code"] = "zz", ["payorGroup"] = "AXA", ["name"] = "test", ["address1"] = "a", ["effectiveDate"] = "01/03/2026" }, "USER1");
        var save = repository.Calls.Single(c => c.StartsWith("genisis.EntityPayor_Save", StringComparison.Ordinal));
        Assert.Contains("isNew=True", save);
        Assert.Contains("code=ZZ", save);
        Assert.Contains("name=TEST", save);
        Assert.Contains("user=USER1", save);
        Assert.Contains("effectiveDate=", save);
        Assert.True(sessions.Last.Committed);
    }

    [Fact]
    public async Task A_taken_key_is_the_desktops_duplicate_message_and_nothing_is_committed()
    {
        var sessions = new FakeSessions();
        var ex = await Assert.ThrowsAsync<BusinessRuleException>(() => Service(sessions, new FakeRepository(saveResult: 2)).SaveAsync("payors", null,
            new Dictionary<string, string?> { ["health"] = "S", ["code"] = "ZZ", ["payorGroup"] = "AXA", ["name"] = "T", ["address1"] = "A" }, "U"));
        Assert.Equal(EntityTableService.Duplicated, ex.Message);
        Assert.False(sessions.Last.Committed);
    }

    [Fact]
    public async Task A_change_keeps_the_key_and_the_fields_edit_locked()
    {
        var repository = new FakeRepository();
        await Service(new FakeSessions(), repository).SaveAsync("payors", new Dictionary<string, string?> { ["code"] = "ZZ" },
            new Dictionary<string, string?> { ["health"] = "N", ["code"] = "QQ", ["payorGroup"] = "OTHER", ["name"] = "new name", ["address1"] = "A" }, "U");
        var save = repository.Calls.Single(c => c.StartsWith("genisis.EntityPayor_Save", StringComparison.Ordinal));
        Assert.Contains("isNew=False", save);
        Assert.Contains("code=ZZ", save);
        Assert.Contains("health=S", save);
        Assert.Contains("payorGroup=AXA", save);
        Assert.Contains("name=NEW NAME", save);
    }

    [Fact]
    public async Task A_delete_in_use_gives_the_desktops_message_and_group_companies_are_not_deleted()
    {
        var message = "This record cannot be deleted because it is used in Member Table!";
        var ex = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            Service(new FakeSessions(), new FakeRepository(deleteResult: 2, deleteMessage: message)).DeleteAsync("payors", new Dictionary<string, string?> { ["code"] = "AX" }, "U"));
        Assert.Equal(message, ex.Message);
        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            Service(new FakeSessions(), new FakeRepository()).DeleteAsync("group-companies", new Dictionary<string, string?> { ["code"] = "A001", ["payor"] = "AX" }, "U"));
        await Assert.ThrowsAsync<NotFoundException>(() => Service(new FakeSessions(), new FakeRepository()).SearchAsync("nothing", new Dictionary<string, string?>()));
    }

    [Fact]
    public async Task The_search_passes_only_the_tabs_criteria_escapes_like_text_and_is_cut()
    {
        var repository = new FakeRepository();
        var result = await Service(new FakeSessions(), repository).SearchAsync("payors", new Dictionary<string, string?> { ["name"] = "a_b", ["other"] = "x", ["code"] = " " });
        Assert.True(result.Truncated);
        Assert.Equal(EntityTableService.MaxRows, result.Rows.Count);
        Assert.Equal(@"genisis.EntityPayor_Search name=A\_B", repository.Calls.Single());
        repository.Calls.Clear();
        await Service(new FakeSessions(), repository).SearchAsync("agents", new Dictionary<string, string?> { ["code"] = "a_1" });
        Assert.Equal("genisis.EntityAgent_Search code=A_1", repository.Calls.Single());
    }

    [Fact]
    public async Task The_procedures_add_change_and_refuse_against_the_database_rolled_back()
    {
        if (TestDb.MainDb is null) return;
        var repository = new EntityTableRepository();
        await using var session = await TestDb.Sessions().BeginAsync();
        var p = new DynamicParameters();
        p.Add("isNew", true);
        p.Add("code", "Q9");
        p.Add("name", "TEST GROUP");
        p.Add("description", null);
        p.Add("user", "TEST");
        Assert.Equal(0, (await repository.WriteAsync(session, "genisis.EntityPayorGroup_Save", p)).Result);
        Assert.Equal(2, (await repository.WriteAsync(session, "genisis.EntityPayorGroup_Save", p)).Result);
        var get = new DynamicParameters();
        get.Add("code", "Q9");
        Assert.Equal("TEST GROUP", (await repository.QueryAsync(session, "genisis.EntityPayorGroup_Get", get)).Single()["name"]);
        Assert.Equal(0, (await repository.WriteAsync(session, "genisis.EntityPayorGroup_Delete", get)).Result);
        var used = new DynamicParameters();
        used.Add("code", (await repository.QueryAsync(session, "genisis.EntityPayor_Search", new DynamicParameters())).First()["payorGroup"]);
        Assert.Equal(2, (await repository.WriteAsync(session, "genisis.EntityPayorGroup_Delete", used)).Result);
        Assert.NotEmpty(await repository.LookupAsync(session, "health"));
    }
}
