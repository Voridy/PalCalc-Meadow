using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using PalCalc.Model;
using static Meadow.UI;
namespace Meadow;
internal partial class Planner {
    Draft99 originalRequest;
    TargetInfo originalContext;
    BreedingHelp.Report ReviewRequirements()=>BreedingHelp.Check(spec.TargetPal.ModelObject,owned,
        req.AsModelEnumerable().ToArray(),spec.RequiredAttacks.AsModelEnumerable().ToArray(),
        controls.MaxBreedingSteps,controls.MaxInputIrrelevantPassives,spec.OptionalPassives.AsModelEnumerable().ToArray(),
        spec.RequiredGender?.Value??PalGender.WILDCARD,spec.MinIv_HP,spec.MinIv_Attack,spec.MinIv_Defense);
    void RestoreRequest(){
        if(originalRequest==null||!RestoreDraft(originalRequest,true))return;
        handoff=originalContext;handoffId=spec.Id;handDesk=deskFile;
        originalRequest=null;originalContext=null;Refresh();
    }
    void ReducedSearch(BreedingHelp.Need[] skip){
        if(busy||goalSolving||WaitingForStock||ReadDraft() is not {} before)return;
        var ctx=ActiveHandoff();
        var smaller=before with{
            Required=before.Required.Except(skip.Where(n=>n.Passive!=null).Select(n=>n.Id)).ToArray(),
            Moves=before.Moves.Except(skip.Where(n=>n.Move!=null).Select(n=>n.Id)).ToArray()
        };
        if(!RestoreDraft(smaller,true))return;
        if(originalRequest==null){originalRequest=before;originalContext=ctx;}
        Refresh();
        if(CanRun)Run();
    }
    void PathHelp(bool searched){
        var goal=spec.TargetPal.ModelObject;
        string id=goal.InternalName;
        bool special=PassiveCatalog.NoEgg.Contains(id);
        var report=ReviewRequirements();
        var page=Col(T(special?"How to get "+PassiveCatalog.Label(goal):searched?"No breeding path found":"Check your breeding target",22,Ink,true,true));
        page.Add(Note(special?PassiveCatalog.Limit(id):
            searched?"Meadow couldn’t combine all the requirements for "+spec.TargetPal.Name.Value+" in this search. Here’s what your selected Pals can provide.":
            dirty?"Your choices changed. Run a new search to update the result. These checks use your current selections.":"Check the requirements below before starting a search.",special?Gold:Dim,14));
        var review=new WrapPanel();
        if(!special)review.Add(Small("Review passives",()=>Switch("Skills")));
        review.Add(Small("Target options",()=>Dropdown("Target options")));
        review.Add(Small("Players",()=>Dropdown("Players")));
        review.Add(Small("Settings",()=>Dropdown("Settings")));
        if(special&&atlas!=null&&atlas.Species.TryGetValue(id,out var species))review.Add(Small("Palpedia",()=>Read10(species)));
        page.Add(review);
        if(owned.Count==0&&controls.MaxWildPals==0)
            page.Add(Note("No Pals selected. Choose a player or allow wild parents in Settings.",Gold));
        if(!special&&controls.BannedBredPals.Contains(goal))
            page.Add(Note("You’ve excluded "+spec.TargetPal.Name.Value+" from bred Pals. Allow this species in Settings.",Gold));
        var stock=StockForBreeding();
        bool HasMethod(BreedingHelp.Need need)=>need.Passive is {} t&&CanApply(t,stock);
        var skip=report.All.Where(n=>n.Lacking&&!HasMethod(n)).ToArray();
        if(skip.Length>0&&!special){
            var names=string.Join(", ",skip.Select(x=>x.Name));
            var reduced=Small("Search without these skills",()=>ReducedSearch(skip),true);
            reduced.IsEnabled=!goalSolving&&!WaitingForStock&&(owned.Count!=0||controls.MaxWildPals>0);
            page.Add(Block(Col(T("Try a separate search",15,Ink,true),Note("Leave out "+names+". Keep your other requirements and use Restore original to bring these skills back.",Gold),reduced.At())));
        }
        foreach(var (label,needs) in new[]{("Required passives",report.Passives),("Required active skills",report.Moves)}){
            page.Add(Heading(label));
            if(needs.Length==0)page.Add(Note("None selected."));
            foreach(var n in needs.OrderByDescending(n=>n.Lacking))page.Add(SkillHelp(n,goal,stock));
        }
        if(report.Closest is {} match){
            var pal=match.Pal;
            var title="Closest match in your collection";
            string sex=pal.Gender switch{PalGender.MALE=>"male",PalGender.FEMALE=>"female",_=>"sex unknown"};
            var profile=$"{PassiveCatalog.Label(pal.Pal)}   ·   {sex}   ·   Lv {pal.Level}   ·   {pal.IV_HP} HP / {pal.IV_Attack} Attack / {pal.IV_Defense} Defense IVs";
            var card=Col(T(title,16,Mint,true,true),Note(profile,Ink),
                Note(match.Missing.Length>0?"Missing on this Pal   ·   "+string.Join(", ",match.Missing):"This Pal has all the requested skills. Check gender, IVs and search limits.",match.Missing.Length>0?Gold:Dim));
            if(Exists(Finder))card.Add(Small("Find this Pal",()=>FindOwned(pal)).At());
            page.Add(Block(card));
        }
        if(!special){
            page.Add(Heading("What else can block a path?"));
            page.Add(Note($"{controls.MaxBreedingSteps} breeding steps   ·   {controls.MaxWildPals} wild parents   ·   {controls.MaxInputIrrelevantPassives} extra passives per starting Pal   ·   {controls.MaxGoldCost:N0} gold for surgery",Ink));
            if(spec.RequiredGender?.Value is PalGender.MALE or PalGender.FEMALE||spec.MinIv_HP+spec.MinIv_Attack+spec.MinIv_Defense>0)
                page.Add(Note($"Check your target’s gender and minimum IVs   ·   {spec.MinIv_HP} HP / {spec.MinIv_Attack} Attack / {spec.MinIv_Defense} Defense. Try loosening one requirement in Target options.",Gold));
            page.Add(Note("Even when each skill is available, the parents still need compatible partners and a line that fits your limits. Try allowing more breeding steps, another player’s Pals or a wild parent. Check excluded species and the extra passive limit too."));
        }
        main.Add(Scroll(page.Sp(16,12,14,14)));
    }
    FrameworkElement SkillHelp(BreedingHelp.Need n,Pal targetPal,Dictionary<string,long> stock){
        var card=Col(T(n.Name,16,Ink,true,true),T(n.Summary,13,n.Lacking?Gold:Mint,true,true).Sp(0,4,0,5));
        var links=new WrapPanel();
        if(n.Example is {} pal){
            var info=roster.FirstOrDefault(x=>ReferenceEquals(x.Pal,pal));
            card.Add(Note((info?.Name??PassiveCatalog.Label(pal.Pal))+(info==null?"":"   ·   "+info.Where),Ink));
            if(Exists(Finder))links.Add(Small("Find carrier",()=>FindOwned(pal)));
        }
        if(n.Passive is {} trait){
            var advice=Source(targetPal.InternalName,trait.Name);
            if(!advice.Legal)card.Add(Note("Meadow has no known way to put this passive on "+PassiveCatalog.Label(targetPal)+".",Gold));
            else if(advice.Via is {} route)card.Add(Note("Possible donor   ·   "+PassiveCatalog.Label(route.Donor.Pal)+"   "+route.Path,Mint));
            if(n.Lacking)card.Add(Note(PassiveCatalog.Find(trait),Ink));
            if(n.Implant is string item){
                bool single=Consumable(trait);
                bool have=single?StockCount(item)>0:HasKey(trait);
                string status=have?(single?$"{StockCount(item):N0} in stock":"Unlocked"):SourceReady?"None in storage":"Stock unconfirmed";
                card.Add(T(trait.Name+" implant   ·   "+status,13,have?Mint:Blue,true,true).Sp(0,5,0,3));
                card.Add(Note(PassiveCatalog.Surgery(trait),Ink));
                if(atlas!=null){
                    if(atlas.Goods.TryGetValue(item,out var implant)){
                        links.Add(Small("View implant",()=>Read10(implant)));
                        if(Book8.Trades.Any(x=>x.Name==implant.Name))links.Add(Small("Merchant offers",()=>PriceCheck(implant.Name)));
                    }
                    if(!single){
                        if(PassiveCatalog.Shop(trait)=="Arena")links.Add(PinPoint("Arena Merchant","arena",631,16).Tip("Arena Merchant   ·   Show on map"));
                        if(PassiveCatalog.Shop(trait)=="PIDF")links.Add(PinPoint("Small Settlement bounty officer","pidf",74,-477).Tip("Bounty officer   ·   Show on map"));
                    }else links.Add(Small("Ancient Relic Recycler",()=>Lookup("Ancient Relic Recycler")));
                }
            }else if(trait.SupportsSurgery&&trait.SurgeryRequiredItem==null)
                card.Add(Note($"Add at a Pal Surgery Table for {trait.SurgeryCost:N0} gold.",Blue));
            if(trait.SupportsSurgery){
                if(controls.BannedSurgeryPassives.Contains(trait))card.Add(Note("Surgery is disabled for this passive in Settings.",Gold));
                else if(controls.MaxGoldCost<trait.SurgeryCost)card.Add(Note($"Your surgery limit is {controls.MaxGoldCost:N0} gold. Raise it in Settings.",Gold));
                else if(CanApply(trait,stock)&&!OptimizeCost&&advice.Via!=null)card.Add(Note("Enable Optimize breeding cost to compare surgery with the donor route.",Blue));
                else if(CanApply(trait,stock)&&n.Lacking)card.Add(Note("You have the supplies and budget for this operation on its own.",Mint));
            }
        }
        if(n.Move is {} move){
            if(n.TargetLevel>0)card.Add(Note(PassiveCatalog.Label(targetPal)+" learns this at level "+n.TargetLevel+". You can remove the inheritance requirement and level it up.",Mint));
            if(!move.CanInherit)card.Add(Note("Parents can’t pass this move to a hatchling.",Gold));
            else if(n.Lacking&&BreedingHelp.Learners(move,targetPal) is {Length:>0} sources)card.Add(Note("Possible donors by level   ·   "+sources,Ink));
            if(n.Fruit is string fruit&&atlas!=null&&atlas.Goods.TryGetValue(fruit,out var item)){
                card.Add(Note(item.Name+"   ·   "+(StockCount(fruit)>0?$"{StockCount(fruit):N0} in stock. ":"")+"Check Skill Fruit trees for random fruit. Teaching a move after hatching won’t satisfy an inheritance requirement.",Blue));
                links.Add(Small("Skill Fruit sources",()=>Read10(item)));
                links.Add(Small("Tree map",()=>MapSource("Skill Fruit")));
            }
        }
        if(links.Children.Count>0)card.Add(links.Sp(0,6));
        return Block(card);
    }
}
