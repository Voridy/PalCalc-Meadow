using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using PalCalc.Model;
using static Meadow.UI;
namespace Meadow;

internal partial class Planner {
    bool guideVictor,guideCake;
    bool GoldenTarget=>spec?.TargetPal?.ModelObject.InternalName==HatchGuide.Golden;
    void ReadQuest(string id)=>Read10(atlas.Chapters.First(x=>x.Id==id));
    Button PinPoint(string name,string key,int x,int y)=>Small($"{x}, {y}   ↗",()=>Locate(RunCatalog.At("guide-"+key,name,x,y,"palpagos"))).Tip("Show "+name+" on the map");
    void QuestSteps(StackPanel page,HatchGuide.Mission mission){
        var links=new WrapPanel();
        if(mission.Id!=HatchGuide.Earlier)links.Add(Small("Earlier story quests",()=>ReadQuest(HatchGuide.Earlier)));
        if(mission.Id!=HatchGuide.Tower)links.Add(Small(mission.Id==HatchGuide.Victor?"Prerequisite   ·   Interspecies Experiments":"Next   ·   Interspecies Experiments",()=>ReadQuest(HatchGuide.Tower),true));
        if(mission.Id!=HatchGuide.Victor)links.Add(Small("Recruit Victor",()=>ReadQuest(HatchGuide.Victor),mission.Id==HatchGuide.Tower));
        else links.Add(Small("Golden Chikipi",()=>Read10(atlas.Species[HatchGuide.Golden])));
        page.Add(links);page.Add(Note(mission.Description,Ink,Reader.Size));
        if(mission.Id==HatchGuide.Victor)page.Add(Note(HatchGuide.VictorTip,Blue,Reader.Size));
        int i=0;
        foreach(var step in mission.Steps){
            ++i;
            var header=new DockPanel();
            if(step.X is int x&&step.Y is int y)
                header.Place(PinPoint(step.Title,mission.Id.Replace('/','-')+"-"+i,x,y).Sp(6),Dock.Right);
            header.Add(T(i+"    "+step.Title,Reader.Size+1,Mint,true,true));
            page.Add(Block(Col(header,Note(step.How,Ink,Reader.Size))));
        }
    }
    StackPanel HatchPanel(bool planner){
        var page=Col();
        if(planner){
            var banner=new DockPanel();
            banner.Place(Img(spec.TargetPal.Icon,60).Sp(0,0,16),Dock.Left);
            banner.Add(Col(T("Golden Chikipi",23,Ink,true,true),T("Ancient Hatchery    /    Mutation",13,Mint,true,true)));
            page.Add(banner.Sp(0,0,0,10));
        }
        var egg=Col(T(HatchGuide.Egg,19,Gold,true,true),Note("Unlock the Ancient Hatchery at level 76 for 8 Ancient Technology Points. Assign one pair below and supply Cake. Look for this egg, hatch it and repeat if you get another Pal. No pair guarantees a Golden Chikipi.",Ink));
        if(atlas!=null){
            var links=new WrapPanel();
            foreach(var (id,label) in new[]{("MultiElectricHatchingPalEggWithBreed","Hatchery materials"),("PalEgg_SpecialMutationPal_03","View egg")})
                if(atlas.Goods.TryGetValue(id,out var item))links.Add(Small(label,()=>Read10(item)));
            links.Add(Small("Mutation calculator",()=>SelectPage(HatchTab)));
            egg.Add(links);
        }
        page.Add(Block(egg));
        page.Add(Heading("Choose one same-species pair"));
        page.Add(Note("Parent passives don’t matter. These pairs have produced Radiant eggs in player reports. Two regular Chikipi won’t work."));
        bool connected=save!=null;
        foreach(var p in HatchGuide.Parents(owned??[])){
            string status=connected?p.Status+"    ·    "+p.Male+" male   /   "+p.Female+" female"+(p.Away>0?"    ·    "+p.Away+" away":""):"One male and one female";
            var row=new DockPanel();
            var icon=portraits.GetValueOrDefault(p.Id)?.Icon;
            var images=Row(Img(icon,36),T("+",15,Dim,true).Sp(6,0,6),Img(icon,36));
            row.Place(images.Sp(0,0,14),Dock.Left);
            if(connected&&Exists(Finder))row.Place(Small("Find Pals",()=>FindSpecies(PassiveCatalog.Species[p.Id])).Sp(6),Dock.Right);
            else if(atlas!=null&&atlas.Species.TryGetValue(p.Id,out var info))row.Place(Small("Palpedia",()=>Read10(info)).Sp(6),Dock.Right);
            row.Add(Col(T(p.Name,15,Ink,true,true),T(status,12.5,connected?p.Ready?Mint:Gold:Dim,false,true).Sp(0,3)));
            page.Add(Box(row,Side,10,11,p.Ready?Mint:Line).Sp(0,0,0,5).Tip(p.Caption+"\n"+status+"\nEither parent can have any passives."));
        }
        if(connected)page.Add(Note("Counts use the selected players and exclude Pals on expeditions. Check that both parents are free to work at the base."));
        var boosts=Col(T("Optional boosts",17,Ink,true));
        var odds=T("",14,Mint,true,true).Sp(0,6,0,4);
        void Calculate(){
            var v=HatchGuide.Estimate(guideVictor,guideCake);
            odds.Text=$"Per egg   ·   Mutation {v.Mutation:P0}    /    Radiant {v.Radiant:P1}    /    Golden Chikipi {v.Target:P3}";
        }
        var node=new DockPanel();
        if(atlas!=null)node.Place(Small("Victor’s quest guide",()=>ReadQuest(HatchGuide.Victor),true).Tip("Subject Under Observation and all earlier steps"),Dock.Right);
        node.Add(Tick("Victor at this base   ·   +2 percentage points",guideVictor,on=>{guideVictor=on;Calculate();}).Tip(HatchGuide.VictorTip));
        boosts.Add(node.Sp(0,9));
        boosts.Add(Note("Assign solo Victor for DNA Modification. Hover over his name to compare both recruits."));
        boosts.Add(Tick("Extravagant Vegetable Cake   ·   +2 percentage points",guideCake,on=>{guideCake=on;Calculate();}).Tip(HatchGuide.CakeTip));
        boosts.Add(Note(HatchGuide.CakeTip));
        var recipes=new WrapPanel();
        if(atlas!=null)foreach(string key in new[]{"Cake","Cake04"})
            if(atlas.Goods.TryGetValue(key,out var item))recipes.Add(Small(item.Name+" recipe",()=>Read10(item)));
        boosts.Add(recipes);boosts.Add(odds);Calculate();
        boosts.Add(Note("Toggle either bonus to compare estimates. These use the mutation calculator’s community data and assume every mutation qualifies for a Radiant roll. Actual results can vary by pair."));
        page.Add(Block(boosts));
        return page;
    }
}
