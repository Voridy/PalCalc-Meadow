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

    static readonly string[] homeCards=["World overview","Continue playing","Goals and supplies","Recent changes","Favorite runs","Recent Pals"];
    void CompareSaves99(){
        var w=Popup99("Compare saves",700,636);
        var body=Col();
        void Show(){
            body.Children.Clear();
            var last=journal.Checkpoint;
            body.Add(Heading("Changes since your checkpoint"));
            body.Add(Note("A checkpoint keeps a list of Pals and scanned supplies for these players. It stays in Meadow and can’t restore a game save."));
            var actions=Buttons();
            actions.Add(Small(last==null?"Save checkpoint":"Replace checkpoint",()=>{
                if(last!=null&&!Confirm99("Replace this checkpoint with the current roster and available supplies?"))return;
                journal.Checkpoint=new(DateTime.Now,journal.Roster.ToList(),storeData?.Bins.Count>0?new(available):null);
                if(!SaveJournal())journal.Checkpoint=last;
                Show();
            },true));
            if(last!=null)actions.Add(Small("Remove checkpoint",()=>{
                if(!Confirm99("Remove this comparison checkpoint?"))return;
                journal.Checkpoint=null;if(!SaveJournal())journal.Checkpoint=last;Show();
            }));
            body.Add(actions.Sp(0,8,0,10));
            if(last==null)return;
            body.Add(T($"{last.Saved:g}    ·    {last.Pals.Count:N0} Pals then    ·    {journal.Roster.Count:N0} now",15,Blue,true,true));
            var changes=journal.SinceCheckpoint().ToList();
            foreach(var change in changes)body.Add(Note(change,Ink));
            if(changes.Count==0)body.Add(Note("No new Pals, passives, perfect IVs, levels or stars to report."));
            var remembered=last.Pals.Select(x=>x.Key).ToHashSet();
            var fresh=journal.Roster.Where(x=>!remembered.Contains(x.Key)).Select(x=>x.Name).Take(30).ToArray();
            if(fresh.Length>0)body.Add(Note("New arrivals    ·    "+string.Join(", ",fresh),Mint));
            body.Add(Heading("Inventory"));
            if(last.Items==null||storeData?.Bins.Count is not >0){body.Add(Note("Both saves need a completed storage scan to compare supplies."));return;}
            var diff=last.Items.Keys.Union(available.Keys).Select(k=>(Key:k,Before:last.Items.GetValueOrDefault(k),Now:available.GetValueOrDefault(k)))
                .Where(d=>d.Now!=d.Before).OrderByDescending(d=>Math.Abs((double)d.Now-d.Before)).ToArray();
            body.Add(Note($"{diff.Length:N0} items changed"));
            foreach(var d in diff)body.Add(Note($"{atlas.Goods.GetValueOrDefault(d.Key)?.Name??d.Key}    ·    {d.Before:N0} → {d.Now:N0}    ({d.Now-d.Before:+#,##0;-#,##0})",d.Now>d.Before?Mint:Gold));
        }
        var panel=new DockPanel();
        panel.Place(Small("Done",w.Close,true),Dock.Bottom);
        panel.Add(Scroll(body));w.Content=panel.Sp(18,16,16,14);Show();w.ShowDialog();
    }
    FrameworkElement HomePage(){
        var wrap=Col();
        var scroll=Scroll(wrap.Sp(20,16,20,16));
        void Draw(){
            wrap.Children.Clear();
            var head=wrap.Add(new DockPanel());
            head.Place(Small("Customize Home",Configure99),Dock.Right);
            head.Add(T(live==null?"Home":live.WorldName+"    ·    Day "+live.InGameDay,23,Ink,true,true));
            var shortcuts=Buttons(Small("Workspaces",()=>SelectPage(SpacesTab),true),Small("Compare Pals",()=>SelectPage(CompareTab)));
            foreach(var id in nav.Pins.Where(Exists).Except([SpacesTab,CompareTab,HomeTab]))shortcuts.Add(Small(PageTitle(id),()=>SelectPage(id)));
            wrap.Add(shortcuts.Sp(0,5,0,10));
            bool Visible(int n)=>!nav.HiddenCards.Contains(homeCards[n]);
            StackPanel Section(int n){
                var inner=Col(T(homeCards[n],17,Ink,true,true).Sp(0,0,0,6));wrap.Add(Block(inner).Sp(0,0,0,10));return inner;
            }
            if(journal.Guard.ReadOnly)wrap.Add(Note("Saved workspaces couldn’t be opened safely. Your file is protected and changes won’t be saved.",Gold));
            if(Visible(0)){
                var overview=Section(0);
                if(live==null)overview.Add(Note("You’re browsing without a save. Open a world to see your Pals, supplies and recent changes."));
                else{
                    var deck=Checklist().Where(x=>x.Group=="Paldeck").ToArray();
                    var data=Buttons();
                    data.Add(Small($"{roster.Count():N0} Pals",()=>SelectPage(Finder)));
                    data.Add(Small($"Paldeck   {deck.Count(x=>x.Observed):N0} / {deck.Length:N0}",()=>SelectPage(ProgressTab)));
                    data.Add(Small($"{roster.Count(x=>Ivs(x.Pal).All(v=>v==100)):N0} perfect IVs",PerfectIV));
                    data.Add(Small($"{desk.Missions.Count} goals",()=>SelectPage(GoalsTab)));
                    overview.Add(data);
                    if(storeData?.Bins.Count>0){
                        var ids=new[]{"Money","DogCoin"}.Concat(soulIds);
                        overview.Add(Note(string.Join("     ·     ",ids.Select(k=>$"{atlas.Goods.GetValueOrDefault(k)?.Name??k}   {available.GetValueOrDefault(k):N0}")),Ink));
                    }else overview.Add(Note(stockMessage));
                    overview.Add(Note($"Save updated {live.LastModified:g}"+(journal.LastRefresh==default?"":$"    ·    Checked {journal.LastRefresh:g}")));
                }
            }
            if(Visible(1)){
                var resume=Section(1);
                var items=Buttons();
                foreach(var m in desk.Missions.Where(m=>journal.Projects.ContainsKey(m.Id)).OrderByDescending(m=>journal.Projects[m.Id].Updated).Take(3))
                    items.Add(Small(m.Name,()=>ResumeSpace(m),true));
                if(save!=null)foreach(var draft in journal.Drafts.Take(3)){
                    if(!atlas.Species.TryGetValue(draft.Species,out var c))continue;
                    var d=draft;
                    items.Add(Small("Breed "+c.Name,()=>{
                        if(ReadDraft() is {} current&&JsonSerializer.Serialize(current)!=JsonSerializer.Serialize(d)&&
                            !Confirm99("Open this target? Your current target will stay in recent breeding projects."))return;
                        CaptureRecentDraft();
                        if(!RestoreDraft(d,true))Notice99("Finish your current search first, then check that the target and its skills are still available.");
                    }).Tip("IVs   "+string.Join(" / ",d.IVs??[])+"    ·    "+(d.Required?.Length??0)+" required passives"));
                }
                foreach(var run in journal.RecentRuns.Select(k=>RunCatalog.Runs.FirstOrDefault(r=>r.Key==k)).OfType<FarmRun>().Take(3))
                    items.Add(Small(run.Title,()=>Farm(run.Key)));
                foreach(var id in recentPages.Where(i=>Exists(i)&&i!=HomeTab&&i!=Preferences).Take(4))items.Add(Small(PageTitle(id),()=>SelectPage(id)));
                if(items.Children.Count==0)items.Add(Small("Choose a farming run",()=>Farm("")));
                resume.Add(items);
            }
            if(Visible(2)){
                var pane=Section(2);var m=CurrentMission();
                if(m==null)pane.Add(Small("Plan a goal",()=>SelectPage(GoalsTab)));
                else try{
                    var plan=Evaluate(m,true,true);
                    pane.Add(Buttons(Small(m.Name,()=>ShowMission(m),true),
                        T($"{plan.Rows.Count(x=>x.Done)} of {plan.Rows.Count} complete",14,Mint,true).Sp(8,6)));
                    foreach(var entry in plan.Rows.OrderBy(x=>x.Done).Take(4))
                        pane.Add(Note((entry.Done?"Ready    ·    ":"")+entry.Task.Label+"    ·    "+entry.Status,entry.Done?Mint:Ink));
                    if(storeData?.Bins.Count>0&&desk.History.Count>=2){
                        var prior=desk.History[^2].Totals;
                        foreach(var g in plan.Rows.Where(x=>x.Task.Kind=="Item").GroupBy(x=>x.Task.Id)){
                            long required=g.Sum(x=>(long)x.Task.Count);
                            if(g.All(r=>r.Done)&&prior.GetValueOrDefault(g.Key)<required&&available.GetValueOrDefault(g.Key)>=required)
                                pane.Add(Note($"You now have enough {g.First().Task.Label} for this goal.",Mint));
                        }
                    }
                    foreach(var item in plan.Rows.Where(x=>x.ToBreed>0&&x.Task.Path!=null).Take(3))
                        pane.Add(Note($"{item.Task.Label}    ·    Breeding plan saved for {item.ToBreed:N0} more.",Blue));
                }catch(Exception e)when(e is ArgumentException or InvalidOperationException or OverflowException or FormatException){
                    pane.Add(Note("Open Goals to review the quantities and choices for this plan.",Gold));
                    pane.Add(Small("Review goal",()=>ShowMission(m)));
                }
            }
            if(Visible(3)){
                var changes=Section(3);
                if(live!=null)changes.Add(Buttons(Small("Compare saves",CompareSaves99),Small("Refresh save",()=>RequestRead(true))));
                if(journal.Changes.Count==0)changes.Add(Note("Meadow compares this roster with the previous one each time you refresh."));
                else foreach(string s in journal.Changes)changes.Add(Note(s,Ink));
                if(storeData?.Bins.Count>0&&desk.History.Count>=2){
                    var a=desk.History[^2];var b=desk.History[^1];
                    var diff=a.Totals.Keys.Union(b.Totals.Keys).Select(k=>(Key:k,Change:b.Totals.GetValueOrDefault(k)-a.Totals.GetValueOrDefault(k)))
                        .Where(d=>d.Change!=0).OrderByDescending(d=>Math.Abs((double)d.Change)).Take(6).ToArray();
                    if(diff.Length>0){
                        changes.Add(Note("Largest inventory changes since "+a.Time.ToLocalTime().ToString("g")));
                        changes.Add(Buttons(diff.Select(d=>Small($"{atlas.Goods.GetValueOrDefault(d.Key)?.Name??d.Key}   {d.Change:+#,##0;-#,##0}",()=>{
                            if(atlas.Goods.TryGetValue(d.Key,out var c))Open(c);else Go(Items,d.Key);
                        })).ToArray()));
                    }
                }
            }
            if(Visible(4)){
                var runs=Section(4);var row=Buttons(Small("Browse farming runs",()=>Farm("")));
                foreach(var r in RunCatalog.Runs.Where(r=>prefsBook.FavoriteRuns.Contains(r.Key)))row.Add(Small(r.Title,()=>Farm(r.Key)));
                runs.Add(row);
            }
            if(Visible(5)){
                var recents=Section(5);var pals=Buttons();
                foreach(string id in journal.RecentPals)
                    if(atlas.Species.TryGetValue(id,out var c))pals.Add(Small(c.Name,()=>Open(c)));
                if(pals.Children.Count==0)pals.Add(Small("Browse Palpedia",()=>SelectPage(Dex)));
                recents.Add(pals);
            }
        }
        paint[HomeTab]=Draw;return scroll;
    }
}
