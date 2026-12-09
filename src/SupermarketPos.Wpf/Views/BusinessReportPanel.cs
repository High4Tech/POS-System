using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using QuestPDF.Fluent;
using ImageGenerationSettings=QuestPDF.Infrastructure.ImageGenerationSettings;
using SupermarketPos.Application.Abstractions;
using SupermarketPos.Application.Dtos;
using SupermarketPos.Infrastructure.Business;
using SupermarketPos.Infrastructure.Documents;
using SupermarketPos.Wpf.Common;
using SupermarketPos.Wpf.Localization;

namespace SupermarketPos.Wpf.Views;

internal static class BusinessReportPanel
{
    private static string T(string key)=>LocalizationManager.Instance[key];
    public static FrameworkElement Create(BusinessReports reports,PosStorage storage)
    {
        var root=new DockPanel{Margin=new Thickness(12)};
        var form=new BusinessForm(3);DockPanel.SetDock(form,Dock.Top);root.Children.Add(form);
        var kind=new ComboBox{ItemsSource=new[]{"Purchases","Inventory","Movements","Cashiers"}.Select(code=>new Choice(code,T("Statement_"+code))).ToArray(),DisplayMemberPath="Name",SelectedValuePath="Code",SelectedIndex=0};
        var from=new DatePicker{SelectedDate=DateTime.Today.AddDays(-7)};var to=new DatePicker{SelectedDate=DateTime.Today};
        form.Add("Statement_Type",kind);form.Add("Statement_From",from);form.Add("Statement_To",to);
        var status=new TextBlock{TextWrapping=TextWrapping.Wrap};status.SetResourceReference(TextBlock.ForegroundProperty,"DangerBrush");form.Add("",status,true);
        var footer=new StackPanel();DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);
        var summary=new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(6)};footer.Children.Add(summary);
        var actions=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Left};footer.Children.Add(actions);
        var grid=new DataGrid{IsReadOnly=true};root.Children.Add(grid);
        BusinessStatement? current=null;
        var export=BusinessForm.Button("Invoice_Download",async(_,_)=>await Run(async()=>
        {
            if(current is not{} report)return;var path=storage.ChoosePdfPath(report.Title+"_"+report.CreatedAt.ToString("yyyyMMdd-HHmmss")+".pdf");
            if(path is not null)await Task.Run(()=>new StatementDocument(report).GeneratePdf(path));
        }),"GhostButton");export.IsEnabled=false;
        var preview=BusinessForm.Button("Trade_PrintReport",async(_,_)=>await Run(async()=>
        {
            if(current is not{} report)return;var dialog=new PrintDialog();if(dialog.ShowDialog()!=true)return;
            var pages=await Task.Run(()=>new StatementDocument(report).GenerateImages(new ImageGenerationSettings{RasterDpi=120}).ToArray());
            await new ReceiptPrinter().PrintAsync(pages,dialog.PrintQueue.FullName,"A4",T(report.Title));
        }),"GhostButton");preview.IsEnabled=false;
        var generate=BusinessForm.Button("Statement_Generate",async(_,_)=>await Run(async()=>
        {
            var first=Equals(kind.SelectedValue,"Inventory")?DateTime.Today:from.SelectedDate??throw new SupermarketPos.Domain.Common.DomainException("Dash_InvalidRange");
            var last=Equals(kind.SelectedValue,"Inventory")?DateTime.Today:to.SelectedDate??throw new SupermarketPos.Domain.Common.DomainException("Dash_InvalidRange");
            if(last==DateTime.MaxValue.Date)throw new SupermarketPos.Domain.Common.DomainException("Dash_InvalidRange");
            var report=await reports.BuildAsync((string)kind.SelectedValue,first.Date,last.Date.AddDays(1));
            grid.Columns.Clear();for(var i=0;i<report.Headers.Length;i++)grid.Columns.Add(new DataGridTextColumn{Header=T(report.Headers[i]),Binding=new Binding("["+i+"]"),CanUserSort=false,ElementStyle=(Style)System.Windows.Application.Current.FindResource("TableValue"),Width=new DataGridLength(1,DataGridLengthUnitType.Star)});
            TableLayout.SetKey(grid,"business-statement-"+kind.SelectedValue);
            grid.ItemsSource=report.Rows;current=report;export.IsEnabled=preview.IsEnabled=true;
            summary.Text=T(report.Title)+Environment.NewLine+string.Join(Environment.NewLine,report.Notes.Concat(report.Totals.Select(total=>T(total.Label)+": "+(total.Money?MoneyText.Format(total.Amount):total.Amount.ToString("0.###")))));
        }));generate.IsDefault=true;actions.Children.Add(generate);actions.Children.Add(preview);actions.Children.Add(export);
        kind.SelectionChanged+=(_,_)=>{var currentStock=Equals(kind.SelectedValue,"Inventory");from.IsEnabled=to.IsEnabled=!currentStock;};
        async Task Run(Func<Task> action){try{actions.IsEnabled=form.IsEnabled=false;status.Text="";await action();}catch(Exception ex){status.Text=T(ex is SupermarketPos.Domain.Common.DomainException?ex.Message:"Reports_LoadError");}finally{actions.IsEnabled=form.IsEnabled=true;}}
        return root;
    }
    public static async Task ShowDocumentAsync(BusinessStatement report,PosStorage storage,string? number=null)
    {
        var preview=await Task.Run(()=>{var doc=new StatementDocument(report);return new ReceiptPreview(doc.GeneratePdf(),doc.GenerateImages(new ImageGenerationSettings{RasterDpi=120}).ToArray());});
        var info=new InvoiceActionInfo(number??report.Title+"-"+report.CreatedAt.ToString("yyyyMMdd-HHmmss"),report.CreatedAt,report.Totals.FirstOrDefault(t=>t.Label=="Pos_Total")?.Amount??0,report.StoreName,null,null,report.Language,"A4","","","");
        var panel=new ReceiptPreviewWindow(preview,info.Number,storage,info);
        await InAppDialog.ShowAsync(panel,close=>panel.RequestClose=close);
    }
    private sealed record Choice(string Code,string Name);
}
