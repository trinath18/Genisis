using Dapper;
using Genisis.Api.Common;
using Genisis.Api.Data;
using Genisis.Api.Maintenance.Hospitals;
using Microsoft.Extensions.Logging.Abstractions;

namespace Genisis.Api.Tests;

/// <summary>Maintenance > Entity > Hospital: the checks and the service, against a fake repository.</summary>
public class HospitalRulesTests
{
    private sealed class FakeRepository(int saveResult = 0, Hospital? existing = null) : IHospitalRepository
    {
        public List<string> Calls { get; } = [];

        public Task<List<HospitalGroup>> GetGroupsAsync(IDbSession session) => Task.FromResult(new List<HospitalGroup> { new() { Code = "OTHER", Name = "OTHERS" } });

        public Task<List<HospitalState>> GetStatesAsync(IDbSession session) => Task.FromResult(new List<HospitalState> { new() { Name = "JOHOR" } });

        public Task<List<HospitalListItem>> SearchAsync(IDbSession session, string? text, string? status)
        {
            Calls.Add($"search {text} {status}");
            return Task.FromResult(new List<HospitalListItem>());
        }

        public Task<Hospital?> GetAsync(IDbSession session, string name) => Task.FromResult(existing is not null && existing.Name == name ? existing : existing is null ? null : new Hospital { Code = existing.Code, Name = name });

        public Task<int> SaveAsync(IDbSession session, string? originalName, Hospital hospital, string userCode)
        {
            Calls.Add($"save {originalName} {hospital.Code} {hospital.Name} {hospital.Status} {hospital.Panel}");
            return Task.FromResult(saveResult);
        }
    }

    private static HospitalService Service(FakeSessions sessions, FakeRepository repository) => new(sessions, repository, NullLogger<HospitalService>.Instance);

    [Fact]
    public void A_hospital_needs_a_code_and_a_name_within_their_columns()
    {
        var validator = new HospitalValidator();
        Assert.Equal("Please Enter Hospital Code!", validator.FirstError(new Hospital { Name = "A" }));
        Assert.Equal("Hospital Code can have only letters, digits, - and _.", validator.FirstError(new Hospital { Code = "A B", Name = "A" }));
        Assert.Equal("Please Enter Hospital Name!", validator.FirstError(new Hospital { Code = "A1" }));
        Assert.Equal("Hospital Code can have at most 10 characters.", validator.FirstError(new Hospital { Code = new string('A', 11), Name = "A" }));
        Assert.Equal("Tel No can have at most 24 characters.", validator.FirstError(new Hospital { Code = "A1", Name = "A", TelNo = new string('1', 25) }));
        Assert.Equal("Status must be Private, Government or Overseas.", validator.FirstError(new Hospital { Code = "A1", Name = "A", Status = "X" }));
        Assert.Equal("Panel must be Y or N.", validator.FirstError(new Hospital { Code = "A1", Name = "A", Panel = "Q" }));
        Assert.Equal("Room and Board cannot be negative.", validator.FirstError(new Hospital { Code = "A1", Name = "A", RoomAndBoard = -1 }));
        Assert.Null(validator.FirstError(new Hospital { Code = "ab-1", Name = "A", Status = "p", Panel = "y", Email = "NA" }));
    }

    [Fact]
    public void Text_is_trimmed_blank_is_null_and_codes_are_upper_case()
    {
        var clean = HospitalService.Clean(new Hospital { Code = " ab1 ", Name = " Alpha ", State = "  ", Status = "p", Panel = "n", Discount = "y", RoomAndBoard = 150m });
        Assert.Equal(("AB1", "Alpha", (string?)null, "P", "N", "Y", 150m), (clean.Code, clean.Name, clean.State, clean.Status, clean.Panel, clean.Discount, clean.RoomAndBoard));
    }

    [Fact]
    public async Task A_search_takes_wildcards_literally()
    {
        Assert.Equal(@"50\% off\_x\[1\\", HospitalService.Like(@"50% off_x[1\"));
        var repository = new FakeRepository();
        await Service(new FakeSessions(), repository).SearchAsync(new HospitalSearch { Text = " 100% ", Status = "private" });
        Assert.Equal([@"search 100\% P"], repository.Calls);
    }

    [Fact]
    public async Task A_new_hospital_is_saved_and_committed()
    {
        var sessions = new FakeSessions();
        var repository = new FakeRepository();
        await Service(sessions, repository).SaveAsync(null, new Hospital { Code = "zz1", Name = "Zed", Status = "g", Panel = "y" }, "ZZTEST");
        Assert.Equal(["save  ZZ1 Zed G Y"], repository.Calls);
        Assert.True(sessions.Last.Committed);
    }

    [Fact]
    public async Task A_change_keeps_the_saved_code()
    {
        var repository = new FakeRepository(existing: new Hospital { Code = "OLD1", Name = "Old Name" });
        await Service(new FakeSessions(), repository).SaveAsync("Old Name", new Hospital { Code = "NEW9", Name = "New Name" }, "ZZTEST");
        Assert.Equal(["save Old Name OLD1 New Name  "], repository.Calls);
    }

    [Theory]
    [InlineData(-1, "Hospital Code ZZ1 is used by another hospital. Choose another code.")]
    [InlineData(-2, "A hospital named Zed is there already.")]
    public async Task A_refused_save_says_why_and_commits_nothing(int result, string message)
    {
        var sessions = new FakeSessions();
        var error = await Assert.ThrowsAnyAsync<BusinessRuleException>(() => Service(sessions, new FakeRepository(saveResult: result)).SaveAsync(null, new Hospital { Code = "ZZ1", Name = "Zed" }, "ZZTEST"));
        Assert.Equal(message, error.Message);
        Assert.False(sessions.Last.Committed);
    }

    [Fact]
    public async Task An_unknown_hospital_is_not_found()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => Service(new FakeSessions(), new FakeRepository()).GetAsync("Nowhere"));
        await Assert.ThrowsAsync<NotFoundException>(() => Service(new FakeSessions(), new FakeRepository()).SaveAsync("Nowhere", new Hospital { Code = "A", Name = "B" }, "ZZTEST"));
    }
}

/// <summary>Maintenance > Entity > Hospital against the database: every write runs in a transaction that is rolled back.</summary>
public class HospitalDatabaseTests
{
    private static HospitalRepository Repository => new();

    [Fact]
    public async Task A_hospital_is_added_found_changed_and_its_code_and_name_kept_unique()
    {
        if (TestDb.MainDb is null) return;
        await SqlScripts.EnsureDeployedAsync(TestDb.MainDb);
        await using var session = await TestDb.Sessions().BeginAsync();
        Assert.NotEmpty((await Repository.GetGroupsAsync(session)));
        Assert.Contains(await Repository.GetStatesAsync(session), s => s.Name == "JOHOR");
        var other = await session.Connection.QueryFirstAsync<(string Code, string Name)>("SELECT TOP (1) RTRIM(HOSCode), RTRIM(HOSName) FROM dbo.HOS ORDER BY HOSName", transaction: session.Transaction);

        var hospital = new Hospital { Code = "ZZTST", Name = "ZZ TEST HOSPITAL", State = "JOHOR", Status = "P", Panel = "Y", RoomAndBoard = 120m, GeneralManager = "GM" };
        Assert.Equal(0, await Repository.SaveAsync(session, null, hospital, "ZZTEST"));
        Assert.Equal(-1, await Repository.SaveAsync(session, null, new Hospital { Code = "ZZTST", Name = "ZZ ANOTHER" }, "ZZTEST"));
        Assert.Equal(-2, await Repository.SaveAsync(session, null, new Hospital { Code = "ZZTS2", Name = other.Name }, "ZZTEST"));
        var found = Assert.Single(await Repository.SearchAsync(session, "ZZ TEST", "P"));
        Assert.Equal(("ZZTST", "JOHOR", "Y"), (found.Code, found.State, found.Panel));
        Assert.Empty(await Repository.SearchAsync(session, "ZZ TEST", "G"));
        var saved = (await Repository.GetAsync(session, "ZZ TEST HOSPITAL"))!;
        Assert.Equal((120m, "GM", "ZZTEST"), (saved.RoomAndBoard, saved.GeneralManager, saved.LastUpdateUser));

        Assert.Equal(0, await Repository.SaveAsync(session, "ZZ TEST HOSPITAL", new Hospital { Code = "ZZTST", Name = "ZZ RENAMED HOSPITAL", Status = "G" }, "ZZTEST"));
        Assert.Null(await Repository.GetAsync(session, "ZZ TEST HOSPITAL"));
        Assert.Equal("G", (await Repository.GetAsync(session, "ZZ RENAMED HOSPITAL"))!.Status);
        Assert.Equal(-2, await Repository.SaveAsync(session, "ZZ RENAMED HOSPITAL", new Hospital { Code = "ZZTST", Name = other.Name }, "ZZTEST"));
        Assert.Equal(-3, await Repository.SaveAsync(session, "ZZ NOT THERE", new Hospital { Code = "ZZTST", Name = "X" }, "ZZTEST"));
    }

    [Fact]
    public async Task A_name_stored_with_a_line_break_is_found_by_its_key_and_saved_clean()
    {
        if (TestDb.MainDb is null) return;
        await SqlScripts.EnsureDeployedAsync(TestDb.MainDb);
        await using var session = await TestDb.Sessions().BeginAsync();
        await session.Connection.ExecuteAsync("INSERT dbo.HOS (HOSCode, HOSName) VALUES (N'ZZTLB', N'ZZ LINE BREAK' + NCHAR(13) + NCHAR(10))", transaction: session.Transaction);
        var row = Assert.Single(await Repository.SearchAsync(session, "ZZ LINE", null));
        Assert.Equal("ZZ LINE BREAK\r\n", row.Key);
        Assert.Equal("ZZ LINE BREAK\r\n", row.Name);
        Assert.Null(await Repository.GetAsync(session, "ZZ LINE BREAK"));
        Assert.Equal("ZZTLB", (await Repository.GetAsync(session, row.Key))!.Code);

        // Saved, the name is stored trimmed.
        Assert.Equal(0, await Repository.SaveAsync(session, row.Key, HospitalService.Clean(new Hospital { Code = "ZZTLB", Name = row.Name }), "ZZTEST"));
        Assert.Equal("ZZ LINE BREAK", (await Repository.GetAsync(session, "ZZ LINE BREAK"))!.Key);
    }
}
