using Npgsql;

static class FinanceEndpoints
{
    public static void Map(WebApplication app)
    {
        var routes = app.MapGroup("/api");
        routes.MapGet("/entries", async (HttpContext ctx,NpgsqlDataSource db,string? month) => {
            var user=await Db.User(ctx,db); if(user is null)return Results.Unauthorized();
            if(!Db.Month(month,out var start))return Results.BadRequest(new {error="Use YYYY-MM."});
            await using var cmd=Db.Command(db,"SELECT id,kind,category,amount_cents,entry_date,note FROM entries WHERE user_id=$1 AND entry_date >= $2 AND entry_date < $3 ORDER BY entry_date DESC,id",user.Value,start,start.AddMonths(1));
            await using var reader=await cmd.ExecuteReaderAsync();var entries=new List<Entry>();
            while(await reader.ReadAsync()) entries.Add(new(reader.GetGuid(0),reader.GetString(1),reader.GetString(2),reader.GetInt64(3),reader.GetFieldValue<DateOnly>(4),reader.GetString(5)));
            return Results.Ok(entries);
        });
        routes.MapPost("/entries", async (HttpContext ctx,NpgsqlDataSource db,EntryInput input) => {
            var user=await Db.User(ctx,db); if(user is null)return Results.Unauthorized();
            if(!Db.Valid(input)) return Results.BadRequest(new {error="Invalid kind, category, amount or date."});
            var id=Guid.NewGuid();
            await using var cmd=Db.Command(db,"INSERT INTO entries(id,user_id,kind,category,amount_cents,entry_date,note) VALUES($1,$2,$3,$4,$5,$6,$7)",id,user.Value,input.Kind!,input.Category!.Trim(),input.AmountCents,input.Date,(input.Note??"").Trim());
            await cmd.ExecuteNonQueryAsync(); return Results.Created($"/entries/{id}",new {id});
        });
        routes.MapPut("/entries/{id:guid}", async (Guid id,HttpContext ctx,NpgsqlDataSource db,EntryInput input) => {
            var user=await Db.User(ctx,db);if(user is null)return Results.Unauthorized();
            if(!Db.Valid(input))return Results.BadRequest(new {error="Invalid entry."});
            await using var cmd=Db.Command(db,"UPDATE entries SET kind=$1,category=$2,amount_cents=$3,entry_date=$4,note=$5 WHERE id=$6 AND user_id=$7",input.Kind!,input.Category!.Trim(),input.AmountCents,input.Date,(input.Note??"").Trim(),id,user.Value);
            return await cmd.ExecuteNonQueryAsync()==0?Results.NotFound():Results.NoContent();
        });
        routes.MapDelete("/entries/{id:guid}", async (Guid id,HttpContext ctx,NpgsqlDataSource db) => {
            var user=await Db.User(ctx,db);if(user is null)return Results.Unauthorized();
            await using var cmd=Db.Command(db,"DELETE FROM entries WHERE id=$1 AND user_id=$2",id,user.Value);return await cmd.ExecuteNonQueryAsync()==0?Results.NotFound():Results.NoContent();
        });
        routes.MapGet("/budget", async (HttpContext ctx,NpgsqlDataSource db,string? month) => {
            var user=await Db.User(ctx,db);if(user is null)return Results.Unauthorized();
            if(!Db.Month(month,out var start))return Results.BadRequest(new {error="Use YYYY-MM."});
            await using var cmd=Db.Command(db,"SELECT amount_cents FROM budgets WHERE user_id=$1 AND month=$2",user.Value,start);var amount=await cmd.ExecuteScalarAsync();return Results.Ok(new {amountCents=amount is long value?value:0L});
        });
        routes.MapPut("/budget", async (HttpContext ctx,NpgsqlDataSource db,BudgetInput input) => {
            var user=await Db.User(ctx,db);if(user is null)return Results.Unauthorized();
            if(!Db.Month(input.Month,out var start)||input.AmountCents is <1 or >100_000_000_000)return Results.BadRequest(new {error="Invalid budget."});
            await using var cmd=Db.Command(db,"INSERT INTO budgets(user_id,month,amount_cents) VALUES($1,$2,$3) ON CONFLICT(user_id,month) DO UPDATE SET amount_cents=EXCLUDED.amount_cents",user.Value,start,input.AmountCents);await cmd.ExecuteNonQueryAsync();return Results.NoContent();
        });
    }
}
