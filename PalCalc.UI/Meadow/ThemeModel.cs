using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Meadow;

// Nothing in the file format depends on a WPF color converter. Imports can
// describe two opaque colors and a display name, never a resource or path.
internal readonly record struct SwatchRgb(byte R,byte G,byte B) {
    public string Hex=>$"#{R:X2}{G:X2}{B:X2}";
    internal static bool Try(string s,out SwatchRgb result){
        result=default;
        if(s?.Length==7&&s[0]=='#')s=s[1..];
        if(s?.Length!=6||!s.All(char.IsAsciiHexDigit)||!int.TryParse(s,NumberStyles.AllowHexSpecifier,CultureInfo.InvariantCulture,out int v))return false;
        result=new((byte)(v>>16),(byte)(v>>8),(byte)v);
        return true;
    }
    internal static SwatchRgb Read(string s)=>Try(s,out var c)?c:throw new InvalidDataException("Enter a six-digit hex color.");
    internal static readonly SwatchRgb Black=new(0,0,0),White=new(255,255,255);
    static byte Channel(double x)=>(byte)Math.Clamp(Math.Round(x),0,255);
    internal SwatchRgb Toward(SwatchRgb b,double f)=>new(Channel(R+(b.R-R)*f),Channel(G+(b.G-G)*f),Channel(B+(b.B-B)*f));
    static double Energy(byte b){
        double v=b/255d;
        return v<=.04045?v/12.92:Math.Pow((v+.055)/1.055,2.4);
    }
    double Light=>.2126*Energy(R)+.7152*Energy(G)+.0722*Energy(B);
    internal double Contrast(SwatchRgb b){
        var x=Light+.05;var y=b.Light+.05;
        return Math.Max(x,y)/Math.Min(x,y);
    }
    internal SwatchRgb Text=>Contrast(Black)>Contrast(White)?Black:White;
    internal SwatchRgb Legible(SwatchRgb paper,double ratio=4.5){
        if(Contrast(paper)>=ratio)return this;
        var target=paper.Text;
        double lo=0,hi=1;
        for(int i=0;i<11;i++){
            double f=(lo+hi)/2;
            if(Toward(target,f).Contrast(paper)>=ratio)hi=f;else lo=f;
        }
        return Toward(target,hi);
    }
    internal (double Hue,double Saturation,double Value) Hsv(){
        double max=Math.Max(R,Math.Max(G,B)),min=Math.Min(R,Math.Min(G,B)),d=max-min;
        if(d==0)return (0,0,max/255);
        double h=max==R?(G-B)/d:max==G?(B-R)/d+2:(R-G)/d+4;
        return ((h+6)%6/6,d/max,max/255);
    }
    internal static SwatchRgb FromHsv(double h,double s,double v){
        byte Band(double n){
            double t=(n+6*h)%6;
            return Channel(255*v*(1-s*Math.Clamp(Math.Min(t,4-t),0,1)));
        }
        return new(Band(5),Band(3),Band(1));
    }
}

internal sealed record ThemeSpec(string Name,string Background,string Accent) {
    internal static readonly ThemeSpec[] BuiltIn=[
        new("Meadow",   "#1A232D","#47F887"),
        new("Ember",    "#202123","#FF872D"),
        new("Obsidian", "#000000","#FFFFFF"),
        new("Royal",    "#1D162E","#C3A0FF"),
        new("Arctic",   "#122132","#86D4FF"),
        new("Crimson",  "#201D22","#FF465E"),
        new("Sakura",   "#281B29","#FFACD3"),
        new("Prestige", "#191919","#C4AC66"),
        new("Emerald",  "#080F0C","#35F26F"),
        new("Cyber",    "#081822","#00E7EF"),
        new("Sunset",   "#28191E","#FFAC89"),
        new("Slate",    "#25282C","#97B9D8"),
        new("Parchment","#F7F3E7","#966B1E"),
        new("Glacier",  "#F1F7FB","#1574B6"),
        new("Midnight", "#000000","#915CFF")
    ];
    internal static bool Same(string a,string b)=>string.Equals(a,b,StringComparison.OrdinalIgnoreCase);
    internal static bool Reserved(string name)=>BuiltIn.Any(p=>Same(p.Name,name));
    internal ThemeSpec Validate(){
        if(string.IsNullOrWhiteSpace(Name)||Name.Length>36||Name.Any(c=>char.IsControl(c)||char.GetUnicodeCategory(c) is UnicodeCategory.Format or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator))
            throw new InvalidDataException("Give your theme a name between 1 and 36 characters on one line.");
        return new(Name.Trim(),SwatchRgb.Read(Background).Hex,SwatchRgb.Read(Accent).Hex);
    }

    // Keep the two picked colors exact. Labels, outlines and status colors
    // use separately adjusted shades so even identical picks stay usable.
    internal Dictionary<string,SwatchRgb> Paints(bool oled){
        var bg=oled?SwatchRgb.Black:SwatchRgb.Read(Background);
        var accent=SwatchRgb.Read(Accent);
        var ink=bg.Text;
        bool dark=ink==SwatchRgb.White;
        var deep=dark?SwatchRgb.Black:SwatchRgb.White;
        var side=bg.Toward(deep,dark ? .31 : .58);
        SwatchRgb Surface(SwatchRgb tint,double amount){
            var surface=bg.Toward(tint,amount);
            // Near middle grey, push panels away from the foreground instead.
            if(surface.Contrast(ink)<5.8)return bg.Toward(deep,amount);
            return surface;
        }
        var card=Surface(ink,dark ? .049 : .045);
        var selected=Surface(accent,.135);
        var header=Surface(accent,.09);
        var hover=Surface(ink,.10);
        var dusk=Surface(accent,.045);
        var gold=Surface(SwatchRgb.Read("#DB9915"),.12);
        var blue=Surface(SwatchRgb.Read("#508CE4"),.12);
        var lilac=Surface(SwatchRgb.Read("#A571FF"),.125);
        var hardest=new[]{bg,side,card,selected,header,dusk,gold,blue,lilac,hover}.MinBy(p=>p.Contrast(ink));
        SwatchRgb Label(SwatchRgb rgb)=>rgb.Legible(hardest);
        SwatchRgb Hue(string day,string night)=>Label(SwatchRgb.Read(dark?night:day));
        var accentText=Label(accent);
        return new(StringComparer.Ordinal){
            ["Bg"]=bg,["Side"]=side,["Card"]=card,["Line"]=bg.Toward(ink,.18),
            ["Ink"]=Label(ink.Toward(bg,.045)),["Dim"]=Label(ink.Toward(bg,.35)),
            ["Mint"]=accentText,["Fill"]=accent,["OnFill"]=accent.Text,
            ["Selected"]=selected,["SelectedEdge"]=bg.Toward(accentText,.64),
            ["ControlEdge"]=bg.Toward(ink,.48),["Hover"]=hover,
            ["Link"]=bg.Toward(accentText,.78).Legible(hardest,3),
            ["Header"]=header,["Dusk"]=dusk,["Warm"]=gold,["Cool"]=blue,["Violet"]=lilac,
            ["Gold"]=Hue("#875802","#FFCF78"),["Blue"]=Hue("#145CA4","#92BBFF"),
            ["Lilac"]=Hue("#7143BC","#C4ADFF"),["Positive"]=Hue("#087343","#47F887"),
            ["Danger"]=Hue("#B32639","#FF959D"),["Rose"]=Hue("#AD2863","#FFA3BD"),
            ["Water"]=Hue("#006D7B","#70E9FF"),["Jade"]=Hue("#00694E","#76EDBB")
        };
    }
}

internal sealed record ThemeBook {
    public int Version{get;init;}=1;
    public string Selected{get;init;}="Meadow";
    public bool ShowPalette{get;init;}=true;
    public bool PinPalette{get;init;}
    public string[] PaletteOrder{get;init;}=[];
    public string[] PaletteHidden{get;init;}=[];
    internal IEnumerable<ThemeSpec> Ordered{
        get{
            var all=All.ToDictionary(t=>t.Name,StringComparer.OrdinalIgnoreCase);
            foreach(var key in PaletteOrder)if(all.Remove(key,out var item))yield return item;
            foreach(var item in All)if(all.ContainsKey(item.Name))yield return item;
        }
    }
    internal IEnumerable<ThemeSpec> Swatches=>Ordered.Where(t=>!PaletteHidden.Contains(t.Name,StringComparer.OrdinalIgnoreCase));
    public bool Oled{get;init;}
    public int TransitionMs{get;init;}=250;
    public ThemeSpec[] Saved{get;init;}=[];
    internal IEnumerable<ThemeSpec> All=>ThemeSpec.BuiltIn.Concat(Saved);
    internal ThemeSpec Active=>All.First(t=>ThemeSpec.Same(t.Name,Selected));
    internal const int MaxSaved=64;
    internal static readonly int[] Speeds=[0,125,250,400,650];
    internal const string FileName="data/meadow-appearance.json";
    static readonly JsonSerializerOptions Format=new(){
        MaxDepth=6,UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow,WriteIndented=true
    };
    internal static ThemeBook Parse(string text){
        var b=JsonSerializer.Deserialize<ThemeBook>(text,Format);
        if(b==null||b.Version!=1||!Speeds.Contains(b.TransitionMs)||b.Saved==null||b.Saved.Length>MaxSaved||b.Saved.Any(x=>x==null))
            throw new InvalidDataException("Invalid appearance settings.");
        b=b with{Saved=b.Saved.Select(x=>x.Validate()).ToArray()};
        var names=b.All.Select(t=>t.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        string[] Clean(string[] ids)=>(ids??[]).Where(n=>!string.IsNullOrWhiteSpace(n)&&names.Contains(n)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        b=b with{PaletteOrder=Clean(b.PaletteOrder),PaletteHidden=Clean(b.PaletteHidden)};
        if(b.All.Select(x=>x.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=b.Saved.Length+ThemeSpec.BuiltIn.Length||
            !b.All.Any(x=>ThemeSpec.Same(x.Name,b.Selected)))throw new InvalidDataException("Check theme names and selection.");
        return b;
    }
    internal static string ReadSmall(string path,int maxBytes){
        using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
        if(stream.Length>maxBytes)throw new InvalidDataException("This file is too large for a theme.");
        byte[] bytes=new byte[stream.Length];
        stream.ReadExactly(bytes);
        return Encoding.UTF8.GetString(bytes).TrimStart('\uFEFF');
    }
    internal string Serialize()=>JsonSerializer.Serialize(this,Format);
    internal static string Export(ThemeSpec theme)=>JsonSerializer.Serialize(theme.Validate(),Format);
    internal static ThemeSpec Import(string text)=>(JsonSerializer.Deserialize<ThemeSpec>(text,Format)
        ??throw new InvalidDataException("This file contains no theme.")).Validate();

    internal string FreeName(string stem){
        if(!All.Any(t=>ThemeSpec.Same(t.Name,stem)))return stem;
        for(int i=2;;i++){
            string suffix=" "+i;
            // Avoid splitting a non-BMP character at the end of a long name.
            int cut=Math.Min(36-suffix.Length,stem.Length);
            if(cut>0&&char.IsHighSurrogate(stem[cut-1]))cut--;
            var name=stem[..cut].TrimEnd()+suffix;
            if(!All.Any(t=>ThemeSpec.Same(t.Name,name)))return name;
        }
    }
    // An existing name is only replaced when editing that saved theme.
    internal ThemeBook Choose(ThemeSpec draft,string original){
        var item=draft.Validate();
        var existing=All.FirstOrDefault(x=>ThemeSpec.Same(x.Name,item.Name));
        if(existing==item)return this with{Selected=existing.Name};
        if(existing!=null&&(ThemeSpec.Reserved(item.Name)||!ThemeSpec.Same(item.Name,original)))
            throw new InvalidDataException("You already have a theme with that name. Try another.");
        if(existing==null&&Saved.Length>=MaxSaved)
            throw new InvalidDataException("Remove a custom theme before saving another.");
        var saved=existing==null?Saved.Append(item).ToArray():Saved.Select(x=>x==existing?item:x).ToArray();
        return this with{Selected=item.Name,Saved=saved};
    }
    internal ThemeBook Remove(string name){
        if(ThemeSpec.Reserved(name))throw new InvalidDataException("Built-in themes cannot be removed.");
        return this with{Selected=ThemeSpec.Same(name,Selected)?"Meadow":Selected,
            PaletteOrder=PaletteOrder.Where(s=>!ThemeSpec.Same(s,name)).ToArray(),
            PaletteHidden=PaletteHidden.Where(s=>!ThemeSpec.Same(s,name)).ToArray(),
            Saved=Saved.Where(t=>!ThemeSpec.Same(t.Name,name)).ToArray()};
    }
}
