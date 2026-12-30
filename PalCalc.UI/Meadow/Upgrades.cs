using System;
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
internal partial class Planner{
    static readonly string[] fruitIds=["Fruit_hp_01","Fruit_attack_01","Fruit__defense_01"];
    static readonly string[] soulIds=["PalUpgradeStone","PalUpgradeStone2","PalUpgradeStone3","PalUpgradeStone4"];
    static readonly string[] attrs=["Health","Attack","Defense","Work speed"];
    FrameworkElement ImplantBox(Action refresh){
        var pane=Col();
        var frame=ExpandArea("Reusable implants",pane);
        void Fill(){
            pane.Children.Clear();
            pane.Add(Note("Check the reusable implants you own. Meadow also counts the ones in your save and any amounts you entered in Craft. Hover over an implant to see who sells it, its price and the surgery fee."));
            foreach(var item in atlas.Items.Where(x=>PassiveCatalog.Implants.TryGetValue(x.Id,out var t)&&!Consumable(t)).OrderBy(x=>x.Name)){
                var implant=PassiveCatalog.Implants[item.Id];var name=implant.Name;var key=Fold(name);
                bool inStock=StockCount(item.Id)>0;
                var check=Tick(name+(inStock?"  ·  in stock":""),inStock||desk.Implants.Contains(key),yes=>{
                    if(yes)desk.Implants.Add(key);else desk.Implants.Remove(key);PersistDesk();refresh();
                });
                check.IsEnabled=!inStock;check.Tip(PassiveCatalog.Surgery(implant));ToolTipService.SetShowOnDisabled(check,true);pane.Add(check);
            }
        }
        frame.Expanded+=(s,e)=>Fill();
        return frame.Sp(0,9,0,12);
    }
    FrameworkElement UpgradePage(){
        var left=TitleBar("Upgrade planner","Start with a species or choose one of your own Pals in Pal Finder or the Palbox.");
        var right=Col();var scroll=Scroll(right);
        var options=atlas.Pals.Where(p=>portraits.ContainsKey(p.Id)).OrderBy(p=>p.Name).ToArray();
        var card=options.FirstOrDefault(c=>c.Id==plannedSpecies)??options.FirstOrDefault(x=>x.Name=="Wistella")??options.First();
        var choice=Pick(options.Select(c=>c.Name),Array.IndexOf(options,card),i=>GoUpgrade(null,null,options[i].Id));
        left.Add(Form("Species",choice));
        var picker=left.Add(Col());
        var quoteFrom=workerQuote;workerQuote=null;
        bool worker=plannedJob>=0;
        bool combat=!worker&&plannedBuild!=null;
        var stars=Pick(Enumerable.Range(0,5).Select(i=>i+" ★"),quoteFrom?.Input.Stars??4);
        var trust=Pick(Enumerable.Range(0,11).Select(i=>i.ToString()),quoteFrom?.Input.Trust??plannedTrust);
        var points=Edit("",9,"Current Trust points (optional)");
        var copies=Edit("",4,"Copies already used toward the next star");
        left.Add(Cells(Form("Target stars",stars),Form("Target Trust",trust)));
        left.Add(Cells(Form("Trust points now",points),Form("Copies used",copies)));
        left.Add(Note("Leave fields blank to use your save. For the next star, enter only the copies you’ve already put into the Condenser."));
        var iv=Enumerable.Range(0,3).Select(i=>Edit(worker?"0":"100",3,"Target "+attrs[i]+" IV")).ToArray();
        left.Add(Heading("Target IVs"));
        left.Add(Cells(iv.Select((f,i)=>Form(attrs[i],f)).ToArray()));
        left.Add(Heading("Soul ranks"));
        var ranks=Enumerable.Range(0,4).Select(i=>Edit((worker&&i<3||combat&&i==3)?"0":(quoteFrom?.Input.Souls??20).ToString(),2,"Rank "+attrs[i])).ToArray();
        for(int i=0;i<4;i+=2)left.Add(Cells(Form(attrs[i],ranks[i]),Form(attrs[i+1],ranks[i+1])));
        left.Add(Heading("Handbook goals"));
        var levels=new Dictionary<int,TextBox>();
        foreach(int i in Enumerable.Range(0,12).Where(i=>Base(card,i)>0)){
            int target=quoteFrom!=null?(i==quoteFrom.Job?Math.Max(0,quoteFrom.E.Level-quoteFrom.Input.Plus):0):combat||worker&&i!=plannedJob?0:10;
            var e=levels[i]=Edit(target.ToString(),2,jobLabels[i]);
            left.Add(Form(jobLabels[i],e));
        }
        left.Add(Note("Set a goal to 0 to skip it. Meadow estimates how many handbooks you need from permanent work levels and expected star bonuses."));
        left.Add(Heading("Desired passives"));
        var names=Modes("Keep this slot",Traits.Values.Where(t=>PassiveCatalog.Legal(card.Id,t.Name)||Donors.Held(t,card.Id)||Donors.Get(card.Id,t)!=null).Select(t=>t.Name).Distinct().Order());
        var passives=Enumerable.Range(0,4).Select(i=>Pick(names,Math.Max(0,Array.FindIndex(names,t=>Fold(t)==Fold(plannedBuild?.ElementAtOrDefault(i)))))).ToArray();
        foreach(var c in passives)left.Add(c.Sp(0,0,0,5));
        if(plannedBuild?.Any(n=>!names.Any(t=>Fold(t)==Fold(n)))==true)left.Add(Note("Unavailable here · "+string.Join(", ",plannedBuild.Where(n=>!names.Any(t=>Fold(t)==Fold(n)))),Gold));
        bool use=true;var errors=Note("",Gold);
        left.Add(ImplantBox(Draw));
        var supplies=left.Add(Tick("Use supplies from my save",true,b=>{use=b;Draw();}));
        left.Add(Small("Calculate costs",()=>{Draw();scroll.ScrollToTop();},true));
        left.Add(errors);
        foreach(var c in passives.Append(stars).Append(trust))c.SelectionChanged+=(s,e)=>Draw();
        foreach(var e in levels.Values.Concat(iv).Concat(ranks).Append(points).Append(copies))e.KeyDown+=(s,a)=>{if(a.Key==Key.Enter)Draw();};
        void Draw(){
            right.Children.Clear();picker.Children.Clear();errors.Text="";
            var ownedRows=roster.Where(r=>Species(r.Pal)==card.Id&&KeyOf(r.Pal)!="").OrderByDescending(r=>r.Pal.Level).ThenBy(r=>r.Where).ToList();
            var row=ownedRows.FirstOrDefault(r=>KeyOf(r.Pal)==currentPlanKey);
            if(ownedRows.Count>0||currentPlanKey!=null)picker.Add(Form("Choose a Pal",Pick(Modes("New Pal",ownedRows.Select(r=>$"{(r.Pal.IsAlpha==true?"Alpha   ·   ":"")}Lv {r.Pal.Level}   ·   {r.Where}  ·  {r.Name}")),row==null?0:ownedRows.IndexOf(row)+1,i=>{
                currentPlanKey=i==0?null:KeyOf(ownedRows[i-1].Pal);points.Clear();copies.Clear();Draw();
            })));
            if(currentPlanKey!=null&&(row==null||ownedRows.Count(r=>KeyOf(r.Pal)==currentPlanKey)!=1)){
                right.Add(Banner("Couldn’t find this Pal","Pick one of your Pals or start with a new one.",Gold));right.Add(Small("Start with a new Pal",()=>GoUpgrade(null,null,card.Id)));return;
            }
            var pal=row?.Pal;var meta=Meta(pal);
            foreach(var box in passives)box.Tip(box.SelectedIndex>0?Source(card.Id,names[box.SelectedIndex],pal,inventory:use).Tip:"Keep this slot as it is.");
            var code=portraits[card.Id].ModelObject;
            var requirements=new Dictionary<string,long>(FieldData.CI);
            void Add(string item,long qty){if(qty>0)requirements[item]=requirements.GetValueOrDefault(item)+qty;}
            long Stock(string id)=>StockCount(id,use);
            try{
                int from=Stars(pal),goal=Math.Max(from,stars.SelectedIndex);
                var readCredit=TrainingMath.Credit(from,meta);
                int credit=copies.Text.Length==0?readCredit??0:Integer(copies.Text,0,from>=4?0:TrainingMath.Need(from,from+1)-1,"Copies used");
                int needed=TrainingMath.Need(from,goal,credit);
                int xp=points.Text==""?Math.Max(0,meta?.Points??0):Integer(points.Text,0,1000000,"Trust");
                int remaining=Math.Max(0,TrainingMath.Trust[trust.SelectedIndex]-xp);
                var existing=Skills(pal).ToList();
                string[] requested=passives.Where(c=>c.SelectedIndex>0).Select(c=>names[c.SelectedIndex]).ToArray();
                if(requested.Distinct().Count()!=requested.Length)throw new ArgumentException("Pick a different passive for each slot.");
                if(card.Id=="WorldTreeDragon"&&requested.Length==4&&!requested.Contains("Homeostasis"))
                    throw new ArgumentException("Leave one slot for Homeostasis on Astralym.");
                // Preserve desired traits already learned before filling extra slots.
                var final=requested.Concat(existing.OrderByDescending(n=>n=="Homeostasis").Where(x=>!requested.Any(n=>Fold(n)==Fold(x)))).Take(4).ToArray();
                bool alpha=pal?.IsAlpha==true||pal==null&&quoteFrom?.Alpha==true&&quoteFrom.Card.Id==card.Id;
                string title=(alpha?"Alpha ":"")+(row?.Name??card.Name);
                right.Add(Block(Col(PalHead(card,title,row?.Where??"New Pal with no upgrades"),
                    Note($"{from} ★ → {goal} ★   ·   {needed:N0} more uncondensed copies needed   ·   {ownedRows.Count} in your roster",Ink),
                    Note($"Trust {TrainingMath.Rank(xp)}   ·   {xp:N0} points    /    {remaining:N0} more for your goal"),
                    Gauge(Math.Min(1,xp/200000d)))));
                if(quoteFrom?.Alpha==true&&card.Id=="Sekhmet"&&!alpha)
                    right.Add(Note("This Pal isn’t an Alpha. Upgrading it won’t unlock the Alpha version of Desert Empress.",Gold));
                if(pal!=null&&from<4)right.Add(Note(copies.Text!=""?$"You’ve entered {credit} copies toward the next star.":readCredit!=null?$"Your save shows {credit} copies toward the next star.":"Meadow couldn’t read progress toward the next star. Enter any copies you’ve already used, or leave it at zero.",readCredit==null&&copies.Text==""?Gold:Dim));
                if(pal!=null&&meta==null&&points.Text=="")right.Add(Note("Meadow couldn’t find this Pal’s Trust points. Enter them here or the estimate will start at zero.",Gold));
                if(pal!=null&&pal.SoulRanks==null)right.Add(Note("Meadow couldn’t read the soul ranks, so the estimate starts at zero.",Gold));
                if(needed>0&&save!=null){
                    var pool=AnalyzeBox().Where(x=>Species(x.Row.Pal)==card.Id&&x.Reasons.Length==0&&KeyOf(x.Row.Pal)!=currentPlanKey).ToList();
                    right.Add(Note($"You have {pool.Count} idle copies to check. If you use them all, you’ll need {Math.Max(0,needed-pool.Count)} more. Check each Pal in game first."));
                    right.Add(Small("Review duplicates",()=>{warehouseFocus=card.Id;paint.Remove(BoxTab);SelectPage(BoxTab);}).At());
                }
                int big=(int)Math.Min(Stock("AffectionFruit_01"),(remaining+19999)/20000);
                int rest=Math.Max(0,remaining-big*20000);
                int small=(int)Math.Min(Stock("AffectionFruit_02"),(rest+1999)/2000);
                int needMore=Math.Max(0,rest-small*2000);
                Add("AffectionFruit_01",big+(needMore+19999)/20000);Add("AffectionFruit_02",small);
                if(remaining>0)right.Add(Note($"For the same Trust, use {(remaining+19999)/20000} regular peaches or {(remaining+1999)/2000} little ones. Meadow counts your regular peaches first."));
                var start=Ivs(pal);for(int i=0;i<3;i++)Add(fruitIds[i],TrainingMath.Fruit(start[i],Integer(iv[i].Text,0,100,attrs[i])));
                var soul=new SoulPlan();soul.Add(pal?.SoulRanks??new int[4],ranks.Select(t=>Integer(t.Text,0,20,"Soul goal")).ToArray());
                soul.Solve(soulIds.Select(k=>(int)Math.Min(Stock(k),int.MaxValue)).ToArray(),true);
                for(int i=0;i<4;i++)Add(soulIds[i],soul.Direct[i]);
                foreach(var (i,f) in levels)Add(BookId(i),TrainingMath.Books(code,pal,i,goal,Integer(f.Text,0,10,jobLabels[i]),final));
                int blocked=0;
                right.Add(Heading("How to get these passives"));right.Add(Note(StockNote()));
                if(requested.Length==0)right.Add(Note("You haven’t requested any passive changes."));
                if(existing.Count>0)right.Add(Note("Already learned   ·   "+string.Join(", ",existing)));
                foreach(var name in requested){
                    var t=Traits[Fold(name)];
                    var item=t.SurgeryRequiredItem;
                    var source=Source(card.Id,name,pal,inventory:use);
                    right.Add(PassiveLine(card.Id,name,pal,use:use));
                    if(source.Kind==Origin.Learned)continue;
                    if(source.Kind==Origin.Donor||source.Kind==Origin.Copy){
                        right.Add(Note("Breeding gives you a new Pal. To change this Pal’s passives, check whether you can use surgery.",Dim,12));
                        if(pal==null)continue;
                    }
                    if(!t.SupportsSurgery){
                        if(pal!=null||source.Kind!=Origin.Innate)blocked++;
                        continue;
                    }
                    Add("Money",t.SurgeryCost);
                    if(Consumable(t))Add(item,1);
                    else if(item!=null&&!HasKey(t,use)){
                        Add(item,1);
                        right.Add(Note("You only need to get this implant once. Hover over the passive for the exchange details.",Gold));
                    }
                }
                if(blocked>0)right.Add(Note("You’ll still need to breed or find a Pal with some of these passives. That cost isn’t included.",Gold));
                right.Add(Heading("Total materials and gold"));
                var report=new StringBuilder(title+"   ·   "+needed+" copies\nItem\tRequired\tIn stock\tMissing\n");
                foreach(var line in requirements){
                    var balance=Math.Max(0,line.Value-Stock(line.Key));
                    var area=new DockPanel();area.Place(Small("Find",()=>ViewStock(line.Key)),Dock.Right);
                    area.Add(Col(T(atlas.Title(line.Key),14,Ink,true,true),Note($"Need {line.Value:N0}    ·    Held {Stock(line.Key):N0}    ·    Missing {balance:N0}",balance>0?Gold:Mint)));
                    report.AppendLine($"{atlas.Title(line.Key)}\t{line.Value}\t{Stock(line.Key)}\t{balance}");right.Add(area);
                }
                if(requirements.Count==0)right.Add(Note("You have everything on the item list.",Mint));
                if(soul.Upgrades>0){
                    right.Add(Note($"The list shows what you’ll spend at the Statue. After combining and crushing, another {soul.Additional:N0} Giant Pal Souls will cover all four tiers.",Blue));
                    report.AppendLine($"Giant equivalents after conversion\t{soul.Additional}");
                }
                right.Add(Buttons(Small("Copy costs",()=>Clipboard.SetText(report.ToString()),true),Small("Palpedia",()=>Open(card)),WikiButton(card),pal==null?null:Small("Find Pal",()=>FindOwned(pal))));
                right.Add(Note("Prices come from Meadow’s surgery table. Each change uses one disposable implant. Unlocked reusable implants cost no extra copies. Totals leave out your time and trades without a known price."));
            }catch(ArgumentException e){errors.Text=e.Message;right.Add(Note(e.Message,Gold));}
        }
        // The owner is stored by Pal ID. A changed roster can reorder the drop-down.
        FrameworkElement[] inputs=[stars,trust,points,copies,..iv,..ranks,..levels.Values,..passives,supplies];
        collectUpgrade=()=>ReadFields(inputs);
        loadUpgrade=fields=>{ApplyFields(inputs,fields);Draw();};
        var defaults=collectUpgrade();
        left.Add(Small("Reset upgrade targets",()=>loadUpgrade(defaults)));
        paint[UpgradeTab]=Draw;return WorkPanel(left,scroll,310);
    }
}
