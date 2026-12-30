using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using static Meadow.UI;

namespace Meadow;
internal partial class Planner {
    bool quickGuide;
    bool IsCollected(Spot p)=>p.Kind=="Pal Effigy"&&journal.Effigies.Contains(p.Id);
    bool RecentStop(Spot p)=>IsCollected(p)||p.Kind!="Pal Effigy"&&prefsBook.Done.GetValueOrDefault(atlas.Routes.Site(p).Id)>DateTime.UtcNow;
    void SetCollected(Spot p,bool value){
        bool old=IsCollected(p);
        if(value)journal.Effigies.Add(p.Id);else journal.Effigies.Remove(p.Id);
        if(!SaveJournal()){
            if(old)journal.Effigies.Add(p.Id);else journal.Effigies.Remove(p.Id);
        }
    }
    void ToggleStep(Itinerary route,int index){
        if(route!=itinerary||route.Guide==null||index<0||index>=route.Trips.Count)return;
        var leg=route.Trips[index];var guide=route.Guide;
        if(leg.Yield>0&&leg.To.Kind=="Pal Effigy"){
            bool collect=!guide.Checked.Contains(index+1);
            SetCollected(leg.To,collect);
            if(IsCollected(leg.To)!=collect)return;
        }
        guide.Toggle(index);
        if(leg.Yield>0&&leg.To.Kind!="Pal Effigy"&&guide.Checked.Contains(index+1)&&guide.Reminders&&!RecentStop(leg.To))
            VisitSpot(leg.To);
        if(canvas!=null&&canvas.PathLines==route.Trips){
            canvas.Visited=prefsBook.Done.Where(t=>t.Value>DateTime.UtcNow).Select(t=>t.Key).Concat(journal.Effigies).ToHashSet();
            canvas.InvalidateVisual();
        }
    }
    FrameworkElement GuideIntro(FarmRun run,int preset,Itinerary route,Action redraw){
        var detail=route?.Guide?.Text??RunGuide.Explain(run,preset);
        var header=new DockPanel();
        header.Place(Small(quickGuide?"Detailed guide":"Quick guide",()=>{quickGuide=!quickGuide;redraw();}),Dock.Right);
        header.Add(T(run?.Title??presets[preset],20,Ink,true,true));
        var pane=Col(header);
        pane.Add(T(detail.Goal,15,Mint,true,true).Sp(0,1,0,7));
        if(!quickGuide)pane.Add(Note(detail.Prep,Dim));
        pane.Add(T("How to run it",13,Ink,true).Sp(0,4));
        pane.Add(Note(detail.Method,Ink,14));
        if(!quickGuide){
            pane.Add(T("After the run",13,Ink,true).Sp(0,4));
            pane.Add(Note(detail.Again));
        }else pane.Add(ExpandArea("Preparation and when to return",Col(Note(detail.Prep),Note(detail.Again))));
        if(run!=null){
            var extra=Col();RunDetails(extra,run,redraw);
            pane.Add(ExpandArea(run.Visitor?"Base placement and merchant checklist":"Favorites, alternatives and other ways to get supplies",extra,run.Visitor&&!quickGuide));
        }
        return Block(pane);
    }
    FrameworkElement RunProgress(Itinerary current,Action redraw,Action<int> reveal){
        var guide=current.Guide;
        var bar=new DockPanel();
        var card=Col(bar);
        var watch=guide.Watch;
        if(guide.Started||guide.Checked.Count>0){
            bar.Place(Small("New lap",()=>{
                if((guide.Checked.Count>0||guide.Loot!=""||watch.Elapsed>TimeSpan.Zero)&&!Confirm99("Clear this lap’s time, checked steps and loot? Your visit reminders and collected effigies will stay saved."))return;
                guide.Reset();redraw();
            }),Dock.Right);
        }
        var progress=T(guide.Progress(),15,Ink,true,true);
        if(!guide.Complete)bar.Place(Small(watch.IsRunning?"Pause":guide.Started?"Resume":"Start timer",()=>{
            if(watch.IsRunning)watch.Stop();else{guide.Started=true;watch.Start();}
            redraw();
        },!watch.IsRunning),Dock.Right);
        bar.Add(progress);
        if(guide.Started){
            var loot=Edit(guide.Loot,9,"Actual total collected this lap",104);
            loot.TextChanged+=(s,e)=>{
                guide.Loot=loot.Text;
                progress.Text=guide.Progress();
            };
            card.Add(Buttons(T("Actual haul   ·   "+guide.Text.Unit,13,Dim,true,true).Sp(0,4,12,4),loot,
                Note("   Enter a total, including zero for an empty run.")));
        }
        if(watch.IsRunning){
            var clock=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
            clock.Tick+=(s,e)=>{if(progress.IsVisible)progress.Text=guide.Progress();};
            progress.Loaded+=(s,e)=>clock.Start();
            progress.Unloaded+=(s,e)=>clock.Stop();
        }
        int next=guide.Next;
        if(next>=0){
            var step=guide.Steps[next];
            var line=new DockPanel();
            line.Place(Small("Go to step",()=>reveal(next)),Dock.Right);
            line.Place(Small("Done",()=>{ToggleStep(current,next);redraw();},true),Dock.Right);
            line.Add(T($"Next   ·   {step.Number}. {step.Name}   ({current.Trips[next].To.Coords})",15,Mint,true,true));
            card.Add(line.Sp(0,8));card.Add(Note(step.Action,Ink));
            if(guide.Run?.Effigies!=true)card.Add(Tick("Start a visit reminder when I check off a stop",guide.Reminders,b=>guide.Reminders=b)
                .Tip("Only affects future route suggestions. Unchecking a step leaves the reminder in place. Use Reset visit to clear it."));
        }else card.Add(Note("Route complete. "+guide.Text.Again,Mint));
        if(!guide.Started)card.Add(Note("The optional timer measures this lap. Rebuilding the route starts a fresh checklist."));
        return Block(card);
    }
    string VisitLabel(Spot p){
        if(p.Kind=="Pal Effigy")return IsCollected(p)?"Undo collection":"Mark collected";
        if(!RecentStop(p))return "Mark visited";
        var when=prefsBook.Done[atlas.Routes.Site(p).Id].ToLocalTime();
        return "Reset visit · "+when.ToString(when.Date==DateTime.Today?"t":"MMM d, HH:mm");
    }
    void Alternative(StackPanel target,FarmRun run,int preset){
        var next=RunCatalog.Get(run?.Next??(preset switch{1=>"M3",2=>"A4",3=>"W1.1",0=>"B1",_=>""}));
        if(next==null)return;
        if(!atlas.Routes.Stops(next).Any(p=>!RecentStop(p))){
            next=RunCatalog.Runs.FirstOrDefault(r=>r!=run&&r.Category==next.Category&&r.World==next.World&&atlas.Routes.Stops(r).Any(p=>!RecentStop(p)));
        }
        if(next!=null)target.Add(Small("Try another run   ·   "+Cut10(next.Title,54),()=>{RecordVisit();chooseRun(next.Key,true);}).Tip(next.Tip));
    }
}
