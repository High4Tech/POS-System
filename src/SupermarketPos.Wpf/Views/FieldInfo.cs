using System.Windows;
using System.Windows.Controls;
using SupermarketPos.Wpf.Localization;

namespace SupermarketPos.Wpf.Views;

public sealed class FieldInfo:Border
{
    public string HelpKey
    {
        set
        {
            var text=BusinessForm.Label(value);text.MaxWidth=420;text.TextWrapping=TextWrapping.Wrap;text.Margin=new Thickness(8);
            ToolTip=new ToolTip{Content=text};
            System.Windows.Automation.AutomationProperties.SetName(this,LocalizationManager.Instance[value]);
        }
    }
    public FieldInfo()
    {
        Width=Height=24;CornerRadius=new CornerRadius(2);BorderThickness=new Thickness(1);Margin=new Thickness(8,0,0,0);
        SetResourceReference(BackgroundProperty,"SurfaceBrush");SetResourceReference(BorderBrushProperty,"FieldBorder");
        Child=new TextBlock{Text="i",FontSize=14,FontWeight=FontWeights.Bold,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        ToolTipService.SetInitialShowDelay(this,150);ToolTipService.SetShowDuration(this,60000);
    }
}
