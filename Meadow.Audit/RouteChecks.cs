using System.Text.Json;

namespace Meadow;
internal partial class Planner {
    void CheckRuns(){
        var catalog=atlas.Routes;
        var all=catalog.Statues;
        Expect(all.Length==151&&all.Select(x=>x.Name).Distinct().Count()==151,"distinct statue names");
        Expect(all.All(p=>!p.Name.Contains("Great Eagle Statue")),"statue labels");
        Expect(atlas.Points.Count(p=>p.Kind=="Nightstar Sand survey")==271&&!atlas.Points.Any(p=>p.Kind=="Soralite"),"NightStone identity");
        Expect(atlas.Points.Count(p=>p.Kind=="Unverified position")==445,"raw origin anomaly");
        Expect(atlas.Points.Count(p=>p.Kind=="Mining survey")==61,"group placements");
        Expect(atlas.Points.Count(p=>p.Kind=="Bounty vicinity")==3,"merchant overlap");
        var entry=all.Single(p=>p.Name=="Boreal Summit");
        var manual=new TravelPrefs();
        var access=new TravelAccess(catalog,manual,null);
        Expect(access.Available.Length==151,"assumed access when offline");
        var scan=new SaveStock.PlayerBags();
        const string path=".SaveData.RecordData.FastTravelPointUnlockFlag";
        scan.VisitString(path+".Key","WorldTree_I");scan.VisitBool(path+".Value",false);
        var emptyScan=new TravelAccess(catalog,manual,scan.Travel,scan.TravelRecords);
        Expect(emptyScan.HasScan&&emptyScan.Available.Length==0,"recognized locked flags do not assume open");
        scan.VisitString(path+".Key","FTPoint78");scan.VisitBool(path+".Value",true);
        scan.VisitString(path+".Key","WorldTree_I");scan.VisitString(path+".Key","None");scan.VisitBool(path+".Value",true);
        Expect(scan.Travel.SetEquals(["FTPoint78"])&&scan.TravelRecords.Count==2,"separate locked and unlocked records");
        var keys=new HashSet<string>(FieldData.CI){"WorldTree_I","FTPoint78"};
        access=new(catalog,manual,keys);
        Expect(access.Available.Length==2&&access.For("worldtree",false).Single()==entry,"save FT keys");
        manual.Excluded.Add(entry.Id);manual.Included.Add(entry.Id);
        access=new(catalog,manual,keys);
        Expect(!access.For("worldtree",false).Any(),"locked even when scanned");
        manual.Mode=1;
        Expect(!new TravelAccess(catalog,manual,null).Available.Any(),"strict mode without evidence");
        manual.Mode=3;manual.Excluded.Clear();
        Expect(new TravelAccess(catalog,manual,keys).Available.Single()==entry,"hand picked statues");
        var migrated=ProfileGuard.ParseNotes(System.Text.Encoding.UTF8.GetBytes("{\"Preset\":\"Custom\",\"Start\":\"X\",\"Locked\":[\"Y\"]}")).Item1;
        Expect(migrated.Preset=="Custom"&&migrated.Start=="X"&&migrated.Locked.Contains("Y")&&migrated.Travel.Count==0,"legacy notes");
        var runs=RunCatalog.Runs;
        Expect(runs.All(r=>!string.IsNullOrWhiteSpace(r.Tip))&&runs.Select(r=>r.Tip.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count()==runs.Length,"each farming run has its own tip");
        Expect(runs.Length==130&&runs.Select(r=>r.Key).Distinct().Count()==runs.Length,"named catalog");
        var changes=RunCatalog.Changes;
        Expect(changes.Count==9&&changes.Values.Count(v=>v=="")==3&&changes.Keys.All(k=>!runs.Any(r=>r.Key==k))&&
            changes.All(kv=>kv.Value==""?RunCatalog.Get(kv.Key)==null:RunCatalog.Get(kv.Key)?.Key==kv.Value),"all 139 route decisions");
        var previous=ProfileGuard.ParseNotes(System.Text.Encoding.UTF8.GetBytes("{\"Run\":\"V2\",\"FavoriteRuns\":[\"V1\",\"V3\",\"F3\"],\"Saved\":[\"Guide-run/Q-sulfur\"]}")).Item1;
        Expect(previous.Run=="V1"&&previous.FavoriteRuns.SetEquals(["V1"])&&previous.Saved.Contains("Guide-run/R17"),"merged favorites and article pins");
        var raw=atlas.Points.Where(p=>p.Aura).ToArray();
        var sites=catalog.GroupStops(raw).ToArray();
        var ids=sites.Select(p=>p.Id).ToHashSet();
        Expect(raw.Length==1512&&sites.Length==21&&ids.Count==21&&sites.All(p=>p.Kind=="Aura habitats"&&!p.Name.Contains("Anubis")&&string.IsNullOrEmpty(p.Pal)),
            "every aura area has one neutral marker");
        Expect(ids.SetEquals(runs.Where(r=>r.Key.StartsWith("A")).SelectMany(catalog.Stops).Select(p=>p.Id))&&
            raw.GroupBy(p=>catalog.Site(p).Id).All(g=>g.Select(p=>p.Pal).Distinct().Count()==72),"21 shared zones cover all encounter tables");
        var oldPins=raw.Where(p=>catalog.Site(p)==sites[0]).ToArray();
        var until=DateTime.UtcNow.AddHours(2);
        var timers=new Dictionary<string,DateTime>{{oldPins[0].Id,until},{oldPins[1].Id,until.AddHours(-1)}};
        catalog.ConvertTimers(timers);catalog.ConvertTimers(timers);
        Expect(timers.Count==1&&timers[sites[0].Id]==until,"aura visit keeps latest reminder");
        for(int i=0;i<7;i++){
            var text=RunGuide.Explain(null,i);
            Expect(text.Prep.Length>12&&text.Goal.Length>12&&text.Method.Length>25&&text.Again.Length>18&&text.Unit.Length>1,"planner help "+i);
        }
        var origin=RunCatalog.At("origin","Start",0,0,"palpagos");
        Expect(RunGuide.Heading(origin,RunCatalog.At("test","N",0,50,"palpagos"))=="north"&&
            RunGuide.Heading(origin,RunCatalog.At("test","W",-50,0,"palpagos"))=="west","map directions");
        int checks=0;
        RunRequest Case(FarmRun run){
            var list=catalog.Stops(run);
            Expect(list.Length==run.Ids.Length&&list.Length is >0 and <=9,"route points "+run.Key);
            var origins=all.Where(p=>RunCatalog.SameRegion(p,list[0])).ToArray();
            var count=run.Bounty?list.Sum(p=>p.Tokens):list.Length;
            return new(origins,list,count,50,35,0,8,1,run.Bounty,0,[],null,new());
        }
        foreach(var r in runs){
            var request=Case(r);
            var trip=RunSearch.Plan(request,default);
            var guide=trip.Guide=new LapGuide(trip,r,7,r.Title);
            Expect(guide.Text.Prep.Length>12&&guide.Text.Method.Length>25&&guide.Text.Again.Length>18&&guide.Text.Unit.Length>1&&
                RunCatalog.Get(r.Next) is {} alternative&&alternative!=r,"guide and alternative "+r.Key);
            Expect(guide.Steps.Length==trip.Trips.Count&&guide.Next==0,"step count "+r.Key);
            Expect(catalog.GroupStops(request.Stops).Count()==request.Stops.Length,"unique targets "+r.Key);
            guide.Reminders=true;
            for(int n=0;n<guide.Steps.Length;n++){
                var step=guide.Steps[n];var leg=trip.Trips[n];
                Expect(guide.Next==n&&step.Number==n+1&&step.Action.Length>=15&&step.Name.Length>1&&step.Move.Length>0&&
                    !step.Action.StartsWith("Look around the marker")&&step.Hover.Contains(step.Action)&&step.Hover.Contains(step.Move),
                    "specific instruction "+r.Key+" "+step.Number+" "+step.Name+" "+step.Action);
                if(leg.Yield>0){
                    Expect(step.Action.StartsWith(RunGuide.At(r,leg.To)),"directions follow actual order "+r.Key);
                    checks++;
                }
                guide.Toggle(n);
            }
            Expect(guide.Complete&&guide.Next==-1,"finished "+r.Key);
            guide.Toggle(0);Expect(!guide.Complete&&guide.Next==0,"undo "+r.Key);
            guide.Reset();Expect(guide.Checked.Count==0&&guide.Reminders&&guide.Next==0,"reset "+r.Key);
            Expect(trip.Exact&&!trip.Short&&trip.Yield==request.Goal,"complete "+r.Key);
            Expect(trip.Trips.Count(x=>x.Yield>0)==request.Stops.Length,"no double counting "+r.Key);
            Expect(trip.Trips.Zip(trip.Trips.Skip(1)).All(x=>x.First.To==x.Second.From),"continuous "+r.Key);
            Expect(Math.Abs(trip.Time-trip.Choices[0].Time)<1e-6&&Math.Abs(trip.Meters-trip.Choices[0].Meters)<1e-6,"cost replay "+r.Key);
        }
        RunRequest Example(string k)=>Case(runs.Single(r=>r.Key==k));
        var m1=Example("M1");var shuttle=RunSearch.Plan(m1 with{Repeat=true},default);
        Expect(shuttle.Trips[0].From==entry&&shuttle.Trips[^1].To==shuttle.Trips[0].To&&shuttle.Yield==2&&
            shuttle.Trips[^1].Yield==0&&shuttle.Meters is >710 and <730,"summit repeat");
        var lab=all.Single(x=>x.Name=="Abandoned Laboratory");
        var flipped=RunSearch.Plan(m1 with{Starts=[lab]},default);
        Expect(flipped.Trips[0].From==lab&&flipped.Trips[0].To!=shuttle.Trips[0].To,"manual start changes order");
        var first=new LapGuide(shuttle,RunCatalog.Get("M1"),7,"shuttle");
        var other=new LapGuide(flipped,RunCatalog.Get("M1"),7,"changed start");
        Expect(first.Steps[0].Name==other.Steps[1].Name&&first.Steps[2].Name.StartsWith("Return"),"instructions follow the chosen statue");
        var fullHunt=RunSearch.Plan(m1 with{Stops=sites,Goal=21},default);
        var hunt=new LapGuide(fullHunt,null,3,"relics");
        Expect(hunt.Steps.Length==21&&hunt.Steps.All(s=>s.Action==RunGuide.AuraAction&&!s.Hover.Contains("Anubis")),"Glistening hunt uses habitat names");
        var f=Example("B8");
        var nine=RunSearch.Plan(f with{Goal=9,ActionSeconds=15},default);
        Expect(nine.Trips[0].From.Name=="Scorched Hill"&&nine.Trips.Select(x=>x.To.Name).SequenceEqual(["Pinch","Ram"])&&nine.Yield==9,"Feybreak pair");
        // Independent brute force for all seven Feybreak bounties. Evaluate every
        // nonempty prefix once, then compare every possible token shortfall.
        foreach(bool back in new[]{false,true}){
            var start=all.Single(t=>t.Name=="Scorched Hill");
            var minimum=Enumerable.Repeat(double.PositiveInfinity,30).ToArray();
            void Enumerate(Spot here,int seen,int tokens,double elapsed){
                if(tokens>0){
                    var t=elapsed+(back?f.Flight.Fly(here,start,f.Speed).seconds:0);
                    for(int k=1;k<=tokens;k++)minimum[k]=Math.Min(minimum[k],t);
                }
                for(int i=0;i<f.Stops.Length;i++){
                    if((seen&(1<<i))!=0)continue;
                    var next=f.Stops[i];
                    var target=next.Id=="bounty_gnaw"?RunCatalog.Tunnel:next;
                    double arrive=elapsed+f.Flight.Fly(here,target,f.Speed).seconds+15;
                    double tunnel=target.Distance(next)/6;
                    int total=tokens+next.Tokens;
                    if(!back&&tunnel>0)
                        for(int k=1;k<=total;k++)minimum[k]=Math.Min(minimum[k],arrive+tunnel);
                    Enumerate(target,seen|(1<<i),total,arrive+2*tunnel);
                }
            }
            Enumerate(start,0,0,0);
            for(int k=1;k<minimum.Length;k++){
                var best=RunSearch.Plan(f with{Goal=k,ActionSeconds=15,Starts=[start],Return=back},default);
                Expect(best.Yield>=k&&Math.Abs(best.Time-minimum[k])<1e-6,"brute force Feybreak "+k+" return="+back);
            }
        }
        var allSeven=RunSearch.Plan(f,default);
        Expect(allSeven.Yield==29&&allSeven.Trips.Any(x=>x.To==RunCatalog.Tunnel),"tunnel entry");
        Expect(RunSearch.Plan(f with{Goal=30},default).Short,"unattainable bounty");
        var withTunnel=RunSearch.Plan(f with{Return=true},default);
        var cave=new LapGuide(withTunnel,RunCatalog.Get("B8"),7,"mine");
        Expect(cave.Steps.Count(s=>s.Name.StartsWith("Enter "))==1&&cave.Steps.Count(s=>s.Name.StartsWith("Exit "))==1&&
            cave.Steps.Count(s=>s.Name=="Gnaw")==1&&withTunnel.Yield==29,"separate entry, fight and exit");
        var officer=RunSearch.Plan(f with{Finish=all.Single(x=>x.Name=="Small Settlement")},default);
        Expect(new LapGuide(officer,null,0,"turn in",true).Steps[^1].Action.Contains("Officer")&&officer.Trips[^1].Yield==0,"officer receives no token credit");
        var quick=RunSearch.Plan(f with{Travel=f.Starts},default);
        Expect(new LapGuide(quick,null,0,"warp").Steps.Any(s=>s.Move.Contains("by statue")),"warp directions");
        Expect(quick.Time<allSeven.Time&&quick.Trips.Any(l=>l.Via!=null),"warp choice");
        var budget=RunSearch.Plan(f with{Budget=18,ActionSeconds=10},default);
        Expect(budget.Time<=18&&budget.Short&&budget.Yield==4,"time limit");
        Expect(RunSearch.Plan(f with{Budget=1,ActionSeconds=20},default).Trips.Count==0,"impossible time limit");
        var locked=RunSearch.Plan(f with{Starts=[f.Starts[0]],Travel=[f.Starts[0]]},default);
        Expect(locked.Trips.All(x=>x.Via==null)&&locked.Trips[0].From==f.Starts[0],"one unlocked");
        var g=new Spot{Id="manual",World="palpagos",Name="Manual point"};
        var t1=new Spot{Id="a",X=100};var t2=new Spot{Id="b",X=500};
        var choice=RunSearch.Plan(new([g],[t1,t2],2,2,1,0,0,1,false,0,[],null,new(Day:20,Night:20,Schedule:new(){{"a",2}})),default);
        Expect(choice.Trips[0].To==t2&&choice.Time==20,"clock-aware order");
        var big=atlas.Points.Where(p=>p.Kind=="Habitats"&&p.Name=="Mimog"&&p.World=="worldtree").ToArray();
        var custom=RunSearch.Plan(m1 with{Stops=big,Goal=20,Travel=m1.Starts},default);
        Expect(!custom.Exact&&!custom.Short&&custom.Yield==20&&custom.Trips.All(l=>l.To.World=="worldtree"),"large custom search");
        try{RunSearch.Plan(f,new CancellationToken(true));throw new Exception("cancellation");}catch(OperationCanceledException){}
        Expect(checks==635,"all planned farming locations checked");
        Say($"PASS | Walkthroughs for {runs.Length} guided runs, {checks} target stops, 7 planners, 21 aura areas, hover text, tracking and redirects.");
        Say($"PASS | {runs.Length} guided runs, {all.Length} statues, 58 brute-force comparisons, save keys, filters, timed routes, partial goals, override, shuttles, warps, tunnels and cancellation.");
    }
}
