using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Path=System.Windows.Shapes.Path;
using Ellipse=System.Windows.Shapes.Ellipse;
using static Meadow.UI;

namespace Meadow;

internal static partial class Appearance {
    static void Observe(FrameworkElement host,Action refresh){
        host.Loaded+=(s,e)=>{Changed-=refresh;Changed+=refresh;refresh();};
        host.Unloaded+=(s,e)=>Changed-=refresh;
    }
    internal static CheckBox VisibilityOption(){
        var box=Planner.Tick("Show quick palette",Current.ShowPalette,enabled=>{
            if(!TryCommit(Current with{ShowPalette=enabled},out var error))
                MessageBox.Show(error,"Meadow appearance");
        });
        box.Click+=(s,e)=>box.IsChecked=Current.ShowPalette;
        Observe(box,()=>box.IsChecked=Current.ShowPalette);
        return box;
    }
    internal static void Open(DependencyObject child){
        var owner=Window.GetWindow(child)??Application.Current.MainWindow;
        new ThemeStudio(owner).ShowDialog();
    }
    static FrameworkElement PaletteSymbol(){
        var face=new Canvas{Width=22,Height=22};
        face.Add(new Path{Fill=B(Mint),Data=Geometry.Parse(
            "M11,1 C5,1 1,5 1,10 C1,16 6,21 12,21 C15,21 15,19 14,17 C13,15 14,14 16,14 C20,14 21,12 21,10 C21,5 17,1 11,1Z")});
        foreach(var (x,y) in new[]{(5,11),(8,6),(13,5),(17,9)}){
            var spot=face.Add(new Ellipse{Width=3.2,Height=3.2,Fill=B(Side)});
            Canvas.SetLeft(spot,x-1.6);Canvas.SetTop(spot,y-1.6);
        }
        return face;
    }
    static Grid SampleDot(ThemeSpec item,bool black){
        var frame=new Grid{Width=24,Height=24};
        var bg=black?SwatchRgb.Black:SwatchRgb.Read(item.Background);
        frame.Add(new Ellipse{Fill=Sample(bg),Width=21,Height=21,Stroke=B(Line),StrokeThickness=.8});
        frame.Add(new Ellipse{Fill=Sample(SwatchRgb.Read(item.Accent)),Width=12,Height=12,
            Stroke=Sample(bg.Text),StrokeThickness=.5});
        return frame;
    }
    internal static FrameworkElement Toolbar(){
        var panel=new DockPanel();
        var shell=new DockPanel{HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center}.Sp(4,3,12,3);
        var options=Btn(PaletteSymbol(),null,"Transparent",null,0,30).Tip("Appearance and custom themes");
        options.Width=36;options.Click+=(s,e)=>Open(options);
        options.Tip("Hover to see colors. Click to open Appearance.");
        var trigger=shell.Place(Box(options,Side,17,1,Line),Dock.Right);
        var tray=shell.Add(new Grid{ClipToBounds=true,Visibility=Visibility.Hidden});
        var slide=new TranslateTransform();
        var track=tray.Add(Box(panel,Side,17,1,Line).Sp(0,0,3));track.RenderTransform=slide;
        var stack=Row();
        bool expanded=false;
        var delay=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(235)};
        DoubleAnimation Ease(double start,double end,int ms)=>new(start,end,TimeSpan.FromMilliseconds(ms)){
            EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop};
        void ShowTray(bool open,bool instant=false){
            delay.Stop();
            open=(open||Current.PinPalette)&&Current.ShowPalette&&stack.Children.Count>0;
            if(expanded==open&&!instant)return;
            if(!open&&tray.IsKeyboardFocusWithin)options.Focus();
            expanded=open;
            double width=tray.ActualWidth;
            double offset=tray.Visibility==Visibility.Visible?slide.X:width;
            slide.BeginAnimation(TranslateTransform.XProperty,null);
            tray.IsHitTestVisible=open;
            slide.X=open?0:width;
            bool play=!instant&&width>0&&Current.TransitionMs>0&&SystemParameters.ClientAreaAnimation&&!SystemParameters.HighContrast;
            tray.Visibility=open||play?Visibility.Visible:Visibility.Hidden;
            if(!play)return;
            var motion=Ease(offset,slide.X,open?215:145);
            motion.Completed+=(s,e)=>{if(!expanded)tray.Visibility=Visibility.Hidden;};
            slide.BeginAnimation(TranslateTransform.XProperty,motion);
            if(open)for(int i=0;i<stack.Children.Count;i++){
                var fade=Ease(0,1,140);
                fade.BeginTime=TimeSpan.FromMilliseconds(Math.Min(95,(stack.Children.Count-1-i)*7));
                stack.Children[i].BeginAnimation(UIElement.OpacityProperty,fade);
            }
        }
        void CheckHover(){
            if(tray.IsKeyboardFocusWithin&&InputManager.Current.MostRecentInputDevice is KeyboardDevice||shell.IsMouseOver){delay.Stop();return;}
            delay.Start();
        }
        delay.Tick+=(s,e)=>{delay.Stop();if(!shell.IsMouseOver&&(!tray.IsKeyboardFocusWithin||InputManager.Current.MostRecentInputDevice is not KeyboardDevice))ShowTray(false);};
        trigger.MouseEnter+=(s,e)=>ShowTray(true);
        shell.MouseEnter+=(s,e)=>delay.Stop();
        shell.MouseLeave+=(s,e)=>CheckHover();
        shell.GotKeyboardFocus+=(s,e)=>ShowTray(true);
        shell.LostKeyboardFocus+=(s,e)=>CheckHover();
        shell.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape&&expanded&&!Current.PinPalette){options.Focus();ShowTray(false);e.Handled=true;}};
        shell.Unloaded+=(s,e)=>{delay.Stop();ShowTray(false,true);};

        var scroll=new ScrollViewer{Focusable=false,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled,
            HorizontalScrollBarVisibility=ScrollBarVisibility.Hidden,Content=stack};
        void Move(int d)=>scroll.ScrollToHorizontalOffset(scroll.HorizontalOffset+d*120);
        Button Arrow(int d){
            var b=Btn(I(d<0?"\uE76B":"\uE76C",11,Ink),()=>Move(d),"Transparent",null,0,30);
            b.Width=24;b.Visibility=Visibility.Collapsed;return b.Tip(d<0?"Previous colors":"More colors");
        }
        var left=panel.Place(Arrow(-1),Dock.Left);
        var right=panel.Place(Arrow(1),Dock.Right);
        panel.Add(scroll.Sp(4,0,1,0));
        scroll.PreviewMouseWheel+=(s,e)=>{if(scroll.ScrollableWidth>0){Move(e.Delta>0?-1:1);e.Handled=true;}};
        scroll.ScrollChanged+=(s,e)=>{
            // Account for the arrows themselves so the bar can shrink again.
            double room=scroll.ViewportWidth+(left.Visibility==Visibility.Visible?48:0);
            left.Visibility=right.Visibility=scroll.ExtentWidth>room+.5?Visibility.Visible:Visibility.Collapsed;
            left.IsEnabled=scroll.HorizontalOffset>.5;right.IsEnabled=scroll.HorizontalOffset<scroll.ScrollableWidth-.5;
        };
        var choices=new List<(ThemeSpec Item,Button Button,Ellipse Ring)>();
        ThemeSpec[] previous=null;
        bool oled=false;
        void Update(){
            shell.Visibility=Current.ShowPalette?Visibility.Visible:Visibility.Collapsed;
            if(!Current.ShowPalette){ShowTray(false,true);return;}
            var swatches=Current.Swatches.ToArray();
            if(previous==null||!previous.SequenceEqual(swatches)||oled!=Current.Oled){
                previous=swatches;oled=Current.Oled;
                stack.Children.Clear();choices.Clear();
                foreach(var theme in swatches){
                    var dot=SampleDot(theme,oled);
                    var ring=dot.Add(new Ellipse{Stroke=B(Ink),StrokeThickness=1.7});
                    var btn=Btn(dot,()=>{
                        if(Current.Active==theme)return;
                        if(!TryCommit(Current with{Selected=theme.Name},out var error))
                            MessageBox.Show(error,"Meadow appearance");
                    },"Transparent",null,0,30);
                    btn.Width=30;
                    choices.Add((theme,btn,ring));stack.Add(btn);
                }
            }
            ShowTray(shell.IsMouseOver||shell.IsKeyboardFocusWithin,true);
            foreach(var (item,button,ring) in choices){
                bool on=ThemeSpec.Same(item.Name,Current.Selected);
                ring.Visibility=on?Visibility.Visible:Visibility.Hidden;
                button.ToolTip=item.Name+(on?"  ·  Selected":"");
                AutomationProperties.SetName(button,"Theme "+item.Name+(on?", selected":""));
                if(on&&button.IsLoaded)button.BringIntoView();
            }
        }
        shell.SizeChanged+=(s,e)=>{
            foreach(var c in choices)if(c.Ring.Visibility==Visibility.Visible)c.Button.BringIntoView();
        };
        Update();Observe(shell,Update);return shell;
    }
}
