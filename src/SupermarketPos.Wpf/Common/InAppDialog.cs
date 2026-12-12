using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace SupermarketPos.Wpf.Common;

/// <summary>A modal layer in the existing window, without a second OS window.</summary>
public static class InAppDialog
{
    private static int _openCount;
    public static bool IsOpen=>_openCount>0;
    public static async Task ShowAsync(FrameworkElement content,Action<Action> setClose,Window? owner=null,double? contentWidth=null,
        bool sizeToContent=false,IInputElement? returnFocus=null,IInputElement? initialFocus=null,Func<bool>? canClose=null)
    {
        owner??=System.Windows.Application.Current.MainWindow;
        if((owner.FindName("DialogHost")??owner.Content) is not Panel root)throw new InvalidOperationException("The host must contain a panel.");
        var previous=returnFocus??Keyboard.FocusedElement;var done=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var siblings=root.Parent is Panel parent?parent.Children.OfType<UIElement>().Where(c=>!ReferenceEquals(c,root)):[];
        var covered=root.Children.OfType<UIElement>().Concat(siblings).Where(c=>c.IsHitTestVisible).ToArray();foreach(var c in covered)c.IsHitTestVisible=false;
        var overlay=new Grid{Background=new SolidColorBrush(Color.FromArgb(110,15,23,42)),Margin=new Thickness(0),Focusable=true};
        Panel.SetZIndex(overlay,int.MaxValue);Grid.SetRowSpan(overlay,Math.Max(1,root is Grid g?g.RowDefinitions.Count:1));Grid.SetColumnSpan(overlay,Math.Max(1,root is Grid grid?grid.ColumnDefinitions.Count:1));
        var productEditor=content is Views.ProductEditorView;
        Viewbox? fit=null;if(!productEditor&&!sizeToContent&&contentWidth is{} width){fit=new Viewbox{Child=new Border{Width=width,Child=content}};fit.SetResourceReference(FrameworkElement.StyleProperty,"DialogFit");}
        var card=new Border{Child=fit is null?content:fit,Margin=new Thickness(20),Padding=new Thickness(16),CornerRadius=new CornerRadius(2),
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        card.SetResourceReference(Border.BackgroundProperty,"SurfaceBrush");
        if(productEditor)card.Padding=new Thickness(0);
        if(content is Views.ShortcutReference reference)card.PreviewMouseWheel+=(_,e)=>{reference.ScrollBy(e.Delta);e.Handled=true;};
        void FitCard()
        {
            var available=Math.Max(0,root.ActualWidth-40);
            card.MaxWidth=Math.Min(contentWidth is {} target && !sizeToContent?target+32:contentWidth??980,available);
            if(sizeToContent)card.Width=Math.Min(contentWidth??620,available);
            if(productEditor)card.Width=Math.Min(contentWidth??836,available);
            card.MaxHeight=Math.Min(root.ActualHeight*.78,Math.Max(0,root.ActualHeight-40));
        }
        void ResizeCard(object sender,SizeChangedEventArgs args)=>FitCard();
        FitCard();
        root.SizeChanged+=ResizeCard;
        overlay.Children.Add(card);KeyboardNavigation.SetTabNavigation(overlay,KeyboardNavigationMode.Cycle);
        void Close(){if(canClose?.Invoke()!=false)done.TrySetResult();}
        void DismissOutside(object sender,MouseButtonEventArgs e)
        {
            if(e.ChangedButton!=MouseButton.Left||!ReferenceEquals(e.OriginalSource,overlay))return;
            e.Handled=true;Close();
        }
        void Escape(object sender,KeyEventArgs e)
        {
            if(e.Key!=Key.Escape)return;
            var combo=Keyboard.FocusedElement as ComboBox??(Keyboard.FocusedElement as FrameworkElement)?.TemplatedParent as ComboBox;
            e.Handled=true;if(combo?.IsDropDownOpen==true)combo.IsDropDownOpen=false;else Close();
        }
        void KeepFocus(object sender,KeyboardFocusChangedEventArgs e){if(root.Children[root.Children.Count-1]!=overlay)return;if(e.NewFocus is DependencyObject target&&!overlay.IsAncestorOf(target)&&!ReferenceEquals(target,overlay))e.Handled=true;}
        void OwnerClosed(object? sender,EventArgs e)=>done.TrySetResult();
        setClose(Close);overlay.PreviewKeyDown+=Escape;overlay.MouseDown+=DismissOutside;owner.Closed+=OwnerClosed;owner.PreviewGotKeyboardFocus+=KeepFocus;_openCount++;root.Children.Add(overlay);
        owner.UpdateLayout();
        if(initialFocus is not null)Keyboard.Focus(initialFocus);
        if(!overlay.IsKeyboardFocusWithin && !overlay.MoveFocus(new TraversalRequest(FocusNavigationDirection.First)))
            overlay.Focus();
        try{await done.Task;}
        finally{_openCount--;owner.Closed-=OwnerClosed;owner.PreviewGotKeyboardFocus-=KeepFocus;root.SizeChanged-=ResizeCard;root.Children.Remove(overlay);if(fit?.Child is Border wrapper)wrapper.Child=null;card.Child=null;foreach(var c in covered)c.IsHitTestVisible=true;if(previous is not null)Keyboard.Focus(previous);}
    }
}
