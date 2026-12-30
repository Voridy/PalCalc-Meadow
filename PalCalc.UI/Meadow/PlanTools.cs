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

    PlayerJournal journal=new();
    string journalPath;
    readonly BoundedTrail<string> undoPlans=new(32),redoPlans=new(32);
    string lastPlan;
    bool recovering99;
    sealed record PlanState(List<Mission> Goals,List<ProcessLine> Processes,List<Flow> Rates,List<Device> Loads,string Mission);
    string PlanPayload()=>JsonSerializer.Serialize(new PlanState(desk.Missions,desk.Processes,desk.Lines,desk.Devices,SavedOpt("lastMission","")));
    void ResetPlanUndo(){undoPlans.Clear();redoPlans.Clear();lastPlan=PlanPayload();}
    readonly List<WeakReference<Button>> undoButtons=[],redoButtons=[];
    void RefreshUndo(){
        void Apply(List<WeakReference<Button>> buttons,int count){
            buttons.RemoveAll(w=>!w.TryGetTarget(out _));
            foreach(var w in buttons)if(w.TryGetTarget(out var b)){b.IsEnabled=count>0;b.Opacity=count>0?1:.52;}
        }
        Apply(undoButtons,undoPlans.Count);Apply(redoButtons,redoPlans.Count);
    }
    FrameworkElement UndoBar(){
        var a=Small("Undo",()=>RestorePlans(false)).Tip("Undo the last goal or production plan edit   ·   Ctrl + Z");
        var b=Small("Redo",()=>RestorePlans(true)).Tip("Redo the last plan edit   ·   Ctrl + Y");
        undoButtons.Add(new(a));redoButtons.Add(new(b));RefreshUndo();return Buttons(a,b);
    }
    partial void TrackPlanUndo(){
        if(lastPlan==null)return;
        var now=PlanPayload();
        if(now==lastPlan)return;
        if(!recovering99){
            var prior=JsonSerializer.Deserialize<PlanState>(lastPlan);
            // Switching the visible goal isn't an edit.
            if(JsonSerializer.Serialize(prior with{Mission=SavedOpt("lastMission","")})!=now){
                undoPlans.Add(lastPlan);redoPlans.Clear();
            }
        }
        lastPlan=now;RefreshUndo();
    }
    void RestorePlans(bool redo){
        var trail=redo?redoPlans:undoPlans;
        if(trail.Count==0||desk.Guard.ReadOnly)return;
        if(goalSolving){Notice99("Wait for the breeding queue to finish before changing this plan.");return;}
        (redo?undoPlans:redoPlans).Add(PlanPayload());
        var state=JsonSerializer.Deserialize<PlanState>(trail.Pop());
        recovering99=true;
        try{
            desk.Missions=state.Goals;desk.Processes=state.Processes;desk.Lines=state.Rates;desk.Devices=state.Loads;
            desk.Options["lastMission"]=activeMission=state.Mission;
            PersistDesk();
            DockPage(ProductionTab);
            paint.Remove(ProductionTab);paint.Remove(GoalsTab);
            if(activeTab>=Discover)ShowFieldPage(activeTab);
        }finally{recovering99=false;RefreshUndo();}
    }
    void Notice99(string s){if(!Entry.testing)MessageBox.Show(Window.GetWindow(host),s,"Meadow",MessageBoxButton.OK,MessageBoxImage.Information);}
    bool Confirm99(string s)=>MessageBox.Show(Window.GetWindow(host),s,"Meadow",MessageBoxButton.YesNo,MessageBoxImage.Question)==MessageBoxResult.Yes;
    void SwitchJournal(string next){
        if(scopeReady){
            StoreActive();CloseFloats();back99.Clear();forward99.Clear();recentPages.Clear();
            if(activeTab>=0)recentPages.Add(activeTab);
            UpdateArrows();workerSearch99=null;collectBattle=collectRoute=collectUpgrade=null;loadBattle=loadRoute=loadUpgrade=null;
            foreach(int i in new[]{Routes,Craft,MapTab}){paint.Remove(i);capturePage.Remove(i);}
        }
        journalPath=next.Replace("data/desk-","data/my-tools-");
        journal=PlayerJournal.Read(journalPath);scopeReady=true;
        // An active workspace is resumed explicitly. Opening another save must never overwrite it.
        sessionSpace="";
    }
    bool SaveJournal(){
        if(!scopeReady)return false;
        bool saved=journal.Store(journalPath);
        if(!saved&&!journal.Guard.ReadOnly)Notice99("Meadow couldn’t save your workspace changes. Check the free space and access to the data folder.");
        return saved;
    }
    void ObserveRoster(){
        if(!scopeReady||live==null||journal.Guard.ReadOnly)return;
        var snapshot=roster.Where(x=>KeyOf(x.Pal)!="").OrderBy(x=>KeyOf(x.Pal),StringComparer.Ordinal).Select(x=>new Snapshot99(KeyOf(x.Pal),x.Name,x.Pal.Level,Stars(x.Pal),Ivs(x.Pal),Skills(x.Pal))).ToList();
        if(journal.LastSeen!=default&&journal.Roster.Count==snapshot.Count&&snapshot.Zip(journal.Roster).All(pair=>
            pair.First.Key==pair.Second.Key&&pair.First.Level==pair.Second.Level&&pair.First.Stars==pair.Second.Stars&&
            pair.First.Ivs.SequenceEqual(pair.Second.Ivs)&&pair.First.Skills.SequenceEqual(pair.Second.Skills))){
            if(journal.Changes.Count>0)journal.Changes.Clear();SaveJournal();return;
        }
        journal.Observe(snapshot,DateTime.Now);SaveJournal();
    }
    void RememberHit(FieldCard c,string raw){
        if(!scopeReady)return;
        if(c.Section=="Pals")PlayerJournal.Touch(journal.RecentPals,c.Id,8);
        PlayerJournal.Touch(journal.Recent,string.IsNullOrWhiteSpace(raw)?c.Name:raw.Trim());
        SaveJournal();
    }
    readonly Dictionary<int,(Grid Grid,double Initial,GridSplitter Handle)> handles99=[];
    void FitDivider(int id){
        var g=(views[id] as Border)?.Child as Grid??views[id] as Grid;
        if(g==null||g.ColumnDefinitions.Count!=2||g.ColumnDefinitions[0].Width.Value<250)return;
        if(handles99.TryGetValue(id,out var existing)&&existing.Grid==g)return;
        var left=g.ColumnDefinitions[0];double original=left.Width.Value;
        var splitter=new GridSplitter{Width=5,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Stretch,
            Background=B(Line),ResizeDirection=GridResizeDirection.Columns,ResizeBehavior=GridResizeBehavior.CurrentAndNext,
            ShowsPreview=false,Focusable=true,Cursor=Cursors.SizeWE,KeyboardIncrement=10};
        splitter.Tip("Drag to resize. Double-click to reset.");
        handles99[id]=(g,original,splitter);
        void Size(){
            if(g.ActualWidth<10)return;
            left.MinWidth=Math.Min(245,g.ActualWidth*.39);
            left.MaxWidth=Math.Max(left.MinWidth,Math.Min(760,g.ActualWidth*.64));
            left.Width=new GridLength(Math.Clamp(nav.Widths.GetValueOrDefault(id,(int)original),left.MinWidth,left.MaxWidth));
        }
        void SaveWidth(){nav.Widths[id]=(int)Math.Round(left.ActualWidth);nav.Store();}
        splitter.DragCompleted+=(s,e)=>SaveWidth();
        splitter.KeyUp+=(s,e)=>SaveWidth();
        splitter.MouseDoubleClick+=(s,e)=>{nav.Widths.Remove(id);nav.Store();Size();e.Handled=true;};
        g.SizeChanged+=(s,e)=>{if(e.WidthChanged)Size();};
        g.Add(splitter);Size();
    }
    void ResetDividers(){
        foreach(var h in handles99.Values)h.Grid.ColumnDefinitions[0].Width=new GridLength(h.Initial);
    }
    readonly List<WeakReference<FrameworkElement>> optionalHints=[];
    void ApplyHints(){
        optionalHints.RemoveAll(w=>!w.TryGetTarget(out _));
        foreach(var w in optionalHints)if(w.TryGetTarget(out var b))b.Visibility=nav.Hints?Visibility.Visible:Visibility.Collapsed;
    }
    T Tip99<T>(T item) where T:FrameworkElement{
        item.Visibility=nav.Hints?Visibility.Visible:Visibility.Collapsed;
        optionalHints.Add(new(item));return item;
    }
    readonly Dictionary<int,Expander> advanced99=[];
    Expander Advanced99(int id,UIElement content,string label="Advanced options"){
        var exp=ExpandArea(label,content,nav.Advanced.GetValueOrDefault(id));
        advanced99[id]=exp;
        void Changed(object sender,RoutedEventArgs e){
            if(e.OriginalSource==exp){nav.Advanced[id]=exp.IsExpanded;nav.Store();}
        }
        exp.Expanded+=Changed;exp.Collapsed+=Changed;return exp;
    }
    void FoldOptions(int id,StackPanel pane,int start,string title="Advanced options"){
        var inside=Col();
        while(pane.Children.Count>start){
            var child=pane.Children[start];pane.Children.RemoveAt(start);inside.Add(child);
        }
        pane.Add(Advanced99(id,inside,title));
    }
    void CopyXY(Spot p){
        if(p==null)return;
        try{Clipboard.SetText(p.Coords);}
        catch(System.Runtime.InteropServices.COMException){Notice99("The clipboard is busy. Try copying the coordinates again.");}
    }
    Button Coords99(Spot p)=>Small("Copy X, Y",()=>CopyXY(p)).Tip("Copy "+p.Coords);
    ComboBox[] FilterChoices()=>new[]{placeFilter,sexFilter,starsFilter,alphaFilter,workType,workMin,levelMin,levelMax,sortBy}.Concat(rankFilters).Concat(ivFilters).ToArray();
    FinderFilters CurrentFilter(bool selections=false)=>nameFilter==null?null:new(nameFilter.Text,traitFilter.Text,moveFilter.Text,
        FilterChoices().Select(x=>x.SelectedIndex).ToArray(),estimateStars.IsChecked==true,selectedOnly.IsChecked==true,
        selections?selectedPals.Select(KeyOf).Where(x=>x!="").ToArray():null);
    void ApplyFilter(FinderFilters f,string exact=null,string expand=null,int page=0){
        if(f?.Choices==null||nameFilter==null)return;
        ResetFilters(false);suspendFinder=true;
        try{
            nameFilter.Text=f.Name??"";traitFilter.Text=f.Passives??"";moveFilter.Text=f.Attacks??"";
            foreach(var t in FilterChoices().Zip(f.Choices))t.First.SelectedIndex=Math.Clamp(t.Second,0,t.First.Items.Count-1);
            selectedOnly.IsChecked=f.Selected;estimateStars.IsChecked=f.Estimated;
            if(f.Selection!=null){
                var keys=f.Selection.ToHashSet();selectedPals.Clear();
                selectedPals.UnionWith(roster.Where(r=>keys.Contains(KeyOf(r.Pal))).Select(r=>r.Pal));
            }
            PalInstance Locate(string key)=>string.IsNullOrEmpty(key)?null:roster.FirstOrDefault(r=>KeyOf(r.Pal)==key)?.Pal;
            expanded=Locate(expand);exactPal=Locate(exact);missingExact=!string.IsNullOrEmpty(exact)&&exactPal==null;matchPage=page;
        }finally{suspendFinder=false;}
        SelectionCaption();FilterRoster(false);
    }
    void FinderPreset(FrameworkElement anchor)=>OpenMenu(anchor,m=>{
        Menu99(m,"Save current filters…",()=>{
            var win=Popup99("Save filters",408,205);win.MinHeight=190;
            var name=Edit("",40,"Name this filter preset");
            void Accept(){
                string label=name.Text.Trim();if(label=="")return;
                if(journal.Filters.ContainsKey(label)&&!Confirm99("Replace the saved filters for “"+label+"”?"))return;
                journal.Filters[label]=CurrentFilter();SaveJournal();win.Close();
            }
            win.Content=Col(Heading("Filter name"),name,Buttons(Small("Save",Accept,true),Small("Cancel",win.Close)).Sp(0,12)).Sp(18,10,18,10);
            name.KeyDown+=(s,e)=>{if(e.Key==Key.Enter)Accept();};win.ShowDialog();
        });
        Menu99(m,"Perfect IVs",PerfectIV);
        if(journal.Filters.Count==0)return;
        var remove=new MenuItem{Header="Remove saved filters"};
        foreach(var pair in journal.Filters.OrderBy(p=>p.Key)){
            Menu99(m,pair.Key,()=>ApplyFilter(pair.Value));
            Menu99(remove,pair.Key,()=>{if(Confirm99("Remove “"+pair.Key+"” from saved filters?")){journal.Filters.Remove(pair.Key);SaveJournal();}});
        }
        m.Items.Add(remove);
    });
    void PerfectIV(){
        if(!Exists(Finder))return;
        SelectPage(Finder);ResetFilters(false);
        foreach(var field in ivFilters)field.SelectedIndex=100;
        filterTimer.Stop();FilterRoster();
    }
}
