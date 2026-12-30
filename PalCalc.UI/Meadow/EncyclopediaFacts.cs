using PalCalc.UI.ViewModel.Mapped;
using S10=Meadow.Signals10;
using System.IO;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Documents;
using System.Windows.Media.Imaging;
using System.Windows.Controls.Primitives;
using System.Text.RegularExpressions;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using PalCalc.Model;
using static Meadow.UI;

namespace Meadow;
internal partial class Planner {

    static string FactColor10(string name,string text){
        if(name=="Stage")return S10.Stage(text);
        if(name is "Elements" or "After shift")return S10.Element(text.Split(' ')[0]);
        if(name=="Level"&&int.TryParse(text,out var lv))return lv>=75?S10.Red:lv>=55?S10.Orange:lv>=35?S10.Gold:S10.Green;
        if(name=="Weak to"||name=="Then weak to")return S10.Green;
        return Ink;
    }
    void Header10(StackPanel main,FieldCard c){
        if(c.Section=="Map"||c.Group=="Unlisted save item")return;
        Index10();string key=CardKey(c);
        var tools=Buttons();
        if(activeTab!=Wiki)tools.Add(Small("Encyclopedia",()=>Read10(c)));
        tools.Add(Small(Shelf.Notes.ContainsKey(key)?"Edit note":"Add note",()=>Note10(c)));
        tools.Add(Small("Collections",()=>Collections10(c)));
        if(activeTab!=Wiki)tools.Add(Small("Compare entries",()=>CompareArticles10(key)));
        if(c.Section!="Pals")tools.Add(Picture10(c));
        var art=ArtCache10.Source(c);
        if(art.StartsWith("File:",StringComparison.Ordinal))tools.Add(WikiButton(WikiLink.Search(art,true),"Image source"));
        main.Add(tools);
        if(c.Section=="Pals"&&c.Id==HatchGuide.Golden)main.Add(HatchPanel(false));
        if(c.Section=="Guide"&&HatchGuide.Missions.FirstOrDefault(q=>q.Id==c.Id) is {} mission)QuestSteps(main,mission);
        if(Shelf.Notes.TryGetValue(key,out var entry))main.Add(Block(Col(T("My note",13,Mint,true),T(entry,Reader.Size,Ink,false,true))));
        if(c.Section!="Wiki"){
            var imported=Resolve10(c.Name).FirstOrDefault(w=>w.Section=="Wiki");
            if(imported!=null){
                var body=Col();var more=ExpandArea("Read the saved wiki article",body);
                more.Expanded+=(s,e)=>{if(body.Children.Count!=0)return;body.Add(Tag10(imported,"Open full article"));RenderWiki10(body,imported);};
                main.Add(more);
            }
        }else{
            var local=Resolve10(c.Name).Where(w=>w.Section!="Wiki").Select(w=>Tag10(w,ArticleLabel(w))).ToArray();
            if(local.Length>0){main.Add(Heading("In Meadow"));main.Add(Buttons(local));}
        }
        if(c.Section=="Pals"){
            var types=Buttons();
            foreach(string t in c.Group.Split('•',StringSplitOptions.TrimEntries))types.Add(T(t,14,S10.Element(t),true).Sp(0,0,12,5));
            var names=c.Group.Split('•',StringSplitOptions.TrimEntries);
            string weak=string.Join(", ",elements8.Where(e=>ElementRate(e,names)>1));
            if(weak!="")types.Add(T("Weak to "+weak,13,Dim,false,true));
            main.Add(types);
            Owned10(main,c);
        }
        if(c.Section=="Items"){
            var variants=Resolve10(c.Name).Where(x=>x.Section=="Items"&&x.Id!=c.Id).ToArray();
            if(variants.Length>0)main.Add(Buttons(variants.Select(v=>Tag10(v,v.Rarity==""?v.Name:v.Rarity+" · "+v.Name)).ToArray()));
            Readiness10(main,c);
        }
        if(c.Section is "Pals" or "Items")Acquisition10(main,c);
        if(c.Group=="Vendor")Merchant10(main,c);
        if(c.Group=="Active skill"){
            var type=Regex.Match(c.Note,@"Element\s+(\w+)").Groups[1].Value;
            if(type!="")main.Add(T(type,15,S10.Element(type),true).Sp(0,5,0,5));
        }
        if(c.Group=="Farming run"){
            var run=RunCatalog.Runs.First(r=>r.Key==c.Number);
            var points=atlas.Routes.Stops(run).ToArray();
            main.Add(Buttons(Small("Build this run",()=>Farm(run.Key),true),T(run.Stage+" game   ·   "+run.Area,14,S10.Stage(run.Stage),true)));
            if(points.Length>0)main.Add(ExpandArea("Mapped stops",Col(points.Select(point=>Buttons(Small(Cut10(point.Name,34),()=>Locate(point)).Tip(RunGuide.At(run,point)),Coords99(point))).ToArray())));
        }
        if(c.Id.StartsWith("boss/")&&int.TryParse(c.Id[5..],out int number)){
            main.Add(Small("Plan this encounter",()=>{
                pendingBattle?.Cancel();paint.Remove(BattleTab);startEncounter10=number;SelectPage(BattleTab);
            },true));
        }
        if(c.Id.StartsWith("tech/")&&int.TryParse(c.Id[5..],out int rank)&&rank>=0&&rank<Book8.Progress.Length){
            var m=Book8.Progress[rank];Tech10(main,m);
            var row=Checklist().FirstOrDefault(r=>r.Source==m);
            main.Add(Buttons(Small("Progress",()=>SelectPage(ProgressTab)),row==null?null:Small("Track unlock",()=>AppendTask(MarkTask(row)))));
            var products=Resolve10(m.Name).Where(x=>x.Section=="Items").ToArray();
            if(products.Length>0)main.Add(Buttons(products.Select(x=>Tag10(x)).ToArray()));
            foreach(var part in m.Cost){
                if(atlas.Goods.TryGetValue(part.Key,out var good))main.Add(Tag10(good,$"{part.Value:N0} × {good.Name}"));
                else main.Add(Rich10($"{part.Value:N0} × {part.Key}",c));
            }
        }
    }
    int startEncounter10;
    void Owned10(StackPanel main,FieldCard c){
        if(live==null)return;
        var own=roster.Where(r=>Species(r.Pal)==c.Id).OrderByDescending(r=>Ivs(r.Pal).Sum()).ThenByDescending(r=>Stars(r.Pal))
            .ThenByDescending(r=>r.Pal.Level).ToList();
        if(own.Count==0){main.Add(Note("None in this selection. Check habitats or plan a breeding path.",Dim));return;}
        var best=own.First();var pal=best.Pal;var ivs=Ivs(pal);
        var panel=Col(T($"Highest IV total   ·   {best.Name}",16,Ink,true,true),
            Note($"{own.Count} owned    ·    Level {pal.Level}    ·    {Stars(pal)} ★    ·    {best.Where}"));
        var tags=Buttons();
        for(int i=0;i<3;i++){
            string label=new[]{"HP","Attack","Defense"}[i];
            tags.Add(T($"{label}   {ivs[i]}",14,ivs[i]==100?S10.Green:Ink,true).Sp(0,4,16,4));
        }
        panel.Add(tags);panel.Add(Note(string.Join("   ·   ",Skills(pal)),Ink));
        var tasks=CurrentMission()?.Tasks.Where(t=>t.Kind=="Pal"&&t.Id==c.Id&&t.Traits?.Length>0).ToArray()??[];
        var desired=tasks.SelectMany(t=>t.Traits).ToList();
        if(spec?.TargetPal?.ModelObject?.InternalName==c.Id)
            desired.AddRange(req.AsModelEnumerable().Select(t=>t.Name??t.InternalName));
        if(desired.Count>0){
            var missing=desired.Distinct().Where(t=>!Skills(pal).Contains(t,FieldData.CI)).ToArray();
            panel.Add(Note(missing.Length==0?"Matches the passives on your targets.":"Still needed for your targets    ·    "+string.Join(", ",missing),missing.Length==0?S10.Green:S10.Orange));
        }
        if(ivs.Any(v=>v<100))panel.Add(Note($"{300-ivs.Sum()} IV points below a perfect roll. Check upgrade costs or try another breeding path.",Dim));
        panel.Add(Buttons(Small("Find",()=>FindOwned(pal)),Small("Compare",()=>CompareOwned(pal)),Small("Check upgrades",()=>GoUpgrade(pal))));
        main.Add(Block(panel));
    }
    void Tech10(StackPanel panel,Milestone tech){
        bool unlocked=tech.SaveId!=null&&storeData?.Unlocks.Contains(tech.SaveId)==true;
        bool checkedAll=storeData is {SingleSelection:true,VerifiedPlayers:>0}&&tech.SaveId!=null&&tech.Group=="Technology";
        string status=unlocked?"✓ Unlocked":checkedAll?"Not found in your unlocks":"Unlock unknown";
        panel.Add(Note(tech.Group+"    ·    "+tech.Hint+"    ·    "+status,unlocked?S10.Green:checkedAll?S10.Orange:S10.Grey));
    }
    void Readiness10(StackPanel main,FieldCard c){
        bool has=atlas.Methods.TryGetValue(c.Id,out var methods);
        string blueprint="Blueprint_"+c.Id;
        if(atlas.Goods.TryGetValue(blueprint,out var schematic)){
            long? n=Amount10(blueprint);
            main.Add(Buttons(Tag10(schematic),T(n==null?"Schematic unknown":n>0?"✓ Schematic found":"No schematic scanned",13,n==null?S10.Grey:n>0?S10.Green:S10.Orange,true,true)));
        }
        if(c.Id.StartsWith("Blueprint_")&&atlas.Goods.TryGetValue(c.Id[10..],out var product))main.Add(Buttons(Tag10(product,"Makes "+ArticleLabel(product))));
        var tech=Book8.Progress.FirstOrDefault(m=>m.Group=="Technology"&&m.SaveId==c.Id);
        if(tech!=null)Tech10(main,tech);
        else if(schematic!=null&&Book8.Progress.FirstOrDefault(m=>m.Group=="Technology"&&m.Name==c.Name) is {} basic){
            main.Add(Note("Base item technology    ·    Schematic requirements may differ.",Dim));Tech10(main,basic);
        }
        if(!has||methods.Length==0)return;
        int selected=prefsBook.Recipes.GetValueOrDefault(c.Id);
        var panel=Col();var content=Col();
        if(methods.Length>1)panel.Add(Pick(methods.Select((m,i)=>$"Recipe {i+1}    ·    {string.Join(", ",m.At)}"),Math.Clamp(selected,0,methods.Length-1),Show));
        panel.Add(content);
        void Show(int i){
            content.Children.Clear();var m=methods[i];
            var needs=m.Cost.Select(k=>(Item:atlas.Goods[k.Key],Want:k.Value,Have:Amount10(k.Key))).ToList();
            var missing=needs.Where(x=>x.Have<x.Want).ToArray();
            double progress=needs.Sum(x=>Math.Min(x.Have??0,x.Want))/(double)needs.Sum(x=>(long)x.Want);
            content.Add(T(StockKnown10?$"Materials   ·   {Math.Floor(progress*100)}% by quantity   ·   {missing.Length} short":"Materials   ·   Storage unknown",
                16,StockKnown10?S10.Supply((long)(progress*100),100).Color:S10.Grey,true,true));
            content.Add(Note($"One batch makes {m.Qty:N0}    ·    {string.Join(", ",m.At)}",Ink));
            foreach(var need in needs){
                var status=S10.Supply(need.Have,need.Want);
                var row=Buttons(Tag10(need.Item),T($"{need.Have?.ToString("N0")??"?"} / {need.Want:N0}   ·   {status.Text}",13,status.Color,true,true).Sp(1,0,6,5));
                if(need.Have<need.Want)row.Add(Source10(need.Item));
                content.Add(row);
            }
            content.Add(Buttons(Small("Plan crafting",()=>{
                prefsBook.Recipes[c.Id]=i;Remember();CraftGoal(c.Id,m.Qty);
            },true),Small("Track this batch",()=>AppendTask(ItemTask(c,m.Qty))),
                missing.Length==0?null:Small("Farm missing materials",()=>Missing10(missing.Select(x=>x.Item).ToArray()))));
            if(!StockKnown10)content.Add(Note("Scan a save to see shortages. You can still plan an order manually."));
            else content.Add(Note("Based on scanned supplies. Craft can also apply manual stock and recipe choices."));
        }
        Show(Math.Clamp(selected,0,methods.Length-1));main.Add(Block(panel));
    }
    Button Source10(FieldCard c){
        if(RunCatalog.Source(c.Id) is {} route)return Small("Farm",()=>Farm(route));
        if(FieldData.Nodes.TryGetValue(c.Id,out var group))return Small("Route",()=>UseSource(group));
        if(atlas.Methods.ContainsKey(c.Id))return Small("Craft",()=>SetOrder(c.Id));
        if(Book8.Trades.Any(t=>!t.Pal&&t.Name==c.Name))return Small("Offers",()=>PriceCheck(c.Name));
        return Small("Sources",()=>Read10(c));
    }
    void Missing10(FieldCard[] items){
        var w=Popup99("Missing materials",580,535);
        var panel=Col(Heading("Choose a material"),Note("Choose a run or map source when available. For crafted parts, open the recipe to see the raw materials."));
        foreach(var c in items){
            var name=Tag10(c);var button=Source10(c);
            panel.Add(Buttons(name,button).Sp(0,10));
        }
        w.AddHandler(Button.ClickEvent,new RoutedEventHandler((s,e)=>w.Close()));
        w.Content=Scroll(panel.Sp(18,12,18,20));w.ShowDialog();
    }
    void Merchant10(StackPanel main,FieldCard c){
        var quotes=Book8.Trades.Where(t=>t.Shop==c.Name).ToArray();
        var site=Fold(c.Name) switch{
            var name when name.Contains("smallsettlement")=>"T1",
            var name when name.Contains("duneshelter")=>"T2",
            var name when name.Contains("medalmerchant")=>"T7",_=>null};
        if(site!=null){
            var run=RunCatalog.Runs.Single(r=>r.Key==site);
            main.Add(Buttons(Small(run.Title,()=>Farm(site),true)));
            foreach(var loc in atlas.Routes.Stops(run).Take(6))
                main.Add(Buttons(Small(loc.Name+"   ·   "+loc.Coords,()=>Locate(loc)),Coords99(loc)));
        }else main.Add(Note("There’s no fixed map location linked to this shop list. Merchant stock and visitors can change.",S10.Orange));
        main.Add(Buttons(Small("Browse merchant runs",()=>Go(Wiki,"Merchant checks")),Small("Legendary visitors",()=>Farm("V1"))));
        if(quotes.Length==0)return;
        var rows=quotes.Select(x=>new[]{x.Name,x.Qty.ToString(),x.Price.ToString(),x.Currency}).ToList();
        main.Add(Heading("Buying from this shop"));
        main.Add(Table10(["Item or Pal","Quantity","Price","Currency"],rows,(r,i)=>i==0?Rich10("[["+r[0]+"]]",c):T(r[i],14,i==2?S10.Gold:Ink,false,true)));
    }
    void Acquisition10(StackPanel main,FieldCard c){
        string saved=SavedOpt("quote|"+c.Id,"");
        if(saved!="")main.Add(Note("Your saved sale price    ·    "+saved+" gold each",S10.Green));
        var offers=Book8.Trades.Where(x=>x.Name==c.Name&&x.Pal==(c.Section=="Pals")).OrderBy(x=>x.Currency).ThenBy(x=>x.Price/(double)x.Qty).ToArray();
        if(offers.Length>0){
            var pane=Col();
            foreach(var offer in offers){
                var shop=atlas.HandbookPages.FirstOrDefault(x=>x.Group=="Vendor"&&x.Name==offer.Shop);
                pane.Add(Buttons(shop==null?Small(offer.Shop,()=>PriceCheck(c.Name)):Tag10(shop),T($"Buy {offer.Qty:N0} for {offer.Price:N0} {offer.Currency}",14,S10.Gold,true,true)));
            }
            if(c.Section=="Items"&&Resolve10(c.Name).Count(x=>x.Section=="Items")>1)pane.Add(Note("Shop references match by name. Check the exact rarity before buying.",S10.Orange));
            main.Add(ExpandArea("Merchant offers    ·    "+offers.Length,pane,true));
        }
        string suggested=RunCatalog.Source(c.Id);
        var runs=RunCatalog.Runs.Where(r=>r.Key==suggested||c.Id=="WorldTreeRelic_05"&&(r.Category=="Relics"||r.Key=="W5"||r.Key.StartsWith("W1."))||
            (c.Name.Length>=3&&Regex.IsMatch(r.Title,@"(?<!\w)"+Regex.Escape(c.Name)+@"(?!\w)",RegexOptions.IgnoreCase)))
            .OrderBy(r=>Array.IndexOf(new[]{"Early","Mid","Late","End"},r.Stage)).ThenBy(r=>r.Title).ToList();
        if(runs.Count!=0){
            var box=Col();
            foreach(var r in runs){
                var row=new DockPanel();
                row.Place(Small("Start",()=>Farm(r.Key)),Dock.Right);
                row.Place(T(r.Stage,13,S10.Stage(r.Stage),true).Sp(0,0,9,5),Dock.Left);
                var b=Btn(T(r.Title,13,Ink,false,true),()=>Read10(cards10["Guide-run/"+r.Key]),Card,Line,9,50).Sp(0,0,6,5);
                b.HorizontalContentAlignment=HorizontalAlignment.Left;row.Add(b);box.Add(row);
            }
            main.Add(ExpandArea("Related runs    ·    "+runs.Count,box,runs.Count<=4));
        }
    }
}
