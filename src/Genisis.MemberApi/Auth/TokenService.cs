using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Genisis.MemberApi.Common;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Genisis.MemberApi.Auth;

/// <summary>Makes access tokens, refresh tokens and one-time codes. Only hashes of the last two are ever stored.</summary>
public sealed class TokenService(IOptions<AuthOptions> options, TimeProvider time)
{
    /// <summary>Issuer and audience. The staff API uses others, so neither accepts the other's tokens even if the keys were ever the same.</summary>
    public const string Issuer = "genisis-member-api";

    private readonly byte[] _codeKey = HMACSHA256.HashData(Encoding.UTF8.GetBytes(options.Value.JwtKey), "one-time-code"u8);

    /// <summary>Key of the access tokens.</summary>
    public SymmetricSecurityKey SigningKey { get; } = new(Encoding.UTF8.GetBytes(options.Value.JwtKey));

    /// <summary>A signed access token for a member.</summary>
    public string AccessToken(string memberNo)
    {
        var now = time.GetUtcNow().UtcDateTime;
        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = Issuer,
            Audience = Issuer,
            Subject = new ClaimsIdentity([new Claim(JwtRegisteredClaimNames.Sub, memberNo)]),
            IssuedAt = now,
            NotBefore = now,
            Expires = now.AddMinutes(options.Value.AccessTokenMinutes),
            SigningCredentials = new SigningCredentials(SigningKey, SecurityAlgorithms.HmacSha256),
        });
    }

    /// <summary>A new random refresh token.</summary>
    public static string NewRefreshToken() => Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(32));

    /// <summary>What is stored of a refresh token (it is 256 random bits, so a plain hash is enough).</summary>
    public static byte[] HashRefreshToken(string token) => SHA256.HashData(Encoding.UTF8.GetBytes(token));

    /// <summary>A new six-digit code.</summary>
    public static string NewCode() => RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>What is stored of a code: keyed, because six digits can be guessed from a plain hash, and bound to its challenge.</summary>
    public byte[] HashCode(Guid challengeId, string code) => HMACSHA256.HashData(_codeKey, Encoding.UTF8.GetBytes($"{challengeId:N}:{code}"));
}
