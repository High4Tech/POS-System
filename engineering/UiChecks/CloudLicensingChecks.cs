using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using SupermarketPos.Application.Abstractions;
using SupermarketPos.Infrastructure.Business;
using SupermarketPos.Infrastructure.Commercial;
using SupermarketPos.Infrastructure.Persistence;
using SupermarketPos.Wpf.Common;
using SupermarketPos.Wpf.Localization;
using SupermarketPos.Wpf.ViewModels;
using SupermarketPos.Wpf.Views;

internal static partial class Program
{
    private static async Task CloudLicensingChecks(IServiceProvider sp,string root,string screens,string fixturePath)
    {
        using var fixture=JsonDocument.Parse(File.ReadAllText(fixturePath));var info=fixture.RootElement;
        var options=new PublisherOptions(info.GetProperty("origin").GetString()!,info.GetProperty("publicKeys").GetRawText(),false);
        var device=ProtectedLocalStore.DeviceHash();var onlineStore=new ProtectedLocalStore(Path.Combine(root,"OnlineLicense"));var online=new LicenseClient(options,onlineStore,device);
        await online.ActivateAsync(info.GetProperty("onlineKey").GetString()!,"QA online counter");
        Assert(online.Current is{Schema:2,Kind:"perpetual",ExpiresAt:null},"Windows client activates against the actual local Worker and verifies its WebCrypto signature");
        Assert(online.Current!.UpdatesUntil<DateTimeOffset.UtcNow,"Expired update eligibility does not invalidate perpetual ownership");
        var activation=online.Current.ActivationId;
        await online.ActivateAsync(info.GetProperty("onlineKey").GetString()!,"QA online counter");Assert(online.Current.ActivationId==activation,"Online retries retain the same device assignment");
        try{await online.ActivateAsync("POS-"+new string('0',48),"QA online counter");throw new Exception("Invalid key accepted");}catch(CommercialException){Assert(online.Current?.ActivationId==activation,"Failed online activation preserves the existing valid certificate");}
        var offlineClient=new LicenseClient(options,new(Path.Combine(root,"OfflineLicense")),device);
        var request=offlineClient.OfflineRequest(info.GetProperty("offlineKey").GetString()!,"QA offline counter");
        using var http=new HttpClient();using var response=await http.PostAsync(options.Endpoint("/admin/offline-activate"),new StringContent(request,Encoding.UTF8,"application/json"));response.EnsureSuccessStatusCode();
        var signed=await response.Content.ReadAsStringAsync();offlineClient.Import(signed);Assert(offlineClient.Current?.Device==device,"Exported Windows challenge receives and imports the actual Worker-signed offline response");
        var store=new ProtectedLocalStore(Path.Combine(root,"OfflineLicense"));var commercialOptions=options with{Commercial=true,Api="https://unavailable.invalid",PublishedAt=DateTimeOffset.UtcNow};
        var commercial=new LicenseClient(commercialOptions,store,device);Assert(commercial.Current is not null,"Activated commercial client starts entirely offline during API outage");
        var copied=new LicenseClient(commercialOptions,store,"different-device");try{_=copied.Current;throw new Exception("Copied license accepted");}catch(CommercialException){Assert(true,"Copying the signed certificate cannot activate a different device");}
        var setup=sp.GetRequiredService<IBusinessSetup>();var auth=sp.GetRequiredService<IAuthService>();await setup.CompleteAsync(new(){StoreName="Licensing UI QA"},"license-owner","LicenseOwnerPassword123!");await auth.LoginAsync("license-owner","LicenseOwnerPassword123!");
        var db=sp.GetRequiredService<PosDbContext>();var referenceCount=await db.MedicineReferences.CountAsync();db.ModulePermission=module=>module!="pharmacy";
        try{await sp.GetRequiredService<MedicineCatalogService>().ImportFileAsync(Encoding.UTF8.GetBytes(MedicineCatalogService.Header+"\n1,001,QA medicine,QA ingredient,QA company\n"),"license-test.csv");throw new Exception("Unlicensed raw catalog import accepted");}catch(CommercialException){Assert(await db.MedicineReferences.CountAsync()==referenceCount,"Raw SQL catalog import cannot bypass the pharmacy entitlement or change existing references");}finally{db.ModulePermission=null;}
        foreach(var language in new[]{"en","ur"})
        {
            LocalizationManager.Instance.SetLanguage(language);var vm=new OnboardingViewModel(setup);var window=new OnboardingWindow(vm,setup,auth,commercial,sp.GetRequiredService<PosStorage>());window.Show();Pump();
            vm.Step=1;typeof(OnboardingWindow).GetMethod("Draw",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)!.Invoke(window,null);Pump();
            var entry=Descendants(window).OfType<ActivationResponseEntry>().Single();entry.IsExpanded=true;Pump();
            var input=Descendants(entry).OfType<TextBox>().Single();Assert(input.MaxLength==64000&&input.AcceptsReturn,"Localized activation response input is bounded and supports paste");
            Assert(Descendants(window).OfType<Button>().Any(b=>Equals(b.Content,LocalizationManager.Instance["License_CopyRequest"]))&&Descendants(window).OfType<Button>().Any(b=>Equals(b.Content,LocalizationManager.Instance["License_ExportRequest"])),"Localized activation keeps both copy and export request actions");
            var accepted=0;string? failure=null;var isolatedEntry=new ActivationResponseEntry(commercial,()=>accepted++,key=>failure=key);var host=new Window{Content=isolatedEntry,Width=600,Height=300};host.Show();isolatedEntry.IsExpanded=true;Pump();
            var pasted=Descendants(isolatedEntry).OfType<TextBox>().Single();var apply=Descendants(isolatedEntry).OfType<Button>().Single();pasted.Text=signed;apply.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Assert(accepted==1&&failure is null,"Pasted signed response imports without reactivating the device");
            isolatedEntry.IsExpanded=true;pasted.Text="invalid response";apply.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Assert(failure=="License_Invalid"&&commercial.Current is not null,"Invalid pasted response reports a safe error and retains activation");host.Close();
            CheckWindow(window,"licensing-"+language);Capture(window,Path.Combine(screens,"licensing-"+language+".png"));window.Close();
        }
        LocalizationManager.Instance.SetLanguage("en");
        using var cross=JsonDocument.Parse(File.ReadAllText(Path.GetFullPath("engineering/qa-data/worker-signed-v2-fixture.json")));var crossInfo=cross.RootElement;
        var crossEnvelope=JsonSerializer.Deserialize<SignedEnvelope>(crossInfo.GetProperty("certificate").GetRawText(),SignedDocuments.Json)!;
        Assert(SignedDocuments.License(crossEnvelope,crossInfo.GetProperty("publicKeys").GetRawText(),crossInfo.GetProperty("device").GetString()!,1).Schema==2,"Independent local test Worker certificate verifies in the published .NET client");
    }
}
