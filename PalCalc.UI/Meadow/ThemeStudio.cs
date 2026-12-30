using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using static Meadow.UI;

namespace Meadow;

internal static partial class Appearance {
    // Edits live in a separate book until Apply. Closing with X, Escape or
    // Cancel restores the original appearance, including pending removals.
    sealed class ThemeStudio : Window {
        ThemeBook working=Current;
        ThemeSpec original,edit;
        bool accent=true,applied,imported;
        readonly StackPanel library=Col();
        readonly ScrollViewer viewport;
        readonly TextBlock status=T("",12,Dim,false,true);
        readonly TextBox name=Planner.Edit("",36,"Theme name");
        readonly ColorPicker picker;
        readonly CheckBox oled;
        readonly Button apply,export,delete,backgroundChip,accentChip;
        readonly Dictionary<ThemeSpec,Button> rows=new();
        readonly TextBlock note=T("",12,Dim,false,true);
        bool Modified=>original!=edit||imported||name.Text!=original.Name;
        void CustomizePalette(){
            var draft=working;
            var rows=Col();
            var list=Scroll(rows);
            var panel=new DockPanel().Sp(18,14,18,15);
            var win=new Window{Title="Meadow  /  Quick palette",Owner=this,Content=panel,Background=B(Bg),
                Foreground=B(Ink),Width=480,MinWidth=399,MinHeight=370,Height=Math.Min(616,SystemParameters.WorkArea.Height*.93),
                WindowStartupLocation=WindowStartupLocation.CenterOwner,ShowInTaskbar=false};
            var options=panel.Place(Col(T("Quick palette",21,Ink,true),T("Choose which themes appear, from left to right. Hiding a color keeps it in Appearance.",13,Dim,false,true).Sp(0,5,0,8)),Dock.Top);
            options.Add(Planner.Tick("Keep colors expanded",draft.PinPalette,x=>draft=draft with{PinPalette=x}));
            options.Add(T("The palette icon opens the colors on hover by default.",12,Dim,false,true).Sp(0,2,0,12));
            void Draw(){
                rows.Children.Clear();
                var order=draft.Ordered.ToList();
                foreach(var theme in order){
                    int index=order.IndexOf(theme);
                    var row=new DockPanel();
                    void Move(int delta){
                        int other=index+delta;
                        if(other<0||other>=order.Count)return;
                        (order[index],order[other])=(order[other],order[index]);
                        draft=draft with{PaletteOrder=order.Select(x=>x.Name).ToArray()};
                        Draw();list.ScrollToVerticalOffset(Math.Max(0,other*46-list.ViewportHeight/2));
                    }
                    var down=row.Place(IconBtn("\uE74B","Move "+theme.Name+" right",()=>Move(1)).Sp(5),Dock.Right);
                    var up=row.Place(IconBtn("\uE74A","Move "+theme.Name+" left",()=>Move(-1)),Dock.Right);
                    down.IsEnabled=index+1<order.Count;up.IsEnabled=index>0;
                    row.Place(SampleDot(theme,draft.Oled).Sp(1,0,11),Dock.Left);
                    row.Add(Planner.Tick(theme.Name,draft.Swatches.Contains(theme),on=>{
                        var hide=draft.PaletteHidden.ToHashSet(StringComparer.OrdinalIgnoreCase);
                        if(on)hide.Remove(theme.Name);else hide.Add(theme.Name);
                        draft=draft with{PaletteHidden=hide.ToArray()};
                    })).At(HorizontalAlignment.Stretch);
                    rows.Add(Box(row,Side,9,4).Sp(0,0,3,4));
                }
            }
            var footer=panel.Place(new DockPanel().Sp(0,12),Dock.Bottom);
            footer.Place(Btn("Done",()=>{working=draft;win.Close();},Mint,null,13,35),Dock.Right);
            footer.Place(Btn("Cancel",win.Close,Card,Line,11,35).Sp(0,0,8),Dock.Right);
            footer.Place(Btn("Restore colors",()=>{draft=draft with{PaletteOrder=[],PaletteHidden=[]};Draw();},Card,Line,11,35),Dock.Left);
            panel.Add(list);Draw();win.ShowDialog();
        }
        internal ThemeStudio(Window owner){
            Title="Meadow  /  Appearance";Owner=owner;WindowStartupLocation=WindowStartupLocation.CenterOwner;
            Width=Math.Min(842,SystemParameters.WorkArea.Width*.95);Height=Math.Min(678,SystemParameters.WorkArea.Height*.95);
            MinWidth=676;MinHeight=455;ShowInTaskbar=false;
            Background=B(Bg);Foreground=B(Ink);FontFamily=new FontFamily("Segoe UI");
            var root=new DockPanel();
            var heading=root.Place(new DockPanel{Background=B(Side),Height=61},Dock.Top);
            var toggle=Planner.Tick("Show quick palette",working.ShowPalette,b=>working=working with{ShowPalette=b});
            heading.Place(Btn("Customize palette",CustomizePalette,Card,Line,11,32).Sp(10,0,18),Dock.Right);
            heading.Place(toggle.Sp(8,0,4),Dock.Right);
            heading.Place(PaletteSymbol().At().Sp(22,0,10),Dock.Left);
            heading.Add(T("Appearance",22,Ink,true));
            var bottom=root.Place(new DockPanel{MinHeight=65,Background=B(Side)},Dock.Bottom);
            apply=Btn("Apply",Apply,Mint,null,18,35);apply.MinWidth=102;
            var cancel=Btn("Cancel",Close,Card,Line,14,35);cancel.IsCancel=true;
            bottom.Place(Row(cancel,apply.Sp(9)).At().Sp(12,8,20,8),Dock.Right);
            bottom.Add(status.Sp(22,10,0,10));

            var left=new DockPanel();
            var actions=left.Place(new System.Windows.Controls.Primitives.UniformGrid{Columns=2}.Sp(0,10,0,0),Dock.Bottom);
            actions.Add(Btn("Import…",Import,Card,Line,8,33).Sp(0,0,3));
            export=actions.Add(Btn("Export…",Export,Card,Line,8,33).Sp(3));
            viewport=left.Add(Scroll(library));
            var right=Col();
            var title=right.Add(new DockPanel());
            delete=title.Place(Btn("Remove",Delete,Card,Line,10,32),Dock.Right);
            title.Add(T("Theme colors",18,Ink,true));
            right.Add(note.Sp(0,3,0,12));
            var chips=right.Add(new System.Windows.Controls.Primitives.UniformGrid{Columns=2}.Sp(0,0,0,10));
            backgroundChip=chips.Add(Btn(null,()=>SelectColor(false),Card,Line,10,54).Sp(0,0,5));
            accentChip=chips.Add(Btn(null,()=>SelectColor(true),Card,Line,10,54).Sp(5));
            picker=right.Add(new ColorPicker(ColorChanged,InvalidColor));
            right.Add(Label("Theme name").Sp(1,12,0,5));right.Add(name);
            name.TextChanged+=(s,e)=>{if(original!=null)UpdateMessage();};
            var prefs=right.Add(new Grid().Sp(0,13,0,4));
            prefs.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});
            prefs.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});
            oled=Planner.Tick("Pure black (OLED)",working.Oled,on=>{
                working=working with{Oled=on};
                if(on&&!accent)SelectColor(true);
                RefreshChips();Preview();UpdateMessage();
            });
            prefs.Add(Col(Label("Background").Sp(0,0,0,6),oled));
            var speed=Planner.Pick(new[]{"Off","Fast   ·   125 ms","Smooth   ·   250 ms","Relaxed   ·   400 ms","Slow   ·   650 ms"},
                Array.IndexOf(ThemeBook.Speeds,working.TransitionMs),i=>{
                    working=working with{TransitionMs=ThemeBook.Speeds[i]};Preview();
                });
            Grid.SetColumn(prefs.Add(Col(Label("Transition").Sp(0,0,0,5),speed)),1);
            root.Add(Split(254,Box(left.Sp(15,12,10,16),Side,0),Scroll(right.Sp(22,15,22,15))));
            Content=root;
            Closed+=(s,e)=>{if(!applied)Restore();};
            PreviewKeyDown+=(s,e)=>{
                if(e.Key==Key.Escape&&Keyboard.FocusedElement is not ComboBox { IsDropDownOpen:true }){
                    e.Handled=true;Close();
                }
            };
            Library();Select(working.Active);
            Loaded+=(s,e)=>{if(rows.TryGetValue(original,out var row))row.BringIntoView();};
        }
        void Library(){
            rows.Clear();library.Children.Clear();
            void Group(string label,IEnumerable<ThemeSpec> items){
                library.Add(Label(label).Sp(8,7,2,8));
                foreach(var theme in items){
                    var caption=new DockPanel();
                    caption.Place(SampleDot(theme,false).Sp(0,0,10),Dock.Left);
                    caption.Add(T(theme.Name,14,Ink,true));
                    var item=Btn(caption,()=>{if(CanChange())Select(theme);},Side,Side,8,38).Sp(0,0,5,3);
                    item.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                    item.Tip(theme.Name+"   "+theme.Background+"   /   "+theme.Accent);
                    rows.Add(theme,item);library.Add(item);
                }
            }
            if(working.Saved.Length>0)Group("My themes",working.Saved);
            Group("Built-in themes",ThemeSpec.BuiltIn);
        }
        bool CanChange()=>!Modified||MessageBox.Show(this,"Discard your unsaved color and name edits?","Switch theme",
            MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes;
        void Select(ThemeSpec item,bool fromFile=false){
            original=edit=item;imported=fromFile;
            delete.Visibility=working.Saved.Contains(item)?Visibility.Visible:Visibility.Collapsed;
            foreach(var (theme,button) in rows){
                button.Background=B(theme==item?"Selected":Side);
                button.BorderBrush=B(theme==item?"SelectedEdge":Side);
            }
            name.Text=item.Name;
            SelectColor(accent);Preview();UpdateMessage();
        }
        void SelectColor(bool useAccent){
            if(!useAccent&&working.Oled){
                working=working with{Oled=false};oled.IsChecked=false;
            }
            accent=useAccent;
            picker.Set(SwatchRgb.Read(accent?edit.Accent:edit.Background));
            RefreshChips();Preview();UpdateMessage();
        }
        void RefreshChips(){
            void Paint(Button button,string title,string hex,bool selected){
                var color=SwatchRgb.Read(hex);
                var chip=new Border{Width=26,Height=26,CornerRadius=new(7),BorderThickness=new(1),
                    Background=Sample(color),BorderBrush=B("ControlEdge")};
                button.Background=B(selected?"Selected":Card);button.BorderBrush=B(selected?Mint:Line);
                button.HorizontalContentAlignment=HorizontalAlignment.Left;
                button.Content=Row(chip,Col(T(title,12,selected?Mint:Dim,true),T(hex,14,Ink,true)).Sp(10));
                System.Windows.Automation.AutomationProperties.SetName(button,"Edit "+title+" "+hex);
            }
            Paint(backgroundChip,"Background",working.Oled?"#000000":edit.Background,!accent);
            Paint(accentChip,"Accent",edit.Accent,accent);
            note.Text=working.Oled?"Pure black replaces the background for every theme. Choose Background to use your saved color again.":
                "Select a color to edit it. Drag across the picker or type a hex or RGB value.";
        }
        void ColorChanged(SwatchRgb color,bool dragging){
            edit=accent?edit with{Accent=color.Hex}:edit with{Background=color.Hex};
            if(ThemeSpec.Reserved(name.Text.Trim())&&edit!=original)
                name.Text=working.FreeName(original.Name+" custom");
            RefreshChips();Preview(dragging);UpdateMessage();
        }
        void Preview(bool drag=false)=>Appearance.Show(edit,working.Oled,drag?0:working.TransitionMs);
        void Message(string text,bool problem=false){
            status.Text=loadWarning??text;
            status.Foreground=B(loadWarning!=null||problem?Gold:Dim);
        }
        void InvalidColor(){
            apply.IsEnabled=export.IsEnabled=false;Message("Use six hex digits or RGB values from 0 to 255.",true);
        }
        ThemeSpec Draft()=>(edit with{Name=name.Text}).Validate();
        void UpdateMessage(){
            if(!picker.Valid){InvalidColor();return;}
            try{
                var item=Draft();
                working.Choose(item,original.Name);
                export.IsEnabled=true;apply.IsEnabled=loadWarning==null;
                bool exists=working.Saved.Any(t=>ThemeSpec.Same(t.Name,item.Name));
                bool save=Modified&&!ThemeSpec.Reserved(item.Name);
                apply.Content=T(!save?"Apply":exists?"Update theme":"Save theme",13.5,OnFill,true);
                Message(imported?"You’re previewing an imported theme. Choose Save to add it to your palette.":
                    exists?"Give the theme a new name to save a copy. Cancel brings back your previous theme.":
                    "You’re previewing your changes. Your themes and palette settings apply to all worlds.");
            }catch(InvalidDataException e){
                apply.IsEnabled=export.IsEnabled=false;Message(e.Message,true);
            }
        }
#if MEADOW_QA
        internal void CheckEditor(){
            Select(ThemeSpec.BuiltIn[1]);SelectColor(false);
            ColorChanged(SwatchRgb.Read("#151515"),false);
            SelectColor(true);
            ColorChanged(SwatchRgb.Read("#FF822A"),false);
            var custom=working.Choose(Draft(),original.Name);
            if(custom.Active.Background!="#151515"||custom.Active.Accent!="#FF822A"||custom.Saved.Length!=working.Saved.Length+1)
                throw new InvalidOperationException("Custom colors did not stay independent.");
        }
#endif
        void Apply(){
            if(!picker.Valid)return;
            try{
                if(!TryCommit(working.Choose(Draft(),original.Name),out var error)){Message(error,true);return;}
                applied=true;Close();
            }catch(InvalidDataException e){Message(e.Message,true);}
        }
        void Delete(){
            if(!working.Saved.Contains(original))return;
            if(MessageBox.Show(this,$"Remove {original.Name} from your saved themes when you apply changes?",
                "Remove custom theme",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
            working=working.Remove(original.Name);Library();Select(working.Active);
            Message("Choose Apply to remove the theme or Cancel to keep it.");
        }
        void Import(){
            var dialog=new OpenFileDialog{Title="Import a Meadow theme",Filter="Meadow theme (*.json)|*.json",CheckFileExists=true};
            if(dialog.ShowDialog(this)!=true)return;
            try{
                var incoming=ThemeBook.Import(ThemeBook.ReadSmall(dialog.FileName,4096));
                if(!CanChange())return;
                if(working.All.Contains(incoming)){Select(incoming);Message("This theme is already in your palette.");return;}
                Select(incoming with{Name=working.FreeName(incoming.Name)},true);
            }catch(Exception e)when(e is IOException or InvalidDataException or JsonException or UnauthorizedAccessException or ArgumentException){
                Message("Meadow couldn’t open this theme. Choose a Meadow JSON file that includes a name, background and accent color.",true);
            }
        }
        void Export(){
            var dialog=new SaveFileDialog{Title="Export a Meadow theme",Filter="Meadow theme (*.json)|*.json",
                FileName="Meadow-theme.json",AddExtension=true,DefaultExt=".json",OverwritePrompt=true};
            if(dialog.ShowDialog(this)!=true)return;
            try{
                string path=dialog.FileName;
                if(!string.Equals(Path.GetExtension(path),".json",StringComparison.OrdinalIgnoreCase)||
                    Path.GetFullPath(path).StartsWith(Path.GetFullPath("data")+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)){
                    Message("Save the .json file outside Meadow’s data folder.",true);return;
                }
                File.WriteAllText(path,ThemeBook.Export(Draft()),new UTF8Encoding(false));
                Message("Saved the theme name and colors. Your display preferences stay on this computer.");
            }catch(Exception e)when(e is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException){
                Message("Try a different file name or a folder where you can save files.",true);
            }
        }
    }
}
