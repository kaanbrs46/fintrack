using System.Security.Cryptography;
using System.Text;
using Npgsql;

static class Db {
    public static NpgsqlCommand Command(NpgsqlDataSource db,string sql,params object[] values){var cmd=db.CreateCommand(sql);foreach(var value in values)cmd.Parameters.Add(new NpgsqlParameter {Value=value});return cmd;}
    public static string Hash(string token)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    public static string? Token(HttpContext ctx){var h=ctx.Request.Headers.Authorization.ToString();return h.StartsWith("Bearer ",StringComparison.OrdinalIgnoreCase)&&h.Length==71?h[7..]:null;}
    public static async Task<Guid?> User(HttpContext ctx,NpgsqlDataSource db){var token=Token(ctx);if(token is null)return null;await using var cmd=Command(db,"SELECT user_id FROM sessions WHERE token_hash=$1 AND expires_at>now()",Hash(token));return await cmd.ExecuteScalarAsync() is Guid id?id:null;}
    public static bool Month(string? month,out DateOnly start){start=default;return DateOnly.TryParseExact(month+"-01","yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,out start)&&start.Year is >=2000 and <=2100;}
    public static bool Valid(EntryInput input)=>(input.Kind is "income" or "expense")&&input.Category is not null&&input.Category.Trim().Length is >=1 and <=50&&input.AmountCents is >0 and <=100_000_000_000&&input.Date.Year is >=2000 and <=2100&&(input.Note?.Length??0)<=200;
}
