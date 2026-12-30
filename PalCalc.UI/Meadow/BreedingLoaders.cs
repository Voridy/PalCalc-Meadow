using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using PalCalc.UI.ViewModel.Mapped;
using PalCalc.UI.ViewModel.Solver;
using static Meadow.UI;

namespace Meadow;

internal partial class Planner
{
    const string LoaderMenu="Breeding loader";
    LoaderOptions loader=LoaderOptions.Load();
    readonly DispatcherTimer loaderTimer=new(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(250)};
    readonly Border loaderStrip=new(){Visibility=Visibility.Collapsed,Background=B("Selected")};
    readonly TextBlock stripText=T("",13,Ink,true);
    readonly Image stripIcon=Img(null,28);
    Button stripPause,stripCancel,stripDismiss;
    LoaderPanel activeLoader;
    SolverJobViewModel finishing,subscribed;
    string loaderNotice;
    string stripAction;

    PalViewModel LoaderTarget(SolverJobViewModel j)=>portraits.GetValueOrDefault(j.TargetId)??j.Specifier.TargetPal;

    void AttachLoaderStrip(DockPanel shell)
    {
        var row=new DockPanel();
        stripDismiss=row.Place(IconBtn("\uE711","Dismiss breeding notification",()=>{
            loaderNotice=null;UpdateLoader();
        }).Sp(8),Dock.Right);
        stripCancel=row.Place(Btn("Cancel",()=>ChangeSearch(true),Card,Line,11,30).Sp(6),Dock.Right);
        stripPause=row.Place(Btn("Pause",()=>ChangeSearch(false),Card,Line,11,30).Sp(6),Dock.Right);
        var link=new DockPanel();
        link.Place(stripIcon.Sp(0,0,10),Dock.Left);
        link.Place(T("Open breeding   ›",13,Mint,true).Sp(8),Dock.Right);
        link.Add(stripText);
        var back=row.Add(Btn(link,()=>SelectPage(Breeding),"Transparent",null,6,35));
        back.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        AutomationProperties.SetName(back,"Open breeding search");
        loaderStrip.Child=row.Sp(10,2,14,2);
        shell.Place(loaderStrip,Dock.Top);
        loaderTimer.Tick+=(s,e)=>UpdateLoader();
        host.Unloaded+=(s,e)=>loaderTimer.Stop();
        host.Loaded+=(s,e)=>{WatchLoader();UpdateLoader();};
        root.IsVisibleChanged+=(s,e)=>UpdateLoader();
    }

    void ChangeSearch(bool cancel)
    {
        var job=controls.CurrentJob;
        if(job?.IsActive!=true||job.Cancelling)return;
        Do(controls,cancel?"CancelSolverCommand":job.CurrentState==SolverState.Paused?"ResumeSolverCommand":"PauseSolverCommand");
        UpdateLoader();
    }

    void WatchLoader()
    {
        var job=controls.CurrentJob;
        if(job!=watched){
            if(watched!=null)watched.PropertyChanged-=JobChanged;
            watched=job;
            if(job!=null)job.PropertyChanged+=JobChanged;
        }
        // Hook synchronously, including RAM hits that can finish before the next layout.
        if(job?.IsActive==true && subscribed!=job){
            if(subscribed!=null)subscribed.JobStopped-=LoaderStopped;
            job.JobStopped+=LoaderStopped;subscribed=job;
            finishing=null;loaderNotice=null;
        }
    }

    void LoaderStopped(SolverJobViewModel job)
    {
        job.JobStopped-=LoaderStopped;
        if(job!=subscribed)return;
        subscribed=null;
        if(job.Results!=null && !job.Cancelling){
            finishing=job;
            if(activeTab!=Breeding && loader.Notify){
                var targetPal=LoaderTarget(job);
                int n=job.Results.Count;
                var summary=n==0?"No path found":$"{n:N0} path{(n==1?"":"s")} found";
                loaderNotice=$"{targetPal?.Name.Value??job.TargetId}   ·   {summary}";
                stripIcon.Source=targetPal?.Icon;
            }
        }
        else{
            finishing=null;loaderNotice=null;
            if(job.Results==null)completed=false;
        }
        QueueUpdate();
    }

    void UpdateLoader()
    {
        if(stripPause==null)return;
        var job=controls.CurrentJob;
        bool active=job?.IsActive==true;
        if(active && host.IsLoaded && root.IsVisible){
            if(!loaderTimer.IsEnabled)loaderTimer.Start();
        }else loaderTimer.Stop();
        if(activeTab==Breeding)loaderNotice=null;
        bool show=activeTab!=Breeding && (active || loaderNotice!=null);
        loaderStrip.Visibility=show?Visibility.Visible:Visibility.Collapsed;
        if(!show){
            if(active && activeLoader?.Job==job && activeTab==Breeding && root.IsVisible)activeLoader.Update();
            return;
        }
        stripDismiss.Visibility=active?Visibility.Collapsed:Visibility.Visible;
        stripPause.Visibility=stripCancel.Visibility=active?Visibility.Visible:Visibility.Collapsed;
        if(!active){stripText.Text=loaderNotice;return;}
        var f=LoaderPanel.Read(job,job.SearchStats);
        var p=LoaderTarget(job);
        stripIcon.Source=p?.Icon;
        stripText.Text=$"{p?.Name.Value??job.TargetId}   ·   {f.Brief}   ·   {f.Clock}";
        string action=f.Paused?"Resume":"Pause";
        if(stripAction!=action){
            stripAction=action;stripPause.Content=T(action,13,Ink,true);
            AutomationProperties.SetName(stripPause,action);
        }
        stripPause.IsEnabled=stripCancel.IsEnabled=!f.Cancelling;
    }

    Button animationButton;
    Button AnimationButton(){
        animationButton=Btn(Row(I("\uE714",15,Mint).Sp(0,0,6),T("Animation  ▾",13,Ink,true)),()=>Dropdown(LoaderMenu),Card,Line,9,33);
        UpdateAnimationLabel();return animationButton;
    }
    void UpdateAnimationLabel(){
        animationButton?.Tip("Breeding animation  ·  "+LoaderOptions.Names[(int)loader.Style]+"\nChoose a style and preview motion.");
    }
    ComboBox StylePicker(Action refresh)
    {
        var control=Pick(LoaderOptions.Names,(int)loader.Style,index=>{
            var style=(LoaderStyle)index;
            if(style==loader.Style)return;
            SetLoader(loader with{Style=style});refresh();
        });
        AutomationProperties.SetName(control,"Breeding loader style");
        return control;
    }

    void SetLoader(LoaderOptions next)
    {
        loader=next;
        UpdateAnimationLabel();
        loader.Store();
        if(!loader.Notify)loaderNotice=null;
        if(busy)Progress();
        UpdateLoader();
    }

    FrameworkElement LoaderSettings()
    {
        var example=new Border();
        var info=T("",13,Dim,false,true);
        void Redraw(){
            var preview=portraits.Values.FirstOrDefault(p=>p.Name.Value=="Wixen Noct")??spec?.TargetPal??portraits.Values.FirstOrDefault();
            var panel=new LoaderPanel(loader with{Details=false},null,portraits,preview);
            example.Child=panel;
            LoaderPanel.FadeIn(panel,loader);
            info.Text=loader.Style switch{
                LoaderStyle.Tree=>"Watch the pairs Meadow is checking. Some may be the parents of a Pal you’ll need along the way.",
                LoaderStyle.Orbital=>"The rings light up as Meadow prepares the search, checks pairs and ranks the paths it finds.",
                LoaderStyle.Minimalist=>"See your target, elapsed time and current progress with very little movement.",
                LoaderStyle.Technical=>"See how many pairs Meadow has checked, which path looks fastest and how much CPU and memory the search uses.",
                LoaderStyle.Incubation=>"The egg rocks and cracks as the search runs. When Meadow finds a path, it hatches to reveal your Pal.",
                _=>"Keep the original progress bars for the search and the current pass."
            };
        }
        var choose=StylePicker(Redraw);
        var motion=Pick(LoaderOptions.Qualities,(int)loader.Motion,i=>{
            SetLoader(loader with{Motion=(LoaderMotion)i});Redraw();
        });
        AutomationProperties.SetName(motion,"Loader motion");
        var extra=Tick("Show technical details in the other styles too",loader.Details,x=>SetLoader(loader with{Details=x}));
        var notify=Tick("Let me know in Meadow when a background search finishes",loader.Notify,x=>SetLoader(loader with{Notify=x}));
        Redraw();
        return Col(Split(220,Form("Style",choose).Sp(0,0,10),Form("Motion",motion)),info.Sp(0,3,0,14),
            extra,notify,T("Meadow saves your choices on this PC as you go. If you’ve turned off animations in Windows, they’ll stay off here too.",12,Dim,false,true).Sp(0,3,0,12),
            Box(Col(Label("Preview with example results").Sp(0,0,0,9),example),Bg,11,13,Line));
    }

    void Progress()
    {
        var job=controls.CurrentJob;
        if(activeLoader!=null && activeLoader.Job==job && activeLoader.Options==loader){
            activeLoader.Update();return;
        }
        main.Children.Clear();
        var panel=new LoaderPanel(loader,job,portraits,LoaderTarget(job));
        activeLoader=panel;
        var group=main.Add(new DockPanel());
        var header=group.Place(new DockPanel().Sp(0,0,0,8),Dock.Top);
        header.Place(Btn("Options",()=>Dropdown(LoaderMenu),Card,Line,10,34).Sp(7),Dock.Right);
        if(loader.Style!=LoaderStyle.Technical){
            header.Place(Btn(loader.Details?"Hide details":"Details",()=>SetLoader(loader with{Details=!loader.Details}),Card,Line,11,34).Sp(7),Dock.Right);
        }
        var choose=StylePicker(()=>{});
        choose.Width=184;choose.HorizontalAlignment=HorizontalAlignment.Left;
        header.Add(choose);
        group.Add(Scroll(panel.Sp(9,3,9,8)));
        LoaderPanel.FadeIn(panel,loader);
    }

    void FinishLoader()
    {
        var done=finishing;finishing=null;
        // PalCalc copies the specifier on publication, keeping its job identity.
        if(done==null || activeTab!=Breeding || spec?.LatestJob!=done || !LoaderPanel.MotionAllowed(loader))return;
        if(main.Children.Count>0)LoaderPanel.FadeIn((FrameworkElement)main.Children[0],loader);
        if(loader.Style!=LoaderStyle.Incubation || done.Results?.Count is not >0)return;
        // Result controls are immediately live beneath a short, click-through hatch.
        var egg=new LoaderArt(loader,LoaderTarget(done)?.Icon,true){Width=240,Height=160};
        var burst=main.Add(Box(egg,Side,22,4,Line).At(HorizontalAlignment.Center));
        burst.IsHitTestVisible=false;
        var fade=new DoubleAnimation(1,0,TimeSpan.FromMilliseconds(180)){BeginTime=TimeSpan.FromMilliseconds(650)};
        fade.Completed+=(s,e)=>main.Children.Remove(burst);
        burst.BeginAnimation(UIElement.OpacityProperty,fade);
    }
}
