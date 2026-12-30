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

    FrameworkElement SearchActions(string raw,FieldCard selected,Action<string> find,out Action first){
        var box=Col();var buttons=Buttons();
        var actions=new List<(string Label,Action Run)>();
        var word=Search99.Alias(Fold(raw.Trim()));
        void Offer(string label,Action run){
            if(actions.Any(a=>a.Label==label))return;
            actions.Add((label,()=>{
                PlayerJournal.Touch(journal.Recent,raw.Trim());SaveJournal();run();
            }));
        }
        bool Match(string key)=>Fold(key).Contains(word);
        if(word.Length==0){
            first=null;
            var hot=Buttons(Small("Workspaces",()=>SelectPage(SpacesTab)),Small("Compare Pals",()=>SelectPage(CompareTab)),
                Exists(Finder)?Small("Perfect IVs",PerfectIV):null,Small("Change theme",()=>Appearance.Open(host)),Small("Layout",Configure99));
            box.Add(hot);
            if(journal.Recent.Count!=0){
                box.Add(Heading("Recent searches"));
                foreach(string s in journal.Recent.Take(6))buttons.Add(Small(s,()=>find(s)));
                buttons.Add(Small("Clear history",()=>{journal.Recent.Clear();SaveJournal();find("");}));
                box.Add(buttons);
            }
            return box.Sp(0,0,0,12);
        }
        if(Match("encyclopedia")||Match("wiki"))Offer("Open "+PageTitle(Wiki),()=>SelectPage(Wiki));
        if(Match("theme")||Match("colors")||Match("colours"))Offer("Change theme",()=>Appearance.Open(host));
        if(Match("layout")||Match("tabs")||Match("navigation")||Match("scale"))Offer("Layout and shortcuts",Configure99);
        if(Exists(Finder)&&Match("perfectiv"))Offer("Find perfect IVs",PerfectIV);
        if(Match("farm")||Match("runs"))Offer("Browse farming runs",()=>Farm(""));
        var defaultNames=new LayoutPrefs().Names;
        foreach(int id in Enumerable.Range(0,views.Length).Where(i=>i!=Discover&&Exists(i))){
            string name=PageTitle(id);
            if(Match(name)||id<defaultNames.Length&&Match(defaultNames[id]))Offer("Open "+name,()=>SelectPage(id));
        }
        for(int j=0;j<jobs.Length;j++){
            int id=j;
            if(Match(jobLabels[j])||Match(jobs[j]))Offer(jobLabels[j]+" workers",()=>{
                chosenJob=id;jobFocus="";paint.Remove(WorkerTab);SelectPage(WorkerTab);
            });
        }
        if(selected?.Section=="Items"){
            if(RunCatalog.Source(selected.Id) is string route)Offer("Farm "+selected.Name,()=>Farm(route));
            if(atlas.Methods.ContainsKey(selected.Id))Offer("Craft "+selected.Name,()=>SetOrder(selected.Id));
        }
        if(selected?.Section=="Pals"&&selected.FoldedName.Contains(word)){
            Offer("Compare "+selected.Name,()=>AddComparison(new(selected.Id)));
            Offer("Open "+selected.Name,()=>Open(selected));
        }
        if(Exists(Finder)&&word.Length>2){
            foreach(var found in roster.Where(r=>!string.IsNullOrWhiteSpace(r.Pal.NickName)&&Match(r.Pal.NickName)).Take(2))
                Offer("Find "+found.Pal.NickName+" · "+found.Where,()=>FindOwned(found.Pal));
        }
        if(word.Length>1){
            foreach(var r in RunCatalog.Runs.Where(r=>Match(r.Keywords)||Fold(r.Keywords).Contains(Fold(raw)))
                .OrderByDescending(r=>Match(r.Title)).Take(4))Offer(r.Title,()=>Farm(r.Key));
            foreach(var m in desk.Missions.Where(m=>Match(m.Name)).Take(3)){
                if(journal.Projects.ContainsKey(m.Id))Offer("Resume "+m.Name,()=>ResumeSpace(m));
                else Offer("Goal · "+m.Name,()=>ShowMission(m));
            }
        }
        first=selected==null||!selected.FoldedName.Contains(word)?actions.FirstOrDefault().Run:null;
        foreach(var a in actions.Take(7))buttons.Add(Small(a.Label,a.Run));
        if(buttons.Children.Count>0)box.Add(buttons);
        if(word.Length is >=4 and <=60&&(selected==null||!selected.FoldedName.Contains(word))&&actions.Count==0){
            var names=atlas.Pals.Concat(atlas.Items).Concat(atlas.Skills).Select(c=>c.Name)
                .Concat(jobLabels).Concat(defaultNames).Concat(RunCatalog.Runs.Select(r=>r.Title));
            var fixes=names.Distinct().Select(n=>(Text:n,Cost:Search99.Distance(word,Fold(n))))
                .Where(x=>x.Cost>0&&x.Cost<=(word.Length<7?1:2)).OrderBy(x=>x.Cost).ThenBy(x=>x.Text).Take(3).ToList();
            if(fixes.Count>0){
                box.Add(Note("Did you mean…",Blue));
                box.Add(Buttons(fixes.Select(x=>Small(x.Text,()=>find(x.Text))).ToArray()));
            }
        }
        return box.Sp(0,0,0,10);
    }
}
