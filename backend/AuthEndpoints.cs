using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Npgsql;

static class AuthEndpoints
{
    public static void Map(WebApplication app)
    {
        var routes = app.MapGroup("/api/auth");
        routes.MapPost("/register", async (Credentials input, NpgsqlDataSource db, PasswordHasher<string> hasher) => {
            var email = (input.Email ?? "").Trim().ToLowerInvariant();
            var password = input.Password ?? "";
            if (!Regex.IsMatch(email, @"^[^\s@]+@[^\s@]+\.[^\s@]+$") || email.Length > 254 || password.Length is < 10 or > 128)
                return Results.BadRequest(new { error = "Use a valid email and a password of 10–128 characters." });
            var id = Guid.NewGuid();
            await using var cmd = Db.Command(db, "INSERT INTO users(id,email,password_hash) VALUES($1,$2,$3)",id,email,hasher.HashPassword(email,password));
            try { await cmd.ExecuteNonQueryAsync(); }
            catch (PostgresException e) when(e.SqlState == "23505") { return Results.Conflict(new { error = "Account already exists." }); }
            return Results.Created("/api/auth/login", new { email });
        }).RequireRateLimiting("authentication");
        routes.MapPost("/login", async (Credentials input, NpgsqlDataSource db, PasswordHasher<string> hasher) => {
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
        }).RequireRateLimiting("authentication");
        routes.MapPost("/logout", async (HttpContext ctx,NpgsqlDataSource db) => {
            var token = Db.Token(ctx); if(token is null) return Results.Unauthorized();
            await using var cmd = Db.Command(db,"DELETE FROM sessions WHERE token_hash=$1",Db.Hash(token)); await cmd.ExecuteNonQueryAsync(); return Results.NoContent();
        });
    }
}
