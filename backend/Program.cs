using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);
var connection = builder.Configuration.GetConnectionString("Database") ?? throw new InvalidOperationException("Set ConnectionStrings__Database.");
builder.Services.AddSingleton(NpgsqlDataSource.Create(connection));
builder.Services.AddSingleton<PasswordHasher<string>>();
var app = builder.Build();
app.UseDefaultFiles();
app.UseStaticFiles();
var db = app.Services.GetRequiredService<NpgsqlDataSource>();
await using (var init = db.CreateCommand("""
    CREATE TABLE IF NOT EXISTS users (id uuid PRIMARY KEY, email text UNIQUE NOT NULL, password_hash text NOT NULL);
    CREATE TABLE IF NOT EXISTS sessions (token_hash text PRIMARY KEY, user_id uuid NOT NULL REFERENCES users(id) ON DELETE CASCADE, expires_at timestamptz NOT NULL);
    CREATE TABLE IF NOT EXISTS entries (id uuid PRIMARY KEY, user_id uuid NOT NULL REFERENCES users(id) ON DELETE CASCADE,
        kind text NOT NULL CHECK(kind IN ('income','expense')), category text NOT NULL, amount_cents bigint NOT NULL CHECK(amount_cents > 0),
        entry_date date NOT NULL, note text NOT NULL);
    CREATE INDEX IF NOT EXISTS entries_user_date ON entries(user_id, entry_date);
    CREATE TABLE IF NOT EXISTS budgets (user_id uuid NOT NULL REFERENCES users(id) ON DELETE CASCADE, month date NOT NULL,
        amount_cents bigint NOT NULL CHECK(amount_cents > 0), PRIMARY KEY(user_id,month));
    """)) await init.ExecuteNonQueryAsync();

app.MapGet("/api/health", () => Results.Ok(new { status = "ok" }));
app.MapPost("/api/auth/register", async (Credentials input, NpgsqlDataSource db, PasswordHasher<string> hasher) => {
    var email = (input.Email ?? "").Trim().ToLowerInvariant();
    var password = input.Password ?? "";
    if (!Regex.IsMatch(email, @"^[^\s@]+@[^\s@]+\.[^\s@]+$") || email.Length > 254 || password.Length is < 10 or > 128)
        return Results.BadRequest(new { error = "Use a valid email and a password of 10–128 characters." });
    var id = Guid.NewGuid();
    await using var cmd = Db.Command(db, "INSERT INTO users(id,email,password_hash) VALUES($1,$2,$3)",id,email,hasher.HashPassword(email,password));
    try { await cmd.ExecuteNonQueryAsync(); }
    catch (PostgresException e) when(e.SqlState == "23505") { return Results.Conflict(new { error = "Account already exists." }); }
    return Results.Created("/api/auth/login", new { email });
});
app.MapPost("/api/auth/login", async (Credentials input, NpgsqlDataSource db, PasswordHasher<string> hasher) => {
    var email = (input.Email ?? "").Trim().ToLowerInvariant(); var password = input.Password ?? "";
    if (email.Length > 254 || password.Length > 128) return Results.Unauthorized();
    Guid id; string hash;
    await using (var cmd = Db.Command(db,"SELECT id,password_hash FROM users WHERE email=$1",email))
    await using (var reader = await cmd.ExecuteReaderAsync()) {
        if (!await reader.ReadAsync()) return Results.Unauthorized();
        id=reader.GetGuid(0); hash=reader.GetString(1);
    }
    if (hasher.VerifyHashedPassword(email,hash,password)==PasswordVerificationResult.Failed) return Results.Unauthorized();
    var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    await using (var clean = db.CreateCommand("DELETE FROM sessions WHERE expires_at <= now()")) await clean.ExecuteNonQueryAsync();
    await using var insert = Db.Command(db,"INSERT INTO sessions(token_hash,user_id,expires_at) VALUES($1,$2,now()+interval '8 hours')",Db.Hash(token),id);
    await insert.ExecuteNonQueryAsync();
    return Results.Ok(new { token, email });
});
app.MapPost("/api/auth/logout", async (HttpContext ctx,NpgsqlDataSource db) => {
    var token = Db.Token(ctx); if(token is null) return Results.Unauthorized();
    await using var cmd = Db.Command(db,"DELETE FROM sessions WHERE token_hash=$1",Db.Hash(token)); await cmd.ExecuteNonQueryAsync(); return Results.NoContent();
});
app.MapGet("/api/entries", async (HttpContext ctx,NpgsqlDataSource db,string? month) => {
    var user=await Db.User(ctx,db); if(user is null)return Results.Unauthorized();
    if(!Db.Month(month,out var start))return Results.BadRequest(new {error="Use YYYY-MM."});
    await using var cmd=Db.Command(db,"SELECT id,kind,category,amount_cents,entry_date,note FROM entries WHERE user_id=$1 AND entry_date >= $2 AND entry_date < $3 ORDER BY entry_date DESC,id",user.Value,start,start.AddMonths(1));
    await using var reader=await cmd.ExecuteReaderAsync();var entries=new List<Entry>();
    while(await reader.ReadAsync()) entries.Add(new(reader.GetGuid(0),reader.GetString(1),reader.GetString(2),reader.GetInt64(3),reader.GetFieldValue<DateOnly>(4),reader.GetString(5)));
    return Results.Ok(entries);
});
app.MapPost("/api/entries", async (HttpContext ctx,NpgsqlDataSource db,EntryInput input) => {
    var user=await Db.User(ctx,db); if(user is null)return Results.Unauthorized();
    if(!Db.Valid(input)) return Results.BadRequest(new {error="Invalid kind, category, amount or date."});
    var id=Guid.NewGuid();
    await using var cmd=Db.Command(db,"INSERT INTO entries(id,user_id,kind,category,amount_cents,entry_date,note) VALUES($1,$2,$3,$4,$5,$6,$7)",id,user.Value,input.Kind!,input.Category!.Trim(),input.AmountCents,input.Date,(input.Note??"").Trim());
    await cmd.ExecuteNonQueryAsync(); return Results.Created($"/api/entries/{id}",new {id});
});
app.MapPut("/api/entries/{id:guid}", async (Guid id,HttpContext ctx,NpgsqlDataSource db,EntryInput input) => {
    var user=await Db.User(ctx,db);if(user is null)return Results.Unauthorized();
    if(!Db.Valid(input))return Results.BadRequest(new {error="Invalid entry."});
    await using var cmd=Db.Command(db,"UPDATE entries SET kind=$1,category=$2,amount_cents=$3,entry_date=$4,note=$5 WHERE id=$6 AND user_id=$7",input.Kind!,input.Category!.Trim(),input.AmountCents,input.Date,(input.Note??"").Trim(),id,user.Value);
    return await cmd.ExecuteNonQueryAsync()==0?Results.NotFound():Results.NoContent();
});
app.MapDelete("/api/entries/{id:guid}", async (Guid id,HttpContext ctx,NpgsqlDataSource db) => {
    var user=await Db.User(ctx,db);if(user is null)return Results.Unauthorized();
    await using var cmd=Db.Command(db,"DELETE FROM entries WHERE id=$1 AND user_id=$2",id,user.Value);return await cmd.ExecuteNonQueryAsync()==0?Results.NotFound():Results.NoContent();
});
app.MapGet("/api/budget", async (HttpContext ctx,NpgsqlDataSource db,string? month) => {
    var user=await Db.User(ctx,db);if(user is null)return Results.Unauthorized();
    if(!Db.Month(month,out var start))return Results.BadRequest(new {error="Use YYYY-MM."});
    await using var cmd=Db.Command(db,"SELECT amount_cents FROM budgets WHERE user_id=$1 AND month=$2",user.Value,start);var amount=await cmd.ExecuteScalarAsync();return Results.Ok(new {amountCents=amount is long value?value:0L});
});
app.MapPut("/api/budget", async (HttpContext ctx,NpgsqlDataSource db,BudgetInput input) => {
    var user=await Db.User(ctx,db);if(user is null)return Results.Unauthorized();
    if(!Db.Month(input.Month,out var start)||input.AmountCents is <1 or >100_000_000_000)return Results.BadRequest(new {error="Invalid budget."});
    await using var cmd=Db.Command(db,"INSERT INTO budgets(user_id,month,amount_cents) VALUES($1,$2,$3) ON CONFLICT(user_id,month) DO UPDATE SET amount_cents=EXCLUDED.amount_cents",user.Value,start,input.AmountCents);await cmd.ExecuteNonQueryAsync();return Results.NoContent();
});
app.Run();

record Credentials(string? Email,string? Password);
record EntryInput(string? Kind,string? Category,long AmountCents,DateOnly Date,string? Note);
record Entry(Guid Id,string Kind,string Category,long AmountCents,DateOnly Date,string Note);
record BudgetInput(string? Month,long AmountCents);
static class Db {
    public static NpgsqlCommand Command(NpgsqlDataSource db,string sql,params object[] values){var cmd=db.CreateCommand(sql);foreach(var value in values)cmd.Parameters.Add(new NpgsqlParameter {Value=value});return cmd;}
    public static string Hash(string token)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    public static string? Token(HttpContext ctx){var h=ctx.Request.Headers.Authorization.ToString();return h.StartsWith("Bearer ",StringComparison.OrdinalIgnoreCase)&&h.Length==71?h[7..]:null;}
    public static async Task<Guid?> User(HttpContext ctx,NpgsqlDataSource db){var token=Token(ctx);if(token is null)return null;await using var cmd=Command(db,"SELECT user_id FROM sessions WHERE token_hash=$1 AND expires_at>now()",Hash(token));return await cmd.ExecuteScalarAsync() is Guid id?id:null;}
    public static bool Month(string? month,out DateOnly start){start=default;return DateOnly.TryParseExact(month+"-01","yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,out start)&&start.Year is >=2000 and <=2100;}
    public static bool Valid(EntryInput input)=>(input.Kind is "income" or "expense")&&input.Category is not null&&input.Category.Trim().Length is >=1 and <=50&&input.AmountCents is >0 and <=100_000_000_000&&input.Date.Year is >=2000 and <=2100&&(input.Note?.Length??0)<=200;
}
