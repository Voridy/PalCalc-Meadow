using System;
using System.IO;
using System.Collections.Generic;
using System.Text.Json;
using System.Linq;

namespace Meadow;

// Keep the old tool IDs stable. The three shortcuts at the end aren't movable tabs.
internal sealed class NavigationOptions {
    internal const int Home=22,Compare=23,Spaces=24;
    internal static readonly (string Name,int[] Pages)[] Groups=[
        ("My Pals",[1,12,14,2]),("Breeding",[0,13]),("Base Management",[15,16,10]),
        ("Exploration",[7,8,18]),("Planning",[21,20,17,19]),("Library",[6,5,9])
    ];
    internal static readonly (string Name,int[] Pins)[] Presets=[
        ("Beginner",[0,1,5,7]),("Breeder",[0,13,1,14]),("Base Builder",[15,16,10,9]),
        ("Explorer",[7,8,18,19]),("Completionist",[20,12,21,5]),("Custom",[])
    ];
    public bool Classic {get;set;}
    public bool Compact {get;set;}
    public bool Top {get;set;}
    public bool HomeFirst {get;set;}
    public bool Hints {get;set;}=true;
    public int Scale {get;set;}=100;
    public int Preset {get;set;}=5;
    public int[] Pins {get;set;}=[];
    public int[] Custom {get;set;}=[];
    public Dictionary<int,bool> Advanced {get;set;}=new();
    public HashSet<string> HiddenCards {get;set;}=new();
    public Dictionary<int,int> Widths {get;set;}=new();

    static int[] Valid(int[] a)=>(a??[]).Where(i=>i>=0&&i<=Spaces).Distinct().ToArray();
    internal void Normalize(){
        Pins=Valid(Pins);Custom=Valid(Custom);Advanced??=new();HiddenCards??=new();Widths??=new();
        if(Scale is <75 or >150)Scale=100;
        if(Preset<0||Preset>=Presets.Length)Preset=5;
    }
    internal void Choose(int n){
        if(Preset==5)Custom=Pins.ToArray();
        Pins=(n==5?Custom:Presets[n].Pins).ToArray();Preset=n;
        if(n==0)Advanced.Clear();
    }
    internal void Toggle(int id){
        Pins=Pins.Contains(id)?Pins.Where(i=>i!=id).ToArray():[.. Pins,id];
        Preset=5;Custom=Pins.ToArray();
    }
    internal static int Group(int id)=>Array.FindIndex(Groups,g=>g.Pages.Contains(id));
    internal IEnumerable<int> Visible(int id,int[] order,bool[] hidden,Func<int,bool> exists){
        int group=Group(id);
        var eligible=order.Where(i=>exists(i)&&(i==id||!hidden[i]));
        if(Classic)return eligible;
        var local=group<0?Array.Empty<int>():eligible.Where(i=>Group(i)==group).ToArray();
        return Pins.Where(exists).Concat(local).Append(id).Distinct();
    }
    const string PathName="data/meadow-navigation.json";
    internal static NavigationOptions Read(){
        try{
            if(File.Exists(PathName)){
                var o=JsonSerializer.Deserialize<NavigationOptions>(FieldData.SmallFile(PathName,200000))??new();
                o.Normalize();return o;
            }
        }catch(Exception e)when(e is IOException or UnauthorizedAccessException or JsonException or InvalidDataException or FormatException){}
        return new();
    }
    internal void Store()=>DiskBudget.TrySave(PathName,JsonSerializer.Serialize(this));
}

internal record ComparisonPal(string Species,string Key="",bool Alpha=false);
internal sealed record FinderFilters(string Name,string Passives,string Attacks,int[] Choices,bool Estimated,bool Selected,string[] Selection=null);
internal sealed record ReadingPlace(string Query,int Category,bool Mine,bool Pinned,int Page,string Card);
internal sealed record Draft99(string Species,string[] Required,string[] Optional,string[] Moves,int[] IVs,string Gender);
internal sealed record Snapshot99(string Key,string Name,int Level,int Stars,int[] Ivs,string[] Skills);
internal sealed record Checkpoint99(DateTime Saved, List<Snapshot99> Pals, Dictionary<string,long> Items);
internal sealed class Space99 {
    public string Mission {get;set;}
    public int Page {get;set;}
    public int[] Recent {get;set;}=[];
    public Draft99 Draft {get;set;}
    public FinderFilters Finder {get;set;}
    public int Job {get;set;}
    public string Worker {get;set;}
    public string WorkerQuery {get;set;}
    public WorkSettings WorkerOptions {get;set;}
    public int[] Seats {get;set;}
    public string[] UpgradeBuild {get;set;}
    public string UpgradeId {get;set;}
    public string UpgradeOwner {get;set;}
    public int UpgradeJob {get;set;}=-1;
    public int UpgradeTrust {get;set;}=10;
    public string[] UpgradeFields {get;set;}
    public string[] RouteFields {get;set;}
    public string RouteName {get;set;}
    public string Region {get;set;}
    public string[] CombatInputs {get;set;}
    public Dictionary<int,ReadingPlace> Books {get;set;}=new();
    public string[] Runs {get;set;}=[];
    public string Route {get;set;}
    public List<ComparisonPal> Compare {get;set;}=new();
    public int CompareJob {get;set;}
    public string Note {get;set;}="";
    public string Product {get;set;}
    public string Quantity {get;set;}
    public string[] Souls {get;set;}
    public DateTime Updated {get;set;}
}
internal sealed class PlayerJournal {
    public Dictionary<string,Space99> Projects {get;set;}=new();
    public Dictionary<string,FinderFilters> Filters {get;set;}=new();
    public Shelf10 Library{get;set;}=new();
    public List<ComparisonPal> Comparison {get;set;}=new();
    public List<string> Recent {get;set;}=new();
    public List<string> RecentPals {get;set;}=new();
    public HashSet<string> Effigies{get;set;}=new();
    public List<string> RecentRuns {get;set;}=new();
    public List<Draft99> Drafts {get;set;}=new();
    public Checkpoint99 Checkpoint {get;set;}
    public List<Snapshot99> Roster {get;set;}=new();
    public List<string> Changes {get;set;}=new();
    public string Active {get;set;}="";
    public DateTime LastSeen {get;set;}
    public DateTime LastRefresh {get;set;}
    internal readonly ProfileGuard Guard=new();
    static (PlayerJournal,string) Parse(byte[] raw){
        var x=JsonSerializer.Deserialize<PlayerJournal>(raw);
        if(x==null||x.Library?.Valid!=true||x.Projects==null||x.Filters==null||x.Comparison==null||x.Recent==null||x.RecentPals==null||x.RecentRuns==null||
            x.Drafts==null||x.Changes==null||x.Roster==null||x.Roster.Any(p=>p?.Key==null||p.Ivs?.Length!=3||p.Skills==null)||
            x.Projects.Values.Any(v=>v==null||v.Runs==null||v.Books==null||v.Recent==null||v.Compare==null||v.Books.Values.Any(b=>b==null))||
            x.Checkpoint!=null&&(x.Checkpoint.Pals==null||x.Checkpoint.Pals.Any(p=>p?.Key==null||p.Ivs?.Length!=3||p.Skills==null))||
            x.Recent.Concat(x.RecentPals).Concat(x.RecentRuns).Any(string.IsNullOrWhiteSpace)||
            x.Filters.Values.Any(v=>v?.Choices==null)||x.Drafts.Any(d=>d?.Species==null)||x.Comparison.Any(c=>c?.Species==null))
            throw new InvalidDataException("Meadow couldn’t read the saved workspaces.");
        x.Effigies??=new();
        var shelf=x.Library;
        static List<string> Remap(IEnumerable<string> keys)=>keys.Select(RunCatalog.BookKey).Distinct().ToList();
        shelf.Recent=Remap(shelf.Recent);shelf.Tabs=Remap(shelf.Tabs);
        foreach(var group in shelf.Collections.Keys.ToArray())shelf.Collections[group]=Remap(shelf.Collections[group]);
        foreach(var (oldKey,text) in shelf.Notes.ToArray()){
            string key=RunCatalog.BookKey(oldKey);
            if(oldKey==key)continue;
            if(shelf.Notes.TryGetValue(key,out var saved)&&saved!=text)shelf.Notes[key]=saved+"\n\n"+text;
            else shelf.Notes[key]=text;
            shelf.Notes.Remove(oldKey);
        }
        x.RecentRuns=x.RecentRuns.Select(RunCatalog.Resolve).Where(k=>k!="").Distinct().ToList();
        foreach(var project in x.Projects.Values){
            project.Route=RunCatalog.Resolve(project.Route);
            project.Runs=project.Runs.Select(RunCatalog.Resolve).Where(k=>k!="").Distinct().ToArray();
        }
        x.Active??="";x.Comparison=x.Comparison.Take(4).ToList();return (x,"");
    }
    internal static PlayerJournal Read(string path)=>ProfileGuard.Load<PlayerJournal>(path,16000000,Parse,v=>v.Guard);
    internal bool Store(string path)=>!Guard.ReadOnly&&Guard.Store(path,JsonSerializer.Serialize(this),16000000);
    internal static void Touch(List<string> list,string s,int max=10){
        if(string.IsNullOrWhiteSpace(s))return;
        list.RemoveAll(q=>string.Equals(q,s,StringComparison.OrdinalIgnoreCase));list.Insert(0,s);
        if(list.Count>max)list.RemoveRange(max,list.Count-max);
    }
    internal IEnumerable<string> SinceCheckpoint(){
        if(Checkpoint==null)yield break;
        var copy=new PlayerJournal{Roster=Checkpoint.Pals,LastSeen=Checkpoint.Saved};
        copy.Observe(Roster,DateTime.Now);
        foreach(var note in copy.Changes)yield return note;
    }
    internal void Observe(List<Snapshot99> rows,DateTime when){
        var previous=Roster.GroupBy(x=>x.Key).ToDictionary(g=>g.Key,g=>g.First());
        var current=rows.GroupBy(x=>x.Key).ToDictionary(g=>g.Key,g=>g.First());
        var notes=new List<string>();
        if(LastSeen!=default){
            var learned=current.Values.SelectMany(x=>x.Skills).Except(previous.Values.SelectMany(x=>x.Skills)).ToList();
            var fresh=current.Where(x=>!previous.ContainsKey(x.Key)).Select(x=>x.Value).ToList();
            int gone=previous.Keys.Except(current.Keys).Count();
            if(fresh.Count+gone>0)notes.Add($"{fresh.Count:N0} new Pals   ·   {gone:N0} no longer in this selection");
            foreach(var item in current.Values.Where(x=>x.Ivs.All(i=>i==100)&&(!previous.TryGetValue(x.Key,out var old)||old.Ivs.Any(i=>i<100))).Take(12))
                notes.Add($"{item.Name} now has perfect IVs.");
            if(learned.Count>0)notes.Add("New passives   ·   "+string.Join(", ",learned.Take(15))+(learned.Count>15?$" and {learned.Count-15} more":""));
            int trained=rows.Count(x=>previous.TryGetValue(x.Key,out var old)&&(x.Level>old.Level||x.Stars>old.Stars));
            if(trained>0)notes.Add($"Pals that gained levels or stars   ·   {trained}");
            Changes=notes;
        }
        Roster=rows;LastSeen=when;
    }
}

internal sealed class BoundedTrail<T>(int count) {
    readonly List<T> items=new();
    internal int Count=>items.Count;
    internal void Add(T item){items.Add(item);if(items.Count>count)items.RemoveAt(0);}
    internal T Pop(){var t=items[^1];items.RemoveAt(items.Count-1);return t;}
    internal void Clear()=>items.Clear();
}
internal static class Search99 {
    internal static string Alias(string word)=>word switch{
        "palboxmanager"=>"palbox","palfinder"=>"finder","ws"=>"workspeed","oremining"=>"ore","dc" or "dogcoins"=>"dogcoin",
        "paldium"=>"paldiumfragment","mozburger" or "mozhamburger" or "hamburger"=>"mozzarinahamburger",
        "perfect" or "100100100" or "perfectivs" or "maxiv"=>"perfectiv","jetrag" or "jetdragon"=>"jetragon",
        "colour" or "color" or "changetheme" or "palette" or "appearance"=>"theme","ft"=>"fasttravel",_=>word};
    // Short prefixes are intentional. Only correct longer searches when the index has no match.
    internal static int Distance(string a,string b){
        if(Math.Abs(a.Length-b.Length)>2||a.Length>60||b.Length>60)return 3;
        Span<int> older=stackalloc int[61],prev=stackalloc int[61],next=stackalloc int[61];
        for(int j=0;j<=b.Length;j++)prev[j]=j;
        for(int i=1;i<=a.Length;i++){
            next[0]=i;
            for(int j=1;j<=b.Length;j++){
                next[j]=Math.Min(Math.Min(prev[j]+1,next[j-1]+1),prev[j-1]+(a[i-1]==b[j-1]?0:1));
                if(i>1&&j>1&&a[i-1]==b[j-2]&&a[i-2]==b[j-1])next[j]=Math.Min(next[j],older[j-2]+1);
            }
            var tmp=older;older=prev;prev=next;next=tmp;
        }
        return prev[b.Length];
    }
}
