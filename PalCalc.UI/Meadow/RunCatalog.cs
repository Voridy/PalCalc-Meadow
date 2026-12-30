using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Meadow;

internal sealed record FarmRun(string Key,string Title,string Category,string Stage,string Area,string Tip,string[] Ids,string Prep,string Method,string Repeat,string Next,string Loot) {
    internal bool Bounty=>Category=="Bounties";
    internal bool Visitor=>Category=="Visitors";
    internal bool Shuttle=>Key is "M1" or "M2";
    internal string World=>Area=="World Tree"?"worldtree":"palpagos";
    internal string Keywords=>Title+" "+Category+" "+Area+" "+Stage+" "+Loot+" "+Tip+" "+(Category switch{
        "Mimog"=>"Dog Coins chest hunting",
        "Bounties"=>"successful bounty tokens",
        "Visitors"=>"base merchant visitor spawn caravan grocer hunter pharmacist ammo gourmet materials",
        "Shopping"=>"merchant shops vendor",
        "Flowers"=>"Beautiful Flowers harvesting Petallia",
        _=>""});
    internal bool Effigies=>Key=="R28"||Key.StartsWith("W4.");
    internal string FullText=>string.Join("\n",Tip,Prep,Method,Repeat);

}
internal sealed class RunCatalog {
    internal sealed record Survey(string Name,double East,double North);
    internal sealed record Reference(Dictionary<string,string[]> Statues,Dictionary<string,Survey> Pins,
        Dictionary<string,string> BountyNotes,FarmRun[] Runs,Dictionary<string,string> Redirect);
    static readonly Reference Data=Read();
    static Reference Read(){
        using var stream=typeof(RunCatalog).Assembly.GetManifestResourceStream("Meadow.RouteGuide.json")
            ??throw new InvalidDataException("Missing route guide.");
        return JsonSerializer.Deserialize<Reference>(stream);
    }
    internal static FarmRun[] Runs=>Data.Runs;
    internal static string Resolve(string key)=>Data.Redirect.GetValueOrDefault(key??"",key??"");
    internal static string BookKey(string key){
        const string prefix="Guide-run/";
        if(key?.StartsWith(prefix,StringComparison.Ordinal)==true&&Resolve(key[prefix.Length..]) is {Length:>0} resolved)
            return prefix+resolved;
        return key;
    }
    internal static FarmRun Get(string key){
        string resolved=Resolve(key);
        return Runs.FirstOrDefault(r=>r.Key==resolved);
    }
    internal static IReadOnlyDictionary<string,string> Changes=>Data.Redirect;
    internal static string BountyHint(string name)=>Data.BountyNotes.GetValueOrDefault(name,"");
    internal static readonly string[] Roles={"Grocer","Game Hunter","Gourmet","Pharmacist","Ammo Merchant","Materials Merchant"};
    internal static readonly Spot Tunnel=At("guide-gnaw-door","Cannibal’s Mine entrance",-733,-1029,"palpagos","Entrance");
    internal static readonly Spot VisitorLookout=At("guide-lookout","Reported visitor approach",259,-494,"palpagos","Observation");
    internal static Spot At(string id,string name,double e,double n,string world,string kind="Survey")=>
        new(){Id=id,Name=name,Kind=kind,World=world,X=n*459-123888,Y=e*459+158000};
    internal static bool Sky(Spot p)=>p.World=="palpagos"&&p.East is >-640 and <-175&&p.North< -1180;
    internal static bool SameRegion(Spot a,Spot b)=>a.World==b.World&&Sky(a)==Sky(b);
    internal static bool Unlocked(Spot p,HashSet<string> keys)=>keys!=null&&(keys.Contains(p.Id)||
        Data.Statues.TryGetValue(p.Id,out var pair)&&keys.Contains(pair[0]));
    internal static string Source(string material)=>material switch{
        "Poppy"=>"H3","SkyIslandOre"=>"S1","WorldTreeOre"=>"S2","RainbowCrystal"=>"S4","Chromium"=>"S5",
        "NightStone"=>"R33","DogCoin"=>"M1","CopperOre"=>"G4","Pal_crystal_S"=>"Q-paldium",
        "Coal"=>"R14","Sulfur"=>"R17","Quartz"=>"Q-pure_quartz","CrudeOil"=>"R21",
        "Berries"=>"R24","Mushroom"=>"R25","BountyProof_1"=>"B8","WorldTreeRelic_05"=>"A4",_=>null};

    // Keep map IDs stable for notes, visited timers and imported fieldbooks.
    internal static void Classify(Spot p){
        if(p.Kind=="Fast Travel"){
            if(Data.Statues.TryGetValue(p.Id,out var pair)){
                if(p.Name!=pair[1])p.Note=(p.Note+"  Also known as "+p.Name).Trim();
                p.Name=pair[1];
            }else if(p.Id.Contains("StaticRespawnPoint"))p.Kind="Respawn";
            else if(p.Id.Contains("DimensionWarp"))p.Kind="Dimension warp";
            else p.Kind="Unverified travel";
        }
        if(p.Kind=="Merchant"&&p.Id.Contains("SpawnerBossBase")){
            p.Kind="Bounty vicinity";p.Name="Encounter marker";p.Note="This spot overlaps a bounty. A shop here hasn’t been confirmed.";
        }
        if(p.Id.StartsWith("BP_PalMapObjectSpawner_NightStone_",StringComparison.Ordinal)){
            p.Kind="Nightstar Sand survey";p.Name="Nightstar Sand check";
            p.Note="Search the sand after dark. The exact item at this marker is unconfirmed.";
        }
        if(p.Kind is "Ore" or "Coal" or "Sulfur" or "Pure Quartz" or "Red Berries"){
            // Mixed deposits at the raw origin look like local placement offsets.
            if(p.X*p.X+p.Y*p.Y<8000d*8000){p.Kind="Unverified position";p.Note="This marker may be misplaced, so Meadow leaves it out of routes.";}
            else if(p.Id.Contains("BoxPlacementTool")){
                p.Kind="Mining survey";p.Name+=" cluster";p.Note="The pin marks the center of a cluster. Count the rocks when you get there.";
            }
        }
        if(p.Kind=="Bounty Targets"&&Data.BountyNotes.TryGetValue(p.Name,out var hint))p.Note+="  "+hint;
    }
    internal readonly Dictionary<string,Spot> Lookup;
    internal readonly Spot[] Statues;
    internal readonly Spot[] AuraSites;
    readonly Dictionary<(double,double),Spot> centers=new();
    internal Spot Site(Spot p)=>p.Aura?centers.GetValueOrDefault((p.X,p.Y),p):p;
    internal void ConvertTimers(Dictionary<string,DateTime> visits){
        foreach(string id in visits.Keys.ToArray()){
            if(!Lookup.TryGetValue(id,out var p)||!p.Aura||Site(p) is not {} resolved||resolved.Id==id)continue;
            var time=visits[id];visits.Remove(id);
            if(time>visits.GetValueOrDefault(resolved.Id))visits[resolved.Id]=time;
        }
    }
    // Spatial deduplication must not promote a random member of a shared
    // encounter table to the required species for that stop.
    internal IEnumerable<Spot> GroupStops(IEnumerable<Spot> candidates){
        foreach(var group in candidates.Select(Site).GroupBy(p=>(Math.Round(p.X),Math.Round(p.Y),p.Kind))){
            var p=group.First();
            if(p.Kind!="Habitats"||!group.Skip(1).Any()){yield return p;continue;}
            var names=group.Select(a=>a.Name).Distinct().Order().ToArray();
            if(names.Length==1){yield return p;continue;}
            yield return new Spot{Id="habitat/"+p.World+"/"+group.Key.Item1.ToString(System.Globalization.CultureInfo.InvariantCulture)+"/"+group.Key.Item2.ToString(System.Globalization.CultureInfo.InvariantCulture),
                World=p.World,Kind="Habitats",X=p.X,Y=p.Y,Z=p.Z,Radius=p.Radius,Name="Shared habitat · "+names.Length+" possible Pals",
                Window=group.Select(e=>e.Window).Distinct().Count()==1?p.Window:0,
                Note="May include "+string.Join(", ",names.Take(6))+(names.Length>6?" and others.":".")};
        }
    }
    internal RunCatalog(Spot[] points){
        Lookup=points.ToDictionary(p=>p.Id,StringComparer.Ordinal);
        Statues=points.Where(p=>p.Kind=="Fast Travel").OrderBy(p=>p.Name,StringComparer.Ordinal).ToArray();
        foreach(var run in Runs)foreach(var id in run.Ids){
            if(Data.Pins.TryGetValue(id,out var pin)){
                var point=At(id,pin.Name,pin.East,pin.North,run.World,run.Visitor?"Visitor site":"Survey");
                point.Note=run.Tip;
                Lookup[id]=point;
            }
        }
        var areas=Runs.Where(r=>r.Key.StartsWith("A",StringComparison.Ordinal)).SelectMany(Stops).ToArray();
        var taken=new HashSet<string>();
        foreach(var group in points.Where(p=>p.Aura&&p.World=="worldtree").GroupBy(p=>(p.X,p.Y))){
            var source=group.First();
            var site=areas.FirstOrDefault(p=>!taken.Contains(p.Id)&&p.Distance(source)<1);
            if(site==null){
                site=new Spot{X=source.X,Y=source.Y,World=source.World,Id="aura/"+source.Coords};
                Lookup[site.Id]=site;
            }
            taken.Add(site.Id);
            var nearby=Statues.Where(p=>p.World==site.World).MinBy(p=>p.Distance(site));
            site.Name=nearby==null?"World Tree aura area":"Aura area · "+RunGuide.Heading(nearby,site)+" of "+nearby.Name;
            site.Kind="Aura habitats";site.Radius=source.Radius;
            site.Note=$"This area lists {group.Select(p=>p.Pal).Distinct().Count()} possible species. Look for a level 80 Pal with a blue aura. The species and drops vary.";
            centers[group.Key]=site;
        }
        AuraSites=centers.Values.ToArray();
        // A map update can move a spawn pool. Never route to a stale survey.
        foreach(var missing in areas.Where(a=>!taken.Contains(a.Id)))Lookup.Remove(missing.Id);
    }
    internal Spot[] Stops(FarmRun run)=>run.Ids.Select(id=>Lookup.GetValueOrDefault(id))
        .Where(p=>p!=null&&p.World==run.World&&p.Kind!="Unverified position"&&Sky(p)==(run.Area=="Sunreach"))
        .ToArray();
}

// Manual choices are stored in the world's notes under the selected player or group.
internal sealed class TravelPrefs {
    public string Start{get;set;}="";
    public int Mode{get;set;}
    public HashSet<string> Included{get;set;}=new();
    public HashSet<string> Excluded{get;set;}=new();
    public string Coordinates{get;set;}="";
    internal bool Allows(Spot p,bool scanned,bool known)=>p.Kind=="Fast Travel"&&!Excluded.Contains(p.Id)
        &&(Included.Contains(p.Id)||Mode==2||Mode==0&&!scanned||Mode!=3&&known);
}
internal sealed class TravelAccess {
    internal readonly HashSet<string> Scanned;
    internal readonly Spot[] Available;
    internal readonly bool HasScan;
    internal TravelAccess(RunCatalog catalog,TravelPrefs profile,HashSet<string> flags,HashSet<string> records=null){
        Scanned=catalog.Statues.Where(p=>RunCatalog.Unlocked(p,flags)).Select(p=>p.Id).ToHashSet();
        HasScan=Scanned.Count>0||catalog.Statues.Any(p=>RunCatalog.Unlocked(p,records));
        Available=catalog.Statues.Where(p=>profile.Allows(p,HasScan,Scanned.Contains(p.Id))).ToArray();
    }
    internal Spot[] For(string world,bool sky)=>Available.Where(p=>p.World==world&&RunCatalog.Sky(p)==sky).ToArray();
}
