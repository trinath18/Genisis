using Microsoft.Data.SqlClient;

namespace Genisis.MemberApi.Common;

/// <summary>Connections to the main database, as the portal's own restricted login (sql/member/grant-member-login.sql).</summary>
public sealed class MemberDb(IConfiguration configuration)
{
    /// <summary>A new connection; Dapper opens it.</summary>
    public SqlConnection Create() => new(configuration.GetConnectionString("MainDb"));
}
