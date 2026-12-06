using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Extensions.DependencyInjection;
using SupermarketPos.Application.Abstractions;
using SupermarketPos.Domain.Business;
using SupermarketPos.Infrastructure.Commercial;
using SupermarketPos.Wpf.Common;
using SupermarketPos.Wpf.Localization;
using SupermarketPos.Wpf.ViewModels;
using SupermarketPos.Wpf.Views;

internal static partial class Program
{
    private static async Task MainRecoveryChecks(IServiceProvider sp,string screens)
    {
        Assert(!RetailTestEdition.Enabled&&AppBrand.Name=="ORMA","Main payload retains the full ORMA edition");
        var setup=sp.GetRequiredService<IBusinessSetup>();var auth=sp.GetRequiredService<IAuthService>();var storage=sp.GetRequiredService<PosStorage>();
        var license=sp.GetRequiredService<LicenseClient>();var vm=sp.GetRequiredService<OnboardingViewModel>();
        var window=new OnboardingWindow(vm,setup,auth,license,storage);window.Show();Pump();
        void Draw(int step){vm.Step=step;typeof(OnboardingWindow).GetMethod("Draw",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(window,null);Pump();}
        BusinessForm Form()=>(BusinessForm)((ContentControl)window.FindName("Page")).Content;
        var next=(Button)window.FindName("NextButton");
        async Task Next(){next.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));for(var i=0;vm.Busy&&i<400;i++){await Task.Delay(25);Pump();}Pump();}
        Draw(1);Assert(Form().Fields.ContainsKey("LicenseKey"),"Full onboarding keeps license activation");
        vm.Profile=new(){StoreName="Main QA",Owner="QA owner",Registered=true,LegalName="Main QA legal",Address="Test road",City="Lahore"};
        Draw(5);Assert(Form().Fields.ContainsKey("Ntn")&&Form().Fields.ContainsKey("Strn"),"Full onboarding keeps business/tax identity fields");
        foreach(var lang in new[]{"en","ur"})foreach(var size in new[]{100,200})
        {
            LocalizationManager.Instance.SetLanguage(lang);sp.GetRequiredService<DesktopTextSize>().Save(size);Draw(7);
            Assert(Form().Fields.ContainsKey("RecoveryQuestion")&&Form().Fields.ContainsKey("RecoveryAnswer"),"Full new-owner setup includes recovery question and answer");
            await Next();Assert(vm.Step==7&&!next.IsEnabled,"Missing owner credentials and recovery details cannot advance");
            CheckWindow(window,$"main-recovery-owner-{lang}-{size}");Capture(window,System.IO.Path.Combine(screens,$"main-recovery-owner-{lang}-{size}.png"));
        }
        LocalizationManager.Instance.SetLanguage("en");sp.GetRequiredService<DesktopTextSize>().Save(100);Draw(7);
        ((TextBox)Form().Fields["Username"]).Text="main-owner";
        ((PasswordBox)Form().Fields["Password"]).Password="MainOwnerPassword123!";
        ((PasswordBox)Form().Fields["ConfirmPassword"]).Password="MainOwnerPassword123!";
        ((TextBox)Form().Fields["RecoveryQuestion"]).Text="What private phrase did I choose?";
        ((PasswordBox)Form().Fields["RecoveryAnswer"]).Password="Private main answer";
        ((PasswordBox)Form().Fields["ConfirmRecoveryAnswer"]).Password="Wrong answer";
        await Next();Assert(vm.Step==7,"Mismatched recovery answers stay on the owner page");
        ((PasswordBox)Form().Fields["ConfirmRecoveryAnswer"]).Password="Private main answer";
        await Next();Assert(vm.Step==8,"Valid recovery details advance to full setup review");
        await Next();Assert((await setup.LoadAsync()).Completed&&auth.IsLoggedIn,"Full setup creates and signs in the owner with recovery configured");
        Assert(await setup.RecoveryQuestionAsync("main-owner")=="What private phrase did I choose?","Owner question is committed with the account");window.Close();
        var commercial=new LicenseClient(license.Options with{Commercial=true},sp.GetRequiredService<ProtectedLocalStore>(),ProtectedLocalStore.DeviceHash());
        var lockedVm=sp.GetRequiredService<OnboardingViewModel>();var locked=new OnboardingWindow(lockedVm,setup,auth,commercial,storage);locked.Show();Pump();
        lockedVm.Step=1;typeof(OnboardingWindow).GetMethod("Draw",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(locked,null);Pump();
        var lockedNext=(Button)locked.FindName("NextButton");lockedNext.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Pump();
        Assert(lockedVm.Step==1&&!lockedNext.IsEnabled,"Commercial activation is still required without a license");locked.Close();
        var settings=sp.GetRequiredService<SettingsViewModel>();await settings.LoadAsync();
        Assert(settings.BusinessSettingsTitle==LocalizationManager.Instance["Business_Settings"],"Main settings retain business/licensing/support");
        var settingsView=new SettingsView{DataContext=settings};var host=new Window{Width=1000,Height=800,Content=settingsView};host.Show();Pump();
        var configure=Descendants(settingsView).OfType<Button>().Single(b=>Equals(b.Content,LocalizationManager.Instance["Recovery_Configure"]));
        configure.BringIntoView();Pump();Assert(configure.IsVisible&&configure.Command is not null,"Main Settings exposes the existing recovery configuration command");host.Close();
        var configureWindow=new RetailPasswordRecoveryWindow(setup,true,"main-owner");configureWindow.Show();Pump();
        var form=Descendants(configureWindow).OfType<BusinessForm>().Single();
        ((PasswordBox)form.Fields["current"]).Password="MainOwnerPassword123!";((TextBox)form.Fields["question"]).Text="What is my updated private phrase?";
        ((PasswordBox)form.Fields["answer"]).Password="Updated main answer";((PasswordBox)form.Fields["answerConfirm"]).Password="Updated main answer";
        var save=Descendants(configureWindow).OfType<Button>().Single(b=>b.IsDefault);save.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        for(var i=0;!save.IsEnabled&&i<400;i++){await Task.Delay(25);Pump();}
        Assert(await setup.RecoveryQuestionAsync("main-owner")=="What is my updated private phrase?","Existing main owner can configure recovery using the current password");configureWindow.Close();auth.Logout();
        var login=new LoginView{DataContext=sp.GetRequiredService<LoginViewModel>()};var signIn=new Window{Width=700,Height=800,Content=login};signIn.Show();Pump();
        Assert(Descendants(login).OfType<Button>().Single(b=>Equals(b.Content,LocalizationManager.Instance["Recovery_Forgot"])).IsVisible,"Main sign-in exposes Forgot password");signIn.Close();
        var forgot=new RetailPasswordRecoveryWindow(setup,false,"main-owner");forgot.Show();Pump();var recovery=Descendants(forgot).OfType<BusinessForm>().Single();
        ((PasswordBox)recovery.Fields["answer"]).Password="UPDATED MAIN ANSWER";((PasswordBox)recovery.Fields["password"]).Password="RecoveredMainPassword123!";((PasswordBox)recovery.Fields["confirm"]).Password="RecoveredMainPassword123!";
        var reset=Descendants(forgot).OfType<Button>().Single(b=>b.IsDefault);reset.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        for(var i=0;!reset.IsEnabled&&i<400;i++){await Task.Delay(25);Pump();}forgot.Close();
        await auth.LoginAsync("main-owner","RecoveredMainPassword123!");Assert(auth.IsLoggedIn,"Main owner signs in with the password recovered through the shared form");
        var products=sp.GetRequiredService<ProductsViewModel>();await products.RefreshAsync();products.NewCommand.Execute(null);products.Editor.Barcode=new string('X',512);
        Assert(products.Editor[nameof(products.Editor.Barcode)]=="","Main product entry accepts the shared 512-character barcode limit");products.CancelEditCommand.Execute(null);
    }
}
