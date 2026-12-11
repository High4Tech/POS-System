using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;
using Microsoft.Win32;
using SupermarketPos.Domain.Common;
using SupermarketPos.Wpf.Common;
using SupermarketPos.Wpf.Localization;
using SupermarketPos.Wpf.ViewModels;

namespace SupermarketPos.Wpf.Views;

public sealed class ProductEntryPanel:UserControl
{
    public ObservableCollection<ProductEntryRow> Rows{get;}=[];
    public bool IsSaving{get;private set;}
    private bool _draftReadable=true;
    private readonly ProductsViewModel _model;
    private readonly DataGrid _grid=new(){CanUserAddRows=true,CanUserDeleteRows=true,MinHeight=200,Height=360,EnableRowVirtualization=true};
    private readonly TextBlock _status=new(){TextWrapping=TextWrapping.Wrap};
    private readonly StackPanel _mapping=new();
    private readonly WrapPanel _tools=new(),_actions=new();
    private readonly ComboBox _location=new(){DisplayMemberPath="Name",SelectedValuePath="Id"};
    private readonly DispatcherTimer _draftTimer=new(){Interval=TimeSpan.FromSeconds(2)};
    private static readonly (string Property,string Label,string Header)[] Fields=[
        ("Name","Products_Name","Name"),("Barcode","Products_Barcode","Barcode"),("Category","Products_Category","Category"),
        ("Price","Products_Price","SellingPricePKR"),("Cost","Purchase_UnitCost","UnitCostPKR"),("Stock","Products_Stock","Stock"),
        ("Unit","Products_Unit","Unit"),("Vat","Products_Vat","VatPercent"),("Lot","Batch_Lot","BatchLot"),("Expiry","Batch_Expiry","ExpiryDate"),
        ("PackageSize","Measure_UnitsPerPack","UnitsPerPackage"),("PackageUnit","Measure_PurchaseUnit","PurchaseUnit"),("PackagePrice","Measure_PackPrice","PackagePrice"),
        ("PackageCost","Measure_PackCost","PackageCost"),("PackageBarcode","Measure_PackBarcode","PackageBarcode"),
        ("StripSize","Pharmacy_UnitsPerStrip","UnitsPerStrip"),("StripPrice","Pharmacy_StripPrice","StripPrice"),("StockUnit","Products_StockUnit","StockUnit"),("Serials","Trade_Identifiers","Serials")];

    public ProductEntryPanel(ProductsViewModel model,Action close)
    {
        _model=model;
        var root=new StackPanel();
        Content=new ScrollViewer{Content=root,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        var title=BusinessForm.Label("Products_QuickEntry");title.SetResourceReference(StyleProperty,"H1");root.Children.Add(title);
        root.Children.Add(BusinessForm.Label("Pharmacy_RequiredLegend"));
        root.Children.Add(_tools);
        _tools.Children.Add(BusinessForm.Button("Bulk_ImportProducts",async(_,_)=>await ImportAsync(),"GhostButton"));
        _tools.Children.Add(BusinessForm.Button("Products_PasteRows",(_,_)=>Paste(),"GhostButton"));
        _tools.Children.Add(BusinessForm.Button("Products_AddCatalog",async(_,_)=>await CatalogAsync(),"GhostButton"));
        root.Children.Add(_mapping);
        if(model.WarehousingAvailable){var active=new TextBlock{TextWrapping=TextWrapping.Wrap};active.SetBinding(TextBlock.TextProperty,new Binding("SelectedItem.Name"){Source=_location});root.Children.Add(active);}

        var defaults=new BusinessForm(3);
        var category=new ComboBox{ItemsSource=model.Editor.Categories,DisplayMemberPath="Name"};
        var supplier=new ComboBox{ItemsSource=model.Editor.Suppliers,DisplayMemberPath="Name",SelectedValuePath="Id",SelectedValue=0};
        var unit=new ComboBox{IsEditable=true,ItemsSource=model.IsPharmacy?new[]{"piece","tablet","capsule","bottle","tube","sachet","vial","other"}:new[]{"piece","kg","litre"},Text="piece"};
        defaults.Add("Products_Category",category);defaults.Add("Purchase_Supplier",supplier);defaults.Add("Products_Unit",unit);
        if(model.WarehousingAvailable){_location.ItemsSource=model.Editor.Locations;_location.SelectedValue=0;defaults.Add("Pharmacy_StockLocation",_location);}
        defaults.Add("",BusinessForm.Button("Bulk_Apply",(_,_)=>{
            foreach(var row in Rows.Where(r=>!r.Saved)){
                if(category.SelectedItem is Domain.Entities.Category c)row.Category=c.Name;
                row.SupplierId=(int?)supplier.SelectedValue??0;row.Unit=unit.Text;row.LocationId=(int?)_location.SelectedValue??0;
            }
            ScheduleDraft();
        },"GhostButton"));
        root.Children.Add(new Expander{Header=LocalizationManager.Instance["Products_SharedDefaults"],Content=defaults});

        _grid.ItemsSource=Rows;
        var nameFactory=new FrameworkElementFactory(typeof(ComboBox));
        nameFactory.SetValue(ComboBox.IsEditableProperty,true);nameFactory.SetValue(ComboBox.IsTextSearchEnabledProperty,false);
        nameFactory.SetValue(ComboBox.DisplayMemberPathProperty,"Caption");
        nameFactory.SetBinding(ComboBox.TextProperty,new Binding("Name"){Mode=BindingMode.TwoWay,UpdateSourceTrigger=UpdateSourceTrigger.PropertyChanged});
        nameFactory.AddHandler(LoadedEvent,new RoutedEventHandler(AttachSearch));
        var nameText=new FrameworkElementFactory(typeof(TextBlock));nameText.SetBinding(TextBlock.TextProperty,new Binding("Name"));nameText.SetValue(TextBlock.TextWrappingProperty,TextWrapping.Wrap);
        _grid.Columns.Add(new DataGridTemplateColumn{Header=LocalizationManager.Instance["Products_NameRequired"],CellTemplate=new(){VisualTree=nameText},CellEditingTemplate=new(){VisualTree=nameFactory},Width=new(2,DataGridLengthUnitType.Star)});
        foreach(var field in Fields.Skip(1).Take(7))_grid.Columns.Add(new DataGridTextColumn{Header=LocalizationManager.Instance[field.Label],Binding=new Binding(field.Property){UpdateSourceTrigger=UpdateSourceTrigger.PropertyChanged},Width=new(1,DataGridLengthUnitType.Star),ElementStyle=(Style)System.Windows.Application.Current.FindResource("TableValue")});
        if(model.WarehousingAvailable)_grid.Columns.Add(new DataGridComboBoxColumn{Header=LocalizationManager.Instance["Pharmacy_StockLocation"],ItemsSource=model.Editor.Locations,DisplayMemberPath="Name",SelectedValuePath="Id",SelectedValueBinding=new Binding("LocationId"){UpdateSourceTrigger=UpdateSourceTrigger.PropertyChanged},Width=new(1.4,DataGridLengthUnitType.Star)});
        _grid.Columns.Add(new DataGridTextColumn{Header=LocalizationManager.Instance["Products_Status"],Binding=new Binding("Error"),IsReadOnly=true,Width=new(1.8,DataGridLengthUnitType.Star),ElementStyle=(Style)System.Windows.Application.Current.FindResource("TableValue")});
        var rowStyle=new Style(typeof(DataGridRow),(Style)System.Windows.Application.Current.FindResource(typeof(DataGridRow)));var saved=new DataTrigger{Binding=new Binding("Saved"),Value=true};saved.Setters.Add(new Setter(IsEnabledProperty,false));rowStyle.Triggers.Add(saved);_grid.RowStyle=rowStyle;
        _grid.RowEditEnding+=(_,_)=>Dispatcher.BeginInvoke(new Action(EnsureBlankRow));
        _grid.PreviewKeyDown+=GridKeyDown;
        root.Children.Add(_grid);
        var details=new BusinessForm(3);
        foreach(var field in Fields.Skip(8)){
            if(!model.IsPharmacy&&field.Property is "StripSize" or "StripPrice"||!model.DeviceTrackingAvailable&&field.Property=="Serials")continue;
            var input=new TextBox{MaxLength=field.Property=="Serials"?65536:512,AcceptsReturn=field.Property=="Serials",TextWrapping=TextWrapping.Wrap};input.SetBinding(TextBox.TextProperty,new Binding("SelectedItem."+field.Property){Source=_grid,Mode=BindingMode.TwoWay});
            details.Add(field.Label,input);
        }
        root.Children.Add(new Expander{Header=LocalizationManager.Instance["Batch_Details"],Content=details});
        root.Children.Add(_status);root.Children.Add(_actions);
        _actions.Children.Add(BusinessForm.Button("Products_SaveRows",async(_,_)=>await SaveAsync()));
        _actions.Children.Add(BusinessForm.Button("Common_Close",(_,_)=>close(),"GhostButton"));
        PreviewKeyDown+=async(_,e)=>{if(e.Key==Key.S&&Keyboard.Modifiers==ModifierKeys.Control){e.Handled=true;await SaveAsync();}};
        Rows.CollectionChanged+=(_,e)=>{
            if(e.NewItems is not null)foreach(ProductEntryRow row in e.NewItems)row.PropertyChanged+=RowChanged;
            if(e.OldItems is not null)foreach(ProductEntryRow row in e.OldItems)row.PropertyChanged-=RowChanged;
            ScheduleDraft();
        };
        _draftTimer.Tick+=(_,_)=>SaveDraft();
        try{
            var json=model.EntryDraftStore.Read(model.EntryDraftKey);
            if(json is not null)foreach(var row in JsonSerializer.Deserialize<ProductEntryRow[]>(json)??[])Rows.Add(row);
        }catch{_draftReadable=false;_status.Text=LocalizationManager.Instance["Products_DraftReadError"];}
        EnsureBlankRow();
        Unloaded+=(_,_)=>SaveDraft();
    }

    private void RowChanged(object? sender,PropertyChangedEventArgs e)=>ScheduleDraft();
    private void ScheduleDraft(){_draftTimer.Stop();if(IsLoaded&&!IsSaving)_draftTimer.Start();}
    private void SaveDraft()
    {
        _draftTimer.Stop();
        if(!_draftReadable)return;
        try{_model.EntryDraftStore.Write(_model.EntryDraftKey,JsonSerializer.Serialize(Rows.Where(r=>!r.Saved&&HasData(r))));}
        catch{_status.Text=LocalizationManager.Instance["Products_DraftWriteError"];}
    }
    private static bool HasData(ProductEntryRow r)=>new[]{r.Name,r.Barcode,r.Price,r.Cost,r.Stock,r.Vat,r.Lot,r.Expiry,r.PackageSize,r.PackagePrice,r.PackageCost,r.PackageBarcode,r.StripPrice,r.StockUnit,r.Serials}.Any(v=>!string.IsNullOrWhiteSpace(v))||r.StripSize!="1";
    private void EnsureBlankRow(){if(Rows.Count==0||HasData(Rows[^1]))Rows.Add(new());}
    public void SetLocation(int id){_location.SelectedValue=id;foreach(var row in Rows.Where(r=>!r.Saved&&!HasData(r)))row.LocationId=id;ScheduleDraft();}
    public void AddScan(string code,Gs1Barcode? gs1)
    {
        var row=Rows.LastOrDefault(r=>!r.Saved&&!HasData(r))??new ProductEntryRow();
        row.Barcode=code;row.Lot=gs1?.Batch??"";row.Expiry=gs1?.ExpiryDate?.ToString("yyyy-MM-dd")??"";
        if(_model.DeviceTrackingAvailable&&gs1?.Batch is null&&gs1?.ExpiryDate is null&&gs1?.SerialNumber is{} serial)row.Serials=serial;
        row.LocationId=(int?)_location.SelectedValue??0;if(!Rows.Contains(row))Rows.Add(row);
        _grid.SelectedItem=row;_grid.ScrollIntoView(row);_grid.CurrentCell=new(row,_grid.Columns[0]);_grid.Focus();_grid.BeginEdit();EnsureBlankRow();
    }
    private void AttachSearch(object sender,RoutedEventArgs e)
    {
        var input=(ComboBox)sender;if(input.Tag is true)return;input.Tag=true;
        CancellationTokenSource? pending=null;var choosing=false;
        input.AddHandler(TextBox.TextChangedEvent,new TextChangedEventHandler(async(_,_)=>{
            if(choosing||!input.IsKeyboardFocusWithin)return;
            pending?.Cancel();var request=pending=new();var term=input.Text;
            try{
                await Task.Delay(150,request.Token);var matches=await _model.FindEntryChoicesAsync(term,request.Token);
                if(request.IsCancellationRequested||input.Text!=term||!input.IsLoaded)return;
                input.ItemsSource=matches;input.IsDropDownOpen=matches.Count>0;
            }catch(OperationCanceledException){}catch{_status.Text=LocalizationManager.Instance["Pharmacy_SearchError"];}
        }));
        input.SelectionChanged+=(_,_)=>{
            if(input.SelectedItem is not ProductsViewModel.EntryChoice choice||input.DataContext is not ProductEntryRow row)return;
            choosing=true;pending?.Cancel();_model.SelectEntryChoice(row,choice);input.IsDropDownOpen=false;choosing=false;ScheduleDraft();
        };
        input.Unloaded+=(_,_)=>pending?.Cancel();
    }
    private async Task SaveAsync()
    {
        if(IsSaving)return;
        if(!_grid.CommitEdit(DataGridEditingUnit.Cell,true)||!_grid.CommitEdit(DataGridEditingUnit.Row,true))return;
        IsSaving=true;IsEnabled=false;
        try{
            foreach(var row in Rows.Where(r=>!r.Saved&&HasData(r)).ToArray()){await _model.SaveEntryRowAsync(row);SaveDraft();}
            _status.Text=LocalizationManager.Instance.Format("Products_RowResult",Rows.Count(r=>r.Saved),Rows.Count(r=>!r.Saved&&HasData(r)));
        }catch(Exception){_status.Text=LocalizationManager.Instance["Scanner_ProductSaveError"];}
        finally{IsSaving=false;IsEnabled=true;SaveDraft();EnsureBlankRow();var next=Rows.First(r=>!r.Saved);_grid.SelectedItem=next;_grid.ScrollIntoView(next);_grid.CurrentCell=new(next,_grid.Columns[0]);_grid.Focus();_grid.BeginEdit();}
    }
    private void GridKeyDown(object sender,KeyEventArgs e)
    {
        if(e.Key==Key.V&&Keyboard.Modifiers==ModifierKeys.Control){Paste();e.Handled=true;}
        if(e.Key==Key.D&&Keyboard.Modifiers==ModifierKeys.Control&&_grid.CurrentCell.Column is DataGridBoundColumn{IsReadOnly:false,Binding:Binding binding}&&_grid.CurrentItem is ProductEntryRow row){
            var index=Rows.IndexOf(row);if(index>0&&!row.Saved){
                var property=typeof(ProductEntryRow).GetProperty(binding.Path.Path);if(property?.CanWrite==true)property.SetValue(row,property.GetValue(Rows[index-1]));
            }e.Handled=true;
        }
    }
    private void Paste()
    {
        try{
            var text=Clipboard.GetText();if(text.Length>20*1024*1024)throw new InvalidDataException();
            var lines=text.Replace("\r","").Split('\n',StringSplitOptions.RemoveEmptyEntries);
            if(lines.Length+Rows.Count>50001)throw new InvalidDataException();
            var map=Fields.Select((f,i)=>(f.Property,Index:i)).ToDictionary(f=>f.Property,f=>f.Index);
            foreach(var line in lines)Add(line.Split('\t'),map);
        }catch{_status.Text=LocalizationManager.Instance["Products_ImportError"];}
    }
    private async Task ImportAsync()
    {
        var picker=new OpenFileDialog{Filter="CSV / Excel (*.csv;*.xlsx)|*.csv;*.xlsx",CheckFileExists=true};if(picker.ShowDialog()!=true)return;
        _tools.IsEnabled=false;
        try{
            var source=await Task.Run(()=>ProductImportFile.Read(picker.FileName));
            if(source.Length<2)throw new InvalidDataException();
            _mapping.Children.Clear();var options=new[]{new Column(-1,LocalizationManager.Instance["Products_IgnoreColumn"])}.Concat(source[0].Select((h,i)=>new Column(i,h))).ToArray();
            var choices=new Dictionary<string,ComboBox>();var form=new BusinessForm(3);_mapping.Children.Add(form);
            foreach(var field in Fields){
                var select=new ComboBox{ItemsSource=options,DisplayMemberPath="Name",SelectedValuePath="Index",SelectedValue=options.FirstOrDefault(o=>o.Name.Equals(field.Header,StringComparison.OrdinalIgnoreCase)||o.Name.Equals(field.Property,StringComparison.OrdinalIgnoreCase))?.Index??-1};
                form.Add(field.Label,select);choices[field.Property]=select;
            }
            _mapping.Children.Add(BusinessForm.Button("Products_PreviewRows",(_,_)=>{
                if(source.Length+Rows.Count>50002){_status.Text=LocalizationManager.Instance["Products_ImportError"];return;}
                var map=choices.ToDictionary(p=>p.Key,p=>(int)p.Value.SelectedValue);
                if(map["Name"]<0&&map["Barcode"]<0){_status.Text=LocalizationManager.Instance["Products_ImportIdentityRequired"];return;}
                foreach(var values in source.Skip(1))Add(values,map);_mapping.Children.Clear();
            },"GhostButton"));
        }catch{_status.Text=LocalizationManager.Instance["Products_ImportError"];}
        finally{_tools.IsEnabled=true;}
    }
    private async Task CatalogAsync()
    {
        var search=new TextBox();var list=new ListBox{SelectionMode=SelectionMode.Extended,DisplayMemberPath="Caption",MinHeight=120,Height=200};
        var panel=new StackPanel();panel.Children.Add(search);panel.Children.Add(list);
        CancellationTokenSource? pending=null;
        search.TextChanged+=async(_,_)=>{
            pending?.Cancel();var request=pending=new();
            try{await Task.Delay(150,request.Token);var found=await _model.FindEntryChoicesAsync(search.Text,request.Token);if(!request.IsCancellationRequested)list.ItemsSource=found.Where(c=>c.ProductId is null).ToArray();}
            catch(OperationCanceledException){}catch{_status.Text=LocalizationManager.Instance["Pharmacy_SearchError"];}
        };
        panel.Children.Add(BusinessForm.Button("Measure_Add",(_,_)=>{
            foreach(var choice in list.SelectedItems.Cast<ProductsViewModel.EntryChoice>()){
                var row=new ProductEntryRow();_model.SelectEntryChoice(row,choice);if(!Rows.Any(r=>r.CatalogKey.Length>0&&r.CatalogKey==row.CatalogKey||r.MedicineReferenceId is not null&&r.MedicineReferenceId==row.MedicineReferenceId))Rows.Add(row);
            }
            pending?.Cancel();_mapping.Children.Clear();EnsureBlankRow();
        },"GhostButton"));
        _mapping.Children.Clear();_mapping.Children.Add(panel);search.Focus();await Task.CompletedTask;
    }
    private void Add(string[] values,IReadOnlyDictionary<string,int> map)
    {
        var row=new ProductEntryRow{LocationId=(int?)_location.SelectedValue??0};
        foreach(var field in Fields)if(map.TryGetValue(field.Property,out var index)&&index>=0&&index<values.Length)typeof(ProductEntryRow).GetProperty(field.Property)!.SetValue(row,values[index]);
        Rows.Add(row);
    }
    private sealed record Column(int Index,string Name);
}
