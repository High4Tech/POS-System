using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using Microsoft.Extensions.DependencyInjection;
using SupermarketPos.Infrastructure.Scanning;
using SupermarketPos.Wpf.Common;
using SupermarketPos.Wpf.Localization;
using SupermarketPos.Wpf.ViewModels;
using SupermarketPos.Wpf.Views;

internal static partial class Program
{
    private static void ScannerCaptionChecks(IServiceProvider sp,string root)
    {
        var folder=Directory.CreateDirectory(Path.Combine(root,"Scanner")).FullName;
        const string refresh="0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF";
        var legacy=new ScannerTrust("Existing phone",SHA256.HashData(Encoding.ASCII.GetBytes(refresh)),new byte[32],DateTimeOffset.UtcNow.AddHours(-1));
        File.WriteAllBytes(Path.Combine(folder,"trust.dat"),ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(legacy),null,DataProtectionScope.CurrentUser));
        var storage=sp.GetRequiredService<ScannerStorage>();
        var migrated=new ScannerSession(store:storage);
        Assert(migrated.Devices.Single().DeviceId!=Guid.Empty&&!File.Exists(Path.Combine(folder,"trust.dat")),"Old protected phone pairing migrates to a stable device ID");
        Assert(migrated.Renew(refresh) is not null,"Expired legacy access renews with the existing refresh credential");
        var second=migrated.PairTrusted(migrated.CreatePairing().Code,"Second phone")!;
        Assert(new ScannerSession(store:storage).Devices.Count==2,"Both pairings persist encrypted across restart");
        migrated.Unpair(migrated.Devices.Single(device=>device.Name=="Existing phone").DeviceId);
        Assert(new ScannerSession(store:storage).Devices.Single().Name=="Second phone","Removing one device preserves its peer on disk");
        migrated.Forget();
        Assert(!new ScannerSession(store:storage).Status.Paired,"An empty device list cannot resurrect legacy pairing");

        var session=sp.GetRequiredService<ScannerSession>();
        session.PairTrusted(session.CreatePairing().Code,"Counter phone");
        session.PairTrusted(session.CreatePairing().Code,"Stock phone");
        var controller=sp.GetRequiredService<ScannerController>();
        foreach(var language in new[]{"en","ur"})foreach(var size in new[]{100,200})
        {
            LocalizationManager.Instance.SetLanguage(language);sp.GetRequiredService<DesktopTextSize>().Save(size);
            var window=new Window{Title="Caption first render",Width=800,Height=600,Content=new Grid(),FlowDirection=LocalizationManager.Instance.FlowDirection};
            var rendered=false;window.ContentRendered+=(_,_)=>rendered=true;window.Show();Pump();
            Assert(rendered,"Caption check runs after first render without resizing");
            Assert(window.FlowDirection==FlowDirection.LeftToRight,"Native caption stays LTR for both languages");
            Assert(((FrameworkElement)window.Content).FlowDirection==LocalizationManager.Instance.FlowDirection,"Application content keeps the selected language direction");
            AssertCaptionButtons(window,true);window.Close();Pump();
            var panel=new ScannerConnectionWindow{DataContext=controller};panel.Show();Pump();
            AssertCaptionButtons(panel,false);
            CheckWindow(panel,$"scanner-{language}-{size}");panel.Close();Pump();
        }
        // Publish the live session rows without starting a listener or touching real devices.
        typeof(ScannerController).GetMethod("PublishStatus",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)!.Invoke(controller,null);
        Assert(controller.Devices.Count==2,"Desktop lists each paired phone separately");
        controller.UnpairDeviceCommand.Execute(controller.Devices.Single(device=>device.Name=="Counter phone"));
        Assert(controller.Devices.Single().Name=="Stock phone","Desktop Unpair removes only its selected phone");
    }

    private static void AssertCaptionButtons(Window window,bool resizable)
    {
        var info=new CaptionInfo{Size=(uint)Marshal.SizeOf<CaptionInfo>(),States=new uint[6],Rects=new CaptionRect[6]};
        CaptionMessage(new WindowInteropHelper(window).Handle,0x033F,IntPtr.Zero,ref info);
        foreach(var button in resizable?new[]{2,3,5}:new[]{5})
            Assert((info.States[button]&0x18000)==0&&info.Rects[button].Right>info.Rects[button].Left&&info.Rects[button].Bottom>info.Rects[button].Top,
                $"Native caption button {button} is visible on first render");
    }

    private static void AssertMaximizedToMonitor(Window window)
    {
        var handle=new WindowInteropHelper(window).Handle;
        var monitor=new CaptionMonitor{Size=Marshal.SizeOf<CaptionMonitor>()};
        if(!CaptionGetMonitorInfo(CaptionMonitorFromWindow(handle,2),ref monitor)||!CaptionGetWindowRect(handle,out var bounds))throw new Exception("Cannot measure the maximized window's monitor");
        // Native pixels avoid comparing a secondary monitor's WPF units with the primary work area.
        Assert(window.WindowState==WindowState.Maximized&&bounds.Left<=monitor.Work.Left+4&&bounds.Top<=monitor.Work.Top+4&&bounds.Right>=monitor.Work.Right-4&&bounds.Bottom>=monitor.Work.Bottom-4,
            $"Setup maximizes to its monitor work area: window={bounds.Left},{bounds.Top},{bounds.Right},{bounds.Bottom}; work={monitor.Work.Left},{monitor.Work.Top},{monitor.Work.Right},{monitor.Work.Bottom}");
    }
    [StructLayout(LayoutKind.Sequential)]private struct CaptionMonitor{public int Size;public CaptionRect Bounds,Work;public uint Flags;}
    [DllImport("user32.dll",EntryPoint="MonitorFromWindow")]private static extern IntPtr CaptionMonitorFromWindow(IntPtr window,uint flags);
    [DllImport("user32.dll",EntryPoint="GetMonitorInfoW")][return:MarshalAs(UnmanagedType.Bool)]private static extern bool CaptionGetMonitorInfo(IntPtr monitor,ref CaptionMonitor info);
    [DllImport("user32.dll",EntryPoint="GetWindowRect")][return:MarshalAs(UnmanagedType.Bool)]private static extern bool CaptionGetWindowRect(IntPtr window,out CaptionRect bounds);
    [StructLayout(LayoutKind.Sequential)]private struct CaptionRect{public int Left,Top,Right,Bottom;}
    [StructLayout(LayoutKind.Sequential)]private struct CaptionInfo
    {
        public uint Size;public CaptionRect Bounds;
        [MarshalAs(UnmanagedType.ByValArray,SizeConst=6)]public uint[] States;
        [MarshalAs(UnmanagedType.ByValArray,SizeConst=6)]public CaptionRect[] Rects;
    }
    [DllImport("user32.dll",EntryPoint="SendMessageW")]private static extern IntPtr CaptionMessage(IntPtr window,uint message,IntPtr param,ref CaptionInfo info);
}
