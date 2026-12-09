using System.Collections.Specialized;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace SupermarketPos.Wpf.Common;

public static partial class TableLayout
{
    public static readonly DependencyProperty ManagedProperty=DependencyProperty.RegisterAttached("Managed",typeof(bool),typeof(TableLayout),new PropertyMetadata(false,(d,e)=>{if(d is DataGrid grid&&(bool)e.NewValue)Attach(grid);}));
    public static bool GetManaged(DependencyObject d)=>(bool)d.GetValue(ManagedProperty);
    public static void SetManaged(DependencyObject d,bool value)=>d.SetValue(ManagedProperty,value);
    public static readonly DependencyProperty MoneyProperty=DependencyProperty.RegisterAttached("Money",typeof(bool),typeof(TableLayout),new PropertyMetadata(false,(d,e)=>{if(d is TextBlock text&&(bool)e.NewValue)text.Loaded+=(_,_)=>AlignMoney(text);}));
    public static bool GetMoney(DependencyObject d)=>(bool)d.GetValue(MoneyProperty);
    public static void SetMoney(DependencyObject d,bool value)=>d.SetValue(MoneyProperty,value);
    public static readonly DependencyProperty IsActionColumnProperty=DependencyProperty.RegisterAttached("IsActionColumn",typeof(bool),typeof(TableLayout),new PropertyMetadata(false));
    public static bool GetIsActionColumn(DependencyObject d)=>(bool)d.GetValue(IsActionColumnProperty);
    public static void SetIsActionColumn(DependencyObject d,bool value)=>d.SetValue(IsActionColumnProperty,value);
    private static readonly DependencyProperty AttachedProperty=DependencyProperty.RegisterAttached("Attached",typeof(bool),typeof(TableLayout));
    private static readonly DependencyProperty FittingProperty=DependencyProperty.RegisterAttached("Fitting",typeof(bool),typeof(TableLayout));
    private static readonly DependencyProperty ManualWidthsProperty=DependencyProperty.RegisterAttached("ManualWidths",typeof(bool),typeof(TableLayout));
    private static readonly DependencyProperty PinningProperty=DependencyProperty.RegisterAttached("Pinning",typeof(bool),typeof(TableLayout));
    private static readonly DependencyProperty ColumnsPendingProperty=DependencyProperty.RegisterAttached("ColumnsPending",typeof(bool),typeof(TableLayout));

    private static void Attach(DataGrid grid)
    {
        if((bool)grid.GetValue(AttachedProperty))return;
        grid.SetValue(AttachedProperty,true);
        grid.Loaded+=Restore;
        grid.Loaded+=(_,_)=>{PinActions(grid);QueueFit(grid);};
        grid.SizeChanged+=(_,_)=>QueueFit(grid);
        ((INotifyCollectionChanged)grid.Items).CollectionChanged+=(_,_)=>QueueFit(grid);
        grid.ColumnReordered+=RememberOrder;
        grid.ColumnReordering+=(_,e)=>{if(IsAction(grid,e.Column))e.Cancel=true;};
        grid.ColumnDisplayIndexChanged+=(_,_)=>
        {
            if((bool)grid.GetValue(PinningProperty)||(bool)grid.GetValue(ColumnsPendingProperty))return;
            grid.SetValue(ColumnsPendingProperty,true);
            grid.Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>
            {
                grid.SetValue(ColumnsPendingProperty,false);PinActions(grid);
                foreach(var text in Visuals<TextBlock>(grid).Where(GetMoney))AlignMoney(text);
            }));
        };
    }
    private static bool IsAction(DataGrid grid,DataGridColumn column)=>GetIsActionColumn(column)||
        grid.Columns.IndexOf(column)>0&&column is DataGridTemplateColumn&&(column.Header is null or "");

    private static void PinActions(DataGrid grid)
    {
        if((bool)grid.GetValue(PinningProperty))return;
        grid.SetValue(PinningProperty,true);
        try
        {
            var actions=grid.Columns.Where(c=>IsAction(grid,c)).ToArray();
            for(var i=0;i<actions.Length;i++){actions[i].CanUserReorder=false;actions[i].DisplayIndex=grid.Columns.Count-actions.Length+i;}
        }
        finally{grid.SetValue(PinningProperty,false);}
    }
    private static void QueueFit(DataGrid grid)
    {
        if(!grid.IsLoaded||(bool)grid.GetValue(FittingProperty)||(bool)grid.GetValue(ManualWidthsProperty)||GetKey(grid) is{} key&&_widths.ContainsKey(key))return;
        grid.SetValue(FittingProperty,true);
        grid.Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>{try{FitDefault(grid);}finally{grid.SetValue(FittingProperty,false);}}));
    }
    private static void FitDefault(DataGrid grid)
    {
        if((bool)grid.GetValue(ManualWidthsProperty)||GetKey(grid) is{} key&&_widths.ContainsKey(key))return;
        var columns=grid.Columns.Where(c=>c.Visibility==Visibility.Visible).ToArray();
        var fixedColumns=columns.Where(c=>IsAction(grid,c)||!c.CanUserResize).ToArray();
        var flex=columns.Except(fixedColumns).ToArray();
        var space=grid.ActualWidth-grid.BorderThickness.Left-grid.BorderThickness.Right-SystemParameters.VerticalScrollBarWidth-4-fixedColumns.Sum(c=>c.Width.IsAbsolute?c.Width.Value:Math.Max(36,c.ActualWidth));
        if(flex.Length==0||space<=0)return;
        double Measure(string value)=>new FormattedText(value.Length>256?value[..256]:value,CultureInfo.CurrentCulture,grid.FlowDirection,new Typeface(grid.FontFamily,grid.FontStyle,grid.FontWeight,grid.FontStretch),grid.FontSize,Brushes.Black,VisualTreeHelper.GetDpi(grid).PixelsPerDip).WidthIncludingTrailingWhitespace+26;
        var realized=Visuals<DataGridRow>(grid).Take(32).ToArray();
        var basicMinimum=flex.Select(c=>Math.Max(grid.MinColumnWidth,c.MinWidth)).ToArray();
        var minimum=flex.Select((c,i)=>Math.Max(basicMinimum[i],Math.Min(120,(c.Header?.ToString()??"").Split(' ',StringSplitOptions.RemoveEmptyEntries).Select(Measure).DefaultIfEmpty(0).Max()))).ToArray();
        if(minimum.Sum()>space)minimum=basicMinimum;
        var wanted=flex.Select((column,i)=>
        {
            var width=Math.Max(minimum[i],Measure(column.Header?.ToString()??""));
            // Measure only realized rows: fitting must not enumerate or render the whole catalog.
            foreach(var row in realized)
                if(column.GetCellContent(row) is{} content)
                    foreach(var text in content is TextBlock value?new[]{value}:Visuals<TextBlock>(content))width=Math.Max(width,Math.Min(320,Measure(text.Text??"")));
            return width;
        }).ToArray();
        var spare=Math.Max(0,space-minimum.Sum());var weights=wanted.Select((v,i)=>Math.Max(1,v-minimum[i])).ToArray();var total=weights.Sum();
        for(var i=0;i<flex.Length;i++)flex[i].Width=new DataGridLength(minimum[i]+spare*weights[i]/total);
        foreach(var text in Visuals<TextBlock>(grid).Where(GetMoney))AlignMoney(text);
    }
    private static void AlignMoney(TextBlock text)
    {
        DependencyObject? parent=text;DataGridCell? cell=null;
        while(parent is not null&&parent is not DataGrid){if(parent is DataGridCell value)cell=value;parent=VisualTreeHelper.GetParent(parent);}
        if(parent is not DataGrid grid||cell is null)return;
        var next=grid.Columns.Where(c=>c.Visibility==Visibility.Visible&&c.DisplayIndex>cell.Column.DisplayIndex).OrderBy(c=>c.DisplayIndex).FirstOrDefault();
        text.TextAlignment=next is not null&&IsAction(grid,next)?TextAlignment.Right:TextAlignment.Left;
    }
    private static IEnumerable<T> Visuals<T>(DependencyObject root) where T:DependencyObject
    {
        for(var i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){var child=VisualTreeHelper.GetChild(root,i);if(child is T value)yield return value;foreach(var nested in Visuals<T>(child))yield return nested;}
    }
}
