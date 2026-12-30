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

    int compareJob,compareView;
    void CompareOwned(PalInstance p)=>AddComparison(new(Species(p),KeyOf(p),p.IsAlpha==true));
    void CompareWorker(JobPick x){
        compareJob=x.Job;compareView=0;
        AddComparison(new(x.Card.Id,KeyOf(x.Pal),x.Alpha));
    }
    void CompareMenu(FrameworkElement item,FieldCard card,PalInstance p=null,bool alpha=false,int job=-1){
        if(card==null)return;
        var menu=item.ContextMenu??new ContextMenu();
        var entry=new ComparisonPal(card.Id,KeyOf(p),alpha||p?.IsAlpha==true);
        Menu99(menu,"Add to comparison",()=>{
            if(job>=0){compareJob=job;compareView=0;}
            AddComparison(entry,false);
        });
        Menu99(menu,"Open comparison",()=>SelectPage(CompareTab));
        item.ContextMenu=menu;
    }
    void AddComparison(ComparisonPal entry,bool jump=true){
        if(!atlas.Species.ContainsKey(entry.Species))return;
        if(!journal.Comparison.Contains(entry)){
            if(journal.Comparison.Count>=4){Notice99("You’ve picked four Pals. Open Compare Pals and remove one to make room.");return;}
            journal.Comparison.Add(entry);SaveJournal();
        }
        if(jump)SelectPage(CompareTab);
        else if(activeTab==CompareTab||floating.ContainsKey(CompareTab))paint.GetValueOrDefault(CompareTab)?.Invoke();
    }
    FrameworkElement ComparisonPage(){
        var root99=new DockPanel();
        var top=root99.Place(Col(),Dock.Top);
        var table=Col();
        var scroll=root99.Add(Scroll(table));scroll.HorizontalScrollBarVisibility=ScrollBarVisibility.Auto;
        var choices=atlas.Pals.OrderBy(c=>c.Name).ToArray();
        var picker=Pick(choices.Select(c=>c.Name),0);picker.Width=202;picker.IsTextSearchEnabled=true;
        var jobsBox=Pick(jobLabels,compareJob);jobsBox.Width=206;
        string[] views99=["Work & food","Combat","Breeding","Movement"];
        jobsBox.SelectionChanged+=(s,e)=>{if(jobsBox.SelectedIndex>=0&&jobsBox.SelectedIndex!=compareJob){compareJob=jobsBox.SelectedIndex;Draw();}};
        void Draw(){
            top.Children.Clear();table.Children.Clear();
            var picks=journal.Comparison.ToArray();
            var cards=picks.Select(p=>atlas.Species.GetValueOrDefault(p.Species)).ToArray();
            var owned=picks.Select(p=>string.IsNullOrEmpty(p.Key)?null:roster.FirstOrDefault(r=>KeyOf(r.Pal)==p.Key&&Species(r.Pal)==p.Species)).ToArray();
            var title=new DockPanel();
            title.Place(Small("Clear",()=>{journal.Comparison.Clear();SaveJournal();Draw();}),Dock.Right);
            title.Add(T($"Compare Pals    {picks.Length} / 4",21,Ink,true));
            top.Add(title);
            if(picker.Parent is Panel holder)holder.Children.Remove(picker);
            top.Add(Buttons(picker,Small("Add species",()=>{
                if(picker.SelectedIndex>=0)AddComparison(new(choices[picker.SelectedIndex].Id),false);
            },true),Small("Palpedia",()=>SelectPage(Dex)),Exists(Finder)?Small("My Pals",()=>SelectPage(Finder)):null,
                Small("Worker settings",()=>SelectPage(WorkerTab))));
            top.Add(Tip99(Note("Right-click a Pal in Workers, Palpedia or Pal Finder to add it while you browse.")));
            var tabs=Buttons();
            for(int j=0;j<views99.Length;j++){
                int n=j;tabs.Add(Small(views99[j],()=>{compareView=n;Draw();scroll.ScrollToTop();},n==compareView));
            }
            if(compareView==0){
                if(jobsBox.Parent is Panel old)old.Children.Remove(jobsBox);
                jobsBox.SelectedIndex=compareJob;tabs.Add(jobsBox);
            }
            top.Add(tabs.Sp(0,4,0,8));
            table.MinWidth=0;
            if(picks.Length==0){table.Add(Banner("Which Pals are you deciding between?","Choose a species above or open Pal Finder to compare individual Pals from your save."));return;}
            int[] ix=Enumerable.Range(0,picks.Length).ToArray();
            table.MinWidth=155+168*picks.Length;
            int stripe=0;
            void Line99(string label,Func<int,FrameworkElement> cell){
                var g=new Grid{Background=B(stripe++%2==0?Side:Card)};
                g.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(155)});
                g.Add(T(label,13,Dim,true,true).Sp(10,9,6,9));
                foreach(int i in ix){
                    g.ColumnDefinitions.Add(new ColumnDefinition());
                    var data=cell(i);Grid.SetColumn(data,i+1);g.Add(data.Sp(9,9,9,9));
                }
                table.Add(g);
            }
            void Text99(string label,Func<int,string> val)=>Line99(label,i=>T(string.IsNullOrWhiteSpace(val(i))?"—":val(i),13.5,Ink,false,true));
            void Metric(string label,Func<int,double?> value,string fmt="N0",bool smaller=false){
                var v=ix.Select(value).ToArray();double? best=smaller?v.Min():v.Max();
                bool different=v.Distinct().Count(a=>a!=null)>1;
                Line99(label,i=>{
                    bool win=different&&v[i]==best;
                    return T((win?(smaller?"↓  ":"↑  "):"")+(v[i]?.ToString(fmt)??"—"),14,win?Signals10.Green:Ink,win,true);
                });
            }
            void Fact(string key)=>Metric(key,i=>cards[i]?.Facts.ContainsKey(key)==true?Stat(cards[i],key):null);
            Line99("Pal",i=>{
                var e=picks[i];var c=cards[i];var r=owned[i];
                var name=(e.Alpha?"Alpha ":"")+(c?.Name??e.Species);
                var where=string.IsNullOrEmpty(e.Key)?"Species":r==null?"Missing from this save":r.Name+"  ·  "+r.Where;
                return Col(c==null?null:Portrait(c,48),T(name,16,Ink,true,true),Note(where),
                    Buttons(Small("Remove",()=>{journal.Comparison.Remove(e);SaveJournal();Draw();}),
                        r!=null?Small("Find",()=>FindOwned(r.Pal)):c==null?null:Small("View",()=>Open(c))));
            });
            top.Add(Tip99(Note("An arrow marks the best value in each row. A dash means the value doesn’t apply or isn’t available.")));
            if(compareView==0){
                var cfg=desk.Work.Copy();var rows=new JobPick[picks.Length];
                foreach(var group in ix.GroupBy(i=>string.IsNullOrEmpty(picks[i].Key)?0:cfg.Scope==2?2:1).ToArray()){
                    cfg.Scope=group.Key;
                    var candidates=Workers(compareJob,cfg,Engine(cfg),AvailablePartners(cfg),cfg.Bonuses);
                    foreach(int i in group){
                        var sel=picks[i];
                        string key=group.Key!=0?sel.Key:sel.Alpha?"alpha:"+sel.Species:sel.Species;
                        var x=candidates.FirstOrDefault(r=>r.Card.Id==sel.Species&&r.Key==key);
                        if(x==null&&group.Key==0&&sel.Alpha)x=candidates.FirstOrDefault(r=>r.Card.Id==sel.Species);
                        if(x?.Eligible==true)rows[i]=x;
                    }
                }
                string meal=atlas.Goods.GetValueOrDefault(cfg.Food)?.Name??cfg.Food;
                top.Add(Note($"{jobLabels[compareJob]}   ·   {meal}   ·   Base Pal bonuses {(cfg.Bonuses?"on":"off")}   ·   Estimates use your Workers settings.",Blue));
                if(compareJob==11)top.Add(Note("Ranch output is only comparable for Pals that produce the same item.",Gold));
                Text99("Build",i=>rows[i]==null?"Unavailable for this job":rows[i].Pal==null?"Planned species":desk.Work.Scope==2?"Planned upgrades":"As saved");
                if(compareJob==11)Text99("Drop",i=>cards[i]==null?null:RanchDrop(cards[i].Name));
                Metric("Work level",i=>rows[i]?.E.Level);
                Metric("Output score",i=>rows[i]?.E.Output,"N2");
                Metric("Working min/h",i=>rows[i]?.E.Active*60,"N2");
                Metric("Meals per hour",i=>rows[i]?.E.Meals,"N2",true);
                Metric("Food buff uptime",i=>rows[i]?.E.Coverage,"P1");
                Metric("Food trips, s/h",i=>rows[i]?.E.FeedTime,"N1",true);
                Metric("Rest, s/h",i=>rows[i]?.E.RestTime,"N1",true);
                Metric("SAN lost per hour",i=>rows[i]?.E.NetSan,"N1",true);
                Metric("Awake",i=>rows[i]?.E.Awake,"P1");
                Metric("Movement score",i=>rows[i]?.E.Motion,"N1");
                Text99("Passives",i=>rows[i] is {} x?string.Join(", ",x.Pal!=null&&desk.Work.Scope!=2?x.Current:x.Build):null);
                Text99("Helpers",i=>rows[i] is {} x?string.Join(", ",x.Helpers):null);
            }else{
                Text99("Elements",i=>cards[i]?.Group);
                if(compareView==3){
                    foreach(var key in new[]{"Run","Sprint","Walk","Transport","Stamina"})Fact(key);
                    Text99("Size",i=>cards[i]?.Facts.GetValueOrDefault("Size"));
                }else{
                    if(compareView==1){
                        top.Add(Note("Health, attack and defense are base species stats. Individual IVs are shown separately.",Blue));
                        Fact("Health");Fact("Attack");Fact("Defense");
                    }else{
                        Text99("Gender",i=>owned[i] is {} r?Sex(r.Pal.Gender):null);
                        Text99("Breeding power",i=>cards[i]?.Facts.GetValueOrDefault("Breeding power"));
                        Text99("Innate passives",i=>string.Join(", ",cards[i]?.Traits??[]));
                    }
                    Metric("Level",i=>owned[i]?.Pal.Level);
                    Metric("Stars",i=>owned[i] is {} r?Stars(r.Pal):null);
                    foreach(int k in Enumerable.Range(0,3))Metric(new[]{"HP IV","Attack IV","Defense IV"}[k],i=>owned[i] is {} r?Ivs(r.Pal)[k]:null);
                    Text99("Active skills",i=>owned[i]?.Attacks);
                }
                Text99("Saved passives",i=>owned[i] is {} r?string.Join(", ",Skills(r.Pal)):null);
                Text99("Partner skill",i=>cards[i]?.Partner);
            }
        }
        paint[CompareTab]=Draw;return root99.Sp(16,10,16,8);
    }
}
