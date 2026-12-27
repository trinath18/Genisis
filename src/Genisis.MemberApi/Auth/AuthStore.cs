using System.Data;
using Dapper;
using Genisis.MemberApi.Common;

namespace Genisis.MemberApi.Auth;

/// <summary>A session a refresh token belongs to.</summary>
public sealed record MemberSession
{
    /// <summary>Membership number.</summary>
    public string MemberNo { get; init; } = "";

    /// <summary>When the session ends, however often it is refreshed (UTC).</summary>
    public DateTime ExpiresUtc { get; init; }

    /// <summary><c>web</c> or <c>app</c>.</summary>
    public string Client { get; init; } = "";
}

/// <summary>Codes and sessions (the <c>memberportal.Auth_*</c> procedures).</summary>
public interface IAuthStore
{
    /// <summary>Records a code when the details match; null when nothing is to be sent.</summary>
    Task<CodeContact?> StartAsync(Guid challengeId, string memberNo, DateOnly dateOfBirth, byte[] codeHash, int minutes, string? clientIp);

    /// <summary>The member of a good code, or null.</summary>
    Task<string?> VerifyAsync(Guid challengeId, byte[] codeHash);

    /// <summary>Opens a session.</summary>
    Task OpenSessionAsync(string memberNo, byte[] tokenHash, string client, DateTime expiresUtc);

    /// <summary>Swaps a refresh token for the next, or null when it is not good any more.</summary>
    Task<MemberSession?> RefreshAsync(byte[] tokenHash, byte[] newHash);

    /// <summary>Ends the session of a refresh token.</summary>
    Task SignOutAsync(byte[] tokenHash);
}

/// <inheritdoc />
public sealed class AuthStore(MemberDb db) : IAuthStore
{
    /// <inheritdoc />
    public async Task<CodeContact?> StartAsync(Guid challengeId, string memberNo, DateOnly dateOfBirth, byte[] codeHash, int minutes, string? clientIp)
    {
        await using var connection = db.Create();
        return await connection.QueryFirstOrDefaultAsync<CodeContact>("memberportal.Auth_Start",
            new { challengeId, memberNo, dob = dateOfBirth.ToDateTime(TimeOnly.MinValue), codeHash, minutes, clientIp }, commandType: CommandType.StoredProcedure);
    }

    /// <inheritdoc />
    public async Task<string?> VerifyAsync(Guid challengeId, byte[] codeHash)
    {
        await using var connection = db.Create();
        return await connection.QueryFirstOrDefaultAsync<string>("memberportal.Auth_Verify", new { challengeId, codeHash }, commandType: CommandType.StoredProcedure);
    }

    /// <inheritdoc />
    public async Task OpenSessionAsync(string memberNo, byte[] tokenHash, string client, DateTime expiresUtc)
    {
        await using var connection = db.Create();
        await connection.ExecuteAsync("memberportal.Auth_OpenSession", new { memberNo, familyId = Guid.NewGuid(), tokenHash, client, expiresUtc }, commandType: CommandType.StoredProcedure);
    }

    /// <inheritdoc />
    public async Task<MemberSession?> RefreshAsync(byte[] tokenHash, byte[] newHash)
    {
        await using var connection = db.Create();
        return await connection.QueryFirstOrDefaultAsync<MemberSession>("memberportal.Auth_Refresh", new { tokenHash, newHash }, commandType: CommandType.StoredProcedure);
    }

    /// <inheritdoc />
    public async Task SignOutAsync(byte[] tokenHash)
    {
        await using var connection = db.Create();
        await connection.ExecuteAsync("memberportal.Auth_SignOut", new { tokenHash }, commandType: CommandType.StoredProcedure);
    }
}
