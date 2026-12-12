using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SupermarketPos.Application.Abstractions;
using SupermarketPos.Application.Services;
using SupermarketPos.Domain.Business;
using SupermarketPos.Domain.Entities;
using SupermarketPos.Infrastructure.Persistence;
using SupermarketPos.Wpf;
using SupermarketPos.Wpf.Common;
using SupermarketPos.Wpf.Localization;
using SupermarketPos.Wpf.ViewModels;
using SupermarketPos.Wpf.Views;

internal static partial class Program
{
    private static async Task ProductOnboardingChecks(IServiceProvider sp,string root,string screens,bool inventoryFiltersOnly=false)
    {
        var setup=sp.GetRequiredService<IBusinessSetup>();var profile=new BusinessProfile{StoreName="Product onboarding QA",BusinessType="electronics",RetailTemplate="pakistan-tech",EnableWarehousing=false};profile.ApplyBusinessDefaults();
        await setup.CompleteAsync(profile,"entry-owner","EntryPassword123!");await sp.GetRequiredService<IAuthService>().LoginAsync("entry-owner","EntryPassword123!");
        var db=sp.GetRequiredService<PosDbContext>();var category=new Category("Entry accessories");category.ConfigureDefaults(.05m,null,null,2);db.Categories.Add(category);await db.SaveChangesAsync();
        if(!inventoryFiltersOnly)
        {
            var taxEditor=new ProductEditViewModel();taxEditor.LoadNew(category.Id,.20m);taxEditor.SetInheritedVat("5");Assert(taxEditor.VatPercent=="5","Category tax inherits independently of decimal formatting");taxEditor.VatPercent="7";taxEditor.SetInheritedVat("10");Assert(taxEditor.VatPercent=="7","Explicit product tax overrides a later category default");
        }
        var shell=sp.GetRequiredService<MainViewModel>();shell.IsLoggedIn=true;await shell.ShowProductsCommand.ExecuteAsync(null);
        var window=new MainWindow(sp.GetRequiredService<PosStorage>()){DataContext=shell};System.Windows.Application.Current.MainWindow=window;window.Show();Pump();
        if(!inventoryFiltersOnly)Assert(window.WindowState==WindowState.Maximized,"Main ORMA opens maximized before any manual resize");
        var model=sp.GetRequiredService<ProductsViewModel>();await model.RefreshAsync();
        var content=Descendants(window).OfType<ContentControl>().Single(c=>c.GetBindingExpression(ContentControl.ContentProperty)?.ParentBinding.Path.Path==nameof(MainViewModel.CurrentViewModel));
        var view=new ProductsView{DataContext=model};content.Content=view;Pump();model.SetInventoryActive(true);
        InventoryFilterLayoutChecks(view,model,window,screens);
        if(inventoryFiltersOnly){model.SetInventoryActive(false);window.Close();return;}
        model.NewCommand.Execute(null);model.Editor.CategoryId=category.Id;model.Editor.Name="Continuous entry one";model.Editor.Price="150";model.Editor.Stock="2";model.Editor.Barcode="ENTRY-ONE";Pump();
        Assert(model.Editor.VatPercent=="5"&&model.Editor.MinimumStock=="2","Category defaults fill missing business values without catalog prices");
        ProductFormCorrectionChecks(sp,window,view,model,screens);
        Assert(Descendants(view).OfType<Button>().Single(b=>ReferenceEquals(b.Command,model.SaveNextCommand)).IsDefault,"Enter uses save-and-next for inventory creation");
        var overlay=Descendants(view).OfType<Grid>().Single(g=>g.IsVisible&&g.Background is SolidColorBrush brush&&brush.Color.A==102);
        Assert(Math.Abs(overlay.ActualWidth-view.ActualWidth)<1&&Math.Abs(overlay.ActualHeight-view.ActualHeight)<1,"Product popup backdrop spans the entire workspace under the navigation");
        Assert(!Descendants(view).OfType<TextBlock>().Any(t=>t.IsVisible&&t.Text.Contains("Weight prices/costs/stock use kg")),"Removed instructional paragraph stays out of the product editor");
        Assert(!Validation.GetHasError(Descendants(view).OfType<ComboBox>().Single(c=>c.IsVisible&&ReferenceEquals(c.ItemsSource,model.Editor.Suppliers))),"No-supplier selection is optional and has no conversion error");
        Assert(!Descendants(view).OfType<ComboBox>().Any(c=>c.IsVisible&&c.ItemsSource==model.Editor.Locations),"Location controls are hidden when warehousing is disabled");
        await model.SaveNextCommand.ExecuteAsync(null);Pump();
        Assert(model.IsEditorOpen&&model.Editor.IsNew&&model.Editor.Name.Length==0&&model.Editor.Price.Length==0&&model.Editor.CategoryId==category.Id,"Save and next clears product values and retains shared category");
        var saved=await db.Products.AsNoTracking().SingleAsync(p=>p.Barcode=="ENTRY-ONE");
        var lookupClock=System.Diagnostics.Stopwatch.StartNew();await sp.GetRequiredService<RegisterBarcodeLookup>().FindAsync("ENTRY-ONE");Console.WriteLine($"KNOWN_BARCODE_MS {lookupClock.Elapsed.TotalMilliseconds:F1}");
        Assert(saved.StockQuantity==2&&saved.Sku.Length>0&&await db.StockMovements.AnyAsync(m=>m.ProductId==saved.Id),"Quick entry creates stock through an audited movement and generates an internal SKU");
        model.CancelEditCommand.Execute(null);await model.OpenProductAsync(saved.Id);model.Editor.Barcode="ENTRY-REPLACEMENT";await model.SaveCommand.ExecuteAsync(null);
        Assert((await sp.GetRequiredService<RegisterBarcodeLookup>().FindAsync("ENTRY-ONE"))?.Product.Id==saved.Id,"Changing a main barcode preserves its previous code as an association");
        await model.OpenProductAsync(saved.Id);model.Editor.AdditionalBarcodes.Clear();await model.SaveCommand.ExecuteAsync(null);
        Assert(await sp.GetRequiredService<RegisterBarcodeLookup>().FindAsync("ENTRY-ONE") is null&&(await sp.GetRequiredService<RegisterBarcodeLookup>().FindAsync("ENTRY-REPLACEMENT"))?.Product.Id==saved.Id,"Explicitly removing an association persists while keeping the primary barcode");
        await shell.ShowPosCommand.ExecuteAsync(null);var cardsModel=(PosViewModel)shell.CurrentViewModel!;var cardsView=new PosView{DataContext=cardsModel};content.Content=cardsView;Pump();await ProductCardCorrectionChecks(cardsView,cardsModel,screens,window);await shell.ShowProductsCommand.ExecuteAsync(null);content.Content=view;model.SetInventoryActive(true);Pump();
        var pending=model.QuickEntryCommand.ExecuteAsync(null);Pump();var panel=Descendants(window).OfType<ProductEntryPanel>().Single();
        var good=new ProductEntryRow{Name="Bulk valid",Barcode="ENTRY-BULK",Category=category.Name,Price="75",Stock="3"};
        var invalid=new ProductEntryRow{Name="Bulk correction",Barcode="ENTRY-CORRECTION",Category=category.Name,Price="wrong",Stock="1"};panel.Rows.Add(good);panel.Rows.Add(invalid);
        var saveRows=Descendants(panel).OfType<Button>().Single(b=>Equals(b.Content,LocalizationManager.Instance["Products_SaveRows"]));saveRows.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        for(var i=0;(!good.Saved||panel.IsSaving)&&i<600;i++){await Task.Delay(25);Pump();}
        Assert(good.Saved&&!invalid.Saved&&invalid.Error.Length>0,"Bulk entry saves a valid row and keeps an invalid row for correction");
        invalid.Price="80";saveRows.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));for(var i=0;(!invalid.Saved||panel.IsSaving)&&i<600;i++){await Task.Delay(25);Pump();}
        Assert(invalid.Saved&&await db.Products.CountAsync(p=>p.Barcode=="ENTRY-BULK")==1,"Correction saves without posting successful rows again");
        await model.SaveEntryRowAsync(new(){EntryId=good.EntryId,Name=good.Name,Barcode=good.Barcode,Category=good.Category,Price=good.Price,Stock=good.Stock});
        Assert(await db.Products.CountAsync(p=>p.RegistrationId==good.EntryId)==1,"Retry after draft recovery is idempotent");
        Descendants(panel).OfType<Button>().Single(b=>Equals(b.Content,LocalizationManager.Instance["Common_Close"])).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await pending;
        Assert(!InAppDialog.IsOpen,"Bulk entry closes without leaving a modal layer");
        pending=model.QuickEntryCommand.ExecuteAsync(null);Pump();panel=Descendants(window).OfType<ProductEntryPanel>().Single();
        var unnamed=new ProductEntryRow{Price="45",Stock="0",Category=category.Name};panel.Rows.Add(unnamed);
        Descendants(panel).OfType<Button>().Single(b=>Equals(b.Content,LocalizationManager.Instance["Products_SaveRows"])).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        for(var i=0;panel.IsSaving&&i<600;i++){await Task.Delay(25);Pump();}
        Assert(!unnamed.Saved&&unnamed.Error.Length>0,"A numeric-only row reports its missing name instead of being skipped");
        Descendants(panel).OfType<Button>().Single(b=>Equals(b.Content,LocalizationManager.Instance["Common_Close"])).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await pending;
        pending=model.QuickEntryCommand.ExecuteAsync(null);Pump();panel=Descendants(window).OfType<ProductEntryPanel>().Single();
        var recovered=panel.Rows.Single(r=>r.EntryId==unnamed.EntryId);Assert(recovered.Price=="45"&&recovered.Name.Length==0,"Closing and reopening restores incomplete rows and their stable identity");
        recovered.Name="Recovered unnamed row";Descendants(panel).OfType<Button>().Single(b=>Equals(b.Content,LocalizationManager.Instance["Products_SaveRows"])).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        for(var i=0;(!recovered.Saved||panel.IsSaving)&&i<600;i++){await Task.Delay(25);Pump();}
        Assert(recovered.Saved&&await db.Products.CountAsync(p=>p.RegistrationId==unnamed.EntryId)==1,"Recovered incomplete row can be corrected and saved exactly once");
        Descendants(panel).OfType<Button>().Single(b=>Equals(b.Content,LocalizationManager.Instance["Common_Close"])).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await pending;
        var serialRow=new ProductEntryRow{Name="Serialized opening",Barcode="ENTRY-DEVICE",Category=category.Name,Price="900",Stock="1",Serials="ENTRY-SERIAL-ONE"};await model.SaveEntryRowAsync(serialRow);
        Assert(serialRow.Saved&&await db.SerializedUnits.AnyAsync(u=>u.Serial=="ENTRY-SERIAL-ONE"),"Opening stock identifiers reuse the serialized receiving ledger");
        var duplicateSerial=new ProductEntryRow{Name="Rejected duplicate identifier",Barcode="ENTRY-DEVICE-TWO",Category=category.Name,Price="900",Stock="1",Serials="ENTRY-SERIAL-ONE"};await model.SaveEntryRowAsync(duplicateSerial);
        Assert(!duplicateSerial.Saved&&!await db.Products.AnyAsync(p=>p.Barcode=="ENTRY-DEVICE-TWO"),"Duplicate device identifiers roll back the entire opening-stock transaction");
        var zero=new ProductEntryRow{Name="Verified empty stock",Category=category.Name,Price="30",Stock="0"};await model.SaveEntryRowAsync(zero);
        var unknown=new ProductEntryRow{Name="Quantity not supplied",Category=category.Name,Price="30"};await model.SaveEntryRowAsync(unknown);
        Assert(zero.Saved&&unknown.Saved&&(await db.Products.AsNoTracking().SingleAsync(p=>p.RegistrationId==zero.EntryId)).StockTracked&&!(await db.Products.AsNoTracking().SingleAsync(p=>p.RegistrationId==unknown.EntryId)).StockTracked,"Explicit zero stock stays distinct from an unknown quantity");
        model.NewCommand.Execute(null);Pump();((TextBox)Descendants(view).OfType<ProductEditorView>().Single().FindName("BarcodeField")).Focus();Pump();
        var gs1=await sp.GetRequiredService<ScannerController>().DispatchPhysicalAsync("(01)09506000134352(21)UI-GS1-SERIAL");
        Assert(gs1.Outcome=="captured"&&model.Editor.TrackSerial&&!model.Editor.TrackExpiry&&model.Editor.OpeningIdentifiers=="UI-GS1-SERIAL"&&model.Editor.Stock.Length==0,"GS1 device serial capture does not invent expiry tracking or opening quantity");model.CancelEditCommand.Execute(null);
        foreach(var lang in new[]{"en","ur"})foreach(var scale in new[]{100,200})
        {
            LocalizationManager.Instance.SetLanguage(lang);sp.GetRequiredService<DesktopTextSize>().Save(scale);
            await model.RefreshAsync();model.NewCommand.Execute(null);Pump();Capture(window,System.IO.Path.Combine(screens,$"product-entry-{lang}-{scale}.png"));
            Assert(model.BatchFilter is not null&&model.ManufacturerFilter is not null&&model.FormFilter is not null,"Language/list refresh keeps filter values valid");
            Assert(Descendants(view).OfType<ProductEditorView>().Single().IsVisible,"Product editor renders in "+lang+" at "+scale+" percent");model.CancelEditCommand.Execute(null);
        }
        LocalizationManager.Instance.SetLanguage("en");sp.GetRequiredService<DesktopTextSize>().Save(100);
        await setup.SaveDraftAsync(profile with{BusinessType="pharmacy",MedicineTemplate="none",EnableWarehousing=false},0);await model.RefreshAsync();
        var referenceRows=Enumerable.Range(0,40).Select(i=>new MedicineReference{SourceKey="ui-page-"+i,Name="UI catalog collision",GenericName="Ingredient "+i,Manufacturer="Factory "+i,Formulation="Tablet",SearchText="ui catalog collision ingredient "+i}).ToArray();db.MedicineReferences.AddRange(referenceRows);await db.SaveChangesAsync();
        var chosen=referenceRows[^1];var chosenMatch=new MedicineMatch(chosen.Id,null,chosen.Name,chosen.GenericName,chosen.Manufacturer,"",chosen.Formulation,"","",null,null,"Catalog");
        var medicineRow=new ProductEntryRow{Price="10",Stock="0"};model.SelectEntryChoice(medicineRow,new(chosen.Name,chosen.Name,Medicine:chosenMatch));await model.SaveEntryRowAsync(medicineRow);
        Assert(medicineRow.Saved&&(await db.Products.AsNoTracking().SingleAsync(p=>p.RegistrationId==medicineRow.EntryId)).MedicineReferenceId==chosen.Id,"Catalog multi-selection keeps the exact medicine identity beyond the first search page");
        var strip=new Product("UI-TABLET","UI strip medicine",10,0,SupermarketPos.Domain.Common.Unit.Piece,30,(await db.Products.SingleAsync(p=>p.RegistrationId==medicineRow.EntryId)).CategoryId);strip.ConfigureMedicineUnits("tablet",10,90);strip.SetDefaultSellingUnit("strip");strip.AssociateBarcode("UI-STRIP","strip");db.Products.Add(strip);await db.SaveChangesAsync();
        await shell.ShowPosCommand.ExecuteAsync(null);var register=(PosViewModel)shell.CurrentViewModel!;content.Content=new PosView{DataContext=register};Pump();
        register.CatalogKind=null!;register.RegisterSort=null!;Pump();Assert(register.CatalogKind=="all"&&register.RegisterSort=="name"&&register.ProductTiles.Count>0,"A cleared dropdown cannot leave the Register with an invalid filter or sort");
        register.RegisterSort="recent";foreach(var selector in Descendants((PosView)content.Content).OfType<ComboBox>().Where(c=>c.GetBindingExpression(ItemsControl.ItemsSourceProperty)?.ParentBinding.Path.Path is "CatalogKinds" or "RegisterSorts"))selector.GetBindingExpression(ItemsControl.ItemsSourceProperty)!.UpdateTarget();Pump();
        Assert(register.CatalogKind=="all"&&register.RegisterSort=="recent"&&register.ProductTiles.Count>0,"Refreshing localized Register options preserves filters, sort and visible products");
        var stripScan=await sp.GetRequiredService<ScannerController>().DispatchPhysicalAsync("UI-STRIP");Console.WriteLine($"STRIP_SCAN {stripScan.Outcome} lines={register.Lines.Count} units={string.Join(',',register.Lines.Select(l=>l.Line.UnitCode+":"+l.Line.Quantity))}");
        Assert(stripScan.Outcome=="added"&&register.Lines.Single().Line.MedicineUnit=="strip"&&register.Lines.Single().Line.Quantity==10&&register.Lines.Single().Line.DisplayQuantity==1,"A strip alias uses the stored selling unit and ten base units in the real Register");register.RemoveLineCommand.Execute(register.Lines.Single());
        var tabletScan=await sp.GetRequiredService<ScannerController>().DispatchPhysicalAsync("UI-TABLET");
        Assert(tabletScan.Outcome=="added"&&register.Lines.Single().Line.MedicineUnit=="tablet"&&register.Lines.Single().Line.Quantity==1,"Scanning an individual barcode keeps one tablet even when the product card defaults to a strip");register.RemoveLineCommand.Execute(register.Lines.Single());
        await setup.SaveDraftAsync(profile,0);await model.RefreshAsync();content.Content=view;Pump();
        var form=new BusinessForm();BusinessFeatureFields.Add(form,profile);var formWindow=new Window{Content=form,Width=1100,Height=700};formWindow.Show();Pump();
        var checks=Descendants(form).OfType<CheckBox>().Where(c=>c.IsVisible).ToArray();Assert(checks.Length>=4&&checks.All(c=>c.ActualHeight<65),"Feature toggles stay compact beneath the fields");Capture(formWindow,System.IO.Path.Combine(screens,"business-feature-alignment.png"));formWindow.Close();
        model.SetInventoryActive(false);window.Close();
    }
}
