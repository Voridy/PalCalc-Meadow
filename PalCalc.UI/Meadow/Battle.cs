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

    CancellationTokenSource pendingBattle;
    FrameworkElement BattlePage(){
        bool loadingForm=false;
        var left=TitleBar("Combat planner","Pick a boss to compare raid teams or tower parties.");
        var right=Col();var scroll=Scroll(right);
        var bosses=Encounters();int idx=Math.Clamp(startEncounter10,0,bosses.Length-1),phase=0,pool=save==null?0:1,preset=0,style=0,page=0,limit=0;
        bool fruit=false,free=false,teamView=false,weak=false,stockOnly=false,direct=false,awaken=false,alphaHealth=true;
        startEncounter10=0;
        var size=Edit(bosses[idx].Tower?"5":"50",2,"Maximum deployed at once");
        var overrideGuard=Edit("",5,"Enter the boss’s damage reduction if your game uses a different value.");
        var contact=Edit("80",5,"How often your attacks land (%)");
        var delay=Edit("2",5,"How long each attack takes in seconds");
        var hp=Edit("",10,"Boss HP in this phase");
        var window=Edit("600",4,"Seconds remaining");var observed=Edit("",11,"HP removed in a timed run");var sample=Edit("30",5,"Observed seconds");
        var level=Edit("80",2,"Level after upgrades");
        var trust=Edit("10",2,"Trust rank after upgrades (0–10)");
        var stab=Edit("1.5",4,"Damage bonus when a move matches the Pal’s element");
        string query="",lastKey="";
        List<Combatant> scores=null;
        CheckBox ready=null,individual=null;ComboBox builds=null;TextBlock teamLabel=null;
        var swap=Pick(new[]{"Opening","After the shift"},0,i=>{phase=i;hp.Clear();observed.Clear();Refresh();});swap.IsEnabled=bosses[idx].Shift!="";
        builds=Pick(new[]{"Best combination","Element specialist","No combat stat penalties","Life steal","Rank 1–3 traits","Attack boosts only"},0,i=>{preset=i;Refresh();});
        teamLabel=T("",12,Dim,false,true);
        left.Add(Form("Encounter",Pick(bosses.Select(x=>x.Name),idx,i=>{
            hp.Clear();observed.Clear();idx=i;swap.IsEnabled=bosses[i].Shift!="";phase=0;size.Text=bosses[i].Tower?"5":"50";swap.SelectedIndex=0;Refresh();
        })));
        left.Add(Form("Boss phase",swap));
        left.Add(Form("Pals to compare",Pick(new[]{"All species • after upgrades","My Pals • as they are","My Pals • after upgrades"},pool,i=>{pool=i;Refresh();})));
        left.Add(Form("Passive search",builds));
        ready=Tick("Only use passives I can get",false,b=>{stockOnly=b;Refresh();});
        ready.Tip("Counts passives your Pals know, breeding donors, implants you own and surgery you can pay for with gold. Each Pal is checked separately. Breeding still uses your exclusions and gold limit.");
        left.Add(ready);
        individual=Tick("Keep this Pal",false,b=>{direct=b;Refresh();});
        individual.Tip("Only use passives this Pal knows or can learn at the Surgery Table. You won’t need to breed a replacement.");
        left.Add(individual);
        left.Add(Form("Rank by",Pick(new[]{"Damage × √durability","Sustained damage","Survival first","Opening burst"},0,i=>{style=i;Refresh();})));
        left.Add(Cells(Form("Team slots",size),Form("Per species",Pick(new[]{"No cap","1","2","5","10","20","25"},0,i=>{limit=new[]{0,1,2,5,10,20,25}[i];Refresh();}))));
        left.Add(Tick("Include Skill Fruits",fruit,b=>{fruit=b;Refresh();}));
        left.Add(Tick("Only idle Pals in my Palbox",free,b=>{free=b;Refresh();}));
        int extraStart=left.Children.Count;
        left.Add(ExpandArea("Damage assumptions",Col(Cells(Form("Hit rate %",contact),Form("Attack time (s)",delay)),Cells(Form("Level",level),Form("Trust",trust)),Cells(Form("Same type ×",stab),Form("Reduction %",overrideGuard)),
            Tick("Add 20% HP for my Alpha Pals",true,b=>{alphaHealth=b;Refresh();}),
            Tick("Assume Awakening (+10% base stats)",false,b=>{awaken=b;Refresh();}),
            Tick("Weak point hits ×1.5",false,b=>{weak=b;Refresh();}),Note("With upgrades, each Pal has 100 in every IV, four stars and +20 souls. Choose ‘as they are’ to use the Trust rank in your save, or zero if it’s missing. The Alpha HP bonus is an estimate. Food and temporary buffs don’t count."))));
        left.Add(ExpandArea("Can I beat the timer?",Col(Cells(Form("Phase HP",hp),Form("Seconds left",window)),
            Note("Time part of a fight with this team. Enter how much HP the boss lost and how long it took. Leave HP removed blank to compare attack scores only."),
            Cells(Form("HP removed",observed),Form("Time taken (s)",sample)))));
        FoldOptions(BattleTab,left,extraStart,"Advanced combat settings");
        left.Add(Small("Recalculate team",Refresh,true));
        left.Add(teamLabel);
        var search=Field("Filter by Pal, move or passive",q=>{query=Fold(q);page=0;Show();},out var box);
        left.Add(box.Sp(0,7));left.Add(Note("Only Pals that match your search can join the team. Pals away on expeditions can’t join."));
        collectBattle=()=>ReadForm(left);
        loadBattle=raw=>{
            loadingForm=true;
            try{ApplyForm(left,raw);}finally{loadingForm=false;}
            Refresh();
        };
        var defaults99=collectBattle();left.Add(Small("Reset combat options",()=>loadBattle(defaults99)));
        capturePage[BattleTab]=()=>{var raw=collectBattle();int n=page;bool teamOnly=teamView;return ()=>{
            loadBattle?.Invoke(raw);page=n;teamView=teamOnly;Show();
        };};
        void Refresh(){if(loadingForm)return;page=0;lastKey="";Show();}
        async void Show(){
            pendingBattle?.Cancel();
            using var request=CancellationTokenSource.CreateLinkedTokenSource(closing.Token);
            pendingBattle=request;
            var token=request.Token;
            right.Children.Clear();scroll.ScrollToTop();
            var enemy=bosses[idx];bool changed=phase==1&&enemy.Shift!="";
            string type=changed?enemy.Shift:enemy.Types;
            builds.IsEnabled=level.IsEnabled=trust.IsEnabled=pool!=1;
            ready.IsEnabled=save!=null&&pool!=1;individual.IsEnabled=pool==2;
            try{
                int n=Math.Min(Integer(size.Text,1,50,"Team size"),enemy.Tower?5:50);
                var top=pool==1?80:Integer(level.Text,1,80,"Level after upgrades");
                int projectedTrust=pool==1?0:Integer(trust.Text,0,10,"Trust");
                double same=Num(stab.Text,.1,5,"Same-type multiplier");
                var fraction=Num(contact.Text,1,100,"Hit rate")/100*(weak?1.5:1);
                double reduction=overrideGuard.Text.Trim()==""?enemy.Guard:Num(overrideGuard.Text,0,99.99,"Reduction");
                var cast=Num(delay.Text,.1,20,"Animation time");
                double seconds=Num(window.Text,.1,3600,"Window");
                double health=hp.Text.Trim()==""?changed?0:RaidHealth(enemy.Slab,enemy.Level):Num(hp.Text,1,1e10,"Health");
                double measured=observed.Text.Trim()==""?0:Num(observed.Text,0,1e10,"HP removed")/Num(sample.Text,.1,3600,"Sample time");
                if(pool!=0&&roster.Count==0){right.Add(Banner("No Pals to compare","Choose All species to try any Pal, or open a world to use your own Pals.",Gold));return;}
                var key=$"{idx}:{phase}:{pool}:{preset}:{style}:{fruit}:{free}:{top}:{fraction}:{cast}:{reduction}:{projectedTrust}:{awaken}:{same}:{stockOnly}:{direct}:{alphaHealth}";
                if(key!=lastKey||scores==null){
                    var wait=Note("Comparing moves and passives that work together…",Blue);
                    right.Add(wait);
                    if(!Entry.testing)await Task.Delay(60,token);
                    var calculate=PrepareCombat(type,pool,preset,style,fruit,free,top,reduction,fraction,cast,stockOnly,direct,projectedTrust,awaken,same,alphaHealth?1.2:1);
                    var result=Entry.testing?calculate(token):await Task.Run(()=>calculate(token),token);
                    if(token.IsCancellationRequested)return;
                    right.Children.Remove(wait);
                    scores=result;lastKey=key;
                }
                var filtered=scores.Where(x=>!enemy.Tower||x.Card.Id!="KingWhale").Where(x=>query.Length==0||Fold(x.Card.Name+" "+x.Row?.Name+" "+string.Join(" ",x.Build)+" "+string.Join(" ",x.Moves.Select(m=>m.Name))).Contains(query)).ToList();
                var team=Assemble(filtered,n,limit==0?n:limit,pool==0,enemy.Tower);
                var groups=team.GroupBy(c=>c.Card.Id).ToArray();
                teamLabel.Text=pool==1?"Uses your Pals’ current passives, moves, IVs, stars and known soul upgrades.":pool==0?"You can use the same species up to your chosen limit.":direct?"Keeps this Pal and only uses passives it knows or can learn through surgery.":"You may need to breed a new Pal for this build.";
                var tags=type.Split(' ');
                string strengths=string.Join("  /  ",elements8.Where(a=>ElementRate(a,tags)>1).Select(a=>$"{a} ×{Fmt(ElementRate(a,tags))}"));
                var head=Col(T(enemy.Name+(enemy.Level>0?$"     Lv {enemy.Level}":""),21,Ink,true,true),
                    Note(type.Replace(" "," + ")+(health>0?$"    ·    {health:N0} HP    ·    {reduction}% reduction":$"    ·    {reduction}% assumed reduction")+(enemy.Tower?"    ·    Party of five, one active":"")),
                    T(strengths.Length==0?"No positive matchup":strengths,16,Mint,true,true));
                if(enemy.Shift!="")head.Add(Note($"{enemy.Types}   →   {enemy.Shift}. Change the boss phase to plan your next team. Enter the boss’s remaining HP for that phase.",Gold));
                if(health>0){
                    head.Add(Note($"You need {health/seconds:N1} HP/s to finish in {seconds:N0} s.",Blue));
                    if(measured>0)head.Add(Note($"Observed {measured:N1} HP/s   ·   {health/measured:N1} s to finish   ·   {Math.Abs(seconds-health/measured):N1} s "+(health/measured<=seconds?"to spare":"over time"),health/measured<=seconds?Mint:Gold));
                }
                right.Add(Block(head));
                var summary=Col(T($"{team.Count} / {n} slots    ·    {groups.Length} species",17,Ink,true,true),
                    Gauge((double)team.Count/n),Note(string.Join("    •    ",groups.Take(8).Select(g=>$"{g.Count()} × {g.First().Card.Name}"))+
                        (groups.Length>8?$"   + {groups.Length-8} more":"")));
                if(team.Count>0){
                    summary.Add(Pair(enemy.Tower?"Lead damage index / s":"Team damage index / s",(enemy.Tower?team.First().Offense:team.Sum(x=>x.Offense)).ToString("N1"),Mint,17));
                    var tally=team.Take(enemy.Tower?1:team.Count).Select(x=>Timeline(x.Moves,cast,seconds)).ToArray();
                    summary.Add(Note($"Rotation over {seconds:0.#} s    ·    {tally.Sum(x=>x.Casts):N0} completed casts    ·    {tally.Average(x=>x.Idle):N1} s idle per fighter    ·    {tally.Sum(x=>x.Total)/seconds:N1} index/s"));
                    if(pool!=1){
                        summary.Add(Note($"{scores.Sum(x=>(long)x.Compared):N0} passive sets checked across {scores.Count:N0} Pals. " +
                            (stockOnly?"Each Pal’s passives were checked separately.":"You may need more donors or implants.")));
                        foreach(var warning in ImplantWarnings(team,direct&&pool==2))summary.Add(Note(warning,Gold));
                    }
                    summary.Add(Note(enemy.Tower?"You can’t bring Panthalus into tower fights.":"Each base can have one Astralym and one Panthalus."));
                    summary.Add(Note(StockNote()));
                    summary.Add(Buttons(Small(teamView?"All rankings":"View lineup",()=>{teamView=!teamView;page=0;Show();}),
                        Small("Plan this team",()=>{
                            var goals=TeamTargets(team,pool,top).Select(t=>t with{DirectOnly=direct&&pool==2,ProjectedTrust=pool!=1?projectedTrust:0,Awaken=pool!=1&&awaken}).ToList();
                            if(atlas.Goods.TryGetValue("PalSummon_"+enemy.Slab,out var slab))goals.Add(ItemTask(slab,1));
                            goals.Add(new("Task","",1,$"Clear {enemy.Name}  ·  {type}"));
                            NewMission(enemy.Name+(changed?" • shift":""),goals);
                        },true),
                        Small("Copy lineup",()=>Clipboard.SetText("Pal\tLocation\tPassives\tMoves\n"+string.Join("\n",team.Select(x=>$"{x.Card.Name}\t{x.Row?.Where??"Projected"}\t{string.Join(", ",x.Build)}\t{string.Join(", ",x.Moves.Select(s=>s.Name))}"))))));
                }else summary.Add(Note("No Pals with suitable moves matched. Clear your search or try a larger group.",Gold));
                right.Add(Block(summary));
                right.Add(ExpandArea("How the scores work",Col(
                    Note("Use the hit score to compare attacks. It leaves out the boss’s defense. Score = 0.008 × attack × move power × element × same-type bonus × passive bonus × hit rate × (1 − damage reduction). Raid HP and damage reduction come from PalDB. Towers start at 0% reduction. You can adjust this for your version."),
                    Note($"Each Pal uses up to three moves and attacks every {cast:0.##} s with its strongest ready move. Burst counts one hit per move. Cooldown bonuses add together, as do matching elemental bonuses. A matching type gives ×{same:0.##}, an advantage gives ×1.5 and resistance gives ×0.5. Opposing advantages cancel."),
                    Note("Durability starts at HP × defense ÷ 1,000 and accounts for resistances against an even mix of the boss’s elements. Survival multiplies durability by sustained damage to the power of 0.2. Life steal favors a drain passive when available. Healing and immunity to control effects break ties. Damage scores leave out regeneration, status effects, weapon skills, projectile counts, hitboxes and temporary partner buffs."),
                    Note("Choose ‘as they are’ to keep your Pal’s passives. With upgrades, Meadow tries four compatible passives, including ones from breeding or surgery. Each slot is checked separately. Use Goals to check supplies for the whole team and Find path to check all four passives together."))));
                var list=teamView?team:filtered;
                right.Add(Heading(teamView?"Planned lineup":$"Builds to compare   ·   {filtered.Count:N0}"));
                Paging(right,list.Count,page,8,i=>{page=i;Show();});
                int index=page*8;
                foreach(var x in list.Skip(index).Take(8)){
                    var p=x.Row?.Pal;
                    var body=Col(PalHead(x.Card,$"{++index}.   {x.Card.Name}",$"{x.Card.Group}    ·    {x.Stats.HP:N0} HP    ·    {x.Stats.Attack:N0} ATK    ·    {x.Stats.Defense:N0} DEF"),
                        Pair("Damage / s    ·    Durability",$"{x.Offense:N1}    /    {x.Bulk:N0}",Mint),
                        Note($"Trust {x.Trust}   ·   "+(pool==1?"Saved passives":$"{x.Compared:N0} sets checked")+
                            (pool!=1&&x.Build.Length<4?"   ·   Open slots":"")),
                        x.Build.Length==0?Note("No passives"):TraitPanel(x.Card.Id,x.Build,p,direct:direct&&pool==2));
                    if(pool!=1&&p!=null&&!direct&&x.Build.Any(n=>!Skills(p).Contains(n)&&!PassiveCatalog.Named[n].SupportsSurgery))
                        body.Add(Note("This Pal can’t learn all four passives through surgery. Try another Pal or breed a new one.",Gold));
                    var fx=BattleEffects.Sum(x.Build);
                    if(pool!=1&&preset==3&&fx.Drain<=0)body.Add(Note("None of your selected sources offer life steal. Here’s the next best build.",Gold));
                    if(pool!=1&&preset==1&&fx.Power==0)body.Add(Note("No matching elemental boost is available. Here’s the next best build.",Gold));
                    body.Add(Note($"ATK {fx.Attack:+0;-0;0}%    DEF {fx.Defense:+0;-0;0}%    HP {fx.Health:+0;-0;0}%    Cooldown cut {fx.Haste}%"+
                        (fx.Drain>0?$"    Drain {fx.Drain}%":"")+(fx.Regen>0?$"    Regen +{fx.Regen}%":""),Blue));
                    if(x.Card.Id=="WorldTreeDragon")body.Add(Note("Uses the base form without mounted Anagenesis. Keep Homeostasis on the quest Pal.",Blue));
                    if(x.Card.Id=="KingWhale")body.Add(Note("You can use one per base. The damage score includes Resonant Guardian.",Blue));
                    if(x.Build.Contains("Mercy Hit"))body.Add(Note("Mercy Hit prevents a finishing blow.",Gold));
                    if(p!=null)body.Add(Note($"{x.Row.Name}   ·   Lv {p.Level}    ·    {x.Row.Where}"));
                    if(x.Moves.Length<3&&!fruit)body.Add(Note("Moves to compare   ·   "+x.Moves.Length+". Include Skill Fruits for more options.",Gold));
                    foreach(var m in x.Moves)body.Add(Note($"{m.Name}{(m.Fruit?"  + fruit":"")}   ·   {m.Type}   ·   {m.Damage:N1} / cast   ·   {m.Time:0.#} s",Ink));
                    var build=CombatTarget(x,pool,top) with{DirectOnly=direct&&pool==2,ProjectedTrust=pool!=1?projectedTrust:0,Awaken=pool!=1&&awaken};
                    body.Add(Buttons(TargetButton(build),Small("Palpedia",()=>Open(x.Card)),WikiButton(x.Card),p==null?null:Small("Find Pal",()=>FindOwned(p)),
                        Small("Upgrades",()=>GoUpgrade(p,x.Build,x.Card.Id,trust:pool==1?10:projectedTrust)),Small("Add to goal",()=>AppendTask(build))));
                    var panel99=Block(body);CompareMenu(panel99,x.Card,p);right.Add(panel99);
                }
                Paging(right,list.Count,page,8,i=>{page=i;Show();});
            }catch(OperationCanceledException) when(token.IsCancellationRequested){}
            catch(ArgumentException e) when(e is not ArgumentNullException){right.Children.Clear();right.Add(Note(e.Message,Gold));}
            catch(Exception e) when(!Entry.testing){
                if(!token.IsCancellationRequested){right.Children.Clear();right.Add(Note("Couldn’t finish comparing teams. "+e.Message,Gold));Entry.Log(e.ToString());}
            }finally{if(pendingBattle==request)pendingBattle=null;}
        }
        paint[BattleTab]=()=>{lastKey="";Show();};return WorkPanel(left,scroll,298);
    }

}

