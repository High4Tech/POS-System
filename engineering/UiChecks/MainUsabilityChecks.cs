using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using Microsoft.Extensions.DependencyInjection;
using SupermarketPos.Application.Abstractions;
using SupermarketPos.Wpf.Common;
using SupermarketPos.Wpf.Localization;
using SupermarketPos.Wpf.ViewModels;
using SupermarketPos.Wpf.Views;

internal static partial class Program
{
    private static async Task MainUsabilityChecks(IServiceProvider sp,string screens)
    {
        var resources=System.Windows.Application.Current.Resources;
        Color Color(string key)=>((SolidColorBrush)resources[key]).Color;
        double L(Color c){double F(byte value){var s=value/255d;return s<=0.04045?s/12.92:Math.Pow((s+0.055)/1.055,2.4);}return 0.2126*F(c.R)+0.7152*F(c.G)+0.0722*F(c.B);}
        double Contrast(Color a,Color b)=>(Math.Max(L(a),L(b))+0.05)/(Math.Min(L(a),L(b))+0.05);
        foreach(var pair in new[]{("TextBrush","SurfaceBrush"),("MutedBrush","BgBrush"),("FieldText","FieldSelected"),("FieldMuted","FieldSubtle")})Assert(Contrast(Color(pair.Item1),Color(pair.Item2))>=4.5,"Normal text meets WCAG AA contrast: "+pair);
        Assert(Contrast(Colors.White,Color("AccentBrush"))>=4.5,"Primary button white text meets WCAG AA");
        Assert(Contrast(Color("AccentBrush"),Color("Surface2Brush"))>=4.5,"Price text remains readable on neutral cards");
        Assert(Contrast(Color("FieldBorder"),Color("SurfaceBrush"))>=3,"Input boundary meets non-text contrast");
        Assert(Contrast(Color("AccentBrush"),Color("BgBrush"))>=3,"Focus indicator meets non-text contrast");
        var brand=(LinearGradientBrush)resources["BrandGradient"];
        Assert(brand.GradientStops.All(s=>s.Color.B>s.Color.R&&Contrast(Colors.White,s.Color)>=4.5),"Restored brand gradient stays blue and supports white text");
        Assert(Color("SuccessBrush").G>Color("SuccessBrush").R&&Color("InfoBrush").B>Color("InfoBrush").R,"Cash and card retain green/blue semantic colors");
        Assert(Contrast(Color("TableHeaderText"),Color("TableHeaderBrush"))>=4.5&&Contrast(Color("FieldText"),Color("TableSelectionBrush"))>=4.5,"Branded table headers and selected rows retain readable contrast");
        Assert(((CornerRadius)resources["FieldRadius"]).TopLeft==2,"Input fields use two-pixel corners");
        var scrollStyle=(Style)resources["ScrollHandle"];
        var scrollColor=((SolidColorBrush)scrollStyle.Setters.OfType<Setter>().Single(s=>s.Property==Control.BackgroundProperty).Value).Color;
        Assert(Contrast(scrollColor,Color("Surface2Brush"))>=3,"Idle scrollbar handle meets non-text contrast");
        Assert(Contrast(Color("StockOkText"),Color("StockOkBackground"))>=4.5&&Contrast(Color("DangerBrush"),Color("StockLowBackground"))>=4.5,"Colored stock badges retain normal-text contrast");
        foreach(var category in CategoryColorConverter.Palette)Assert(Contrast(Colors.White,CategoryColorConverter.TileBrush(category.ToString(),0).Color)>=4.5,"Restored category hue retains readable white text");
        var grid=new DataGrid{IsReadOnly=true,ItemsSource=new[]{new LayoutRow("A long product name that must wrap without losing its text","PKR 78,945.00","Stock untracked"),new LayoutRow("Short","PKR 1.00","In stock")}};
        TableLayout.SetKey(grid,"main-usability-grid");
        grid.Columns.Add(new DataGridTextColumn{Header="Product",Binding=new Binding("Name"),ElementStyle=(Style)resources["TableName"],Width=new DataGridLength(2,DataGridLengthUnitType.Star)});
        var price=new DataGridTextColumn{Header="Price",Binding=new Binding("Price"),ElementStyle=(Style)resources["TableMoney"]};grid.Columns.Add(price);
        grid.Columns.Add(new DataGridTextColumn{Header="Status",Binding=new Binding("Status"),ElementStyle=(Style)resources["TableValue"]});
        var action=new DataGridTemplateColumn{Width=64,CanUserResize=false};grid.Columns.Add(action);
        var root=new DockPanel();var menu=new ContextMenu();var item=new MenuItem{Header="Open",InputGestureText="Enter"};var submenu=new MenuItem{Header="More"};submenu.Items.Add(new MenuItem{Header="Child"});menu.Items.Add(item);menu.Items.Add(submenu);
        var more=BusinessForm.Button("Common_More",(_,_)=>{});more.ContextMenu=menu;DockPanel.SetDock(more,Dock.Top);root.Children.Add(more);root.Children.Add(grid);
        var window=new Window{Width=1020,Height=740,Content=root};window.Show();Pump();Pump();
        Assert(!action.CanUserReorder&&action.DisplayIndex==3,"Action column is fixed at the trailing edge");
        Assert(grid.Columns.Sum(c=>c.ActualWidth)<grid.ActualWidth,"First-use columns fit the viewport");
        Assert(grid.AlternatingRowBackground==resources["TableAlternateBrush"]&&Descendants(grid).OfType<System.Windows.Controls.Primitives.DataGridColumnHeader>().Any(h=>h.Background==resources["TableHeaderBrush"]),"Tables use branded headers and alternating rows");
        TextBlock PriceText()=>Descendants(grid).OfType<TextBlock>().First(t=>t.Text=="PKR 78,945.00");
        Assert(PriceText().TextAlignment==TextAlignment.Left,"Money in the middle follows the table alignment");price.DisplayIndex=2;Pump();Assert(PriceText().TextAlignment==TextAlignment.Right,"Money immediately before actions aligns right");price.DisplayIndex=1;Pump();Assert(PriceText().TextAlignment==TextAlignment.Left,"Moving money back restores normal alignment");
        action.DisplayIndex=0;Pump();Assert(action.DisplayIndex==3,"Other column moves cannot displace actions");
        grid.Columns[0].Width=280;typeof(TableLayout).GetMethod("Remember",BindingFlags.NonPublic|BindingFlags.Static)!.Invoke(null,[grid]);window.Width=1200;Pump();Assert(Math.Abs(grid.Columns[0].ActualWidth-280)<2,"Explicit user widths survive viewport resizing");
        TableLayout.FitColumnsCommand.Execute(null,grid);Pump();Assert(grid.Columns.Sum(c=>c.ActualWidth)<grid.ActualWidth,"Fit columns restores automatic viewport sizing");
        menu.PlacementTarget=more;menu.IsOpen=true;Pump();Assert(menu.Template is not null&&item.Template is not null,"More menu and items use the app templates");Assert(menu.HasDropShadow==false,"More menu has no bitmap shadow");submenu.IsSubmenuOpen=true;Pump();Assert(submenu.IsSubmenuOpen,"Themed nested menus remain functional");menu.IsOpen=false;
        foreach(var lang in new[]{"en","ur"})foreach(var size in new[]{100,200})
        {
            LocalizationManager.Instance.SetLanguage(lang);sp.GetRequiredService<DesktopTextSize>().Save(size);root.FlowDirection=menu.FlowDirection=LocalizationManager.Instance.FlowDirection;window.UpdateLayout();Pump();TableLayout.FitColumnsCommand.Execute(null,grid);Pump();
            Assert(grid.Columns.Sum(c=>c.ActualWidth)<grid.ActualWidth,"Default table remains inside the viewport at "+lang+" "+size);
            Assert(Descendants(grid).OfType<TextBlock>().Any(t=>t.Text.StartsWith("A long product")),"Long cell text remains intact");Capture(window,System.IO.Path.Combine(screens,$"neutral-table-{lang}-{size}.png"));
            Assert(Descendants(window).OfType<Border>().All(b=>new[]{b.CornerRadius.TopLeft,b.CornerRadius.TopRight,b.CornerRadius.BottomLeft,b.CornerRadius.BottomRight}.All(r=>r<=2)),"Rendered controls and table surfaces keep rectangular corners");
        }
        Assert(!Descendants(window).OfType<UIElement>().Any(e=>e.Effect is not null),"Shared table/menu surfaces require no shader effects");
        LocalizationManager.Instance.SetLanguage("en");sp.GetRequiredService<DesktopTextSize>().Save(100);
        grid.ItemsSource=Enumerable.Range(0,80).Select(i=>new LayoutRow("Product "+i,"PKR 100.00","In stock")).ToArray();Pump();
        var scroll=Descendants(grid).OfType<ScrollViewer>().First();scroll.ScrollToVerticalOffset(20);Pump();
        var scrollbar=Descendants(grid).OfType<System.Windows.Controls.Primitives.ScrollBar>().First(b=>b.Orientation==Orientation.Vertical&&b.IsVisible);
        Assert(scroll.VerticalOffset>0&&scrollbar.Template is not null&&Descendants(scrollbar).OfType<System.Windows.Controls.Primitives.Thumb>().Any(t=>t.Template is not null),"Flat table scrollbar preserves scrolling and its drag handle");
        window.Close();Pump();
        var setup=sp.GetRequiredService<IBusinessSetup>();await setup.CompleteAsync(new(){StoreName="Main reports QA"},"owner","MainReportsPassword123!");await sp.GetRequiredService<IAuthService>().LoginAsync("owner","MainReportsPassword123!");
        var vm=sp.GetRequiredService<ReportsViewModel>();var view=new ReportsView{DataContext=vm};var reportWindow=new Window{Width=1100,Height=800,Content=view};reportWindow.Show();Pump();
        var tabs=Descendants(view).OfType<TabControl>().First();var reportsTab=tabs.Items.OfType<TabItem>().Single(t=>Equals(t.Header,LocalizationManager.Instance["Statement_Business"]));tabs.SelectedItem=reportsTab;Pump();
        var tabCaption=Descendants(reportsTab).OfType<TextBlock>().Single(t=>t.Text==LocalizationManager.Instance["Statement_Business"]);
        Assert(tabCaption.Foreground is SolidColorBrush caption&&caption.Color==Colors.White,"Selected tab caption remains white on brand blue");
        var panel=vm.BusinessReportsContent;var kind=Descendants(panel).OfType<ComboBox>().First();var generate=Descendants(panel).OfType<Button>().Single(b=>b.IsDefault);
        foreach(var code in new[]{"Purchases","Inventory","Movements","Cashiers"})
        {
            kind.SelectedValue=code;generate.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));for(var i=0;!generate.IsEnabled&&i<600;i++){await Task.Delay(25);Pump();}Pump();
            var expected=code switch{"Purchases"=>7,"Inventory"=>5,"Movements"=>6,_=>8};
            Assert(Descendants(panel).OfType<DataGrid>().Single().Columns.Count==expected&&Descendants(panel).OfType<TextBlock>().Any(t=>t.Text.StartsWith(LocalizationManager.Instance["Statement_"+code]+Environment.NewLine)),"Owner can generate the "+code+" report");
        }
        Capture(reportWindow,System.IO.Path.Combine(screens,"main-business-reports.png"));reportWindow.Close();
        var main=sp.GetRequiredService<MainViewModel>();await main.ShowDashboardCommand.ExecuteAsync(null);
        var dashboardWindow=new Window{Width=1360,Height=950,Content=new DashboardView{DataContext=main.CurrentViewModel}};dashboardWindow.Show();Pump();
        Assert(Descendants(dashboardWindow).OfType<Border>().Any(b=>b.Background is LinearGradientBrush)&&Descendants(dashboardWindow).OfType<Border>().Any(b=>b.Background is SolidColorBrush brush&&brush.Color==System.Windows.Media.Color.FromRgb(0xDD,0xEC,0xE7)),"Dashboard restores blue metrics and colored catalog accents");
        foreach(var language in new[]{"en","ur"})foreach(var size in new[]{100,200}){LocalizationManager.Instance.SetLanguage(language);sp.GetRequiredService<DesktopTextSize>().Save(size);Pump();Capture(dashboardWindow,System.IO.Path.Combine(screens,$"colored-dashboard-{language}-{size}.png"));}
        dashboardWindow.Close();
    }
    private sealed record LayoutRow(string Name,string Price,string Status);
}
