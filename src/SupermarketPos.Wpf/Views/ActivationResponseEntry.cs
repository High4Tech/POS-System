using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using SupermarketPos.Infrastructure.Commercial;
using SupermarketPos.Wpf.Localization;

namespace SupermarketPos.Wpf.Views;

public sealed class ActivationResponseEntry : Expander
{
    public ActivationResponseEntry(LicenseClient license,Action accepted,Action<string> failed)
    {
        Header=LocalizationManager.Instance["License_PasteResponse"];
        var panel=new StackPanel();
        var input=new TextBox{AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,Height=110,MaxLength=64000,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Margin=new Thickness(0,8,0,8)};
        AutomationProperties.SetName(input,LocalizationManager.Instance["License_PasteResponse"]);
        panel.Children.Add(input);
        panel.Children.Add(BusinessForm.Button("License_ImportResponse",(_,_)=>
        {
            try{license.Import(input.Text);input.Clear();IsExpanded=false;accepted();}
            catch(CommercialException error){failed(error.Message);}
            catch(System.Text.Json.JsonException){failed("License_Invalid");}
        }));Content=panel;
    }
}
