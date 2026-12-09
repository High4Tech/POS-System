namespace SupermarketPos.Application.Dtos;

public sealed record StatementTotal(string Label,decimal Amount,bool Money=true);
public sealed record BusinessStatement(string Title,string StoreName,string Language,DateTime CreatedAt,
    string[] Headers,IReadOnlyList<string[]> Rows,IReadOnlyList<StatementTotal> Totals,string[] Notes);
