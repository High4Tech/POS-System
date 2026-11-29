using System.Windows;
using System.Windows.Data;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using SupermarketPos.Wpf.Localization;
namespace SupermarketPos.Wpf.Common;

public static class WindowCaption
{
    public static readonly DependencyProperty NativeProperty=DependencyProperty.RegisterAttached("Native",typeof(bool),typeof(WindowCaption),new PropertyMetadata(false,Changed));
    public static bool GetNative(DependencyObject value)=>(bool)value.GetValue(NativeProperty);
    public static void SetNative(DependencyObject value,bool enabled)=>value.SetValue(NativeProperty,enabled);
    private static void Changed(DependencyObject value,DependencyPropertyChangedEventArgs e)
    {
        if(value is not Window window)return;
        if(e.NewValue is true)
        {
            Apply(window,EventArgs.Empty);
            window.Initialized+=Apply;window.SourceInitialized+=Apply;window.Loaded+=Apply;window.ContentRendered+=RefreshFrame;
        }
        else{window.Initialized-=Apply;window.SourceInitialized-=Apply;window.Loaded-=Apply;window.ContentRendered-=RefreshFrame;}
    }
    private static void Apply(object? sender,System.EventArgs e)
    {
        if(sender is not Window window)return;
        // Keep OS chrome LTR; mirror only the application content.
        BindingOperations.ClearBinding(window,FrameworkElement.FlowDirectionProperty);window.FlowDirection=FlowDirection.LeftToRight;
        if(window.Content is FrameworkElement content)content.SetBinding(FrameworkElement.FlowDirectionProperty,new Binding(nameof(LocalizationManager.FlowDirection)){Source=LocalizationManager.Instance});
    }
    private static void RefreshFrame(object? sender,EventArgs e)
    {
        if(sender is not Window window)return;
        window.ContentRendered-=RefreshFrame;
        // Recalculate native caption buttons after the initial DPI and content layout.
        SetWindowPos(new WindowInteropHelper(window).Handle,IntPtr.Zero,0,0,0,0,0x0001|0x0002|0x0004|0x0010|0x0020);
    }
    [DllImport("user32.dll",SetLastError=true)]
    [return:MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(IntPtr window,IntPtr after,int x,int y,int width,int height,uint flags);
}
