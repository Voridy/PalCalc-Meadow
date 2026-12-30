#if MEADOW_QA
using System;
using System.Windows;
using System.Threading.Tasks;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using static Meadow.UI;

namespace Meadow;

internal static partial class Appearance {
    internal static async Task CheckWindow(Window window){
        var original=Current;
        var bar=(Grid)window.FindName("PaletteHost");
        var shell=(FrameworkElement)bar.Children[0];
        try{
            if(shell.IsVisible!=original.ShowPalette)throw new Exception("Palette visibility on startup.");
            Current=original with{ShowPalette=false};Changed?.Invoke();
            if(shell.Visibility!=Visibility.Collapsed)throw new Exception("Palette did not hide.");
            Current=original with{ShowPalette=true};Changed?.Invoke();
            if(shell.Visibility!=Visibility.Visible)throw new Exception("Unable to restore palette.");
            var ink=B(Ink);
            var ramp=Grad("Header",Card);
            foreach(var spec in ThemeSpec.BuiltIn){
                Show(spec,false,0);
                foreach(var (key,c) in spec.Paints(false)){
                    var paint=Brush(key);
                    if(paint.IsFrozen||paint.Color!=Rgb(c)||paint!=window.FindResource("Meadow."+key))
                        throw new Exception("Theme paint mismatch "+spec.Name+" "+key);
                }
                if(ink!=B(Ink)||ramp.GradientStops[0].Color!=B("Header").Color)
                    throw new Exception("Theme detached from existing controls.");
            }
            if(B("Fill")!=window.FindResource(AdonisUI.Brushes.AccentBrush))throw new Exception("Classic accent mismatch.");
            Show(ThemeSpec.BuiltIn[0],false,125);
            Show(ThemeSpec.BuiltIn[1],true,125);
            await Task.Delay(400);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            if(B(Bg).Color!=Colors.Black||B("Fill").Color!=Rgb(SwatchRgb.Read("#FF872D")))
                throw new Exception("Interrupted animation ended on the wrong theme.");
            var dialog=new ThemeStudio(window){WindowStartupLocation=WindowStartupLocation.Manual,Top=-13000,Left=-13000};
            dialog.Show();dialog.UpdateLayout();dialog.CheckEditor();dialog.Close();
            Entry.Log("Appearance checks passed.");
        }finally{
            Current=original;Show(Current.Active,Current.Oled,0);Changed?.Invoke();
        }
    }
}
#endif
