using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using PalCalc.Solver;
using PalCalc.Solver.Processing;
using PalCalc.UI.ViewModel.Mapped;
using PalCalc.UI.ViewModel.Solver;
using static Meadow.UI;

namespace Meadow;

internal sealed class LoaderPanel : Grid
{
    readonly LoaderOptions options;
    readonly SolverJobViewModel job;
    readonly Dictionary<string,PalViewModel> pals;
    readonly LoaderArt art;
    readonly TextBlock stage=T("",14,Ink,true), clock=T("",14,Mint,true), counts=T("",12.5,Dim);
    readonly TextBlock caption=T("",12,Dim),originalStats=T("",12,Mint,false,true);
    readonly TextBlock tested=T("",18,Ink,true),skipped=T("",18,Ink,true),depth=T("",18,Ink,true),rate=T("",18,Ink,true);
    readonly TextBlock process=T("",12,Dim,false,true),best=T("",13,Mint,true,true);
    readonly ScaleTransform fill=new(0,1);
    readonly Border track;
    LoaderFrame? previous;
    PairSample shownPair;
    TimeSpan sampleTime;
    internal LoaderOptions Options=>options;
    internal SolverJobViewModel Job=>job;
    internal static bool MotionAllowed(LoaderOptions o)=>o.Animate(SystemParameters.ClientAreaAnimation,SystemParameters.HighContrast);
    internal static void FadeIn(FrameworkElement e,LoaderOptions settings)
    {
        if(!MotionAllowed(settings)||Appearance.Current.TransitionMs<=0)return;
        var animation=new DoubleAnimation(.18,1,TimeSpan.FromMilliseconds(Math.Min(240,Appearance.Current.TransitionMs))){
            FillBehavior=FillBehavior.Stop,EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut}
        };
        e.BeginAnimation(OpacityProperty,animation);
    }
    internal static LoaderFrame Read(SolverJobViewModel j, MeadowSearchSession.Statistics stats)
    {
        var s=j.LatestStatus;
        var phase=stats?.Hit==true?LoaderPhase.Cached:s?.CurrentPhase switch
        {
            SolverPhase.Breeding=>LoaderPhase.Searching,
            SolverPhase.Finalizing=>LoaderPhase.Ranking,
            SolverPhase.Finished=>LoaderPhase.Publishing,
            _=>LoaderPhase.Preparing
        };
        int pass=s==null||s.CurrentPhase==SolverPhase.Initializing||s.CurrentWorkSize==0?0:s.CurrentStepIndex+1;
        return new(phase,pass,s?.WorkProcessedCount??0,s?.CurrentWorkSize??0,stats?.Pairs??0,
            stats?.StepBudget??0,j.CurrentState==SolverState.Paused,j.Cancelling,j.SearchElapsed);
    }
    internal LoaderPanel(LoaderOptions options,SolverJobViewModel job,Dictionary<string,PalViewModel> pals,PalViewModel target)
    {
        this.options=options;this.job=job;this.pals=pals;
        var style=options.Style;
        var panel=Col();
        panel.MaxWidth=style==LoaderStyle.Original?480:566;
        panel.VerticalAlignment=VerticalAlignment.Center;
        var title=target?.Name.Value??"Target Pal";
        if(style==LoaderStyle.Original)
        {
            panel.Add(Img(target?.Icon,91).At(HorizontalAlignment.Center));
            panel.Add(T("Planning for "+title,22,Ink,true).At(HorizontalAlignment.Center).Sp(0,14,0,22));
            foreach(string k in new[]{"Solver","Step"}){
                var line=panel.Add(T("",13,Dim,false,true).Sp(0,7,0,7));
                var bar=panel.Add(new ProgressBar{Height=6,Minimum=0,Maximum=100,Foreground=B(k=="Step"?Blue:Mint),Background=B(Line)});
                if(job!=null){
                    line.Bind(TextBlock.TextProperty,k+"StatusMessage.Value",job);
                    bar.Bind(ProgressBar.ValueProperty,k+"Progress",job);
                }else{
                    line.Text=k=="Solver"?"Breeding pass":"Parent pairs";bar.Value=k=="Solver"?25:40;
                }
            }
            panel.Add(originalStats.Sp(0,12));
        }
        else
        {
            if(style is LoaderStyle.Tree or LoaderStyle.Orbital or LoaderStyle.Incubation)
            {
                art=panel.Add(new LoaderArt(options,target?.Icon));
                panel.Add(caption.At(HorizontalAlignment.Center).Sp(0,3,0,13));
            }
            var summary=new DockPanel();
            if(art==null||style==LoaderStyle.Incubation)
                summary.Place(Img(target?.Icon,style==LoaderStyle.Minimalist?52:40).Sp(0,0,12),Dock.Left);
            summary.Place(clock.Sp(10),Dock.Right);
            summary.Add(Col(T(title,20,Ink,true),stage.Sp(0,3)));
            panel.Add(summary);
            var inner=new Border{Background=B(Mint),CornerRadius=new CornerRadius(3),RenderTransform=fill};
            track=panel.Add(new Border{Background=B(Line),Height=6,CornerRadius=new CornerRadius(3),Child=inner}.Sp(0,15,0,8));
            panel.Add(counts);
        }
        if(style==LoaderStyle.Technical||options.Details)
        {
            FrameworkElement Metric(string name,TextBlock value)=>Box(Col(Label(name),value.Sp(0,4)),Card,9,11,Line);
            var metrics=new System.Windows.Controls.Primitives.UniformGrid{Columns=2};
            metrics.Add(Metric("Pairs checked",tested).Sp(0,0,4,8));
            metrics.Add(Metric("Ruled out early",skipped).Sp(4,0,0,8))
                .Tip("Meadow ruled out these pairs before checking their offspring. They’re already included in Pairs checked. Classic skips this step.");
            metrics.Add(Metric("Search progress",depth).Sp(0,0,4))
                .Tip("Each pass checks another generation of possible parents. The step limit counts all breedings in a path.");
            metrics.Add(Metric("Pairs per second",rate).Sp(4))
                .Tip("Pairs checked per second since the search began, including pauses.");
            panel.Add(metrics.Sp(0,17,0,0));
            panel.Add(process.Sp(1,11,1,10));
            panel.Add(Box(best,"Selected",9,11,"SelectedEdge"));
        }
        this.Add(panel);
        if(job==null)Example();else Update();
    }
    void Example()
    {
        // Explicitly labeled illustration in Settings, never a live estimate.
        var f=new LoaderFrame(LoaderPhase.Searching,2,40,100,140,4,false,false,TimeSpan.FromSeconds(3));
        Display(f,null);
        if(art!=null){
            var a=pals.Values.FirstOrDefault(x=>x.Name.Value=="Wixen");
            var b=pals.Values.FirstOrDefault(x=>x.Name.Value=="Katress");
            art.Set(f,a?.Icon,b?.Icon);
            if(options.Style==LoaderStyle.Tree)caption.Text="Sample parent pair";
        }
        process.Text="Start a search to see how much CPU and memory Meadow is using.";
        best.Text="You’ll see the fastest path found so far here.";
    }
    internal void Update()
    {
        if(job==null)return;
        var stats=job.SearchStats;
        var f=Read(job,stats);
        // Keep names on screen long enough to read. A different pass or budget
        // always clears the old pair, even when the last sample was recent.
        if(previous?.Depth!=f.Depth || previous?.Budget!=f.Budget)shownPair=null;
        Display(f,stats);
        if(art!=null)
        {
            if(!f.Still && (shownPair==null || (f.Elapsed-sampleTime).TotalSeconds>=1.4)){
                shownPair=job.Preview.Pair;sampleTime=f.Elapsed;
            }
            var pair=shownPair;
            PalViewModel a=null,b=null;
            if(pair!=null){
                pals.TryGetValue(pair.Left,out a);
                pals.TryGetValue(pair.Right,out b);
            }
            art.Set(f,a?.Icon,b?.Icon);
            if(options.Style==LoaderStyle.Tree)
                caption.Text=pair==null?"Looking for possible parents…":$"Checking pairs like   {a?.Name.Value??pair.Left}   ×   {b?.Name.Value??pair.Right}";
        }
        if(options.Style==LoaderStyle.Technical||options.Details)
        {
            var found=job.Preview.Best;
            string Name(string id)=>pals.GetValueOrDefault(id)?.Name.Value??id;
            best.Text=found==null?"Still looking for a breeding path…":
                $"Best time so far   ·   {found.Steps} step{(found.Steps==1?"":"s")}   ·   {Planner.TimeText(found.Effort.TotalSeconds)} estimated"+
                (found.Parents is {} p?$"\n{Name(p.Left)}   ×   {Name(p.Right)}":"")+"\nMeadow still needs to check this path.";
        }
    }
    void Display(LoaderFrame f,MeadowSearchSession.Statistics s)
    {
        if(options.Style==LoaderStyle.Original)
            originalStats.Text=s==null?(job==null?"Sample statistics":"Preparing search"):
                $"{s.Workers} workers  ·  {s.Pairs:N0} pairs  ·  {s.Routes:N0} paths before final checks\n"+
                $"{s.Backend}  ·  {s.Rejected:N0} skipped  ·  {s.GpuPairs:N0} GPU pairs  ·  step limit {s.StepBudget}\n"+
                $"Process allocations  {s.Allocated/1048576d:N1} MiB   ·   GC  {s.Gen0:N0} young / {s.Gen2:N0} full";
        else
        {
            clock.Text=f.Clock;stage.Text=f.Stage;counts.Text=f.Progress;
            if(options.Style==LoaderStyle.Orbital)
                caption.Text=f.Ring switch {0=>"Preparing   •   Search   •   Rank",1=>"Prepare   •   Searching   •   Rank",_=>"Prepare   •   Search   •   Ranking"};
            if(options.Style==LoaderStyle.Incubation)
                caption.Text=f.Still?f.Stage:f.Ring switch{0=>"Warming the incubator",1=>"Incubating",_=>"Checking paths"};
            if(previous?.Fraction!=f.Fraction||previous?.Depth!=f.Depth||previous?.Budget!=f.Budget||previous?.Still!=f.Still||previous==null){
                track.Visibility=f.Fraction.HasValue?Visibility.Visible:Visibility.Hidden;
                double from=fill.ScaleX,to=f.Fraction??0;
                bool ease=MotionAllowed(options)&&!f.Still&&previous?.Depth==f.Depth&&previous?.Budget==f.Budget&&from<to;
                fill.ScaleX=to;
                fill.BeginAnimation(ScaleTransform.ScaleXProperty,ease?new DoubleAnimation(from,to,TimeSpan.FromMilliseconds(180)){
                    FillBehavior=FillBehavior.Stop,EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut}
                }:null);
            }
        }
        previous=f;
        if(options.Style!=LoaderStyle.Technical&&!options.Details)return;
        tested.Text=$"{f.Pairs:N0}";
        skipped.Text=s==null?"—":$"{s.Rejected:N0}";
        depth.Text=f.Depth==0?"—":$"Pass {f.Depth}";
        rate.Text=s==null||s.Hit?"—":$"{LoaderFrame.Rate(s.Pairs,s.Elapsed):N0}";
        process.Text=s==null?"Gathering performance data…":
            $"Meadow   ·   {s.CpuPercent:N1}% average CPU   ·   {s.WorkingSet/1048576d:N0} MiB RAM\n"+
            $"{s.Backend}   ·   {s.Workers} workers   ·   {s.GpuPairs:N0} GPU pairs   ·   Step limit {s.StepBudget}";
    }
}
