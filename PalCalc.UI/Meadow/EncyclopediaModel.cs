using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using System.Net;

namespace Meadow;

internal sealed record Passage(string Text,string Kind="text",List<string[]> Rows=null,int Depth=0);
internal sealed record Span10(string Label,string Link="");
internal static class WikiText {
    // Keep formatting data, never evaluate MediaWiki templates or HTML.
    static readonly TimeSpan Limit=TimeSpan.FromMilliseconds(350);
    static string Sub(string text,string pattern,string value)=>Regex.Replace(text,pattern,value,RegexOptions.IgnoreCase,Limit);
    static readonly Regex heading=new(@"^(={2,6})\s*(.*?)\s*\1\s*$",RegexOptions.None,Limit);
    static readonly Regex link=new(@"\[\[([^\[\]\r\n]{1,500})\]\]",RegexOptions.None,Limit);
    static readonly Regex macro=new(@"\{\{([^{}]{1,16000})\}\}",RegexOptions.None,Limit);
    internal static string Media(string text){
        foreach(Match m in link.Matches(text??"")){
            var name=m.Groups[1].Value.Split('|')[0].Trim();
            if(Regex.IsMatch(name,@"^(File|Image):[^\\/:?#]{1,180}\.(png|jpe?g)$",RegexOptions.IgnoreCase))
                return "File:"+name[(name.IndexOf(':')+1)..];
        }
        return "";
    }
    internal static IEnumerable<Span10> Inlines(string text){
        int last=0;
        foreach(Match m in link.Matches(text)){
            if(m.Index>last)yield return new(text[last..m.Index]);
            var parts=m.Groups[1].Value.Split('|');var target=parts[0].Trim().TrimStart(':');
            if(!Regex.IsMatch(target,"^(File|Image|Category):",RegexOptions.IgnoreCase))
                yield return new(parts.Length>1?parts[^1].Trim():target.Replace('_',' '),target);
            last=m.Index+m.Length;
        }
        if(last<text.Length)yield return new(text[last..]);
    }
    internal static string Plain(string text)=>string.Concat(Inlines(text).Select(p=>p.Label));
    static string Expand(Match match){
        var args=match.Groups[1].Value.Split('|',StringSplitOptions.TrimEntries);
        if(args.Length<2)return args[0]=="!"?"|":"";
        string name=args[0].ToLowerInvariant();
        if(name is "pal" or "item" or "itemicon" or "palicon" or "skill" or "element" or "icon")
            return "[["+args[1]+"]]";
        if(name is "lang" or "color" or "nowrap" or "small" or "formatnum")return args[^1];
        if(name is "main" or "see also")return string.Join(", ",args.Skip(1).Select(x=>"[["+x+"]]"));
        if(name.Contains("infobox")||args.Length>2&&args.Count(s=>s.Contains('='))>1){
            var rows=args.Skip(1).Select(s=>s.Split('=',2,StringSplitOptions.TrimEntries))
                .Where(a=>a.Length==2&&a[1].Length>0&&!a[0].StartsWith("image",StringComparison.OrdinalIgnoreCase));
            return "\n{|\n! Detail !! Value\n"+string.Join("\n",rows.Select(a=>"|-\n| "+a[0].Replace('_',' ')+" || "+a[1]))+"\n|}\n";
        }
        return "";
    }
    static IEnumerable<string> Cells(string line,string divider){
        int start=0,depth=0;
        for(int i=0;i<line.Length-1;i++){
            var s=line.AsSpan(i,2);
            if(s.SequenceEqual("[[")){depth++;i++;}
            else if(s.SequenceEqual("]]")){depth=Math.Max(0,depth-1);i++;}
            else if(depth==0&&s.SequenceEqual(divider)){
                yield return Cell(line[start..i]);i++;start=i+1;
            }
        }
        yield return Cell(line[start..]);
    }
    static string Cell(string s){
        int bar=s.IndexOf('|');
        if(bar>=0&&s[..bar].Contains('=')&&!s[..bar].Contains("[["))s=s[(bar+1)..];
        return s.Trim();
    }
    internal static List<Passage> Parse(string raw){
        string s=Sub(raw.Replace("\r",""),@"(?s)<!--.*?-->|<ref\b[^>]*>.*?</ref>|<script\b[^>]*>.*?</script>","");
        s=Sub(s,@"<br\s*/?>","\n");
        s=Sub(s,@"<[^>\n]{1,512}>","");
        for(int i=0;i<6&&s.Contains("{{");i++)s=macro.Replace(s,Expand);
        s=WebUtility.HtmlDecode(s).Replace("'''","").Replace("''","");
        var output=new List<Passage>();var para=new StringBuilder();
        List<string[]> table=null;var row=new List<string>();string caption="";bool headers=false;
        int number=0;
        void Flush(){if(para.Length>0){output.Add(new(para.ToString().Trim()));para.Clear();}}
        void EndRow(){if(row.Count>0){table.Add(row.ToArray());row.Clear();}}
        void EndTable(){
            EndRow();
            if(table.Count>0)output.Add(new(caption,"table",table,headers?1:0));
            table=null;caption="";
        }
        foreach(var l in s.Split('\n')){
            var line=l.Trim();
            if(table!=null){
                if(line.StartsWith("|}")){EndTable();continue;}
                if(line.StartsWith("|-"))EndRow();
                else if(line.StartsWith("|+"))caption=Cell(line[2..]);
                else if(line.StartsWith('!')||line.StartsWith('|')){
                    if(line[0]=='!'&&table.Count==0)headers=true;
                    row.AddRange(Cells(line[1..],line[0]=='!'?"!!":"||"));
                }else if(row.Count>0&&line!="")row[^1]+=" "+line;
                continue;
            }
            if(line.Length==0||line=="----"){Flush();number=0;continue;}
            if(line.StartsWith("{|")){Flush();table=new();headers=false;continue;}
            var match=heading.Match(line);
            if(match.Success){Flush();number=0;output.Add(new(Plain(match.Groups[2].Value),"heading",null,match.Groups[1].Length));continue;}
            if(line[0] is '*' or '#' or ';' or ':'){
                Flush();
                string label=line[0]=='#'?(++number)+".  ":line[0]=='*'?"•  ":"";
                output.Add(new(label+line.TrimStart('*','#',';',':',' '),line[0]==';'?"label":"list"));continue;
            }
            if(para.Length>0)para.Append(' ');
            para.Append(line);
            if(para.Length>2200)Flush();
        }
        if(table!=null)EndTable();
        Flush();return output;
    }
    internal static IComparable SortValue(string s){
        string v=Plain(s??"").Trim().TrimEnd('%');
        return double.TryParse(v,NumberStyles.Number,CultureInfo.InvariantCulture,out double n)?n:v;
    }
    internal static IEnumerable<string[]> Sort(IEnumerable<string[]> rows,int col,bool reverse){
        int Compare(IComparable a,IComparable b)=>a.GetType()==b.GetType()?a.CompareTo(b):a is double?-1:1;
        var comparer=Comparer<IComparable>.Create(Compare);
        return reverse?rows.OrderByDescending(r=>SortValue(r.ElementAtOrDefault(col)),comparer):rows.OrderBy(r=>SortValue(r.ElementAtOrDefault(col)),comparer);
    }
}

internal sealed class ReaderPrefs {
    public int Size {get;set;}=15;
    public int Palette {get;set;}
    public int CacheMb {get;set;}=96;
    public bool Enabled {get;set;}=true;
    public bool LinkWords {get;set;}=true;
    public bool Preview {get;set;}=true;
    public bool Expand {get;set;}=true;
    const string Path="data/reader.json";
    internal static ReaderPrefs Load(){
        try{
            if(File.Exists(Path)){
                var p=JsonSerializer.Deserialize<ReaderPrefs>(FieldData.SmallFile(Path,4096));
                if(p!=null&&p.Size is >=12 and <=24&&p.Palette is >=0 and <=3&&p.CacheMb is >=0 and <=512)return p;
            }
        }catch(Exception e)when(e is IOException or JsonException or UnauthorizedAccessException or InvalidDataException){}
        return new();
    }
    internal void Save()=>DiskBudget.TrySave(Path,JsonSerializer.Serialize(this));
}
internal sealed class Shelf10 {
    public List<string> Recent{get;set;}=[];
    public Dictionary<string,string> Notes{get;set;}=new();
    public Dictionary<string,List<string>> Collections{get;set;}=new();
    public List<string> Tabs{get;set;}=[];
    internal bool Valid=>Recent!=null&&Notes!=null&&Tabs!=null&&Collections!=null&&Collections.Values.All(x=>x!=null)&&
        !Tabs.Concat(Recent).Concat(Collections.Values.SelectMany(x=>x)).Any(string.IsNullOrEmpty);
}

internal static class Signals10 {
    // The words and symbols matter even when every color is turned off.
    internal static readonly string[] Names=["Standard","Deuteranopia","Protanopia","Tritanopia"];
    static readonly string[][] palettes=[
        ["#A4B2C2","#39B978","#4899FF","#BC82FF","#E9B734","#F68439","#F36167","#38CAD0","#DC879D"],
        ["#A7ACBC","#39BDE5","#537EFF","#B37AF4","#F6C640","#ED9C3B","#DE6672","#51CDD4","#FE8ABA"],
        ["#A5B2BC","#55BBCF","#5886F9","#D184C8","#ECD243","#E8A337","#E17746","#55CFB8","#EF77AA"],
        ["#A7ADB8","#46BD8D","#46BFC0","#AD83B1","#FFD58A","#F58D51","#FA5863","#5DCFAD","#E8849A"]];
    internal const string Grey="Ref0",Green="Ref1",Blue="Ref2",Purple="Ref3",Gold="Ref4",Orange="Ref5",Red="Ref6",Cyan="Ref7",Pink="Ref8";
    internal static string Rarity(string s)=>s?.ToLowerInvariant() switch{
        "legendary"=>Gold,"epic"=>Purple,"rare"=>Blue,"uncommon"=>Green,_=>Grey};
    internal static string Element(string s)=>s?.ToLowerInvariant() switch{
        "fire"=>Orange,"water"=>Blue,"grass"=>Green,"electric"=>Gold,"ice"=>Cyan,"ground"=>Pink,"dark"=>Purple,"dragon"=>Red,_=>Grey};
    internal static string Work(int rank)=>rank switch{>=10=>Gold,>=7=>Purple,>=5=>Blue,>=3=>Green,_=>Grey};
    internal static string Effect(string line){
        string s=line.ToLowerInvariant();
        if(s.Contains("hunger decreases")||s.Contains("san drops")){
            if(s.Contains("slower"))return Green;
            if(s.Contains("faster"))return Red;
        }
        if(s.Contains("cooldown reduction"))return Green;
        bool up=Regex.IsMatch(line,@"\+\d"),down=Regex.IsMatch(line,@"-\d");
        if(up==down)return "Ink";
        if(s.Contains("cooldown extension")||s.Contains("damage taken"))up=!up;
        return up?Green:Red;
    }
    internal static string Stage(string t)=>t.ToLowerInvariant() switch{
        var a when a.Contains("early")=>Green,var a when a.Contains("mid")=>Blue,var a when a.Contains("end")=>Purple,_=>Orange};
    internal static (string Color,string Text) Supply(long? count,long required){
        if(count==null)return (Grey,"Unknown");
        if(count>=required)return (Green,"✓ Enough");
        if(count==0)return (Red,"None");
        return count>=required/2d?(Gold,"Partial"):(Orange,"Low");
    }
    internal static IEnumerable<KeyValuePair<string,SwatchRgb>> Colors(ReaderPrefs prefs,Dictionary<string,SwatchRgb> paints,bool high=false){
        var surfaces=new[]{"Bg","Side","Card","Selected","Hover"}.Select(x=>paints[x]).ToArray();
        var values=palettes[prefs.Palette];
        for(int i=0;i<values.Length;i++){
            var color=SwatchRgb.Read(values[i]);
            var worst=surfaces.MinBy(s=>s.Contrast(paints["Ink"]));
            var corrected=color.Legible(worst);
            // When a hue already contrasts on the opposite side, use ink as the fallback.
            if(high||!prefs.Enabled||surfaces.Any(s=>s.Contrast(corrected)<4.5))corrected=paints["Ink"];
            yield return new("Ref"+i,corrected);
        }
    }
}

internal partial class Planner {
    internal static FieldCard[] ReferencePages(FieldData atlas){
        var pages=new List<FieldCard>();
        void Add(FieldCard c){c.Init("Guide");pages.Add(c);}
        foreach(var quest in HatchGuide.Pages())Add(quest);
        foreach(var run in RunCatalog.Runs)Add(new(){Id="run/"+run.Key,Name=run.Title,Group="Farming run",Note=run.FullText,
            Number=run.Key,Aliases=[run.Category,run.Stage,run.Area,run.Keywords],Facts=new(){{"Stage",run.Stage},{"Region",run.Area},{"Stops",run.Ids.Length.ToString()}}});
        string GoodAgainst(string types)=>string.Join(", ",elements8.Where(e=>ElementRate(e,types.Split(' '))>1));
        foreach(var (boss,index) in Encounters().Select((b,i)=>(b,i))){
            var facts=new Dictionary<string,string>{{"Level",boss.Level.ToString()},{"Elements",boss.Types}};
            if(boss.HP>0)facts["HP"]=boss.HP.ToString("N0");
            string weakness=GoodAgainst(boss.Types);
            if(weakness!="")facts["Weak to"]=weakness;
            if(boss.Shift!=""){
                facts["After shift"]=boss.Shift;string next=GoodAgainst(boss.Shift);if(next!="")facts["Then weak to"]=next;
            }
            Add(new(){Name=boss.Name,Id="boss/"+index,Group=boss.Tower?"Tower":"Raid",Facts=facts,
                Note="Combat planner estimates   ·   "+boss.Types+"   ·   Level "+boss.Level+(weakness.Length>0?"   ·   Weak to "+weakness:""),
                Links=atlas.Goods.TryGetValue(boss.Slab,out var t)?[t.Name]:[]});
        }
        var details=(atlas.Strategy??StrategyBook.Bundled.Value).Progress;
        foreach(var (m,i) in details.Select((m,i)=>(m,i)).Where(x=>x.m.Group is "Research" or "Technology")){
            Add(new(){Name=m.Name,Group=m.Group,Note=m.Hint,Id="tech/"+i,Links=m.Cost.Keys.Select(atlas.Title).ToArray()});
        }
        return pages.ToArray();
    }
}
internal static class Topics10 {
    internal static readonly (string Name,string Icon,string Hint)[] All=[
        ("Palpedia","\uE8D4","Habitats, skills and drops"),("Equipment","\uE7FC","Weapons, armor and schematics"),
        ("Resources","\uE7B8","Materials, food and farming"),("Base building","\uE80F","Structures, stations and work"),
        ("Combat","\uE945","Bosses, phases and attacks"),("Merchants","\uE7BF","Shops, prices and visitors"),
        ("Technology","\uE9D9","Unlocks and research"),("Exploration","\uE707","Routes, expeditions and chests"),
        ("Mechanics","\uE713","Traits, breeding and training"),("Guides","\uE82D","Walkthroughs and imported pages")];
    internal static bool In(int id,FieldCard c)=>id switch{
        0=>c.Section=="Pals",
        1=>c.Group is "Armor" or "Weapon" or "Blueprint" or "Accessory" or "Glider" or "Pal Gear" or "Ammo" or "Sphere" or "Sphere Module",
        2=>c.Group is "Material" or "Food" or "Consumable" or "Ingredient" or "Enhancement" or "Skill Fruit" or "Pal Egg" or "Recipe reference" or "Key" or "Farming run",
        3=>c.Group is "Structure" or "Workshop" or "Work reference"||c.Section=="Guide"&&c.FoldedName.Contains("base"),
        4=>c.Group is "Active skill" or "Tower" or "Raid",
        5=>c.Group=="Vendor"||c.Group=="Farming run"&&c.Aliases.FirstOrDefault() is "Visitors" or "Shopping",
        6=>c.Group is "Technology" or "Research" or "Progress reference",
        7=>c.Group is "Expedition" or "Chest tables" or "Farming run",
        8=>c.Group is "Passive skill" or "Work reference"||c.Section=="Guide"&&!c.Id.Contains('/'),
        9=>c.Section=="Wiki"||c.Section=="Guide"&&(c.Group=="Quest"||!c.Id.Contains('/')&&!c.Id.StartsWith("library-")),_=>true};
}
