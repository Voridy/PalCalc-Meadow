using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Text.Json;
using System.Globalization;
using PalCalc.UI.ViewModel.Mapped;
using static Meadow.UI;
namespace Meadow;
internal partial class Planner {

    Itinerary itinerary;
    CancellationTokenSource navigating;
    ComboBox routePreset;
    TextBox cooldown,routeGoal;
    static readonly string[] presets={"Bounties","Mimog","World Tree chests","Glistening hunt","Resources","My pins","Custom",Guided};
    static readonly (string name,int price)[] rewards={
        ("Custom goal",0),("Advanced Technical Manual",5),("Pal Reverser",7),("Kinship Peach",15),
        ("Implant • Artisan",15),("Implant • Musclehead",15),("Implant • Burly Body",15),("Implant • Vanguard",15),("Implant • Stronghold Strategist",15),("Implant • Motivational Leader",15),("Implant • Wellness Watcher",15),
        ("Life Fruit",25),("Power Fruit",25),("Stout Fruit",25),("Ripe Starfruit",50)};
    Action<int,string,string> usePreset;
    void UseSource(string name,string world=null,string query=""){
        if(name=="Bounty Targets")name="Bounties";
        int i=Array.IndexOf(presets,name);
        if(i<0){prefsBook.Sources=[name];i=4;}
        SelectPage(Routes,false);usePreset?.Invoke(i,world,query);
    }
    void VisitSpot(Spot p){
        p=atlas.Routes.Site(p);
        if(p.Kind=="Pal Effigy"){SetCollected(p,!IsCollected(p));return;}
        int minutes=60;
        if(int.TryParse(cooldown?.Text,out int n))minutes=Math.Clamp(n,1,10080);
        if(prefsBook.Done.GetValueOrDefault(p.Id)>DateTime.UtcNow)prefsBook.Done.Remove(p.Id);
        else prefsBook.Done[p.Id]=DateTime.UtcNow.AddMinutes(minutes);
        Remember();
    }
    FrameworkElement RoutePage(){
        var left=Col(T("Routes",22,Ink,true).Sp(0,0,0,6));
        var right=new DockPanel();
        var message=right.Place(Note("",Mint),Dock.Top);
        var content=Col();var scroll=right.Add(Scroll(content));
        bool syncing=false;
        Action onChanged=null,redraw=null;
        Func<Task> calculate=null;
        FarmRun run=null;
        var filters=Col();var starts=Col();var chosen=Col();var setup=Col();
        var options=Col();var bountyControls=Col();
        int idx=Math.Max(0,Array.IndexOf(presets,prefsBook.Preset));
        bool Named()=>idx==7;
        bool Locations()=>idx is 1 or 2 or 3;
        bool Bounty()=>idx==0||run?.Bounty==true;
        string Opt(int i,string fallback)=>prefsBook.Options.ElementAtOrDefault(i)??fallback;
        var total=routeGoal=Edit(Named()?"25":Opt(0,"25"),7,"Target units");
        var hold=Edit(Opt(1,"0"),10,"Tokens held");
        var maxLevel=Edit(Opt(2,"80"),3,"Maximum level");
        var speed=Edit(Opt(3,"30"),6,"Travel speed");
        var action=Edit(Opt(4,"15"),6,"Stop seconds");
        var maxStops=Edit(Opt(5,"50"),3,"Maximum visits");
        var yield=Edit(Opt(6,"1"),5,"Yield per visit");
        var delay=Edit(Opt(7,"8"),4,"Loading seconds");
        cooldown=Edit(Opt(8,"60"),5,"Visit cooldown");
        var filter=routeQuery=Edit(Named()?"":Opt(9,""),80,"Filter by name or coordinates");
        var minutes=Edit(Opt(21,"0"),4,"How long you want to spend in minutes");
        bool fast=Opt(10,"1")=="1",exclude=Opt(11,"1")=="1",sky=false;
        var criteria=Pick(new[]{"Fastest to goal","Shortest flight without fast travel","Quickest next stop"},Math.Clamp(int.TryParse(Opt(14,"0"),out int sort)?sort:0,0,2));
        var finish=Pick(new[]{"Finish at last stop","Return to start","Loop to first check"},Opt(12,"0")=="1"?1:0);
        var reward=Pick(rewards.Select(x=>x.name),0,i=>{if(i!=0)total.Text=rewards[i].price.ToString();});
        var officer=Tick("Finish near the bounty officer",Opt(13,"0")=="1",_=>onChanged());
        var region=Pick(new[]{"Palpagos","World Tree","Sunreach"},0,i=>{
            if(syncing)return;
            ClearTrip();prefsBook.Region=i==1?"worldtree":"palpagos";sky=i==2;Remember();redraw();
        });
        var climb=Edit(Opt(15,"0"),5,"Optional vertical speed");
        var stamina=Edit(Opt(16,"0"),6,"Seconds of continuous flight");
        var refill=Edit(Opt(17,"0"),6,"Rest in seconds");
        var sun=Edit(Opt(18,"0"),6,"Day in real seconds");var moon=Edit(Opt(19,"0"),6,"Night in real seconds");
        var clock=Edit(Opt(20,"0"),7,"Seconds since dawn");
        var button=Btn("Build route",()=>_=calculate(),Mint,null,10,39);
        var idle=Note("Choose a run on the right. You can change where you start, which statues you’ve unlocked and how fast you travel.");
        routePreset=Pick(presets,idx,i=>{if(!syncing){RecordVisit();usePreset(i,null,"");}});
        left.Add(Form("Planner",routePreset));
        left.Add(Btn("Browse farming runs",()=>{RecordVisit();chooseRun("",false);},Card,Line,9,34).Sp(0,0,0,9));
        left.Add(chosen);left.Add(idle);left.Add(setup);
        var regionBox=setup.Add(Form("Region",region));
        setup.Add(starts);
        setup.Add(button.Sp(0,3,0,7));
        setup.Add(filters);
        bountyControls.Add(Form("Bounty reward",reward));
        bountyControls.Add(Cells(Form("Token goal",total),Form("Already held",hold)));
        bountyControls.Add(Cells(Form("Max level",maxLevel),Form("Stop limit",maxStops)));
        bountyControls.Add(Small("Use scanned tokens",()=>hold.Text=available.GetValueOrDefault("BountyProof_1").ToString()));
        bountyControls.Add(officer);
        setup.Add(bountyControls);
        // The custom count and limit fields are independent of a named tour.
        var amount=Edit(idx==3&&total.Text=="25"?atlas.Routes.AuraSites.Length.ToString():total.Text,7,"Target for custom route");var cap=Edit(maxStops.Text,3,"Maximum check count");
        var targetCaption=Label("Target units").Sp(1,4,0,6);
        var each=Form("How much you expect per stop",yield);
        var ordinary=setup.Add(Col(Cells(Col(targetCaption,amount),Form("Stop limit",cap)),each));
        var fixedLimit=Edit("8",2,"Maximum stops on this run");
        var guidedLimit=setup.Add(Form("Stop limit",fixedLimit));
        setup.Add(Form("Optimize for",criteria));setup.Add(Form("Finish",finish));
        setup.Add(Cells(Form("Travel m/s",speed),Form("Stop time (s)",action)));
        var useTravel=setup.Add(Tick("Use fast travel between stops",fast,b=>{fast=b;onChanged();}));
        setup.Add(Cells(Form("Load time (s)",delay),Form("Minutes · 0 off",minutes)));
        options.Add(Cells(Form("Climb m/s",climb),Form("Flight limit (s)",stamina)));
        options.Add(Cells(Form("Refill (s)",refill),Form("Since dawn (s)",clock)));
        options.Add(Cells(Form("Day (s)",sun),Form("Night (s)",moon)));
        options.Add(Note("Meadow assumes you start each stop with full stamina. Enter 0 to turn off a limit. For day or night stops, enter both day and night lengths in seconds."));
        setup.Add(Advanced99(Routes,options,"Altitude, stamina and time"));
        var skipVisits=setup.Add(Tick("Skip recent visits",exclude,b=>{exclude=b;onChanged();}));
        setup.Add(Form("Minutes before revisiting a stop",cooldown));
        var oreHint=setup.Add(Small("Use 30 minutes for ore",()=>cooldown.Text="30")
            .Tip("A starting estimate for normal settings. This applies to new reminders only."));
        setup.Add(Note("This only controls when Meadow suggests the stop again. Respawn times vary by world and activity."));
        var filterBox=setup.Add(Form("Filter by name or X, Y",filter));
        setup.Add(Small("Clear visit reminders",()=>{prefsBook.Done.Clear();Remember();onChanged();}));
        var collectionHelp=setup.Add(Note("Collected effigies stay checked for this player selection. Turn off Skip recent visits to restore a marker."));
        var browser=BrowseRuns(r=>{RecordVisit();chooseRun(r.Key,true);},out var refreshBrowser);
        // Each view fills the same space. Collapse the inactive child before layout.
        var workspace=new Grid();right.Children.Remove(scroll);
        workspace.Add(scroll);workspace.Add(browser);right.Add(workspace);
        string currentSelection=deskFile;
        Spot[] plannedStatues=null;
        onChanged=Changed;redraw=Draw;calculate=Build;

        foreach(var edit in new[]{total,hold,maxLevel,speed,action,maxStops,yield,delay,filter,minutes,climb,stamina,refill,sun,moon,clock,amount,cap,fixedLimit})
            edit.TextChanged+=(s,e)=>Changed();
        criteria.SelectionChanged+=(s,e)=>Changed();finish.SelectionChanged+=(s,e)=>Changed();
        void Changed(){
            if(syncing)return;
            ClearTrip();message.Text="Your settings changed. Select Build route to update the trip.";Report();
        }
        chooseRun=(code,build)=>{
            var choice=RunCatalog.Get(code);
            if(choice!=null&&build){PlayerJournal.Touch(journal.RecentRuns,choice.Key,8);SaveJournal();}
            ClearTrip();syncing=true;

            idx=7;routePreset.SelectedIndex=idx;run=choice;
            prefsBook.Preset=Guided;prefsBook.Run=choice?.Key??"";
            if(choice!=null){
                prefsBook.Region=choice.World;sky=choice.Area=="Sunreach";
                var set=atlas.Routes.Stops(choice);
                fixedLimit.Text=choice.Key=="T7"?"1":choice.Ids.Length.ToString();
                if(choice.Bounty){
                    reward.SelectedIndex=0;total.Text=set.Sum(p=>p.Tokens).ToString();hold.Text="0";
                    maxStops.Text=choice.Ids.Length.ToString();officer.IsChecked=choice.Key=="B13";
                }
                finish.SelectedIndex=choice.Shuttle?2:0;
            }
            syncing=false;message.Text="";Remember();Draw();scroll.ScrollToTop();
            if(build&&choice!=null)_=Build();
        };
        usePreset=(i,world,raw)=>{
            if(i==7){chooseRun("",false);return;}
            ClearTrip();syncing=true;
            if(Named()){
                maxStops.Text=cap.Text;total.Text=amount.Text;hold.Text="0";reward.SelectedIndex=0;
                officer.IsChecked=false;finish.SelectedIndex=0;
            }
            idx=i;routePreset.SelectedIndex=i;run=null;
            prefsBook.Preset=presets[i];prefsBook.Run="";
            prefsBook.Region=world??(i is 2 or 3?"worldtree":i is 5 or 6?prefsBook.Region:"palpagos");
            sky=false;filter.Text=raw;
            if(i==3)amount.Text=atlas.Routes.AuraSites.Length.ToString();
            else if(i==2)amount.Text=atlas.Chests.Count(p=>p.World=="worldtree").ToString();
            if(i==4&&prefsBook.Sources.Count==0)prefsBook.Sources.Add("Ore");
            routeGoal=i==0?total:amount;
            syncing=false;message.Text="";Remember();Draw();scroll.ScrollToTop();
        };
        void StartOptions(){
            starts.Children.Clear();
            var profile=RouteAccess;
            var access=AllowedTravel();
            var enabled=access.For(prefsBook.Region,sky);
            if(itinerary!=null&&plannedStatues!=null&&!enabled.SequenceEqual(plannedStatues)){
                ClearTrip();message.Text="Your statue list changed. Select Build route to use the new list.";
            }
            var anchors=prefsBook.Pins.Concat(storeData?.Centers??[]).Where(p=>p.World==prefsBook.Region&&RunCatalog.Sky(p)==sky)
                .OrderBy(p=>p.Kind).ThenBy(p=>p.Name).Concat(enabled).ToList();
            var linked=atlas.Routes.Lookup.GetValueOrDefault(profile.Start??"");
            if(linked==null&&routeStart?.Id==profile.Start&&routeStart?.Kind=="Base storage")
                linked=storeData?.Bins.Select(b=>b.Pin).FirstOrDefault(p=>p?.Id==profile.Start);
            if(linked!=null&&linked.World==prefsBook.Region&&RunCatalog.Sky(linked)==sky&&
                linked.Kind is not ("Fast Travel" or "Respawn" or "Dimension warp" or "Unverified position" or "Unverified travel")&&
                !anchors.Contains(linked))anchors.Insert(0,linked);
            var selected=anchors.FirstOrDefault(p=>p.Id==profile.Start);
            routeStart=selected;
            bool coordinates=profile.Start=="coords";
            int selectedIndex=coordinates?1:selected==null?0:anchors.IndexOf(selected)+2;
            starts.Add(Form("Start",Pick(new[]{"Auto · Best available statue","Enter my coordinates"}.Concat(anchors.Select(p=>p.Name+"    "+p.Coords)),selectedIndex,i=>{
                if(i==1){ClearTrip();profile.Start="coords";Remember();}
                else PinStart(i==0?null:anchors[i-2]);
                Draw();
            })));
            if(coordinates){
                var input=Edit(profile.Coordinates??"",20,"Current coordinates, X, Y");
                input.TextChanged+=(s,e)=>{profile.Coordinates=input.Text;Changed();};
                starts.Add(Form("Current X, Y",input));
            }
            if(selected==null&&!coordinates&&!string.IsNullOrEmpty(profile.Start))
                starts.Add(Note("Your saved starting point isn’t available here. Meadow will pick one for this run.",Gold));
            var source=profile.Mode switch{
                1=>"Scan + additions",2=>"Assumes unlocked",3=>"Manual selection",
                _ when access.HasScan=>"From your save and manual changes",
                _ when scanning!=null=>"Checking your save. Assuming statues are unlocked for now.",
                _=>"Couldn’t verify unlocks. Assuming all checked statues are available."};
            starts.Add(Note($"{enabled.Length} statues   ·   "+source,enabled.Length==0?Gold:Dim));
            starts.Add(Small("Manage unlocked statues",()=>{ManageStatues(prefsBook.Region,sky);Draw();}));
        }
        void Draw(){
            if(currentSelection!=deskFile){ClearTrip();currentSelection=deskFile;routeStart=null;}
            syncing=true;
            if(run!=null){prefsBook.Region=run.World;sky=run.Area=="Sunreach";}
            if(idx is 2 or 3)prefsBook.Region="worldtree";
            if(prefsBook.Region=="worldtree")sky=false;
            region.SelectedIndex=sky?2:prefsBook.Region=="worldtree"?1:0;
            syncing=false;
            bool browsing=Named()&&run==null;
            browser.Visibility=idle.Visibility=browsing?Visibility.Visible:Visibility.Collapsed;
            setup.Visibility=scroll.Visibility=browsing?Visibility.Collapsed:Visibility.Visible;
            chosen.Children.Clear();filters.Children.Clear();
            if(browsing){message.Text="";refreshBrowser();return;}
            if(run!=null)chosen.Add(T(run.Title,16,Mint,true,true).Sp(0,0,0,8));
            if(run!=null&&journal.Projects.TryGetValue(sessionSpace,out var current)&&!current.Runs.Contains(run.Key))
                chosen.Add(Small("Link run to workspace",()=>{
                    current.Runs=current.Runs.Append(run.Key).Distinct().TakeLast(24).ToArray();SaveJournal();Draw();
                }));
            regionBox.Visibility=Named()||idx is 2 or 3?Visibility.Collapsed:Visibility.Visible;
            filterBox.Visibility=Named()?Visibility.Collapsed:Visibility.Visible;
            useTravel.Visibility=run?.Shuttle==true?Visibility.Collapsed:Visibility.Visible;
            oreHint.Visibility=run?.Loot=="Ore"||idx==4?Visibility.Visible:Visibility.Collapsed;
            bountyControls.Visibility=Bounty()?Visibility.Visible:Visibility.Collapsed;
            each.Visibility=Locations()?Visibility.Collapsed:Visibility.Visible;
            targetCaption.Text=Locations()?"Places to check":"Target units";
            collectionHelp.Visibility=run?.Effigies==true?Visibility.Visible:Visibility.Collapsed;
            ordinary.Visibility=!Bounty()&&!Named()?Visibility.Visible:Visibility.Collapsed;
            guidedLimit.Visibility=!Bounty()&&Named()?Visibility.Visible:Visibility.Collapsed;
            StartOptions();
            if(idx==3)filters.Add(Note($"{atlas.Routes.AuraSites.Length} shared World Tree aura areas. Each stop counts once, regardless of what spawns.",Gold));
            if(idx is 4 or 6){
                var names=idx==4?new[]{"Ore","Coal","Sulfur","Pure Quartz","Crude Oil","Paldium","Mushrooms","Red Berries","Chest","Skill Fruit","Mining survey","Nightstar Sand survey"}:
                    atlas.Points.Select(p=>p.Kind).Where(k=>k is not ("Unverified position" or "Unverified travel" or "Bounty vicinity")).Append("My pins").Append("Mimog").Append("Aura habitats").Distinct().Order().ToArray();
                var checks=new WrapPanel();
                foreach(var k in names){
                    var c=Tick(k,prefsBook.Sources.Contains(k),on=>{prefsBook.Sources.Remove(k);if(on)prefsBook.Sources.Add(k);Remember();Changed();});
                    c.Width=132;checks.Add(c);
                }
                filters.Add(Form("Include any of these",checks));
            }
            Report();
        }
        void Report(){
            content.Children.Clear();
            if(Named()&&run==null)return;
            var r=itinerary;
            if(r!=null)r.Guide??=new LapGuide(r,run,idx,run?.Title??presets[idx],Bounty()&&officer.IsChecked==true);
            content.Add(GuideIntro(run,idx,r,Report));
            if(r==null||r.Trips.Count==0){
                if(r!=null)content.Add(Note("No stops fit this route. Try a different region, raise the limits or include recently visited spots.",Gold));
                if(run!=null){
                    content.Add(Heading("Places to check"));
                    content.Add(Note("Build the route to put these stops in travel order."));
                    if(r!=null)Alternative(content,run,idx);
                    foreach(var p in atlas.Routes.Stops(run)){
                        var point=content.Add(new DockPanel());
                        point.Place(Small("Map",()=>Locate(p)),Dock.Right);
                        if(RecentStop(p))point.Place(Small(VisitLabel(p),()=>{VisitSpot(p);Report();}),Dock.Right);
                        point.Add(Note(RunGuide.Label(p)+"   ·   "+p.Coords+(p.Tokens>0?$"   ·   {p.Tokens} tokens":""),Ink).Tip(RunGuide.At(run,p)));
                    }
                }else{
                    content.Add(Note("Choose Build route to see numbered stops from your best available start. You can also start from a base, saved pin or coordinates."));
                    if(r!=null)Alternative(content,run,idx);
                    foreach(var s in prefsBook.Routes.TakeLast(5).Reverse())content.Add(Block(Note(s,Ink)));
                }
                return;
            }
            var origin=r.Trips[0].From;
            string units=Bounty()?"tokens":Named()||Locations()?"locations":"estimated units";
            var lap=r.Guide;
            string title=lap.Name;
            string TripText(Leg l,StepText step)=>$"{step.Name}  ({l.To.Coords}){(WindowAt(l.To)==2?"  ·  night":WindowAt(l.To)==1?"  ·  day":"")}   ·   {l.Meters:N0} m   ·   {TimeText(l.Seconds)}"+(l.Recharge>0?$"   ·   refill {TimeText(l.Recharge)}":"");
            string Directions()=>$"{title}\n{lap.Text.Goal}\n{lap.Text.Prep}\n{lap.Text.Method}\nStart at {origin.Name} ({origin.Coords})   ·   {TimeText(r.Time)}   ·   {r.Yield:N0} {units}\n\n"+
                string.Join("\n\n",r.Trips.Select((l,i)=>{
                    var step=lap.Steps[i];
                    return $"{i+1}. {TripText(l,step)}\n{step.Move} {step.Detail}\n{step.Action}";
                }))+"\n\n"+lap.Text.Again;
            var tools=Buttons(Small("View on map",ViewRoute,true),Coords99(origin),Small("Copy directions",()=>Clipboard.SetText(Directions())),
                Small("Save directions",()=>{prefsBook.Routes=prefsBook.Routes.TakeLast(4).Append(Directions()).ToList();Remember();message.Text="Saved to recent routes on this PC.";}),Small("Clear",()=>{ClearTrip();message.Text="";Report();}));
            var stats=Col(T("Start at "+origin.Name+"    "+origin.Coords,16,Mint,true,true).Sp(0,7,0,4),
                Note($"{TimeText(r.Time)}   ·   {r.Meters:N0} m   ·   {r.Yield:N0} {units}   ·   {r.Trips.Count(t=>t.Via!=null)} jumps",Ink),tools);
            if(r.Short)stats.Add(Note("This route falls short of your goal. Try allowing more stops or giving yourself more time.",Gold));
            if(r.Choices.Length>1){
                var alt=Col(Note("Pick another starting point to see how the route changes. Meadow will keep that start until you change it."));
                foreach(var other in r.Choices.Skip(1)){
                    var a=alt.Add(new DockPanel());
                    a.Place(Small("Start here",()=>{PinStart(other.Point);Draw();_=Build();}),Dock.Right);
                    a.Add(Note($"{other.Point.Name}   ·   {TimeText(other.Time)}   ·   {other.Meters:N0} m   ·   {other.Units} {units}",Ink));
                }
                stats.Add(ExpandArea("Other starts",alt));
            }
            var rows=new List<FrameworkElement>();
            void Reveal(int at){if(at>=0&&at<rows.Count)rows[at].BringIntoView();}
            var notes=Col();
            int flat=r.Trips.Count(l=>!l.To.Z.HasValue||!l.From.Z.HasValue||l.Via!=null&&(!l.Via.Z.HasValue||!l.Landing.Z.HasValue));
            notes.Add(Note((r.Exact?"Meadow compared the stop orders. ":"Meadow used an estimated stop order for this large route. ")+
                $"Travel times assume direct movement and the stop time you set. {flat} legs lack height data. Terrain, access and respawns may add time. Waiting {TimeText(r.Trips.Sum(l=>l.Wait))}   ·   Stamina recovery {TimeText(r.Trips.Sum(l=>l.Recharge))}."));
            if(r.Time>0&&Bounty())notes.Add(Note($"About {r.Yield*3600/r.Time:N0} tokens per hour at this pace, before respawn delays."));
            stats.Add(ExpandArea("How Meadow estimates travel time",notes));
            content.Add(Block(stats));
            content.Add(RunProgress(r,Report,Reveal));
            int sum=0;
            for(int n=0;n<r.Trips.Count;n++){
                int j=n;
                var l=r.Trips[j];var step=lap.Steps[j];sum+=l.Yield;
                bool done=lap.Checked.Contains(j+1),next=lap.Next==j;
                var heading=new DockPanel();
                var number=Small((done?"✓  ":"")+step.Number.ToString(),()=>{ToggleStep(r,j);Report();},next).Tip(step.Hover);
                heading.Place(number,Dock.Left);
                heading.Place(Small("Map",()=>{NavigateMap(l.To.World,"Current route",l.To,stepIndex:j);}).Tip(step.Hover),Dock.Right);
                heading.Add(T(TripText(l,step),15,done?Dim:next?Mint:Ink,true,true).Tip(step.Hover));
                var stop=Col(heading,Note(step.Action,done?Dim:Ink,14));
                if(!quickGuide||l.Via!=null||l.Yield==0)stop.Add(Note(step.Move+" "+step.Detail));
                if(Bounty()&&l.Yield>0)stop.Add(Note($"+{l.Yield} tokens   ·   {sum} planned so far",Mint));
                var actions=stop.Add(Buttons(Small(done?"Undo step":"Done",()=>{ToggleStep(r,j);Report();}),Coords99(l.To)));
                if(l.Yield>0){
                    if(l.To.Kind!="Pal Effigy")actions.Add(Small(VisitLabel(l.To),()=>{VisitSpot(l.To);Report();}));
                    else if(IsCollected(l.To)&&!done)actions.Add(Small("Undo collection",()=>{VisitSpot(l.To);Report();}));
                    actions.Add(Small("Replan from here",()=>{
                        if(!RecentStop(l.To))VisitSpot(l.To);
                        exclude=true;skipVisits.IsChecked=true;
                        PinStart(l.To);Draw();_=Build();
                    }).Tip("Mark visited and plan a fresh route from this point. Update held tokens separately."));
                }
                var row=Box(stop,Side,11,14,next?Mint:Line).Sp(0,0,0,10);
                rows.Add(row);content.Add(row);
            }
            content.Add(Heading("After the last stop"));
            content.Add(Note(lap.Text.Again,Ink));
            Alternative(content,run,idx);
        }
        async Task Build(){
            if(navigating!=null&&!navigating.IsCancellationRequested){navigating.Cancel();return;}
            CancellationTokenSource job=null;
            int Number(TextBox b,int min,int max,string label)=>int.TryParse(b.Text,NumberStyles.None,CultureInfo.InvariantCulture,out var value)&&value>=min&&value<=max?value:throw new ArgumentException($"{label} must be {min}–{max}.");
            try{
                itinerary?.Guide?.Watch.Stop();itinerary=null;
                bool bounty=Bounty();
                var profile=RouteAccess;
                string world=prefsBook.Region;
                var statues=AllowedTravel().For(world,sky);
                Spot start=routeStart;
                if(profile.Start=="coords"){
                    var coords=Spot.ParseCoords(profile.Coordinates??"");
                    if(coords is not {} xy||Math.Abs((long)xy.East)>4000||Math.Abs((long)xy.North)>4000)throw new ArgumentException("Enter two whole numbers separated by a comma, like -1828, 1588. Use a minus sign for negative values.");
                    start=RunCatalog.At("current-position","My position",xy.East,xy.North,world,"Coordinate");
                    if(RunCatalog.Sky(start)!=sky)throw new ArgumentException("Check that the coordinates are in the selected region.");
                }
                if(start!=null&&start.Kind=="Fast Travel"&&!statues.Contains(start))throw new ArgumentException("That starting point isn’t available. Pick another statue or choose Auto.");
                if(start==null&&statues.Length==0)throw new ArgumentException("No statues are available here. Mark a statue as unlocked or start from a base, a pin or your coordinates.");
                int limit=Number(bounty?maxStops:Named()?fixedLimit:cap,1,200,"Stop limit");
                int goal=bounty?Number(total,1,9999999,"Token goal")-Number(hold,0,int.MaxValue,"Held"):Named()?run.Ids.Length:Number(amount,1,9999999,"Goal");
                if(goal<=0){Report();message.Text="You already have enough tokens.";return;}
                var rate=Number(speed,1,5000,"Speed");var seconds=Number(action,0,86400,"Stop time");
                var loading=Number(delay,0,3600,"Load time");var units=bounty||Named()||Locations()?1:Number(yield,1,99999,"Yield");
                var level=bounty?Number(maxLevel,1,999,"Level"):999;
                int budget=Number(minutes,0,9999,"Session minutes")*60;
                Number(cooldown,1,10080,"Cooldown");
                var mode=criteria.SelectedIndex;
                var flight=new Flight(Number(climb,0,9999,"Climb"),Number(stamina,0,99999,"Flight limit"),Number(refill,0,99999,"Recharge"),
                    Number(sun,0,999999,"Day"),Number(moon,0,999999,"Night"),Number(clock,0,9999999,"Since dawn"),new(prefsBook.Windows));
                if((flight.Day==0)!=(flight.Night==0))throw new ArgumentException("Enter both day and night lengths, or set both to 0.");
                var sources=prefsBook.Sources.ToHashSet();
                string raw=Named()?"":filter.Text.Trim(),query=Fold(raw);
                var pair=Spot.ParseCoords(raw);
                string loot=raw.StartsWith("loot=",StringComparison.Ordinal)?raw[5..]:null;
                string table=raw.StartsWith("pool=",StringComparison.Ordinal)?raw[5..]:null;
                bool Match(Spot p){
                    if(table!=null)return p.Tables.Contains(table);
                    if(loot!=null)return prefsBook.Found.TryGetValue(p.Id,out var drops)&&drops.Contains(loot);
                    return query.Length==0||p.Matches(query,pair)||pair==null&&prefsBook.Found.Count>0&&FoundAt(p,query);
                }
                bool Include(Spot p)=>idx switch{
                    0=>p.Tokens>0,1=>p.Kind=="Habitats"&&p.Name=="Mimog",3=>p.Aura,
                    2=>p.World=="worldtree"&&p.Kind=="Chest",5=>p.Kind=="My pins",
                    4=>sources.Contains(p.Kind)&&p.Kind is "Ore" or "Coal" or "Paldium" or "Pure Quartz" or "Crude Oil" or "Sulfur" or "Mushrooms" or "Red Berries" or "Mining survey" or "Nightstar Sand survey" or "Chest" or "Skill Fruit",
                    _=>sources.Contains(p.Kind)||(p.Aura&&sources.Contains("Aura habitats"))||(p.Name=="Mimog"&&sources.Contains("Mimog"))};
                var candidates=run==null?AllSpots().Where(p=>p.World==world&&RunCatalog.Sky(p)==sky&&Include(p)&&Match(p)):atlas.Routes.Stops(run);
                var pool=atlas.Routes.GroupStops(candidates.Where(p=>p.Kind is not ("Unverified position" or "Unverified travel" or "Bounty vicinity")&&
                    (p.Kind!="Fast Travel"||statues.Contains(p))&&(!bounty||p.Level<=level)))
                    .Where(p=>!exclude||!RecentStop(p)).ToArray();
                if(!bounty&&Named()&&pool.Length>0)goal=Math.Min(limit,pool.Length);
                if(flight.Day>0)foreach(var p in pool)if(p.Window is 1 or 2)flight.Schedule.TryAdd(p.Id,p.Window);
                var end=bounty&&officer.IsChecked==true?atlas.Routes.Statues.FirstOrDefault(p=>p.World==world&&p.Name=="Small Settlement"):null;
                if(bounty&&officer.IsChecked==true&&(end==null||sky))throw new ArgumentException("Choose Palpagos to finish near the bounty officer.");
                var request=new RunRequest(start==null?statues:[start],pool,goal,limit,rate,seconds,loading,units,bounty,mode,fast&&run?.Shuttle!=true?statues:[],end,flight,
                    end==null&&finish.SelectedIndex==1,end==null&&finish.SelectedIndex==2,budget);
                prefsBook.Options=[Named()?amount.Text:bounty?total.Text:amount.Text,hold.Text,maxLevel.Text,speed.Text,action.Text,Named()?cap.Text:bounty?maxStops.Text:cap.Text,yield.Text,delay.Text,cooldown.Text,filter.Text,fast?"1":"0",exclude?"1":"0",finish.SelectedIndex==1?"1":"0",officer.IsChecked==true?"1":"0",mode.ToString(),climb.Text,stamina.Text,refill.Text,sun.Text,moon.Text,clock.Text,minutes.Text];
                Remember();job=navigating=new();var cancel=job.Token;
                button.Content=T("Cancel",14,OnFill,true);message.Text="Comparing starting points and routes…";
                Report();
                var result=await Task.Run(()=>RunSearch.Plan(request,cancel),cancel);
                cancel.ThrowIfCancellationRequested();
                if(!statues.SequenceEqual(AllowedTravel().For(world,sky))){
                    message.Text="Your statue list changed. Select Build route to use the new list.";Report();return;
                }
                plannedStatues=statues;
                result.Guide=new(result,run,idx,run?.Title??presets[idx],end!=null);
                for(int i=0;i<result.Trips.Count;i++)
                    if(result.Trips[i].Yield>0&&IsCollected(result.Trips[i].To))result.Guide.Checked.Add(i+1);
                itinerary=result;message.Text=start==null?$"Auto   /   {statues.Length} eligible statues":"Manual start   /   "+start.Name;
                if(end!=null)message.Text+="   ·   Ends near the officer";
                Report();scroll.ScrollToTop();
            }catch(OperationCanceledException){if(job==navigating&&message.Text.StartsWith("Comparing"))message.Text="Route planning canceled.";}
            catch(Exception ex){if(job==null||job==navigating){message.Text=ex.Message;Report();}}
            finally{
                if(job==navigating){navigating=null;button.Content=T("Build route",14,OnFill,true);}
                job?.Dispose();
            }
        }
        FrameworkElement[] inputs=[reward,total,hold,maxLevel,speed,action,maxStops,yield,delay,filter,minutes,climb,stamina,refill,
            sun,moon,clock,amount,cap,fixedLimit,criteria,finish,officer,useTravel,skipVisits,cooldown];
        collectRoute=()=>[..ReadFields(inputs),RouteAccess.Start??"",RouteAccess.Coordinates??"",sky?"1":"0",..prefsBook.Sources];
        loadRoute=values=>{
            int n=inputs.Length;
            if(values==null||values.Length<n+3)return;
            ClearTrip();syncing=true;
            try{
                ApplyFields(inputs,values[..n]);RouteAccess.Start=values[n]??"";RouteAccess.Coordinates=values[n+1]??"";
                sky=values[n+2]=="1";prefsBook.Sources.Clear();
                foreach(string kind in values.Skip(n+3).Where(t=>!string.IsNullOrEmpty(t)).Take(200))prefsBook.Sources.Add(kind);
            }finally{syncing=false;}
            Remember();Draw();
        };
        capturePage[Routes]=()=>{
            int tab=idx;string code=run?.Key??"",world=prefsBook.Region;
            var values=collectRoute();var trip=itinerary;var statues=plannedStatues;
            return ()=>{
                if(tab==7)chooseRun(code,false);else usePreset(tab,world,"");
                loadRoute(values);itinerary=trip;plannedStatues=statues;paint[Routes]();
            };
        };
        paint[Routes]=Draw;
        if(Named()&&!string.IsNullOrEmpty(prefsBook.Run))chooseRun(prefsBook.Run,false);
        else if(!Named())routeGoal=idx==0?total:amount;
        return WorkPanel(left,right,344);
    }
}
