using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Meadow;

internal static partial class Appearance {
    // One shared paint per role. A bound base color keeps WPF from freezing
    // the brush when a style or resource dictionary is sealed.
    sealed class Paint {
        readonly SolidColorBrush basis;
        internal readonly SolidColorBrush Brush=new();
        internal Paint(Color c){
            basis=new SolidColorBrush(c);
            BindingOperations.SetBinding(Brush,SolidColorBrush.ColorProperty,new Binding("Color"){
                Source=basis,Mode=BindingMode.OneWay
            });
        }
        internal void Fade(Color next,int ms){
            var current=Brush.Color;
            if(ms>0&&basis.Color==next)return;
            basis.Color=next;
            // Sample the displayed color, including any unfinished transition.
            // SnapshotAndReplace never queues older swatches behind this one.
            ColorAnimation fade=ms==0||current==next?null:new ColorAnimation(current,next,TimeSpan.FromMilliseconds(ms)){
                EasingFunction=new CubicEase{EasingMode=EasingMode.EaseInOut},
                FillBehavior=FillBehavior.Stop
            };
            Brush.BeginAnimation(SolidColorBrush.ColorProperty,fade,HandoffBehavior.SnapshotAndReplace);
        }
    }
    internal static readonly ReaderPrefs ReaderOptions=ReaderPrefs.Load();
    static readonly Dictionary<string,Paint> colors=new(StringComparer.Ordinal);
    internal static ThemeBook Current{get;private set;}=new();
    static bool loaded;
    static string loadWarning;
    static event Action Changed;
    internal static Color Rgb(SwatchRgb c)=>Color.FromRgb(c.R,c.G,c.B);
    internal static SolidColorBrush Sample(SwatchRgb c){
        var result=new SolidColorBrush(Rgb(c));result.Freeze();return result;
    }
    internal static SolidColorBrush Brush(string role){
        if(colors.Count==0)Show(Current.Active,Current.Oled,0);
        return colors[role].Brush;
    }
    internal static void Show(ThemeSpec spec,bool oled,int ms){
        if(!SystemParameters.ClientAreaAnimation||SystemParameters.HighContrast)ms=0;
        var paints=spec.Paints(oled);
        foreach(var (key,paint) in paints.Concat(Signals10.Colors(ReaderOptions,paints,SystemParameters.HighContrast))){
            if(colors.TryGetValue(key,out var current))current.Fade(Rgb(paint),ms);
            else colors.Add(key,new Paint(Rgb(paint)));
        }
    }
    internal static void Recolor()=>Restore();
    static void Restore()=>Show(Current.Active,Current.Oled,Current.TransitionMs);
    internal static bool TryCommit(ThemeBook book,out string error){
        error=loadWarning;
        if(error!=null)return false;
        if(!DiskBudget.TrySave(ThemeBook.FileName,book.Serialize())){
            error="Meadow couldn’t save your theme. Check that you can save files in the Meadow folder.";return false;
        }
        Current=book;loaded=true;
        Restore();Changed?.Invoke();
        return true;
    }
    internal static void UsePreviousLightMode(){
        if(loaded||Application.Current==null)return;
        Current=Current with{Selected="Glacier"};
        Show(Current.Active,false,0);
    }
    internal static void Install(ResourceDictionary resources){
        try{
            Current=ThemeBook.Parse(ThemeBook.ReadSmall(ThemeBook.FileName,65536));
            loaded=true;
        }catch(Exception e)when(e is FileNotFoundException or DirectoryNotFoundException){}
        catch(Exception e)when(e is JsonException or IOException or InvalidDataException or UnauthorizedAccessException){
            loaded=true;
            loadWarning="Meadow couldn’t read your appearance settings. Close Meadow and move data/meadow-appearance.json to a safe place before trying again.";
            Entry.Log(loadWarning);
        }
        Show(Current.Active,Current.Oled,0);
        foreach(var (name,color) in colors)resources["Meadow."+name]=color.Brush;

        // Adonis also draws the window frame, menus, Classic view and dialogs.
        // Map its four control layers to the same brushes as the planner.
        foreach(var property in typeof(AdonisUI.Brushes).GetProperties(BindingFlags.Public|BindingFlags.Static)){
            if(property.PropertyType!=typeof(ComponentResourceKey))continue;
            resources[property.GetValue(null)]=Brush(AdonisRole(property.Name));
        }
        void Alias(string role,params string[] keys){
            foreach(string key in keys)resources[key]=Brush(role);
        }
        Alias("Ink","BasicPassiveForegroundBrush","ActiveSkillForegroundBrush","LocationForegroundBrush");
        Alias("Card","BasicPassiveBackgroundBrush","ActiveSkillBackgroundBrush","LocationSlotBackgroundBrush","BreedingNodeBackgroundBrush","SolverAlternatingRowBackgroundBrush");
        Alias("Side","GraphZoomControlsBackgroundBrush","BreedingPopupBackgroundBrush");
        Alias("Line","LocationSlotBorderBrush");
        Alias("Dim","BreedingUncheckedIconBrush");
        Alias("Positive","BreedingCompleteBrush");
        Alias("Link","BreedingEdgeBrush");
        Alias("Mint","SaveVirtualIconBrush","SaveFolderIconBrush");
    }
    static string AdonisRole(string name){
        if(name.StartsWith("Layer",StringComparison.Ordinal))return name[6..] switch{
            "BackgroundBrush"=>name[5] switch{'0'=>"Side",'1'=>"Bg",'2'=>"Card",'3'=>"Side",_=>"Card"},
            "BorderBrush"=>"Line","HighlightBrush"=>"Hover","IntenseHighlightBrush"=>"Selected",
            "HighlightBorderBrush"=>"ControlEdge","IntenseHighlightBorderBrush"=>"SelectedEdge",
            "InteractionBrush"=>"Fill","InteractionForegroundBrush"=>"OnFill","InteractionBorderBrush"=>"Mint",
            _=>"Line"
        };
        return name switch{
            "ForegroundBrush"=>"Ink","AccentForegroundBrush" or "AccentInteractionForegroundBrush"=>"OnFill",
            "DisabledForegroundBrush" or "DisabledAccentForegroundBrush"=>"Dim",
            "AccentHighlightBrush" or "AccentIntenseHighlightBrush" or "WindowButtonHighlightBrush"=>"Selected",
            "AccentIntenseHighlightBorderBrush" or "AccentInteractionBorderBrush"=>"Mint",
            "WindowButtonInteractionBrush"=>"SelectedEdge","SuccessBrush"=>"Positive","ErrorBrush"=>"Danger",
            "AlertBrush"=>"Gold","HyperlinkBrush"=>"Blue",_=>"Fill"
        };
    }
}
