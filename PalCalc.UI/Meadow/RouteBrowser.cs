using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using static Meadow.UI;
namespace Meadow;

internal partial class Planner {
    const string Guided="Farming runs";
    Action<string,bool> chooseRun;
    void Farm(string code){
        SelectPage(Routes,false);chooseRun?.Invoke(code,true);
    }
    TravelPrefs RouteAccess {
        get {
            if(!prefsBook.Travel.TryGetValue(deskFile,out var profile)){
                // Legacy exclusions are a starting point for each new profile.
                prefsBook.Travel[deskFile]=profile=new(){Excluded=new(prefsBook.Locked)};
            }
            return profile;
        }
    }
    TravelAccess AllowedTravel(){
        var scan=storeData;
        var player=scan is {SingleSelection:true, Evidence.Count:1}?scan.Evidence[0]:null;
        return new(atlas.Routes,RouteAccess,player?.Travel,player?.TravelRecords);
    }
    void ClearTrip(){
        navigating?.Cancel();itinerary?.Guide?.Watch.Stop();itinerary=null;
    }
    void PinStart(Spot point){
        ClearTrip();routeStart=point;
        var profile=RouteAccess;
        profile.Start=point?.Id??"";
        if(point?.Kind=="Coordinate"){
            profile.Start="coords";profile.Coordinates=point.Coords;
        }
        Remember();
    }
    void SetTravel(Spot p,bool available){
        var profile=RouteAccess;
        profile.Excluded.Remove(p.Id);profile.Included.Remove(p.Id);
        if(available)profile.Included.Add(p.Id);
        else {
            profile.Excluded.Add(p.Id);
            if(profile.Start==p.Id){profile.Start="";routeStart=null;}
        }
        ClearTrip();Remember();
    }

    void ManageStatues(string world,bool sky){
        var profile=RouteAccess;
        var win=new Window{Owner=Window.GetWindow(host),Title="Available statues",Width=560,Height=650,
            MinHeight=420,MinWidth=400,Background=B(Bg),WindowStartupLocation=WindowStartupLocation.CenterOwner};
        var layout=new DockPanel().Sp(18);
        var top=layout.Place(Col(T("Available statues",21,Ink,true)),Dock.Top);
        var status=Note("",Mint);
        var rows=Col();
        string query="";
        void Draw(){
            var access=AllowedTravel();
            var selected=access.For(world,sky).ToHashSet();
            var points=atlas.Routes.Statues.Where(p=>p.World==world&&RunCatalog.Sky(p)==sky).ToArray();
            status.Text=$"{(sky?"Sunreach":WorldLabel(world))}    ·    {selected.Count} of {points.Length} enabled    ·    {points.Count(p=>access.Scanned.Contains(p.Id))} scanned";
            rows.Children.Clear();
            foreach(var p in points.Where(p=>p.Matches(Fold(query),Spot.ParseCoords(query)))){
                string tag=profile.Excluded.Contains(p.Id)?"excluded":profile.Included.Contains(p.Id)?"added":access.Scanned.Contains(p.Id)?"scanned":"";
                var row=rows.Add(new DockPanel());
                row.Place(Note(p.Coords+(tag.Length>0?"    "+tag:""),Dim,12),Dock.Right);
                row.Add(Tick(p.Name,selected.Contains(p),enabled=>{SetTravel(p,enabled);Draw();}));
            }
        }
        top.Add(Form("Travel access",Pick(new[]{"Auto · Use my save if available","Unlocked statues plus any I add","All statues except those I uncheck","Only statues I check"},profile.Mode,i=>{
            profile.Mode=i;ClearTrip();Remember();Draw();
        })));
        top.Add(Note("Meadow uses these statues to choose a starting point and plan fast travel for the selected players. If Auto can’t find your unlocks, it uses every statue you haven’t unchecked."));
        Field("Search by name or coordinates",s=>{query=s;Draw();},out var frame);
        top.Add(frame);top.Add(status);
        layout.Place(Buttons(Small("Done",()=>win.Close(),true),Small("Reset choices for this region",()=>{
            foreach(var p in atlas.Routes.Statues.Where(p=>p.World==world&&RunCatalog.Sky(p)==sky)){
                profile.Included.Remove(p.Id);profile.Excluded.Remove(p.Id);
            }
            ClearTrip();Remember();Draw();
        })),Dock.Bottom);
        layout.Add(Scroll(rows));win.Content=layout;Draw();win.ShowDialog();
    }

    FrameworkElement BrowseRuns(Action<FarmRun> choose,out Action refresh){
        Action update=null;
        string query="";int group=0,stage=0,page=0;bool favorites=false;
        var groups=new[]{"All methods"}.Concat(RunCatalog.Runs.Select(x=>x.Category).Distinct().Order()).ToArray();
        string[] stages=["All stages","Early","Mid","Late","End"];
        var list=Col();var head=Col(T("Find a farming run",22,Ink,true),
            Note("Pick a run for a walkthrough and numbered steps. Meadow compares your available starts."));
        Field("Search for an item, Pal, place or activity",s=>{query=s;page=0;update();},out var search);
        head.Add(search.Sp(0,5,0,9));
        head.Add(Cells(Pick(groups,0,i=>{group=i;page=0;update();}),Pick(stages,0,i=>{stage=i;page=0;update();}),
            Tick("Favorites",false,b=>{favorites=b;page=0;update();})));
        var info=Note("",Mint);
        var nav=head.Add(new DockPanel().Sp(0,7,0,0));
        var next=nav.Place(Small("Next  ›",()=>{page++;update();}),Dock.Right);
        var prev=nav.Place(Small("‹  Back",()=>{page--;update();}),Dock.Right);
        nav.Add(info);
        var body=new DockPanel();
        body.Place(Block(head),Dock.Top);
        var scroll=body.Add(Scroll(list));
        var items=RunCatalog.Runs.Select(r=>(run:r,stops:atlas.Routes.Stops(r))).Select(x=>(x.run,x.stops,
            text:Fold(x.run.Keywords+" "+x.run.Method+" "+string.Join(" ",x.stops.Select(p=>p.Name))+" "+x.run.Key))).ToArray();
        void Draw(){
            var words=query.Split(' ',StringSplitOptions.RemoveEmptyEntries).Select(Fold).ToArray();
            var a=items.Where(x=>(stage==0||x.run.Stage==stages[stage])&&(group==0||x.run.Category==groups[group])&&
                (!favorites||prefsBook.FavoriteRuns.Contains(x.run.Key))&&words.All(w=>x.text.Contains(w)))
                .OrderByDescending(x=>prefsBook.FavoriteRuns.Contains(x.run.Key)).ToArray();
            const int size=8;
            page=Math.Clamp(page,0,Math.Max(0,(a.Length-1)/size));
            prev.IsEnabled=page>0;next.IsEnabled=a.Length>(page+1)*size;
            info.Text=a.Length==0?"No runs found. Try a different search or clear a filter.":$"{page*size+1}–{Math.Min((page+1)*size,a.Length)} of {a.Length} runs";
            list.Children.Clear();scroll.ScrollToTop();
            foreach(var (run,stops,_) in a.Skip(page*size).Take(size)){
                bool pinned=prefsBook.FavoriteRuns.Contains(run.Key);
                var line=new DockPanel();
                line.Place(Small(pinned?"★":"☆",()=>{
                    if(!prefsBook.FavoriteRuns.Remove(run.Key))prefsBook.FavoriteRuns.Add(run.Key);
                    Remember();Draw();
                },pinned).Tip(pinned?"Remove favorite":"Save favorite"),Dock.Right);
                string count=run.Bounty?$"{stops.Sum(x=>x.Tokens)} tokens":run.Visitor?"Base survey":$"{stops.Length} stop{(stops.Length==1?"":"s")}";
                var details=Col(T(run.Stage.ToUpperInvariant()+"    /    "+run.Area+"    ·    "+count,11,Mint,true),
                    T(run.Title,16,Ink,true,true).Sp(0,3,0,4),T(run.Tip,12.5,Dim,false,true)).Sp(1,9,1,9);
                var open=Btn(details,()=>choose(run),Card,Line,12,0).Sp(0,0,7,8);
                open.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                open.IsEnabled=stops.Length==run.Ids.Length;
                if(!open.IsEnabled)open.Tip("The local map is missing some of this run’s stops.");
                System.Windows.Automation.AutomationProperties.SetName(open,"Plan "+run.Title);
                line.Add(open);list.Add(line);
            }
            if(page==0)foreach(var s in prefsBook.Routes.TakeLast(5).Reverse())list.Add(Block(Note(s,Ink)));
        }
        refresh=update=Draw;Draw();return body;
    }

    void RunDetails(StackPanel content,FarmRun run,Action redraw){
        if(run==null)return;
        var meta=Col(T(run.Stage.ToUpperInvariant()+"    /    "+run.Area+"    /    "+run.Category,12,Mint,true));
        if(run.Visitor){
            var site=atlas.Routes.Stops(run).FirstOrDefault();
            if(site!=null){
                meta.Add(T("Check the base site at "+site.Coords,15,Mint,true));
                var links=meta.Add(Buttons(Small("View site",()=>Locate(site))));
                if(run.Key=="V1"){
                    links.Add(Small("View reported spawn",()=>Locate(RunCatalog.VisitorLookout)));
                    meta.Add(Note("Face east-southeast. The gold marker shows where players have seen merchants appear, about 132 m away. You can stay at the base.",Gold));
                }
                meta.Add(Note("Try this at a spare base. Some players report better luck at base level 22 or higher, but results vary. You can still get raids and ordinary visitors."));
                meta.Add(Heading("Legendary merchants you have"));
                var roles=meta.Add(new WrapPanel());
                foreach(var role in RunCatalog.Roles)roles.Add(Tick(role,prefsBook.Merchants.Contains(role),on=>{
                    if(on)prefsBook.Merchants.Add(role);else prefsBook.Merchants.Remove(role);Remember();
                }).Sp(0,4,16,4));
            }
        }
        var actions=meta.Add(new WrapPanel());
        actions.Add(Small(prefsBook.FavoriteRuns.Contains(run.Key)?"★  Saved":"☆  Favorite",()=>{
            if(!prefsBook.FavoriteRuns.Remove(run.Key))prefsBook.FavoriteRuns.Add(run.Key);
            Remember();redraw();
        }));
        string item=run.Category switch{
            "Flowers"=>"Beautiful Flower","Mimog"=>"Dog Coin","Relics"=>"Glistening Ancient Relic",
            _ when run.Key=="W5"||run.Key.StartsWith("W1.")=>"Glistening Ancient Relic",
            _ when run.Title.Contains("Paldium")=>"Paldium Fragment",
            _ when run.Title.Contains("Soralite")=>"Soralite",
            _ when run.Title.Contains("Paloxite")=>"Paloxite",
            _ when run.Title.Contains("Crude Oil")=>"Crude Oil",
            _ when run.Title.Contains("Ore")=>"Ore",
            _ when run.Category=="Pal drops"=>run.Loot,
            _=>run.Title.Split(" · ")[0].Split(" + ")[0]};
        var offer=Book8.Trades.Where(o=>o.Name==item&&!o.Pal&&o.Currency=="Gold Coin").OrderBy(o=>(double)o.Price/o.Qty).FirstOrDefault();
        if(offer!=null)actions.Add(Small($"Compare offers · {offer.Price:N0} gold / {offer.Qty}",()=>PriceCheck(item)));
        var expedition=Book8.Expeditions.Where(e=>e.Drops.ContainsKey(item)).OrderByDescending(e=>e.Drops[item]/e.Minutes).FirstOrDefault();
        if(expedition!=null)actions.Add(Small("Compare expeditions",()=>ToExpeditions(item))
            .Tip($"{expedition.Name} · about {expedition.Drops[item]:0.#} per {expedition.Minutes} min. {expedition.Unlock}"));
        if(item=="Beautiful Flower")meta.Add(Note("Check the price when the caravan arrives. Stock varies and players have reported different prices."));
        content.Add(meta);
    }
}
