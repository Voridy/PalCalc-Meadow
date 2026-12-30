using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Threading;
using System.Text.Json;
namespace Meadow;

internal sealed record CraftLine(string Item,int Depth,long Needed,long Used,long Made,long Batches,Formula Method,bool Cycle);
internal sealed class OrderSheet {
    internal List<CraftLine> Steps=new();
    internal Dictionary<string,long> Missing=new(FieldData.CI),Spent=new(FieldData.CI),Extra=new(FieldData.CI);
    internal double Work;
    internal static OrderSheet Plan(FieldData db,string id,long quantity,Dictionary<string,long> stock,Dictionary<string,int> picks,bool deductProduct){
        if(quantity<1||quantity>1000000000)throw new ArgumentOutOfRangeException(nameof(quantity));
        var q=new OrderSheet();
        var inventory=new Dictionary<string,long>(stock,FieldData.CI);
        var trail=new HashSet<string>(FieldData.CI);
        long Take(Dictionary<string,long> pool,string key,long amount){
            long use=Math.Min(amount,pool.GetValueOrDefault(key));
            if(use>0)pool[key]-=use;
            return use;
        }
        void Visit(string key,long amount,int depth){
            if(depth>100||q.Steps.Count>=20000)throw new InvalidOperationException("This order is too large. Split it up or choose to buy one of the ingredients instead of crafting it.");
            checked{
                long need=amount-Take(q.Extra,key,amount);
                long used=depth>0||deductProduct?Take(inventory,key,need):0;
                if(used>0)q.Spent[key]=q.Spent.GetValueOrDefault(key)+used;
                need-=used;
                var methods=db.Methods.GetValueOrDefault(key)??[];
                int pick=picks.GetValueOrDefault(key);
                bool cycle=need>0&&trail.Contains(key);
                var formula=cycle||pick<0||pick>=methods.Length?null:methods[pick];
                if(formula==null||need==0){
                    if(need>0)q.Missing[key]=q.Missing.GetValueOrDefault(key)+need;
                    q.Steps.Add(new(key,depth,amount,used,0,0,formula,cycle));
                    return;
                }
                long batches=(need+formula.Qty-1)/formula.Qty;
                long output=batches*formula.Qty;
                q.Steps.Add(new(key,depth,amount,used,output,batches,formula,false));
                q.Work+=batches*formula.Work;
                trail.Add(key);
                foreach(var c in formula.Cost)Visit(c.Key,c.Value*batches,depth+1);
                trail.Remove(key);
                // Surplus is available to siblings, never to a recipe's own inputs.
                if(output>need)q.Extra[key]=q.Extra.GetValueOrDefault(key)+output-need;
            }
        }
        Visit(id,quantity,0);return q;
    }
}
internal sealed record Flight(double Vertical=0,double Endurance=0,double Rest=0,double Day=0,double Night=0,double Elapsed=0,Dictionary<string,int> Schedule=null){
    internal (double distance,double seconds,double rest) Fly(Spot a,Spot b,double speed){
        var planar=a.Distance(b);
        double height=a.Z.HasValue&&b.Z.HasValue?Math.Abs(a.Z.Value-b.Z.Value)/100:0;
        double distance=Math.Sqrt(planar*planar+height*height);
        double air=Math.Max(distance/speed,Vertical>0?height/Vertical:0);
        double pauses=Endurance>0?Math.Max(0,Math.Ceiling(air/Endurance)-1)*Rest:0;
        return (distance,air+pauses,pauses);
    }
    public double Wait(string id,double time){
        if(Schedule==null||Day<=0||Night<=0)return 0;
        var t=(Elapsed+time)%(Day+Night);
        return Schedule.GetValueOrDefault(id) switch{1 when t>=Day=>Day+Night-t,2 when t<Day=>Day-t,_=>0};
    }
}
internal sealed record Leg(Spot From,Spot To,double Meters,double Seconds,int Yield,Spot Via=null,Spot Landing=null,double Wait=0,double Recharge=0);
internal sealed class Itinerary {
    internal List<Leg> Trips=new();
    internal LapGuide Guide;
    internal int Yield=>Trips.Sum(t=>t.Yield);
    internal double Time=>Trips.Sum(t=>t.Seconds);
    internal double Meters=>Trips.Sum(t=>t.Meters);
    internal bool Short;
    internal bool Exact;
    internal StartChoice[] Choices=[];
    internal static Itinerary Build(Spot start,IEnumerable<Spot> source,int target,int limit,double speed,double fight,double load,int yield,bool tokens,int sort,Spot[] travel,Spot finish,CancellationToken cancel,Flight flight=null)=>
        RunSearch.Plan(new([start],source.ToArray(),target,limit,speed,fight,load,yield,tokens,sort,travel,finish,flight??new()),cancel);
}
internal sealed class AtlasPrefs {
    public Dictionary<string,int> Windows{get;set;}=new();
    public Dictionary<string,HashSet<string>> Found{get;set;}=new();
    public List<Spot> Pins{get;set;}=new();
    public Dictionary<string,DateTime> Done{get;set;}=new();
    public Dictionary<string,long> Stock{get;set;}=new();
    public Dictionary<string,int> Recipes{get;set;}=new();
    public List<string> Saved{get;set;}=new();
    public List<string> Routes{get;set;}=new();
    public List<string> Sources{get;set;}=new();
    public HashSet<string> Locked{get;set;}=new();
    [System.Text.Json.Serialization.JsonExtensionData]
    public Dictionary<string,JsonElement> ExtraFields{get;set;}
    public string Region{get;set;}="palpagos";
    public string Craft{get;set;}="Cake";
    public string Order{get;set;}="100";
    public string Start{get;set;}="";
    public string Preset{get;set;}="Farming runs";
    public string Run{get;set;}="";
    public HashSet<string> FavoriteRuns{get;set;}=new();
    public HashSet<string> Merchants{get;set;}=new();
    public Dictionary<string,TravelPrefs> Travel{get;set;}=new();
    public string[] Options{get;set;}=[];
    internal readonly ProfileGuard Guard=new();
    public static AtlasPrefs Read(string path)=>ProfileGuard.Load<AtlasPrefs>(path,4000000,ProfileGuard.ParseNotes,p=>p.Guard);
    public void Store(string path)=>Guard.Store(path,JsonSerializer.Serialize(this),4000000);
}
