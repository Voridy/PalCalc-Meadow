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

    void Describe(StackPanel main,FieldCard c){
        Index10();var hero=new DockPanel();
        if(c.Section!="Map")hero.Place(Thumb10(c,92).Sp(0,0,16),Dock.Left);
        var badges=new WrapPanel();
        if(c.Section!="Map"&&c.Group!="Unlisted save item")badges.Add(WikiButton(c));
        if(c.Section!="Map")badges.Add(Small(prefsBook.Saved.Contains(CardKey(c))?"Unpin":"Pin",()=>Saved(CardKey(c))));
        if(c.Section=="Map"){
            var p=AllSpots().FirstOrDefault(s=>s.Id==c.Id);
            if(p!=null){
                if(LocationWiki(atlas,p) is {} target)badges.Add(WikiButton(target));
                badges.Add(Coords99(p));badges.Add(Small("Locate on map",()=>Locate(p),true));badges.Add(Small("Add stop",()=>AppendTask(VisitTask(p))));}
        }else if(c.Section=="Pals"){
            badges.Add(Small("Compare",()=>AddComparison(new(c.Id))));
            badges.Add(Small("Upgrades",()=>GoUpgrade(null,null,c.Id)));
            badges.Add(Small("Add to goal",()=>AppendTask(new("Pal",c.Id,1,c.Name))));
            if(c.Jobs.Count>0)badges.Add(Small("Workers",()=>ShowWorker(c)));
            if(save!=null){
                var total=roster.Count(x=>FieldData.CI.Equals(x.Pal.Pal.InternalName,c.Id));
                badges.Add(Small($"Find Pal   ·   {total}",()=>{SelectPage(Finder);ResetFilters();nameFilter.Text=portraits.GetValueOrDefault(c.Id)?.Name.Value??c.Name;FilterRoster();}));
                if(portraits.ContainsKey(c.Id))badges.Add(TargetButton(new("Pal",c.Id,1,c.Name)));
            }
            if(atlas.Habitat[c.Id].Any())badges.Add(Small($"Map   ·   {atlas.Habitat[c.Id].Count():N0}",()=>ShowPlaces(c.Id,""),true));
        }else if(c.Section=="Items"){
            if(!InvalidImplant(c))badges.Add(Small("Add to goal",()=>AppendTask(ItemTask(c,1))));
            if(Book8.Trades.Any(x=>x.Name==c.Name))badges.Add(Small("Offers",()=>PriceCheck(c.Name)));
            if(Book8.Expeditions.Any(x=>x.Drops.ContainsKey(c.Name)))badges.Add(Small("Expeditions",()=>ToExpeditions(c.Name)));
            if(atlas.Methods.ContainsKey(c.Id))badges.Add(Small("Plan order",()=>SetOrder(c.Id),true));
            if(RunCatalog.Source(c.Id) is string plan)badges.Add(Small("Farming runs",()=>Farm(plan),true));
            if(FieldData.Nodes.TryGetValue(c.Id,out var node))badges.Add(Small("Route   ·   "+node,()=>UseSource(node)));
        }
        var heading=Col(T((c.Number!=""?"#"+c.Number+"    ":"")+c.Group.ToUpperInvariant()+(c.Rarity!=""?"    /    "+c.Rarity.ToUpperInvariant():""),12,Shade10(c),true,true),
            T(c.Name,29,Ink,true,true).Sp(0,3,0,9),badges);
        hero.Add(heading);main.Add(Block(hero));
        Header10(main,c);
        if(PassiveCatalog.Implants.TryGetValue(c.Id,out var implant))main.Add(Note(PassiveCatalog.Surgery(implant),Mint));
        else if(InvalidImplant(c))main.Add(Note("Meadow lists this item but can’t match it to a Surgery Table option.",Gold));
        if(c.Group=="Passive skill"&&Traits.TryGetValue(Fold(c.Name),out var passive))
            main.Add(Note(PassiveCatalog.Find(passive)+"\n"+PassiveCatalog.Surgery(passive),Mint));
        void Cloud(IEnumerable<string> tags,Action<string> click,int count=24){
            var arr=tags.Distinct().ToArray();if(arr.Length==0)return;
            var wrap=main.Add(new WrapPanel());int at=0;
            void More(){foreach(var t in arr.Skip(at).Take(count)){
                    var found=Resolve10(t).FirstOrDefault();
                    if(found!=null&&activeTab==Wiki)wrap.Add(Tag10(found));
                    else{
                        var tag=Small(t,()=>click(t));if(found!=null)Preview10(tag,found);wrap.Add(tag);
                    }
                }at+=count;
                if(arr.Length>at){Button b=null;b=Small($"+ {arr.Length-at} more",()=>{wrap.Children.Remove(b);More();});wrap.Add(b);}}
            More();
        }
        void Sources(IEnumerable<Spot> points){
            foreach(var p in points.Take(5))main.Add(Small(p.Name+"   ·   "+p.Coords+"   →",()=>Locate(p)).At());
        }
        if(c.Section=="Items"){
            var bins=storeData?.With(c.Id).ToArray()??[];
            var qty=available.GetValueOrDefault(c.Id);
            if(live!=null){
                main.Add(Heading(!StockKnown10?stockMessage:$"In your selected storage   ·   {qty:N0} across {bins.Length} containers"));
                foreach(var b in bins){
                    var matches=b.Contents.Where(x=>FieldData.CI.Equals(x.Item,c.Id)).ToArray();
                    var slotNames=string.Join(", ",matches.Select(x=>(x.Slot+1).ToString()));
                    var box=Col(Pair(b.Name,$"{matches.Sum(x=>(long)x.Amount):N0}",Mint,16),Note(b.Base+"   ·   Slots "+slotNames+"   ·   "+b.Contents.Count+" / "+b.Capacity+" occupied"));
                    if(b.Pin!=null){
                        box.Add(Note(b.Pin.Note,Blue));box.Add(Small($"Locate   {b.Pin.Coords}   →",()=>Locate(b.Pin)).At());
                    }
                    main.Add(Block(box));
                }
            }
        }
        if(c.Partner!="")main.Add(Heading(c.Partner));
        if(c.Section=="Wiki")RenderWiki10(main,c);
        else if(c.Note!=""&&!(c.Section=="Guide"&&HatchGuide.Missions.Any(m=>m.Id==c.Id))){
            if(c.Group=="Passive skill"){
                foreach(var line in c.Note.Split('\n',StringSplitOptions.RemoveEmptyEntries)){
                    main.Add(Rich10(line,c,Signals10.Effect(line)));
                }
            }else if(c.Group=="Vendor")main.Add(Note(c.Note.Split('\n')[0]));
            else if(c.Section=="Map")main.Add(Note(c.Note,Ink,Reader.Size));
            else main.Add(Rich10(c.Note,c));
        }
        if(c.Id=="Sekhmet"&&c.Section=="Pals"){
            main.Add(Note("Alpha Sekhmet’s workshop bonus starts at +200% and reaches +400% at four stars. Both forms give Anubis the same boost. Compare them in Workers under Handiwork.",Mint));
        }
        if(c.Section=="Map")return;
        if(c.Jobs.Count>0){
            main.Add(Heading("Base work suitability"));
            var panel=main.Add(new WrapPanel());
            foreach(var job in c.Jobs.OrderByDescending(x=>x.Value))panel.Add(Box(Row(T(job.Key,13),T("   "+job.Value,16,Signals10.Work(job.Value),true)),Side,8,10,Line).Sp(0,0,7,7));
        }
        if(c.Facts.Count>0){
            main.Add(Heading(c.Section=="Pals"?"Species baseline":"Details"));
            var body=main.Add(new WrapPanel());
            foreach(var fact in c.Facts){
                var box=Box(Col(Label(fact.Key),T(fact.Value,16,FactColor10(fact.Key,fact.Value),true,true).Sp(0,3)),Side,9,11);
                box.Width=154;body.Add(box.Sp(0,0,7,7));
            }
        }
        if(c.Section=="Pals"){
            var points=atlas.Habitat[c.Id].ToArray();
            main.Add(Heading("Where to find"));
            if(points.Length==0)main.Add(Note("There’s no known location on this map. Check whether this Pal comes from breeding, a raid or a special event."));
            else{
                main.Add(Note(string.Join("    •    ",points.GroupBy(x=>x.World).Select(g=>WorldLabel(g.Key)+"   "+g.Count().ToString("N0")))+
                    "\nLook inside the habitat circles. "+(points.Any(x=>x.Kind=="Habitats"&&x.Window==2)?"Check at night.":points.Any(x=>x.Kind=="Habitats"&&x.Window==3)?"You can search during the day or at night.":"Spawn times vary by area or haven’t been confirmed.")));
                Sources(points.OrderBy(x=>x.Kind=="Habitats"));
            }
            if(c.Drops.Length>0){main.Add(Heading("Reported drops"));main.Add(Note("The drop list doesn’t include probabilities."));Cloud(c.Drops,Lookup);}
            if(c.Id=="ChickenPal_Gold"){main.Add(Heading("Ranch output"));main.Add(Small("Golden Egg",()=>Open(atlas.Goods["Egg_Gold"])).At());}
            var innate=c.Id=="WorldTreeDragon"?new[]{"Homeostasis"}:c.Traits;
            if(innate.Length>0){main.Add(Heading("Innate passives"));main.Add(TraitPanel(c.Id,innate));}
            if(PassiveCatalog.NoEgg.Contains(c.Id))main.Add(Note(PassiveCatalog.Limit(c.Id),Gold));
            var access=Col();
            var full=ExpandArea("Passive sources for "+c.Name,access);
            full.Expanded+=(s,e)=>{
                access.Children.Clear();
                access.Add(Note(StockNote()));
                foreach(var trait in Traits.Values.OrderByDescending(t=>t.Rank).ThenBy(t=>t.Name)){
                    var hint=Source(c.Id,trait.Name);
                    if(hint.Legal)access.Add(PassiveLine(c.Id,trait.Name));
                }
            };
            main.Add(full);
            if(c.Moves.Length>0){
                main.Add(Heading("Skills by level"));
                Cloud(c.Moves,s=>Lookup(s.Split("   ").Last()));
            }
            if(c.Variant.Length>0){main.Add(Heading("Related forms"));main.Add(Note(string.Join("\n",c.Variant)));}
            main.Add(Note("PalCalc v29   /   PalSphere 1.1   /   Drop references from helios57, where available."));
        }
        if(c.Section=="Items"){
            if(atlas.Methods.TryGetValue(c.Id,out var formulas)){
                main.Add(Heading("Crafting methods"));
                foreach(var m in formulas){
                    var inputs=new WrapPanel();
                    foreach(var pair in m.Cost)inputs.Add(Tag10(atlas.Goods[pair.Key],$"{pair.Value} × {atlas.Title(pair.Key)}"));
                    main.Add(Block(Col(Pair("Batch of "+m.Qty,$"{m.Work:N0} work",Blue),Note(string.Join("   ·   ",m.At)),inputs)));
                }
                main.Add(Note("Some recipes list a general workstation. Check which upgrade and workers you need in game."));
            }
            if(FieldData.Nodes.TryGetValue(c.Id,out var layer)){
                main.Add(Heading("Map sources"));
                main.Add(Small("Show "+layer+"   →",()=>MapSource(layer)).At());
                if(c.Id=="WorldTreeRelic_05"){
                    main.Add(Small("Plan an aura hunt",()=>UseSource("Glistening hunt")).At());
                    main.Add(Note("Search the 21 World Tree aura areas for level 80 Pals. Species vary. The 38 chest markers are a separate way to try for relics."));
                }
            }
            if(c.Chests.Length>0){
                main.Add(Heading("Regional chest sources"));
                main.Add(Note("This item can drop from the chest types below. Meadow estimates the locations from the region and chest type. A pin may cover more than one grade. Your own finds appear separately."));
                foreach(var t in c.Chests){
                    var cluster=atlas.LootTables[t].Where(p=>p.Kind=="Chest").ToArray();
                    if(cluster.Length==0){main.Add(Note(t+"   ·   no known locations"));continue;}
                    var origin=cluster[0];string region=origin.World;
                    main.Add(Note($"{t}   ·   {cluster.Length:N0} possible locations",Mint));
                    main.Add(Buttons(Small("Map",()=>TableMap(t,region,false)),Small("Route",()=>TableMap(t,region,true)),
                        Small(origin.Coords,()=>Locate(origin))));
                }
            }
            if(c.Chests.Length==0&&(c.Group.Contains("Blueprint")||c.Name.Contains("Schematic")||c.Name.EndsWith("Key")||c.Name=="Gold Coin")){
                main.Add(Heading("Chest hunting"));
                main.Add(Note("Chest loot depends on region and grade. These pins mark places to try. Drops of this item haven’t been confirmed there."));
                main.Add(Row(Small("Chest map",()=>MapSource("Chest")),Small("Loot guide",()=>Lookup("Treasure chests"))));
            }
            var found=atlas.Chests.Where(p=>prefsBook.Found.TryGetValue(p.Id,out var seen)&&seen.Contains(c.Id)).ToArray();
            if(found.Length>0){
                main.Add(Heading("Chest observations   ·   "+found.Length));
                foreach(var p in found)main.Add(Small(p.World+"   ·   "+p.Coords+"   →",()=>Locate(p)).At());
                foreach(var region in found.Select(p=>p.World).Distinct())
                    main.Add(Small("Plan a route to chests you’ve found   ·   "+region,()=>ChestRoute(region,c)).At());
            }
            var producers=atlas.Drops[c.Name].ToArray();
            if(producers.Length>0){main.Add(Heading("Possible Pal drops"));main.Add(Note("Drop odds aren’t included in this catalog."));Cloud(producers.Select(p=>p.Name),Lookup);}
            var uses=atlas.Recipes.Where(r=>r.Cost.ContainsKey(c.Id)).Select(r=>atlas.Goods[r.Id]).Distinct().ToArray();
            if(uses.Length>0){
                main.Add(Heading("Used in   ·   "+uses.Length));
                var targets=uses.ToDictionary(p=>p.Name+"   ·   "+p.Rarity+"   /   "+p.Id);
                Cloud(targets.Keys,name=>{if(activeTab==Wiki)Read10(targets[name]);else Open(targets[name]);});
            }
            var workstations=atlas.Recipes.Where(r=>r.At.Any(station=>FieldData.CI.Equals(station,c.Name))).Select(r=>atlas.Goods[r.Id]).Distinct().ToArray();
            if(workstations.Length>0){
                main.Add(Heading("Made here   ·   "+workstations.Length));
                var targets=workstations.ToDictionary(p=>p.Name+"   ·   "+p.Rarity+"   /   "+p.Id);
                Cloud(targets.Keys,name=>{if(activeTab==Wiki)Read10(targets[name]);else Open(targets[name]);});
            }
            var manual=Edit(prefsBook.Stock.GetValueOrDefault(c.Id).ToString(),10,"Amount on hand",140);
            var hint=Note("Craft will use this amount in place of the scan result. Your game save stays untouched.");
            void SetStock(bool clear){
                if(clear)prefsBook.Stock.Remove(c.Id);
                else if(long.TryParse(manual.Text,NumberStyles.None,CultureInfo.InvariantCulture,out var n)&&n<=9999999999)prefsBook.Stock[c.Id]=n;
                else{hint.Text="Enter a whole number up to 9,999,999,999.";return;}
                Remember();hint.Text=clear?"Using scanned stock.":"Saved for this world.";
            }
            main.Add(Heading("Crafting stock"));main.Add(Row(manual.Sp(0,0,8,6),Small("Set",()=>SetStock(false)),Small("Use scan",()=>SetStock(true))));main.Add(hint);
        }
        if(c.Section=="Wiki"){
            if(WikiLink.Revision(c) is {} revision)main.Add(WikiButton(revision,"View saved revision").At());
            main.Add(Note("Palworld Wiki contributors   ·   CC BY-SA 4.0   ·   Formatting simplified"));
            main.Add(Small("Copy attribution",()=>Clipboard.SetText(c.Name+" • Palworld Wiki contributors • CC BY-SA 4.0 https://creativecommons.org/licenses/by-sa/4.0/ • Formatting simplified • "+string.Join(" ",c.Links))).At());
        }else if(c.Links.Length>0){main.Add(Heading("Related entries"));Cloud(c.Links,Lookup);}
        if(c.Section!="Wiki")main.Add(Note($"Field guide    ·    Palworld {atlas.Info.Game}    ·    Pack {atlas.Info.Release}    ·    {atlas.Info.ReferenceDate??"Bundled references"}",Dim,12));
        if(c.Section is "Pals" or "Items" or "Skills"){
            var related=atlas.Reading.Concat(articles).Where(a=>a.Links.Contains(c.Name)||a.Name==c.Name).Take(8).ToList();
            if(related.Count!=0){
                main.Add(Heading("Read more"));
                var wp=main.Add(new WrapPanel());
                foreach(var a in related)wp.Add(Tag10(a));
            }
            main.Add(Note(c.Id,Dim,12));
        }
    }
}
