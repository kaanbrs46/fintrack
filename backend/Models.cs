record Credentials(string? Email,string? Password);
record EntryInput(string? Kind,string? Category,long AmountCents,DateOnly Date,string? Note);
record Entry(Guid Id,string Kind,string Category,long AmountCents,DateOnly Date,string Note);
record BudgetInput(string? Month,long AmountCents);
