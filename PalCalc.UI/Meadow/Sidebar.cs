using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using PalCalc.UI.ViewModel.Mapped;
using PalCalc.UI.ViewModel.Solver;
using static Meadow.UI;
namespace Meadow;

internal partial class Planner {
    readonly DockPanel picker=new();
    bool completed;
    void Sidebar(){
        rail.Children.Clear(); picker.Children.Clear();
        var header=new DockPanel();
        header.Place(IconBtn("\uE710","New plan",New).Sp(4),Dock.Right).IsEnabled=!busy;
        header.Add(Brand());
        rail.Place(header.Sp(0,12,0,14),Dock.Top);
        rail.Place(new Border{Background=B(Line),Height=1}.Sp(0,0,0,15),Dock.Top);
        var pal=spec.TargetPal;
        var right=pal!=null?Img(pal.Icon,40):null;
        var chosen=req.AsEnumerable().ToArray();
        var pair=Slots(owned.Count.ToString("N0")+" Pals",pal?.Name.Value??"Choose target",right,
            ()=>Switch("Roster"),()=>Switch("Target"),mode=="Roster",mode=="Target",owned.Count>0?"MY PALS":"CHOOSE SOURCE");
        pair.IsEnabled=!busy;
        rail.Place(pair.Sp(0,0,0,12),Dock.Top);
        var bottom=rail.Place(Col(),Dock.Bottom);
        if(pal!=null&&!GoldenTarget){
            var traits=new WrapPanel();
            foreach(var skill in chosen){
                var d=new DockPanel();
                d.Place(I("\uE711",10,Dim).Sp(4),Dock.Right);
                d.Add(T(skill.Name.Value,11.5,Rank(skill.Rank),true));
                var b=Btn(d,()=>Toggle(skill),Card,Line,7,29);
                b.HorizontalContentAlignment=HorizontalAlignment.Stretch;b.Width=161;
                traits.Add(b.Sp(0,0,3,4)).Tip("Remove "+skill.Name.Value+"\n\n"+Source(pal.ModelObject.InternalName,skill.ModelObject.Name).Tip);
            }
            if(chosen.Length<4){
                var add=Btn("+  Passive",()=>Switch("Skills"),"Selected","SelectedEdge",7,29);
                add.Width=161;add.Content=T("+  Passive",12,Mint,true);traits.Add(add.Sp(0,0,3,4));
            }else{
                traits.Add(Link("Edit passives",()=>Switch("Skills")));
            }
            traits.IsEnabled=!busy;
            rail.Place(traits.Sp(0,0,0,6),Dock.Top);
        }
        if(desk!=null&&pal!=null&&!busy&&!GoldenTarget)bottom.Add(CostToggle(Refresh));
        bottom.Add(new Border{Background=B(Line),Height=1}.Sp(0,7,0,6));
        var extra=new DockPanel();
        extra.Place(Link("Target options  \u25BE",()=>Dropdown("Target options")),Dock.Right).IsEnabled=!busy;
        extra.Add(T(controls.MaxWildPals==0?"Owned Pals only":"Wild Pals allowed",12,Dim).Tip(controls.AllowSpecialCakesForPassives?"Special Cake allowed":"Use regular Cake for passives"));
        if(!GoldenTarget)bottom.Add(extra);
        if(busy){
            var pause=controls.CurrentJob.CurrentState==SolverState.Paused;
            var action=Btn(pause?"Resume":"Pause",()=>ChangeSearch(false),Mint,null,10,39);
            bottom.Add(Split(164,action,Btn("Cancel",()=>ChangeSearch(true),Card,Line,10,39).Sp(7))).IsEnabled=!controls.CurrentJob.Cancelling;
        }else{
            if(originalRequest!=null)bottom.Add(Link("Restore original   ·   "+PassiveCatalog.Label(PassiveCatalog.Species[originalRequest.Species]),RestoreRequest)).IsEnabled=!goalSolving;
            string label=GoldenTarget?"Hatchery guide":pal!=null&&!CanRun?"Check target":"Find path";
            var run=Btn(label,Run,Mint,null,10,39).Tip(label+"  ·  Ctrl + Enter");
            run.IsEnabled=pal!=null&&(GoldenTarget||!WaitingForStock)&&!goalSolving;
            bottom.Add(Split(160,run,Btn("Saved paths",()=>Dropdown("Plans"),"Cool","SelectedEdge",10,39).Sp(8)));
        }
        rail.Add(picker);picker.IsEnabled=!busy;
        if(mode=="Roster")Roster();else Picker(!GoldenTarget&&(mode=="Skills"||mode=="Route"&&pal!=null));
    }
    void Empty(){
        var pal=spec.TargetPal;
        var sample=pal??PalViewModel.All.FirstOrDefault(p=>p.Name.Value=="Chillet")??PalViewModel.All.First();
        var portrait=Img(sample.Icon,96);portrait.Clip=new EllipseGeometry(new Point(48,48),48,48);
        var disk=Box(portrait,"Warm",48,0).At(HorizontalAlignment.Center);
        var title=pal==null?"Choose a target Pal":pal.Name.Value;
        var msg=pal==null?"Pick the Pal you want to breed from the list on the left.":owned.Count==0 && controls.MaxWildPals==0?"Open Players and choose someone who owns Pals.":
            req.AsEnumerable().Count()==4?"You’ve picked all four passives. Ready to find a path?":"Pick up to four passives, or leave them blank to see any breeding path.";
        var text=T(msg,14,Dim,false,true).Sp(0,7);text.TextAlignment=TextAlignment.Center;
        var empty=Col(disk,T(title,21,Ink,true).At(HorizontalAlignment.Center).Sp(0,20),text).At(HorizontalAlignment.Center).Sp(14,0,14);
        if(pal!=null){
            var targetId=pal.ModelObject.InternalName;
            if(PassiveCatalog.NoEgg.Contains(targetId))empty.Add(Note(PassiveCatalog.Limit(targetId),Gold));
            if(req.AsEnumerable().Any()){
                empty.Add(TraitPanel(targetId,req.AsEnumerable().Select(t=>t.ModelObject.Name)));
                empty.Add(Note(StockNote()));
            }
            var instructions=BuildInstructions(true);
            if(instructions.Children.Count>0)empty.Add(Block(instructions).Sp(0,12,0,0));
            if(WaitingForStock)empty.Add(Note("Looking for implants in storage…",Blue));
            else if(OptimizeCost){
                empty.Add(Note($"You can spend up to {controls.MaxGoldCost:N0} gold on surgery per path. Change this in Settings.",Mint));
                if(storeData==null)empty.Add(Note("Meadow couldn’t read your storage. Only unlocked implants and amounts you entered count toward this plan.",Gold));
            }
            var find=Btn("Find breeding path",Run,Mint,null,18,39).At(HorizontalAlignment.Center).Sp(0,21);find.IsEnabled=CanRun&&!WaitingForStock&&!goalSolving;empty.Add(find);
            empty.Add(WikiButton(SpeciesWiki(pal.ModelObject)).At(HorizontalAlignment.Center).Sp(0,10));
        }
        empty.MaxWidth=520;main.Add(Scroll(empty));
    }
}
