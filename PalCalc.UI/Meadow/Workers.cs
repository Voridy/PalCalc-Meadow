using System;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using PalCalc.Model;
using static Meadow.UI;
namespace Meadow;
internal partial class Planner {

    string jobFocus="";
    void ShowWorker(FieldCard c){
        // Among equally strong roles choose the one with fewer eligible species.
        chosenJob=Enumerable.Range(0,12).OrderByDescending(j=>Base(c,j)).ThenBy(j=>atlas.Pals.Count(p=>Base(p,j)>0)).First();
        jobFocus=c.Id;paint.Remove(WorkerTab);SelectPage(WorkerTab);
    }
    static readonly string[] workScopes=["All species","My Pals as they are","My Pals after upgrades"];
    static readonly string[] facilities=["Automatic by role","Workshop","Weapon line","Ancient Workbench","Ancient Kitchen","Cold Food Box","Crop plantation","Material Synthesizer","No station specialty","Ancient Clinic","Ancient Furnace","Ancient Power Generator"];
    static readonly string[] drainModes=["% of max fullness per minute","Hunger points per minute","Hunger bars (legacy)"];
    static string FacilityNotes(int i)=>i switch{
        3=>"The Ancient Workbench needs Handiwork 6+ and Medicine 6+. To finish batches faster, improve the slower job first.",
        4=>"The Ancient Kitchen needs Kindling 6+ and Handiwork 6+. Watch both progress bars to see which job takes longer.",
        5=>"For the Cold Food Box, Meadow weighs Cooling level and time on duty. Keep your Pal assigned so the box stays cold.",
        9=>"The Ancient Clinic uses Medicine level and time on duty. Work Speed won’t change the ranking. You can include SAN loss in Partner settings.",
        10=>"The Ancient Furnace needs Kindling 6+ and Cooling 6+. For charcoal, use a Gigantic Furnace.",
        11=>"The Ancient Power Generator needs Electricity 6+. Keep a Pal with any Watering level nearby to cool it down.",
        _=>""};
    // WorkTrial looks up the original field names. Use the same display text for labels and errors.
    static string InputLabel(string name)=>name switch{
        "Empty m"=>"Empty trip (m)", "Loaded m"=>"Loaded trip (m)",
        "Handling sec"=>"Handling (s)", "Alpha Eidrolon saved m / leg"=>"Meters Alpha Eidrolon saves each way",
        "Growth share %"=>"Time spent growing (%)", "Capacity %/min"=>"Fullness %/min",
        "Points/min"=>"Hunger pts/min", "Night %"=>"Nighttime (%)", "Feed trip sec"=>"Food trip (s)",
        "Food/bar/h"=>"Points/bar/hour", "SAN/h"=>"SAN lost/hour", "Sec / 40 SAN"=>"Rest per 40 SAN (s)",
        "SAN relief %"=>"SAN loss cut (%)", "Soul cap %"=>"Soul bonus cap %",
        "Work % per Trust level"=>"Work speed per Trust level (%)", _=>name
    };
    FrameworkElement WorkerPage(){
        var s=desk.Work;
        var left=TitleBar("Work optimizer","Find the best Pal for a job or build a team for your whole base.");
        var main=Col();var scroll=Scroll(main);string query="";int page=0;
        var warning=Note("",Gold);var pending=Note("",Gold);
        var team=false;var seats=new TextBox[12];var keys=new List<(string Name,TextBox Box,double High,Action<double> Apply)>();
        var capacity=Edit(s.Limit.ToString(),2,"Total base slots");
        var help=Note("");var scope=Col();
        var cropPanel=Col();var routePanel=Col();var ranchPanel=Col();
        // Page changes and text filtering can reuse the same scored roster.
        int scoredJob=-1;
        WorkEngine engine=null;
        List<JobPick> enabled=null,disabled=null,contrast=null;
        var search=Field("Find a Pal or passive",text=>{query=Fold(text);page=0;jobFocus="";Draw();},out var box);
        var selector=Pick(jobLabels,chosenJob,j=>{chosenJob=j;team=false;page=0;jobFocus="";search.Clear();Draw();scroll.ScrollToTop();});
        left.Add(Buttons(Small("Rankings",()=>{team=false;Draw();scroll.ScrollToTop();}),Small("Build a crew",Plan,true)));
        left.Add(Form("Work suitability",selector));left.Add(box.Sp(0,0,0,6));
        left.Add(Form("Pals to compare",Pick(workScopes,s.Scope,i=>{s.Scope=i;jobFocus="";Refresh();})));
        left.Add(Tick("Min/Max",s.Maximize,b=>{s.Maximize=b;Refresh();}));
        left.Add(Tick("Base Pal Bonuses",s.Bonuses,b=>{s.Bonuses=b;Refresh();}));
        left.Add(help);
        var context=Col();
        left.Add(context);
        context.Add(Form("Workstation",Pick(facilities,s.Facility,i=>{s.Facility=i;Refresh();})));
        scope.Add(Tick("4★ Alpha outside workshops",s.ExtendedAlpha,b=>{s.ExtendedAlpha=b;Refresh();}));
        scope.Add(Note("Include the reported bonus at mines and other crafting stations. Turn this off to count it only at workshops.",Dim,12));
        context.Add(scope);
        var meals=atlas.Items.Where(c=>Stat(c,"Nutrition")>0).OrderByDescending(c=>c.Id=="Hamburger_2").ThenBy(c=>c.Name).ToArray();
        if(!meals.Any(t=>t.Id==s.Food))s.Food=meals[0].Id;
        left.Add(Form("Food",Pick(meals.Select(c=>c.Name),Array.FindIndex(meals,c=>c.Id==s.Food),i=>{s.Food=meals[i].Id;Refresh();})));
        left.Add(cropPanel);left.Add(routePanel);left.Add(ranchPanel);
        left.Add(warning);
        var teamPane=Col(Form("Total slots",capacity));
        for(int i=0;i<12;i++){
            seats[i]=Edit(desk.Seats[i].ToString(),2,jobLabels[i]);var dock=new DockPanel();dock.Place(seats[i].Sp(0,1,0,3),Dock.Right);seats[i].Width=55;
            dock.Add(T(jobLabels[i],13,Ink));teamPane.Add(dock);
        }
        teamPane.Add(Buttons(Small("Assign workers",Plan,true),Small("Clear",()=>{foreach(var n in seats)n.Text="0";})));
        teamPane.Add(Note("Enter how many workers each job needs. A helper can do another job or take a spare slot."));
        var seatEditor=ExpandArea("Workers per job",teamPane);left.Add(seatEditor);
        int advancedStart=left.Children.Count;
        var a=Col();
        a.Add(Tick("Add skill and passive bonuses",s.AddSkillSpeed,b=>{s.AddSkillSpeed=b;Refresh();}));
        a.Add(Note("For Handiwork and Mining, it’s unclear how these bonuses stack. Turn this off to compare multiplying them instead."));
        a.Add(Tick("Work buildings (+20% per job)",s.Structures,b=>{s.Structures=b;Refresh();}));
        a.Add(Note("Count one building per job. This excludes clinic and food box duty, transporting and ranching. Leave this bonus out of Work boost %."));
        a.Add(Tick("Helpers that raise work levels (+1)",s.Aura,b=>{s.Aura=b;Refresh();}));
        a.Add(Tick("Prunelia  ·  crop yield",s.Harvest,b=>{s.Harvest=b;Refresh();}));
        a.Add(Tick("Lullu  ·  growth speed",s.Growth,b=>{s.Growth=b;Refresh();}));
        a.Add(Tick("Prefer smaller Pals for tied coverage",s.Compact,b=>{s.Compact=b;Refresh();}));
        a.Add(Tick("Include SAN loss at the clinic",s.ClinicRest,b=>{s.ClinicRest=b;Refresh();}));
        a.Add(Tick("Woolipop reduces hunger",s.Snacks,b=>{s.Snacks=b;Refresh();}));
        a.Add(Tick("Shroomer Noct reduces SAN loss",s.Spores,b=>{s.Spores=b;Refresh();}));
        a.Add(Note("Turn on Base Pal Bonuses to count the helpers you’ve checked. Pals on expeditions can’t work or help at your base."));
        left.Add(ExpandArea("Partner settings",a));
        var bld=Col();
        bld.Add(Cells(Form("Stars",Pick(Enumerable.Range(0,5).Select(x=>x+" ★"),s.Stars,i=>{s.Stars=i;Refresh();})),Form("Books per Pal",Pick(Enumerable.Range(0,11).Select(x=>x.ToString()),s.Books,i=>{s.Books=i;Refresh();}))));
        bld.Add(Cells(Form("Work souls",Pick(Enumerable.Range(0,21).Select(x=>x.ToString()),s.Souls,i=>{s.Souls=i;Refresh();})),Form("Trust",Pick(Enumerable.Range(0,11).Select(x=>x.ToString()),s.Trust,i=>{s.Trust=i;Refresh();}))));
        bld.Add(Note("With Min/Max on, projected builds use these goals. Choose ‘My Pals as they are’ to use the upgrades and passives in your save. Levels at 1–3 stars are estimates. At 4 stars, Meadow uses PalDB 1.1 levels before adding books and passives."));
        left.Add(ExpandArea("Upgrade goals",bld));
        FrameworkElement Input(string name,double val,double max,Action<double> change){
            var label=InputLabel(name);
            var entry=Edit(Fmt(val),9,label);keys.Add((name,entry,max,change));return Form(label,entry);
        }
        void Commit(){if(Apply()){warning.Text="";Refresh();}else warning.Text=pending.Text;}
        cropPanel.Add(ExpandArea("Crop cycle",Col(
            Note("Already have Prunelia or Lullu at your base? Check them below to see what another worker would add. Crew plans count the helpers on the team."),
            Tick("Prunelia already present",s.HasYield,b=>{s.HasYield=b;Refresh();}),
            Tick("Lullu already present",s.HasGrowth,b=>{s.HasGrowth=b;Refresh();}),
            Input("Growth share %",s.GrowthShare,100,x=>s.GrowthShare=x),
            Note("What percentage of a crop cycle do you spend waiting for plants to grow? Enter 0 if your workers are the limiting factor."),
            Small("Apply crop timing",Commit))));
        routePanel.Add(ExpandArea("Transport route",Col(
            Note("Time a round trip. Include pickup, drop-off and any waiting in the handling time."),
            Cells(Input("Empty m",s.EmptyMeters,10000,x=>s.EmptyMeters=x),Input("Loaded m",s.LoadedMeters,10000,x=>s.LoadedMeters=x)),
            Cells(Input("Handling sec",s.Handling,3600,x=>s.Handling=x),Input("Stack size",s.Stack,99999,x=>s.Stack=x)),
            Input("Alpha Eidrolon saved m / leg",s.AlphaReach,1000,x=>s.AlphaReach=x),
            Note("Leave this at 0 until you’ve measured how much walking Alpha Eidrolon saves. Enter a distance to compare it."),
            Tick("Favor time on the job for short trips",s.HaulUptime,b=>{s.HaulUptime=b;Refresh();}),
            Small("Apply route",Commit))));
        var products=atlas.Pals.Where(c=>Base(c,11)>0).Select(c=>RanchDrop(c.Name)).Distinct().Order().Prepend("All products (speed only)").ToArray();
        int productIndex=Array.IndexOf(products,s.RanchProduct);
        if(productIndex<1)s.RanchProduct="";
        ranchPanel.Add(Form("Ranch product",Pick(products,Math.Max(0,productIndex),i=>{s.RanchProduct=i==0?"":products[i];jobFocus="";Refresh();})));
        left.Add(Tick("Let food buffs wear off between meals",s.TimedBuffs,x=>{s.TimedBuffs=x;Refresh();}));
        var cond=Col(Form("Hunger model",Pick(drainModes,s.DrainMode,i=>{s.DrainMode=i;Refresh();})),
            Cells(Input("Capacity %/min",s.PercentMinute,100,x=>s.PercentMinute=x),Input("Points/min",s.PointsMinute,5000,x=>s.PointsMinute=x)),
            Cells(Input("Night %",s.Night,100,x=>s.Night=x),Input("Feed trip sec",s.Seconds,3600,x=>s.Seconds=x)),
            Cells(Input("Food/bar/h",s.Hunger,5000,x=>s.Hunger=x),Input("SAN/h",s.San,5000,x=>s.San=x)),
            Cells(Input("Sec / 40 SAN",s.Bath,3600,x=>s.Bath=x),Input("SAN relief %",s.SanRelief,100,x=>s.SanRelief=x)),
            Cells(Input("Work boost %",s.Station,1000,x=>s.Station=x),Input("Soul cap %",s.SoulMax,500,x=>s.SoulMax=x)),
            Input("Work % per Trust level",s.TrustPerLevel,100,x=>s.TrustPerLevel=x),
            Note("Only the hunger rate you picked affects the estimate. Adjust the 3% community estimate and the 12-second food trip to match your base. Turn off ‘Let food buffs wear off between meals’ to assume they’re always active. Trust adds no speed until you enter a value."),
            Small("Apply conditions",()=>{if(Apply())Refresh();},true),pending);
        left.Add(ExpandArea("Timing and base conditions",cond));
        left.Add(ExpandArea("Use my own measurements",WorkTrial(keys,()=>{if(Apply())Refresh();})));
        left.Add(ImplantBox(Draw));
        FoldOptions(WorkerTab,left,advancedStart,"Advanced worker settings");
        workerSearch99=search;
        capturePage[WorkerTab]=()=>{
            int job=chosenJob,n=page;string focus=jobFocus,raw=search.Text;bool crewMode=team;
            return ()=>{selector.SelectedIndex=job;search.Text=raw;jobFocus=focus;page=n;team=crewMode&&crew.Count>0;Draw();};
        };
        left.Add(Small("Reset worker settings",()=>{
            if(!Confirm99("Restore the default food, work bonuses, timings and upgrade goals for these players?"))return;
            desk.Work=new();PersistDesk();paint.Remove(WorkerTab);SelectPage(WorkerTab);
        }));
        bool Apply(){
            pending.Text="";
            try{
                var values=keys.Select(k=>Num(k.Box.Text,0,k.High,InputLabel(k.Name))).ToArray();
                double V(string key)=>values[keys.FindIndex(x=>x.Name==key)];
                if(V("Stack size")<1||V("Stack size")!=Math.Truncate(V("Stack size")))throw new ArgumentException("Enter a whole number of at least 1 for the stack size.");
                if(V("Handling sec")==0&&Math.Max(V("Empty m"),V("Loaded m"))<=V("Alpha Eidrolon saved m / leg"))
                    throw new ArgumentException("Enter a handling time above zero or increase the travel distance.");
                for(int i=0;i<values.Length;i++)keys[i].Apply(values[i]);
                return true;
            }catch(ArgumentException ex){pending.Text=ex.Message;return false;}
        }
        void Refresh(){scoredJob=-1;page=0;crew.Clear();supportSeats=[];warning.Text="";PersistDesk();Draw();scroll.ScrollToTop();}
        void Plan(){
            try{
                int cap=Integer(capacity.Text,1,50,"Slot limit");
                var targets=seats.Select((t,i)=>Integer(t.Text,0,50,jobLabels[i])).ToArray();
                if(targets.Sum()>cap||targets.Sum()==0)throw new ArgumentException($"Set a total of 1–{cap} workers under Workers per job.");
                if(!Apply()){warning.Text=pending.Text;return;}
                desk.Options["allocated"]="1";
                s.Limit=cap;desk.Seats=targets;team=true;Refresh();
            }catch(ArgumentException ex){warning.Text=ex.Message;}
        }
        void Draw(){
            pendingCrew?.Cancel();
            main.Children.Clear();int j=chosenJob;
            cropPanel.Visibility=team||j is 2 or 5?Visibility.Visible:Visibility.Collapsed;
            routePanel.Visibility=team||j==10?Visibility.Visible:Visibility.Collapsed;
            ranchPanel.Visibility=team||j==11?Visibility.Visible:Visibility.Collapsed;
            scope.Visibility=team||j is 4 or 7?Visibility.Visible:Visibility.Collapsed;
            help.Text=(s.Maximize?"Meadow ranks Pals by how much they get done after meals and breaks. Faster movement breaks ties, then the higher starting level.":"Pals with a higher starting work level rank first. If they tie, Meadow compares output, then movement speed.")+
                (s.Scope==1?" Uses each Pal’s current upgrades and passives.":" Includes the recommended passives.");
            if(s.Compact&&s.Coverage(j))help.Text="Meadow compares work level and time on duty. If coverage is equal, smaller Pals come first, then faster ones.";
            if(team){CrewView(main,s);return;}
            if(scoredJob!=j){
                engine=Engine(s);
                var support=AvailablePartners(s);
                enabled=Workers(j,s,engine,support,true);
                disabled=Workers(j,s,engine,support,false);
                var opposite=s.Copy();opposite.TimedBuffs=!s.TimedBuffs;
                contrast=Workers(j,opposite,Engine(opposite),support,s.Bonuses).Where(r=>r.Eligible).ToList();
                scoredJob=j;
            }
            var pool=s.Bonuses?enabled:disabled;
            var ranked=s.RequiresSix(j)?pool.Where(r=>r.Eligible).ToList():pool;
            var list=ranked.Where(r=>query==""||Fold(r.Label+" "+(r.Alpha?r.Card.Name+" Alpha ":"")+r.Pal?.NickName+" "+r.Where+" "+string.Join(" ",r.Current.Concat(r.Build))).Contains(query)).ToList();
            JobPick picked=list.FirstOrDefault(r=>r.Key==jobFocus)??list.FirstOrDefault(r=>r.Card.Id==jobFocus)??list.FirstOrDefault();
            var positions=ranked.Select((r,i)=>(r.Key,Rank:i+1)).DistinctBy(p=>p.Key).ToDictionary(p=>p.Key,p=>p.Rank);
            var header=new DockPanel();
            header.Place(Small("Copy ranking",()=>Clipboard.SetText("Rank\tSpecies\tBase\tTier\tIndex\tActive %\tMeals/h\tMovement\tBuff %\tWork min/h\tFeed sec/h\tRest sec/h\tWork min/meal\tStation index\tItems/min\tProduct\tScored passives\tSuggested\n"+
                string.Join("\n",list.Select(r=>$"{positions[r.Key]}\t{r.Label}\t{r.Natural}\t{r.E.Level}\t{r.E.Output:F3}\t{r.E.Active*100:F2}\t{r.E.Meals:F3}\t{r.E.Motion:F1}\t{100*r.E.Coverage:F2}\t{60*r.E.Active:F2}\t{r.E.FeedTime:F2}\t{r.E.RestTime:F2}\t{r.E.Interval/60:F2}\t{r.E.Raw:F3}\t{r.E.Delivery:F2}\t{(j==11?RanchDrop(r.Card.Name):"")}\t{string.Join(", ",s.Projected?r.Build:r.Current)}\t{string.Join(", ",r.Build)}")))),Dock.Right);
            header.Add(T($"{jobLabels[j]}    /    {list.Count} of {ranked.Count}",21,Ink,true));main.Add(header);
            var food=atlas.Goods[s.Food];
            bool hasBuff=Meal.Read(food).Duration>0;
            string foodEffect=!hasBuff?"No timed bonus":s.TimedBuffs?"Buffs can wear off":"Buffs stay active";
            main.Add(Note($"{food.Name}   ·   {foodEffect}   ·   {s.RateLabel}   ·   {s.Seconds:g} s per food trip",Blue));
            if(FacilityNotes(s.Facility)!="")main.Add(Note(FacilityNotes(s.Facility)+(s.RequiresSix(j)?$"   {pool.Count-ranked.Count} Pals fall short of the required level.":""),Blue));
            if(j is 2 or 5)main.Add(Note($"Crop output includes {(j==5?"gathering level, ":"")}yield and growth. Growth share {s.GrowthShare:g}%. See Crop cycle for existing specialists."));
            if(j==10)main.Add(Note(s.HaulUptime?"For short trips, Meadow compares how much each Pal carries and how often it’s working. Faster movement breaks ties.":"Pals are ranked by items delivered per minute. Enter both distances and the handling time under Transport route."));
            if(j==11)main.Add(Note(s.RanchProduct==""?"Pick a product to compare Pals that drop the same item. With All products, Meadow compares speed only. Prices and drop rates don’t count.":"Ranch product   /   "+s.RanchProduct));
            if(picked==null){main.Add(Banner("No matching workers",s.Scope>0&&roster.Count==0?"Open a world and select a player, or choose All species.":"Try another job or clear your search.",Gold));return;}
            int index=positions[picked.Key];
            double score=ranked.Max(x=>x.E.Output);
            double Relative(JobPick x)=>score<=0?0:100*x.E.Output/score;
            string Grade(JobPick x)=>Relative(x).ToString("0.##")+"/100";
            var hero=Col(PalHead(picked.Card,$"#{index}   {picked.Label}    ·    {Grade(picked)}",picked.Where+(picked.Pal?.NickName?.Length>0?"   /   "+picked.Pal.NickName:"")),
                Gauge(Relative(picked)/100),Cells(T($"Lv {picked.Natural} → {picked.E.Level}",14,Mint,true),T($"{picked.E.Active:P1} active",14,Blue,true),T($"{picked.E.Meals:0.##} meals/h",14,Gold,true)));
            string coverage=hasBuff?$"Food bonus for {picked.E.Coverage:P1} of that time   ·   ":"";
            hero.Add(Note($"{60*picked.E.Active:N2} min of work per hour   ·   {coverage}"+(picked.E.Interval>0?$"{picked.E.Interval/60:N2} min of work between meals":"No trips for food"),Ink));
            if(hasBuff&&j<10&&!s.Coverage(j)&&contrast.Count>0){
                int otherRank=contrast.FindIndex(r=>r.Key==picked.Key);
                if(otherRank>=0){
                    string timed=s.TimedBuffs?$"#{index}":$"#{otherRank+1}";
                    string continuous=s.TimedBuffs?$"#{otherRank+1}":$"#{index}";
                    string effect=timed==continuous
                        ?$"{picked.Label} stays at {timed} whether the {food.Name} bonus lasts until the next meal or can wear off."
                        :$"{picked.Label} ranks {timed} if the {food.Name} bonus can wear off and {continuous} if it stays active.";
                    if(ranked[0].Key!=contrast[0].Key&&ranked[0].Label!=contrast[0].Label)
                        effect+=s.TimedBuffs?$" With a constant bonus, {contrast[0].Label} takes first place.":$" If the bonus can wear off, {contrast[0].Label} takes first place.";
                    hero.Add(Note(effect,Blue));
                }
            }
            if(s.Coverage(j))hero.Add(Note($"Size {picked.Card.Facts.GetValueOrDefault("Size")}   ·   {picked.E.Motion:N0} movement   ·   {(1-picked.E.Active)*3600:N1}s away/h",Blue));
            if(j==10)hero.Add(Note($"{picked.E.Delivery:N1} items/min   ·   {picked.E.Load:g} per load   ·   {picked.E.Trip:N2}s per trip",Mint));
            if(j==11)hero.Add(Note("Produces   ·   "+RanchDrop(picked.Card.Name),Mint));
            if(picked.Specialty>0){
                var where=j==7?"Mining":s.Facility switch{2=>"Weapon line",4=>"Ancient Kitchen",7=>"Material Synthesizer",_=>"Workshop"};
                bool reported=j==7||s.Facility is 2 or 4 or 7&&picked.Card.Id=="Sekhmet";
                hero.Add(Note($"{picked.Card.Partner}   ·   +{picked.Specialty:0}% at {where}   ·   {picked.Input.Stars} ★"+(reported?"   ·   reported":""),
                    reported?Gold:Mint,14));
            }
            var on=enabled.First(x=>x.Key==picked.Key);var off=disabled.First(x=>x.Key==picked.Key);
            int r1=enabled.IndexOf(on)+1,r0=disabled.IndexOf(off)+1;
            string gain=off.E.Output==0?"—":(on.E.Output/off.E.Output-1).ToString("+0.##%;-0.##%;0%");
            if(!off.Eligible)hero.Add(Note($"With {WorkEngine.Auras[j]}, this Pal reaches Lv 6 and ranks #{r1}. Score with help   {on.E.Output:N1}",Gold));
            else hero.Add(Note($"Solo   #{r0} ({off.E.Output:N1})   ·   With help   #{r1} ({on.E.Output:N1})   ·   Change {gain}   ·   Extra slots needed {on.Helpers.Length}",Ink));
            var details=Col();
            bool wide=host.ActualWidth>=1290;
            void Jump(){host.UpdateLayout();details.BringIntoView(new Rect(0,0,1,Math.Min(450,details.ActualHeight)));}
            hero.Add(Buttons(Small("Compare",()=>CompareWorker(picked)),Small("Plan upgrades",()=>QuoteWorker(picked),true),TargetButton(WorkerTarget(picked)),Small("Palpedia",()=>Open(picked.Card)),WikiButton(picked.Card),picked.Pal==null?null:Small("Find Pal",()=>FindOwned(picked.Pal)),wide?null:Small("Build details ↓",Jump)));
            var lead=Block(hero);CompareMenu(lead,picked.Card,picked.Pal,picked.Alpha,j);main.Add(lead);
            var leader=ranked.MaxBy(r=>r.E.Output);
            string measure=s.Coverage(j)?"coverage":j==11?"production speed":"output";
            string Gap(JobPick x){
                double gap=1-Relative(x)/100;
                return gap<0.0001?"less than 0.01%":gap.ToString("P2");
            }
            string comparison;
            if(score<=0)comparison="No Pal can do this job under these conditions.";
            else if(picked.E.Output<score)
                comparison=$"For estimated {measure}, {picked.Label} trails {(picked.Label==leader.Label?"the top Pal":leader.Label)} by {Gap(picked)}.";
            else{
                var runner=ranked.Where(x=>x.Key!=picked.Key).MaxBy(x=>x.E.Output);
                if(runner==null)comparison=$"{picked.Label} is the only eligible Pal for this job.";
                else{
                    string other=runner.Label==picked.Label?"another "+runner.Label:runner.Label;
                    comparison=runner.E.Output==score?$"{picked.Label} and {other} tie for the highest estimated {measure}.":
                        $"{picked.Label} leads on estimated {measure}. With meals and breaks included, {other} trails by {Gap(runner)}.";
                }
            }
            int peers=ranked.Count(x=>Relative(x)>=99);
            if(peers>1&&Relative(picked)>=99)main.Add(Note($"{peers} Pals are within 1% of the best score. Travel distance or upgrades you already have could make the difference.",Gold));
            main.Add(Note(comparison+" Select a Pal to see its build and breaks."));
            void Inspect(JobPick x){jobFocus=x.Key;Draw();scroll.ScrollToTop();}
            const int per=10;page=Math.Clamp(page,0,Math.Max(0,(list.Count-1)/per));
            var footer=new DockPanel();var n=footer.Place(Small("›",()=>{page++;Draw();}),Dock.Right);n.IsEnabled=(page+1)*per<list.Count;
            var p=footer.Place(Small("‹",()=>{page--;Draw();}),Dock.Right);p.IsEnabled=page>0;
            footer.Add(T($"Rankings    ·    {page+1} / {(list.Count+per-1)/per}",15,Ink,true));main.Add(footer);
            var table=Col();
            foreach(var row in list.Skip(page*per).Take(per)){
                var e=row.E;bool sel=row==picked;
                var line=new DockPanel();
                line.Place(T("#"+(positions[row.Key]),12,Dim,true).Sp(0,0,10),Dock.Left);
                if(Portrait(row.Card,29) is {} pic)line.Place(pic.Sp(0,0,7),Dock.Left);
                line.Place(T(Grade(row),13,sel?Mint:Ink,true).Sp(14),Dock.Right);
                line.Place(T($"Lv {row.Natural} → {e.Level}   ·   {e.Active*60:F1} min/h   ·   {e.Coverage:P0} buff",12.5,Dim).Sp(8),Dock.Right);
                line.Add(T(row.Label+(row.Pal==null?"":"    /    "+row.Where),14,sel?Mint:Ink,true));
                var button=Btn(line,()=>Inspect(row),sel?Card:Side,sel?Mint:Line,12,42).Sp(0,0,0,3);button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                CompareMenu(button,row.Card,row.Pal,row.Alpha,j);
                button.Tip(row.Label+"    "+row.Where+"   /   "+(row.Job==11?RanchDrop(row.Card.Name)+"   /   ":"")+$"{row.Input.Appetite}/10 hunger   /   "+string.Join(", ",s.Projected?row.Build:row.Current));table.Add(button);
            }
            WorkerDetail(details,picked,engine,s,on);
            var grid=new Grid();
            if(wide){
                grid.ColumnDefinitions.Add(new(){Width=new GridLength(1.13,GridUnitType.Star)});grid.ColumnDefinitions.Add(new());
                grid.Add(table.Sp(0,0,14));Grid.SetColumn(details,1);grid.Add(details);main.Add(grid);
            }else{main.Add(table);main.Add(details.Sp(0,10));}
        }
        paint[WorkerTab]=()=>{scoredJob=-1;Draw();};return WorkPanel(left,scroll,316);
    }
    void WorkerDetail(StackPanel dest,JobPick x,WorkEngine engine,WorkSettings s,JobPick on){
        var v=x.Input;var t=x.E;
        if(v.Stars==4&&WorkLevels.FourStar.ContainsKey(x.Card.Id))dest.Add(Note("The 4★ levels come from PalDB 1.1. Compare them with your Pal’s levels before adding books or passives.",Blue));
        if(x.Specialty>0&&x.Alpha&&x.Job==7)dest.Add(Note("This estimate includes the reported 4★ Alpha bonus at mines. Turn off ‘4★ Alpha outside workshops’ to compare.",Gold));
        var body=Col(T("Recommended passives",16,Ink,true,true));
        if(x.Pal!=null)body.Add(Note("Saved   ·   "+(x.Current.Length==0?"No passives":string.Join(", ",x.Current)),Blue));
        var unlocked=Unlimited();body.Add(Note(StockNote()));
        if(x.Build is not {Length:4}){
            body.Add(Note("Meadow couldn’t check which passives this Pal can learn. Try restoring the original data in Data Center.",Gold));
            dest.Add(Block(body));return;
        }
        for(int slot=0;slot<x.Build.Length;slot++){
            string name=x.Build[slot];var alt=engine.Alternatives(x,slot,unlocked);
            body.Add(PassiveLine(x.Card.Id,name,x.Pal,$"{slot+1}    "));
            var choices=body.Add(new WrapPanel());
            foreach(var n in alt){
                var src=Source(x.Card.Id,n,x.Pal);
                choices.Add(T(n,12.5,Dim).Sp(0,3,14,6).Tip(src.Short+"\n\n"+src.Tip));
            }
        }
        body.Add(Note("Each row shows the best alternatives for that slot. Meadow skips reusable implants and the other three passives in your build."));
        dest.Add(Block(body));
        var why=Col(T(s.Bonuses?"Partners and stations":"Solo and available partners",16,Ink,true));
        if(!s.Bonuses)why.Add(Note("This ranking counts the Pal’s own skills. Turn on Base Pal Bonuses to include the helpers below.",Gold));
        if(on.Effects.Length==0)why.Add(Note("These helpers don’t add a bonus here."));
        foreach(var fact in on.Effects)why.Add(Note(fact,Ink));
        var allies=roster.Where(r=>atlas.Species.ContainsKey(Species(r.Pal))).ToLookup(r=>atlas.Species[Species(r.Pal)].Name);
        foreach(var name in on.Helpers){
            var count=allies[name].Count();why.Add(Note($"{name}   ·   {count} owned"+(count>0?$"   /   best {allies[name].Max(r=>Stars(r.Pal))} ★":""),count>0?Mint:Gold));
        }
        if(s.Coverage(x.Job)&&x.Job==8)why.Add(Note("These builds favor time at the clinic. If your Pal spends a lot of time running back, try Swift and Runner in the last two slots. Travel between patients isn’t included."));
        if(x.Job==1&&x.Card.Name is "Jellroy" or "Jelliette")why.Add(Note("Keep Jellroy and Jelliette at the same base to activate the bonus. The Pal doing the work sets the bonus with its star rank."));
        if(x.Job is 2 or 5)why.Add(Note($"Work score {t.Raw:N1}   ·   Crop score {t.Output:N1}. Prunelia increases the harvest. Lullu helps crops grow faster. Each bonus counts once per base."));
        if(x.Job is 0 or 4&&s.Facility==4)why.Add(Note("Assign one Pal with Kindling 6 or higher and another with Handiwork 6 or higher. Both jobs get the Ancient Kitchen’s 500% bonus in this estimate.",t.Level<6?Gold:Blue));
        if(x.Job==3)why.Add(Note("The Ancient Power Generator needs Watering too. When you enter power output in Production, include the time it spends cooling down."));
        if(x.Job is 4 or 7){
            if(x.Job==4)why.Add(Note("Automatic assumes a production workbench. Choose Weapon line to count Ribbuny Botan’s weapon skill."));
            if(x.Card.Id=="Sekhmet"){
                why.Add(Note(x.Alpha?"Alpha Desert Empress grants +200 / 220 / 260 / 320 / 400% at eligible workshops. The broader 4★ effect is version-sensitive.":"Regular Desert Empress grants +30 / 36 / 42 / 48 / 60% at eligible workshops."));
                why.Add(Note($"Anubis gets +{WorkEngine.AnubisSpeed[x.Input.Stars]}% Work Speed. This bonus doesn’t increase Sekhmet’s own score."));
            }
            if(x.Input.Boost>0)why.Add(Note(s.AddSkillSpeed?"Meadow adds the skill and passive bonuses together.":"Meadow applies the skill and passive bonuses separately, multiplying their effects."));
        }
        if(x.Job==6)why.Add(Note("If your Pals take long breaks, try assigning Shroomer Noct to logging. Turn on its SAN bonus in Partner settings to see how much it helps the crew."));
        if(x.Job==9&&s.Facility!=5)why.Add(Note("This ranking measures Cooling. If your Pal leaves the box often, food may spoil sooner."));
        if(x.Job==11)why.Add(Note("Compare Pals that produce the same item. Each species drops different things. "+x.Card.Note));
        if(x.Job==10)why.Add(Note("In open spaces, try Alpha Eidrolon. For long trips with a full load, compare Eye of Cthulhu. In tight aisles, try Mimog. Include detours when measuring the route."));
        if(x.Job==10)why.Add(Note($"{s.EmptyMeters:g} m empty, {s.LoadedMeters:g} m carrying items and {s.Handling:g} s handling them. Reach saves {v.Reach:g} m each way. Movement speed affects travel time. Work Speed doesn’t increase the load."));
        if(WorkEngine.Structures[x.Job]!=""&&!s.Coverage(x.Job)){
            var structure=WorkEngine.Structures[x.Job];
            why.Add(Note($"{structure}   /   +20% once per base   ·   {(s.Structures?"included":"off in Partner settings")}",s.Structures?Mint:Dim));
        }
        var aura=WorkEngine.Auras[x.Job];
        why.Add(Note($"At any star rank, {aura} adds one level to other workers, up to level 10 here. You own {allies[aura].Count()}. Each helper counts once. Meadow estimates bonuses between star ranks when only the range is known."));
        dest.Add(Block(why));
        var metrics=Col(T("Where the time goes",16,Ink,true),
            Note($"{v.Stars} ★   ·   Trust {v.Trust}   ·   Work souls {v.Souls}   ·   {x.Books} books to apply",Mint),
            Note($"{(v.Awake?"Naturally nocturnal":"Normally sleeps at night")}   /   awake {t.Awake:P0}   ·   {v.Appetite}/10 hunger   ·   {v.Capacity} capacity"),
            Note($"Per hour   ·   {t.Drain:N1} hunger points used   ·   {t.FeedTime:N1} s eating and traveling for food   ·   {t.NetSan:N1} SAN lost after meals   ·   {t.RestTime:N1} s resting"),
            Note($"Run {Stat(x.Card,"Run")}   /   carry {Stat(x.Card,"Transport")}   ·   Movement score {t.Motion:N1}"),
            Note(s.Coverage(x.Job)?"Coverage depends on work level after bonuses and time on duty.":x.Job==10?"Trip time includes the return journey, pickup and drop-off.":$"Work level score {WorkEngine.Power(v.Job,t.Level):N0} × speed {t.Speed:N2} × time working {t.Active:P1} × partner and station bonuses.",Ink));
        if(x.Specialty>0){
            var traits=WorkEngine.Sum(s.Projected?x.Build:x.Current);
            var plain=engine.Predict(v with{Boost=0},traits);
            metrics.Add(Note($"Score without this skill   {plain.Output:N1}   ·   With it   {t.Output:N1}",Blue));
        }
        if(x.Pal!=null){
            var adjusted=engine.Predict(v,WorkEngine.Sum(x.Build));var initial=engine.Predict(v,WorkEngine.Sum(x.Current));
            metrics.Add(Note($"With the same training, saved passives score {initial.Output:N1} and recommended passives score {adjusted.Output:N1}.",Blue));
        }
        metrics.Add(Note("Meadow assumes your Pal eats when half full. Under Timing and base conditions, you can adjust hunger, SAN loss and the time it takes to recover 40 SAN."));
        var slowerCfg=s.Copy();slowerCfg.Seconds+=10;
        var slower=Engine(slowerCfg);
        var swap=s.Copy();swap.TimedBuffs=!s.TimedBuffs;
        var other=Engine(swap).Predict(v,WorkEngine.Sum(s.Projected?x.Build:x.Current));
        var meal=Meal.Read(atlas.Goods[s.Food]);
        metrics.Add(Note($"Meal   ·   {meal.Food:g} nutrition   ·   {meal.San:g} SAN   ·   +{meal.Speed:g}% work speed   ·   {meal.Duration/60:g} min   ·   −{meal.Calm:g}% SAN loss   ·   −{meal.Resist:g}% hunger"));
        if(s.TimedBuffs&&meal.Duration>0&&t.Interval>0)metrics.Add(Note(t.Interval>meal.Duration
            ?$"After the bonus wears off, this Pal works for another {(t.Interval-meal.Duration)/60:N2} min before eating."
            :"The food bonus lasts until this Pal eats again."));
        if(meal.Duration>0)metrics.Add(Note($"Same build, different food settings   ·   Buffs expire {(s.TimedBuffs?t.Output:other.Output):N2}   ·   Always active {(s.TimedBuffs?other.Output:t.Output):N2}",Blue));
        var sensitivity=slower.Predict(v,WorkEngine.Sum(s.Projected?x.Build:x.Current));
        metrics.Add(Note($"If each meal takes 10 seconds longer, time on the job changes from {t.Active:P2} to {sensitivity.Active:P2}.",Blue));
        dest.Add(Block(metrics));
    }
    CancellationTokenSource pendingCrew;
    async void CrewView(StackPanel main,WorkSettings s){
        pendingCrew?.Cancel();
        using var request=CancellationTokenSource.CreateLinkedTokenSource(closing.Token);
        pendingCrew=request;
        var token=request.Token;
        try{
            var state=new WorkSession(this,token);
            var cfg=s.Copy();var demand=desk.Seats.ToArray();
            (List<JobPick> rows,string[] helpers) Calculate(){
                var items=state.MakeCrew(cfg,demand,out var supporters);
                return (items,supporters);
            }
            var wait=Note("Finding available workers and room for helpers…",Blue);
            main.Add(wait);
            var result=Entry.testing?Calculate():await Task.Run(Calculate,token);
            if(token.IsCancellationRequested||!ReferenceEquals(s,desk.Work))return;
            main.Children.Remove(wait);
            crew=result.rows;supportSeats=result.helpers;helperTrials=state.helperTrials;
            RenderCrew(main,s);
        }catch(OperationCanceledException) when(token.IsCancellationRequested){}
        catch(Exception e) when(!Entry.testing){
            if(!token.IsCancellationRequested){main.Children.Clear();main.Add(Note("Crew planning stopped. "+e.Message,Gold));Entry.Log(e.ToString());}
        }finally{if(pendingCrew==request)pendingCrew=null;}
    }
    void RenderCrew(StackPanel main,WorkSettings s){
        int used=crew.Count+supportSeats.Length;int lacking=desk.Seats.Sum()-crew.Count;
        main.Add(Banner($"{used} of {s.Limit} slots   /   {crew.Count} working",$"{supportSeats.Length} helpers without a job   ·   {lacking} jobs unfilled   ·   {crew.Sum(r=>r.Books)} handbooks needed",lacking>0?Gold:Mint));
        if(FacilityNotes(s.Facility)!="")main.Add(Note(FacilityNotes(s.Facility),Blue));
        (int a,int b)=s.Facility switch{3=>(4,8),4=>(0,4),10=>(0,9),11=>(3,1),_=>(-1,-1)};
        if(a>=0&&crew.Any(r=>r.Job==a||r.Job==b)){
            int countA=crew.Count(r=>r.Job==a),countB=crew.Count(r=>r.Job==b);
            if(s.Facility==11?countB==0||countA==0:countA!=countB)
                main.Add(Note($"Check that you’ve assigned both jobs. You have {countA} for {jobLabels[a]} and {countB} for {jobLabels[b]}.",Gold));
        }
        if(desk.Seats[11]>0)main.Add(Note(s.RanchProduct==""?"Ranch workers are ranked by speed. Choose a product to find Pals that drop it.":"Ranch product   ·   "+s.RanchProduct));
        main.Add(Note($"Your workers need about {crew.Sum(x=>x.E.Meals):N1} meals of {atlas.Goods[s.Food].Name} per hour, assuming {s.RateLabel}. Add food for any helpers without a job."));
        main.Add(Note(workScopes[s.Scope]+"   ·   Meadow tries different teams to fill your requests. Each Pal you own can take one slot. Only helpers assigned to the base count toward the team’s output."));
        if(helperTrials>0)main.Add(Note($"Meadow compared {helperTrials:N0} combinations of helpers.",Mint));
        if(s.Scope==0)main.Add(Note("When planning by species, you can use more than one of the same Pal.",Blue));
        if(supportSeats.Length>0)main.Add(Note("Support only    /    "+string.Join(", ",supportSeats),Lilac));
        if(crew.Count>0){
            main.Add(Buttons(Small("Breed entire crew",QueueCrew,true).Tip("Save these builds as a goal. Check which workers you still need before searching."),save!=null?CostToggle(DrawCrew):null));
            main.Add(Note("Plan breeding paths for the recommended passives. Each matching Pal counts once. Review the list in Goals before you start."));
            void DrawCrew(){main.Children.Clear();CrewView(main,s);}
        }
        if(crew.Count>0)main.Add(Buttons(Small("Forecast supplies",()=>SelectPage(ProductionTab),true),Small("Copy crew",()=>Clipboard.SetText("Job\tPal\tLocation\tLevel\tBooks\tMeals/h\tBuff %\tWork min/h\tProduct\tHelpers\n"+
            string.Join("\n",crew.Select(x=>$"{jobLabels[x.Job]}\t{x.Label}\t{x.Where}\t{x.E.Level}\t{x.Books}\t{x.E.Meals:F2}\t{x.E.Coverage*100:F2}\t{x.E.Active*60:F2}\t{(x.Job==11?RanchDrop(x.Card.Name):"")}\t{string.Join(", ",x.Helpers)}"))+"\nSupport only\t"+string.Join(", ",supportSeats)))));
        for(int j=0;j<12;j++)if(desk.Seats[j]>0){
            var rows=crew.Where(r=>r.Job==j).ToArray();main.Add(Heading($"{jobLabels[j]}    /    {rows.Length} of {desk.Seats[j]}"));
            foreach(var g in rows.GroupBy(x=>x.Key)){
                var r=g.First();var card=Col(PalHead(r.Card,$"{g.Count()} × {r.Label}   ·   Lv {r.E.Level}",r.Where),
                    Note($"{r.E.Active*60:N1} min/h   ·   {r.E.Coverage:P0} buff   ·   {g.Sum(x=>x.E.Meals):N2} meals/h   ·   {g.Sum(x=>x.Books)} books    /    "+string.Join(", ",s.Projected?r.Build:r.Current),Ink));
                if(!s.Projected)card.Add(Note("Breeding target   ·   "+string.Join(", ",r.Build),Mint));
                foreach(var e in r.Effects)card.Add(Note(e));
                card.Add(Buttons(Small("Upgrade plan",()=>QuoteWorker(r)),TargetButton(WorkerTarget(r)),WikiButton(r.Card),r.Pal==null?null:Small("Find Pal",()=>FindOwned(r.Pal))));
                main.Add(Block(card));
            }
            if(rows.Length<desk.Seats[j])main.Add(Note("There aren’t enough eligible Pals in this roster to fill the job.",Gold));
        }
    }

}

