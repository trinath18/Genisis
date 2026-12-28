using System.Net;
using System.Net.Http.Json;
using Genisis.Api.Common;
using Genisis.Api.Data;
using Genisis.Api.MemberPortal;
using Microsoft.Extensions.Logging.Abstractions;

namespace Genisis.Api.Tests;

/// <summary>The staff's side of the member portal's hospital claims, against a fake repository.</summary>
public class MemberClaimsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private sealed class FakeRepository(int result = 0) : IMemberClaimRepository
    {
        public List<string> Calls { get; } = [];

        public Task<List<MemberClaimRow>> ListAsync(IDbSession session, bool open, string? search)
        {
            Calls.Add($"list {open} {search ?? "-"}");
            return Task.FromResult(new List<MemberClaimRow>());
        }

        public Task<MemberClaimDetail?> GetAsync(IDbSession session, string submissionNo) => Task.FromResult<MemberClaimDetail?>(null);

        public Task<MemberRequestFile?> DocumentAsync(IDbSession session, string submissionNo, int documentId) => Task.FromResult<MemberRequestFile?>(null);

        public Task<int> SetStatusAsync(IDbSession session, string submissionNo, string status, string note, string userCode)
        {
            Calls.Add($"{status} {submissionNo} {note} {userCode}");
            return Task.FromResult(result);
        }

        public Task<int> LinkCaseAsync(IDbSession session, string submissionNo, string caseNo, string userCode)
        {
            Calls.Add($"case {submissionNo} {caseNo} {userCode}");
            return Task.FromResult(result);
        }
    }

    private static MemberClaimService Service(FakeSessions sessions, FakeRepository repository) => new(sessions, repository, NullLogger<MemberClaimService>.Instance);

    [Fact]
    public async Task Asking_declining_and_linking_are_saved_with_the_user()
    {
        var sessions = new FakeSessions();
        var repository = new FakeRepository();
        var service = Service(sessions, repository);
        await service.AskAsync("SUB-0000001", " Please add the quote. ", "USER1");
        await service.DeclineAsync("SUB-0000001", "Not covered.", "USER1");
        await service.LinkCaseAsync("SUB-0000001", " ZZ1 ", "USER1");
        await service.ListAsync(true, "  ");
        Assert.Equal(["I SUB-0000001 Please add the quote. USER1", "D SUB-0000001 Not covered. USER1", "case SUB-0000001 ZZ1 USER1", "list True -"], repository.Calls);
        Assert.True(sessions.Sessions.Take(3).All(s => s.Committed));
    }

    [Theory]
    [InlineData(1, typeof(NotFoundException))]
    [InlineData(2, typeof(ConflictException))]
    [InlineData(3, typeof(BusinessRuleException))]
    [InlineData(4, typeof(BusinessRuleException))]
    [InlineData(5, typeof(ConflictException))]
    public async Task A_case_that_cannot_be_linked_is_said_so_and_nothing_is_committed(int result, Type error)
    {
        var sessions = new FakeSessions();
        Assert.Equal(error, (await Record.ExceptionAsync(() => Service(sessions, new FakeRepository(result)).LinkCaseAsync("SUB-0000001", "ZZ1", "USER1")))?.GetType());
        Assert.False(sessions.Last.Committed);
    }

    [Theory]
    [InlineData(2, "declined already")]
    [InlineData(3, "registered as a case")]
    public async Task A_claim_that_cannot_be_declined_is_said_so_and_nothing_is_committed(int result, string message)
    {
        var sessions = new FakeSessions();
        var error = await Assert.ThrowsAsync<ConflictException>(() => Service(sessions, new FakeRepository(result)).DeclineAsync("SUB-0000001", "x", "USER1"));
        Assert.Contains(message, error.Message);
        Assert.False(sessions.Last.Committed);
    }

    [Fact]
    public async Task A_missing_claim_is_not_found()
    {
        var service = Service(new FakeSessions(), new FakeRepository(1));
        await Assert.ThrowsAsync<NotFoundException>(() => service.GetAsync("SUB-0000009"));
        await Assert.ThrowsAsync<NotFoundException>(() => service.DocumentAsync("SUB-0000009", 1));
        await Assert.ThrowsAsync<NotFoundException>(() => service.AskAsync("SUB-0000009", "x", "USER1"));
    }

    [Fact]
    public async Task The_screen_needs_the_case_registration_right_and_a_message()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.ClientWith(null).GetAsync("/api/case/member-claims")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await factory.ClientWith(ApiFactory.NoRights).GetAsync("/api/case/member-claims")).StatusCode);
        var client = factory.ClientWith(ApiFactory.AllRights);
        var answer = await client.PostAsJsonAsync("/api/case/member-claims/SUB-0000001/ask", new { note = " " });
        Assert.Equal(HttpStatusCode.BadRequest, answer.StatusCode);
        Assert.Contains("Please Enter a Message for the Member", await answer.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync("/api/case/member-claims/SUB-0000001/case", new { caseNo = "1234567890123456" })).StatusCode);
    }
}
