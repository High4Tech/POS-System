using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using SupermarketPos.Application.Dtos;
using SupermarketPos.Domain.Common;
using SupermarketPos.Domain.Localization;
using SupermarketPos.Domain.Pricing;

namespace SupermarketPos.Infrastructure.Documents;

public sealed class StatementDocument(BusinessStatement statement):IDocument
{
    public DocumentMetadata GetMetadata()=>DocumentMetadata.Default;
    public void Compose(IDocumentContainer container)
    {
        var culture=PosText.Culture(statement.Language);string T(string key)=>PosText.Get(key,culture);
        container.Page(page=>
        {
            page.Size(statement.Headers.Length>6?PageSizes.A4.Landscape():PageSizes.A4);page.Margin(24);
            page.DefaultTextStyle(t=>t.FontSize(9).FontFamily(ReceiptFonts.Family(statement.Language)));
            if(culture.TextInfo.IsRightToLeft)page.ContentFromRightToLeft();
            page.Header().Column(c=>{c.Item().Text(statement.StoreName).Bold().FontSize(15);c.Item().Text(T(statement.Title)).Bold().FontSize(12);c.Item().Text(statement.CreatedAt.ToString("g",culture));});
            page.Content().PaddingVertical(12).Column(c=>
            {
                c.Spacing(5);foreach(var note in statement.Notes)c.Item().Text(note);
                c.Item().Table(table=>
                {
                    table.ColumnsDefinition(columns=>{for(var i=0;i<statement.Headers.Length;i++)columns.RelativeColumn(i==0?1.7f:1);});
                    table.Header(h=>{foreach(var header in statement.Headers)h.Cell().BorderBottom(1).Padding(4).Text(T(header)).Bold();});
                    foreach(var row in statement.Rows)foreach(var value in row)table.Cell().BorderBottom(0.4f).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(value);
                });
                foreach(var total in statement.Totals)c.Item().Text(T(total.Label)+": "+(total.Money?Money.Format(total.Amount):total.Amount.ToString("0.###",culture))).Bold();
            });
            page.Footer().AlignCenter().Text(t=>{t.CurrentPageNumber();t.Span(" / ");t.TotalPages();});
        });
    }
}
