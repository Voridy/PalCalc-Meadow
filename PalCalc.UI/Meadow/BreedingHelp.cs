using System;
using System.Collections.Generic;
using System.Linq;
using PalCalc.Model;
namespace Meadow;

internal sealed record Chances(double Mutation,double Radiant,double Target){
    internal static Chances Create(bool ancient,bool extra,bool victor,double eligible,double radiantRoll,double target){
        foreach(double f in new[]{eligible,radiantRoll,target})if(!double.IsFinite(f)||f<0||f>1)throw new ArgumentOutOfRangeException();
        double m=(extra?.03:.01)+(victor?.02:0),r=ancient?m*eligible*radiantRoll:0;
        return new(m,r,r*target);
    }
    internal static (double low,double high) Interval(long hits,long n){
        if(n<=0||hits<0||hits>n)throw new ArgumentException("Invalid observations.");
        const double z=1.95996398454;
        double p=(double)hits/n,baseP=p+z*z/(2*n),radius=z*Math.Sqrt((p*(1-p)+z*z/(4*n))/n),denom=1+z*z/n;
        return (hits==0?0:Math.Max(0,(baseP-radius)/denom),hits==n?1:Math.Min(1,(baseP+radius)/denom));
    }
    internal static double Hit(double p,long n)=>p>=1&&n>0?1:p<=0||n==0?0:1-Math.Pow(1-p,n);
    internal static double Attempts(double p,double confidence)=>p<=0?double.PositiveInfinity:p>=1?1:Math.Ceiling(Math.Log(1-confidence)/Math.Log(1-p));
    internal static bool Valid(int eggs,int special,int radiant,int target)=>eggs>0&&eggs>=special&&special>=radiant&&radiant>=target&&target>=0;
}
internal static class HatchGuide {
    internal const string Golden="ChickenPal_Gold",Egg="Large Radiant Mutated Egg";
    internal const string Victor="quest/victor",Tower="quest/interspecies",Earlier="quest/victor-prep";
    internal const string VictorTip="Victor  ·  DNA Modification\nAssign Victor himself to the base with your Ancient Hatchery. He adds 2 percentage points to the mutation chance and speeds up research by 30%. His SAN never drops. Extra copies don’t stack.\n\nVictor & Shadowbeak  ·  Modified Organism\nAt a base this duo speeds up Breeding Farm egg production by 50%. In your party they halve surgery fees. Use solo Victor for mutations.";
    internal const string CakeTip="Regular Cake works. Extravagant Vegetable Cake adds 2 percentage points to the mutation chance. Special Cake is for inheriting passives.";
    internal static readonly string[] Options=["JetDragon","DomeArmorDragon","FlowerPrince"];
    internal sealed record Pair(string Id,string Name,int Male,int Female,int Away){
        internal bool Ready=>Male>0&&Female>0;
        internal string Caption=>"Male "+Name+" + Female "+Name;
        internal string Status=>Ready?"Both parents available":Male>0?"Find a female":Female>0?"Find a male":"Find both parents";
    }
    internal static Pair[] Parents(IEnumerable<PalInstance> pals){
        var groups=pals.Where(x=>x?.Pal!=null).ToLookup(x=>x.Pal.InternalName,StringComparer.OrdinalIgnoreCase);
        return Options.Select(id=>{
            var group=groups[id];
            int Count(PalGender sex)=>group.Count(x=>!x.IsOnExpedition&&x.Gender==sex);
            return new Pair(id,PassiveCatalog.Label(PassiveCatalog.Species[id]),Count(PalGender.MALE),Count(PalGender.FEMALE),group.Count(x=>x.IsOnExpedition));
        }).OrderByDescending(p=>p.Ready).ThenByDescending(p=>p.Male+p.Female>0).ToArray();
    }
    // Same provisional weights as the mutation calculator, conditional on an eligible pair.
    internal const double TargetShare=5d/265, RadiantShare=.60;
    internal static Chances Estimate(bool victor,bool vegetable)=>Chances.Create(true,vegetable,victor,1,RadiantShare,TargetShare);
    internal sealed record Stop(string Title,string How,int? X=null,int? Y=null);
    internal sealed record Mission(string Id,string Name,string Description,Stop[] Steps);
    internal static readonly Mission[] Missions=[
        new(Victor,"Subject Under Observation","Recruit Victor for your Ancient Hatchery. Finish Interspecies Experiments and turn it in first. The side mission then appears automatically.",[
            new("Talk to the researcher","Find the researcher outside the PAL Genetic Research Unit Tower. Track Subject Under Observation in your mission list.",-148,451),
            new("Meet Victor","Visit Victor near Land of Absolute Zero. Accept his request before going to the sanctuary.",-301,447),
            new("Catch a Shadowbeak","Take high-level spheres to No. 3 Wildlife Sanctuary. Avoid the patrols and catch a fresh Shadowbeak for the quest.",663,634),
            new("Give Victor the spare","Return to Victor and hand over the catch. You lose this Shadowbeak permanently, so check which one you’re giving him.",-301,447),
            new("Win the rematch","Defeat Victor & Shadowbeak again at the tower. Normal difficulty is enough. Speak to Victor outside afterward to recruit both versions.",-148,447),
            new("Assign solo Victor","Put him in a base slot at the same base as your Ancient Hatchery. Hover over Victor in the breeding guide to compare the two versions.")]),
        new(Tower,"Interspecies Experiments","Finish Ruler of the Sands, then follow the main mission into the snowy mountains. Pack cold protection and bring a Dragon attacker for Shadowbeak.",[
            new("Start at Unthawable Lake","Speak with the marked quest giver and take the search assignment.",-100,303),
            new("Recover the lost Pal Sphere","Search the marked area for the Kitsun sphere. Return it and get your next lead.",-135,282),
            new("Inspect the abandoned ruins","Check the ruins near Icy Weasel Hill and report your findings before moving on.",-107,166),
            new("Find the runaway researcher","Go to the marker near Pristine Snow Field, talk to the researcher and report back.",-273,301),
            new("Clear the tower","Defeat Victor & Shadowbeak at the PAL Genetic Research Unit Tower within ten minutes. Return to the quest giver to finish the mission and unlock Subject Under Observation.",-148,447)]),
        new(Earlier,"The road to Victor","Follow the main story through the first four towers. Check your mission log for the next marker. Side objectives can appear alongside the tower missions.",[
            new("Activate Great Eagle Statue · The First Islander","Activate the starting statue and speak with the surveyor. Follow the tablet prompts to start the survival tutorial."),
            new("How to Stay Alive · Set Up a Workbench","Pick up wood and stone, follow the survival prompts and build a Primitive Workbench."),
            new("Crafting an Axe and a Pickaxe · Enhance Stats","Make both stone tools at the workbench, then spend a stat point after you level up."),
            new("Catching a Pal · Putting Pals to Work","Weaken a wild Pal, catch it in a Pal Sphere, build your Palbox and assign a Pal to your base."),
            new("Filling Your Belly · Protect Yourself","Eat berries, gather wool and make a Cloth Outfit. Equip it to complete the clothing objective."),
            new("The Weakest Pal · Gearing Up","Catch a Lamball. Craft and equip a Common Shield and a Normal Parachute."),
            new("The Adventure Begins · Small Settlement","Return to the surveyor. Follow the marker to Small Settlement and speak with the chief."),
            new("Crafting Pal Gear","Catch Foxparks, unlock its harness and craft the harness at a Pal Gear Workbench."),
            new("The Rayne Syndicate · The Girl and the Tower","Follow the tower lead and beat Zoe & Grizzbolt at Rayne Syndicate Tower. Ground attacks help here."),
            new("The Key Sphere · Zoe Rayne","Show the recovered Key Sphere to the chief, then return to the tower and speak to Zoe."),
            new("Wildlife Sanctuaries","Take spheres to No. 1 Wildlife Sanctuary, catch Eikthyrdeer Terra and follow the return marker. Watch for patrols."),
            new("Thou Shalt Not Harm Pals","Follow the mission to the Free Pal Alliance Tower. Use Fire attacks to defeat Lily & Lyleen within the time limit."),
            new("Gathering the Key Spheres","Track this alongside your tower missions. Collect each Key Sphere as you clear the towers. You can continue toward Victor while the collection is incomplete."),
            new("Flawless Victory Fixation","Ask the villager for clues, then speak to the porter in the volcanic region and report back. Beat Axel & Orserk at the Brothers of the Eternal Pyre Tower and report the win."),
            new("Ruler of the Sands","Investigate the next tower and report back. Check all three tunnel markers and the PIDF station. Report in, beat Marcus & Faleris at the PIDF Tower and return to finish the mission.")])
    ];
    internal static IEnumerable<FieldCard> Pages()=>Missions.Select(m=>new FieldCard{
        Id=m.Id,Name=m.Name,Group="Quest",Note=m.Description,Aliases=["Victor","Golden Chikipi","DNA Modification",..m.Steps.Select(x=>x.Title)]
    });
}

// This explains the current roster and individual requirements. A possible donor
// for one skill does not prove the entire set can be inherited in one search.
internal static class BreedingHelp {
    internal enum Availability { Missing,Away,Learn,Incompatible,TooFar,Filtered,Present }
    internal sealed record Need(PassiveSkill Passive,ActiveSkill Move,Availability State,PalInstance Example,int Total,int Steps,int LearnAt,int TargetLevel){
        internal string Name=>Move?.Name??Passive.Name;
        internal string Id=>Move?.InternalName??Passive.InternalName;
        internal bool Lacking=>State is not (Availability.Present or Availability.Learn);
        internal string Implant=>Passive?.SupportsSurgery==true&&Passive.SurgeryRequiredItem is string item&&
            PassiveCatalog.Implants.TryGetValue(item,out var match)&&match.InternalName==Passive.InternalName?item:null;
        internal string Fruit=>Move?.HasSkillFruit==true?"SkillCard_"+Move.InternalName:null;
        internal string Summary=>State switch{
            Availability.Missing=>"Missing from the selected Pals",
            Availability.Away=>"Only on expedition",
            Availability.Incompatible=>Move?.CanInherit==false?"Can’t be passed down":"No known line to this species",
            Availability.TooFar=>$"Needs at least {Steps} breeding steps",
            Availability.Filtered=>"Carriers excluded by the extra passive limit",
            Availability.Learn=>$"Can learn at level {LearnAt}",
            _=>Total==1?"One carrier found":$"{Total:N0} carriers found"
        };
    }
    internal sealed record Close(PalInstance Pal,int Score,string[] Missing);
    internal sealed record Report(Need[] Passives,Need[] Moves,Close Closest){
        internal IEnumerable<Need> All=>Passives.Concat(Moves);
        internal string Brief(){
            var list=All.Where(n=>n.Lacking).Select(n=>n.Name+" · "+n.Summary.ToLowerInvariant()).ToArray();
            return list.Length==0?"Check breeding limits and combinations":string.Join(", ",list);
        }
    }
    static int Learns(Pal p,ActiveSkill move)=>move==null?0:p.InternalAttackLeveling.Where(e=>e.AttackInternalId==move.InternalName)
        .Select(e=>e.Level).DefaultIfEmpty(0).Min();
    static bool Knows(PalInstance p,ActiveSkill move){
        int level=Learns(p.Pal,move);
        return p.ActiveSkills?.Any(x=>x?.InternalName==move.InternalName)==true||level>0&&level<=p.Level;
    }
    static int Distance(Pal from,Pal target)=>from.InternalName==target.InternalName?0:
        PassiveCatalog.CanReach(from,target)?PassiveCatalog.Pairs.MinBreedingSteps[from][target]:int.MaxValue;
    internal static Report Check(Pal target,IEnumerable<PalInstance> roster,PassiveSkill[] must,ActiveSkill[] moves,
        int steps,int extra=4,PassiveSkill[] optional=null,PalGender gender=PalGender.WILDCARD,int hp=0,int attack=0,int defense=0){
        var wanted=must.Concat(optional??[]).Select(t=>t.InternalName).ToHashSet();
        var pals=roster.Where(p=>p?.Pal!=null).ToArray();
        var distance=pals.Select(p=>p.Pal).DistinctBy(p=>p.InternalName).ToDictionary(p=>p.InternalName,p=>Distance(p,target));
        bool Filter(PalInstance p)=>(p.PassiveSkills?.Count(t=>t!=null&&!wanted.Contains(t.InternalName))??0)>extra;
        Need Assess(PassiveSkill passive,ActiveSkill move){
            int native=Learns(target,move);
            var have=pals.Where(p=>passive!=null?PassiveCatalog.Carries(p,passive):Knows(p,move)).ToArray();
            int D(PalInstance p)=>move?.CanInherit==false&&p.Pal.InternalName!=target.InternalName?int.MaxValue:distance[p.Pal.InternalName];
            var ready=have.Where(p=>!p.IsOnExpedition).OrderBy(D).ToArray();
            Need Result(Availability state,PalInstance p,int level=0)=>new(passive,move,state,p,ready.Length,p==null?0:D(p),level,native);
            if(ready.FirstOrDefault(p=>D(p)<=steps&&!Filter(p)) is {} ok)return Result(Availability.Present,ok);
            if(move!=null){
                var learner=pals.Where(p=>!p.IsOnExpedition&&!Filter(p)&&D(p)<=steps)
                    .Select(p=>(Pal:p,Level:Learns(p.Pal,move))).Where(x=>x.Level>x.Pal.Level)
                    .OrderBy(x=>D(x.Pal)).ThenBy(x=>x.Level-x.Pal.Level).FirstOrDefault();
                if(learner.Pal!=null)return Result(Availability.Learn,learner.Pal,learner.Level);
            }
            if(ready.Length==0)return have.Length==0?Result(Availability.Missing,null):Result(Availability.Away,have[0]);
            var first=ready[0];
            return Result(D(first)==int.MaxValue?Availability.Incompatible:D(first)>steps?Availability.TooFar:Availability.Filtered,first);
        }
        Close Score(PalInstance p){
            var missing=must.Where(t=>!PassiveCatalog.Carries(p,t)).Select(t=>t.Name)
                .Concat(moves.Where(a=>!Knows(p,a)).Select(a=>a.Name)).ToArray();
            return new(p,must.Length+moves.Length-missing.Length,missing);
        }
        var best=pals.Where(p=>p.Pal.InternalName==target.InternalName&&!p.IsOnExpedition).Select(Score)
            .OrderByDescending(x=>x.Score).ThenByDescending(x=>x.Pal.Gender==gender)
            .ThenBy(x=>Math.Max(0,hp-x.Pal.IV_HP)+Math.Max(0,attack-x.Pal.IV_Attack)+Math.Max(0,defense-x.Pal.IV_Defense))
            .ThenByDescending(x=>x.Pal.Level).FirstOrDefault();
        return new(must.Select(t=>Assess(t,null)).ToArray(),moves.Select(a=>Assess(null,a)).ToArray(),best);
    }
    internal static string Learners(ActiveSkill move,Pal target)=>string.Join(", ",PassiveCatalog.Db.Pals
        .Select(p=>(Pal:p,Level:Learns(p,move))).Where(x=>x.Level>0&&x.Pal.InternalName!=target.InternalName&&PassiveCatalog.CanReach(x.Pal,target))
        .OrderBy(x=>x.Level).ThenBy(x=>x.Pal.Name).Take(4).Select(x=>PassiveCatalog.Label(x.Pal)+" (Lv "+x.Level+")"));
}
