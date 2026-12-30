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

    const int HomeTab=NavigationOptions.Home,CompareTab=NavigationOptions.Compare,SpacesTab=NavigationOptions.Spaces;
    readonly NavigationOptions nav=NavigationOptions.Read();
    readonly DockPanel categories=new(){Height=43,Background=B(Side)};
    readonly StackPanel groupButtons=Row();
    readonly Dictionary<int,int> groupLast=new();
    readonly Dictionary<int,Window> floating=new();
    readonly List<int> recentPages=[];
    readonly Dictionary<int,Func<Action>> capturePage=new();
    readonly Dictionary<int,Func<ReadingPlace>> readPlace=new();
    readonly Dictionary<int,Action<ReadingPlace>> restorePlace=new();
    sealed record Visit99(int Tab, Action Restore,double[] Offsets);
    readonly BoundedTrail<Visit99> back99=new(50),forward99=new(50);
    bool replaying,scopeReady;
    Button backNav,nextNav,more99;
    int visitToken;
    string PageTitle(int i)=>i switch{HomeTab=>"Home",CompareTab=>"Compare Pals",SpacesTab=>"Workspaces",Wiki when layout.Names[Wiki]=="Wiki"=>"Encyclopedia",_=>layout.Names[i]};
    string PageIcon(int i)=>i switch{HomeTab=>"\uE80F",CompareTab=>"\uE8FD",SpacesTab=>"\uE8B7",_=>TabIcon(i)};
    bool Exists(int n)=>n>=0&&n<views.Length&&views[n]!=null;
    static MenuItem Menu99(ItemsControl list,string name,Action click,bool on=false){
        var item=new MenuItem{Header=name,IsChecked=on};
        item.Click+=(s,e)=>{e.Handled=true;click();};list.Items.Add(item);return item;
    }
    static void OpenMenu(FrameworkElement owner,Action<ContextMenu> fill){
        var m=new ContextMenu{PlacementTarget=owner,Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom};
        fill(m);m.IsOpen=true;
    }
    void AllPages(FrameworkElement anchor)=>OpenMenu(anchor,m=>{
        foreach(var i in new[]{HomeTab,CompareTab,SpacesTab,Discover})Menu99(m,PageTitle(i),()=>SelectPage(i),activeTab==i);
        m.Items.Add(new Separator());
        foreach(var g in NavigationOptions.Groups){
            var group=new MenuItem{Header=g.Name};
            foreach(int i in g.Pages.Where(Exists))Menu99(group,PageTitle(i),()=>SelectPage(i),i==activeTab);
            if(group.Items.Count>0)m.Items.Add(group);
        }
        m.Items.Add(new Separator());
        Menu99(m,"Reading settings",ReaderSetup10);
        Menu99(m,"Data Center",()=>SelectPage(DataTab));
        if(save!=null)Menu99(m,"Settings",()=>SelectPage(Preferences));
        Menu99(m,"Layout and shortcuts",Configure99);
        Menu99(m,"Appearance",()=>Appearance.Open(host));
    });
    Button MenuButton(string icon,string tip,Action<Button> action){
        var b=IconBtn(icon,tip,null);b.Click+=(s,e)=>action(b);return b;
    }
    void MakeBar(DockPanel strip){
        backNav=strip.Place(IconBtn("\uE72B","Back   ·   Alt + Left",()=>History99(false)).Sp(6,0,3),Dock.Left);
        nextNav=strip.Place(IconBtn("\uE72A","Forward   ·   Alt + Right",()=>History99(true)).Sp(0,0,3),Dock.Left);
        strip.Place(IconBtn("\uE80F","Home",()=>SelectPage(HomeTab)).Sp(0,0,4),Dock.Left);
        more99=strip.Place(MenuButton("\uE700","All tools and settings",AllPages).Sp(0,0,5),Dock.Right);
        strip.Place(MenuButton("\uE713","Layout, settings and data",b=>OpenMenu(b,m=>{
            if(save!=null)Menu99(m,"Settings",()=>SelectPage(Preferences));
            Menu99(m,"Layout and shortcuts",Configure99);
            Menu99(m,"Reading settings",ReaderSetup10);
        Menu99(m,"Data Center",()=>SelectPage(DataTab));
            Menu99(m,"Appearance",()=>Appearance.Open(host));
            if(save!=null)Menu99(m,"Breeding loader",()=>Dropdown(LoaderMenu));
            Menu99(m,"Compact mode",()=>{nav.Compact=!nav.Compact;ApplyView();},nav.Compact);
            Menu99(m,"Always on top",()=>{nav.Top=!nav.Top;ApplyView();},nav.Top);
        })).Sp(0,0,3),Dock.Right);
        strip.Place(MenuButton("\uE8A7","Recent tools   ·   Ctrl + Tab",b=>OpenMenu(b,m=>{
            foreach(var i in recentPages.Where(Exists))Menu99(m,PageTitle(i),()=>SelectPage(i),activeTab==i);
        })).Sp(0,0,3),Dock.Right);
        strip.Place(IconBtn("\uE721","Search everything   ·   Ctrl + K",FocusSearch).Sp(0,0,3),Dock.Right);
        strip.Place(IconBtn("\uE8B7","Workspaces",()=>SelectPage(SpacesTab)).Sp(0,0,3),Dock.Right);
        strip.Place(IconBtn("\uE8FD","Compare Pals",()=>SelectPage(CompareTab)).Sp(0,0,3),Dock.Right);
        strip.Place(IconBtn("\uE76C","More tabs",()=>tabViewport.ScrollToHorizontalOffset(tabViewport.HorizontalOffset+240)).Sp(0,0,4),Dock.Right);
        strip.Place(IconBtn("\uE76B","Earlier tabs",()=>tabViewport.ScrollToHorizontalOffset(tabViewport.HorizontalOffset-240)).Sp(0,0,3),Dock.Right);
        tabViewport.Content=tabs.Sp(3);
        tabViewport.PreviewMouseWheel+=(s,e)=>{tabViewport.ScrollToHorizontalOffset(tabViewport.HorizontalOffset-e.Delta);e.Handled=true;};
        strip.Add(tabViewport);
        categories.Add(groupButtons.At(HorizontalAlignment.Center));
        categories.SizeChanged+=(s,e)=>{if(e.WidthChanged&&activeTab>=0)BuildGroups();};
        host.PreviewKeyDown+=Shortcuts;
        host.PreviewMouseDown+=(s,e)=>{
            if(host.Content==root&&drop==""&&e.ChangedButton is MouseButton.XButton1 or MouseButton.XButton2){
                History99(e.ChangedButton==MouseButton.XButton2);e.Handled=true;
            }
        };
        host.SizeChanged+=(s,e)=>{if(host.Content==root)FitScale99();};
        root.Loaded+=(s,e)=>ApplyView(false);
        root.Unloaded+=(s,e)=>{StoreActive();CloseFloats();};
        FitScale99();
    }
    void Shortcuts(object sender,KeyEventArgs e){
        if(host.Content!=root||drop!="")return;
        var key=e.Key==Key.System?e.SystemKey:e.Key;
        if(Keyboard.Modifiers==ModifierKeys.Alt&&key is Key.Left or Key.Right)History99(key==Key.Right);
        else if(Keyboard.Modifiers==ModifierKeys.Control&&key==Key.K)FocusSearch();
        else if(key==Key.Tab&&(Keyboard.Modifiers&ModifierKeys.Control)!=0){
            if(recentPages.Count>1)SelectPage(recentPages[(Keyboard.Modifiers&ModifierKeys.Shift)!=0?recentPages.Count-1:1]);
        }else if(Keyboard.Modifiers==ModifierKeys.Control&&key is Key.Z or Key.Y&&
                 Keyboard.FocusedElement is not TextBox&&(activeTab==GoalsTab||activeTab==ProductionTab||activeTab==SpacesTab))
            RestorePlans(key==Key.Y);
        else return;
        e.Handled=true;
    }
    void BuildGroups(){
        groupButtons.Children.Clear();
        categories.Visibility=nav.Classic||nav.Compact?Visibility.Collapsed:Visibility.Visible;
        if(categories.Visibility!=Visibility.Visible)return;
        int active=NavigationOptions.Group(activeTab);
        if(active>=0)groupLast[active]=activeTab;
        var narrow=categories.ActualWidth is >0 and <774;
        string[] shorter=["Pals","Breeding","Base","Explore","Plans","Library"];
        for(int n=0;n<NavigationOptions.Groups.Length;n++){
            var g=NavigationOptions.Groups[n];var id=n;
            if(!g.Pages.Any(Exists))continue;
            int go=groupLast.TryGetValue(n,out var last)&&Exists(last)&&!layout.Hidden[last]?last:
                g.Pages.FirstOrDefault(i=>Exists(i)&&!layout.Hidden[i],g.Pages.First(Exists));
            var b=Btn(narrow?shorter[n]:g.Name,()=>SelectPage(go),active==n?Mint:Side,null,narrow?6:13,32).Sp(2,0,2);
            b.Tip(g.Name+"   ·   "+string.Join(", ",g.Pages.Where(Exists).Select(PageTitle)));
            var menu=new ContextMenu();
            foreach(var i in g.Pages.Where(Exists))Menu99(menu,PageTitle(i),()=>SelectPage(i),activeTab==i);
            b.ContextMenu=menu;groupButtons.Add(b);
        }
    }
    void SetPin(int id){
        nav.Toggle(id);nav.Store();RenderTabs();
        if(activeTab==Preferences)EditTabs();
    }
    ContextMenu ToolMenu(int id){
        var menu=new ContextMenu();
        Menu99(menu,nav.Pins.Contains(id)?"Unpin from navigation":"Pin to navigation",()=>SetPin(id));
        if(CanFloat(id))Menu99(menu,"Open in a floating window",()=>FloatPage(id));
        if(id<LayoutPrefs.Count&&save!=null)Menu99(menu,"Start here",()=>{
            nav.HomeFirst=false;layout.Startup=id;layout.Hidden[id]=false;layout.Store();nav.Store();
        });
        Menu99(menu,"Layout and shortcuts",Configure99);return menu;
    }
    void FitScale99(){
        double scale=nav.Scale/100d;
        if(host.ActualWidth>0)scale=Math.Min(scale,host.ActualWidth/(nav.Compact?825:925));
        if(host.ActualHeight>0)scale=Math.Min(scale,host.ActualHeight/(nav.Compact?545:620));
        scale=Math.Clamp(scale,.65,1.5);
        if(root.LayoutTransform is not ScaleTransform old||Math.Abs(old.ScaleX-scale)>.001)
            root.LayoutTransform=new ScaleTransform(scale,scale);
    }
    void ApplyView(bool persist=true){
        if(persist)nav.Store();
        var window=Window.GetWindow(host);
        if(window!=null){
            window.Topmost=nav.Top;
            window.MinWidth=nav.Compact?710:925;window.MinHeight=nav.Compact?510:620;
        }
        foreach(var win in floating.Values)win.Topmost=nav.Top;
        FitScale99();
        if(activeTab>=0)RenderTabs();
        if(activeTab==Preferences)EditTabs();
        ApplyHints();
    }
    void Configure99(){
        var win=Popup99("Layout and shortcuts",548,730);
        var pane=Col();
        void Draw(){
            pane.Children.Clear();
            pane.Add(T("Make Meadow yours",22,Ink,true));
            pane.Add(Note("Right-click a tab to pin it. Your custom pins stay saved when you try another preset."));
            pane.Add(Form("Navigation",Pick(["Grouped tabs","Classic tab bar"],nav.Classic?1:0,i=>{nav.Classic=i==1;ApplyView();Draw();})));
            pane.Add(Form("Pinned tools",Pick(NavigationOptions.Presets.Select(p=>p.Name),nav.Preset,i=>{nav.Choose(i);if(i==0)foreach(var item in advanced99.Values.ToArray())item.IsExpanded=false;ApplyView();Draw();})));
            if(nav.Preset==0)pane.Add(Note("Beginner starts with the simpler controls. You can expand more options on each tool."));
            var wrap=Buttons();
            foreach(int i in nav.Pins.Where(Exists))wrap.Add(Small(PageTitle(i)+"  ×",()=>{SetPin(i);Draw();},true));
            pane.Add(wrap);
            pane.Add(ExpandArea("Choose pinned tools",Col(layout.Order.Concat([HomeTab,CompareTab,SpacesTab]).Where(Exists)
                .Select(id=>Tick(PageTitle(id),nav.Pins.Contains(id),x=>{SetPin(id);Draw();})).ToArray())));
            pane.Add(Small("Reset navigation",()=>{
                nav.Preset=5;nav.Classic=false;nav.Custom=[];nav.Pins=[];nav.Advanced.Clear();
                foreach(var item in advanced99.Values.ToArray())item.IsExpanded=false;
                ApplyView();Draw();
            }));
            pane.Add(Heading("Display"));
            var scales=new[]{75,85,90,100,110,125,150};
            pane.Add(Form("Interface size",Pick(scales.Select(x=>x+"%"),Array.IndexOf(scales,nav.Scale),i=>{nav.Scale=scales[i];ApplyView();})));
            pane.Add(Note("Meadow scales down to fit smaller windows."));
            pane.Add(Tick("Compact mode   ·   hide categories and allow a smaller window",nav.Compact,b=>{nav.Compact=b;ApplyView();}));
            pane.Add(Tick("Always on top",nav.Top,b=>{nav.Top=b;ApplyView();}));
            pane.Add(Tick("Show optional tips",nav.Hints,b=>{nav.Hints=b;ApplyView();}));
            pane.Add(Heading("Home"));
            pane.Add(Tick("Open Home at startup",nav.HomeFirst,b=>{nav.HomeFirst=b;nav.Store();}));
            foreach(string name in homeCards)pane.Add(Tick(name,!nav.HiddenCards.Contains(name),on=>{
                if(on)nav.HiddenCards.Remove(name);else nav.HiddenCards.Add(name);
                nav.Store();if(activeTab==HomeTab)Repaint();
            }));
            pane.Add(Heading("Shortcuts"));
            pane.Add(Note("Ctrl + K    Search tools, Pals and items\nCtrl + Tab    Switch to the previous tool\nAlt + Left / Right    Go back or forward\nCtrl + Z / Y    Undo or redo plan changes"));
            pane.Add(Buttons(Small("Reset display",()=>{nav.Scale=100;nav.Hints=true;nav.Top=nav.Compact=false;nav.Widths.Clear();ResetDividers();ApplyView();Draw();}),
                Small("Reset home",()=>{nav.HiddenCards.Clear();nav.HomeFirst=false;nav.Store();Draw();if(activeTab==HomeTab)Repaint();})));
        }
        var panel=new DockPanel();panel.Place(Buttons(Small("Done",win.Close,true)),Dock.Bottom);panel.Add(Scroll(pane));win.Content=panel.Sp(19,17,15,12);Draw();win.ShowDialog();
    }
    Window Popup99(string name,int w,int h)=>new(){
        Title=name+"   ·   Meadow",Owner=Window.GetWindow(host),Width=Math.Min(w,SystemParameters.WorkArea.Width),
        Height=Math.Min(h,SystemParameters.WorkArea.Height),MinWidth=360,MinHeight=300,WindowStartupLocation=WindowStartupLocation.CenterOwner,
        Background=B(Bg),Foreground=B(Ink),ShowInTaskbar=false,Topmost=nav.Top,FontFamily=new FontFamily("Segoe UI")
    };
    static bool CanFloat(int i)=>i is Souls or Craft or WorkerTab or ProductionTab or UpgradeTab or CompareTab or BattleTab or HatchTab or EconomyTab or ExpeditionTab;
    void CloseFloats(){foreach(var w in floating.Values.ToArray())w.Close();}
    void DockPage(int id){if(floating.TryGetValue(id,out var w))w.Close();}
    void FloatPage(int id){
        if(!CanFloat(id)||atlas==null||!Exists(id)||floating.ContainsKey(id))return;
        SelectPage(id);
        var go=recentPages.FirstOrDefault(i=>i!=id&&Exists(i)&&!floating.ContainsKey(i),HomeTab);
        var view=views[id];var win=Popup99(PageTitle(id),1100,740);win.MinWidth=670;win.MinHeight=445;
        var dock=new DockPanel();
        var bar=dock.Place(new DockPanel{Background=B(Side)},Dock.Top);
        bar.Place(Small("Dock",()=>{win.Close();SelectPage(id);}).Sp(8,6,8,6),Dock.Right);
        bar.Add(T(PageTitle(id),16,Ink,true).Sp(14));
        pages.Children.Remove(view);floating[id]=win;
        dock.Add(view);win.Content=dock;
        win.Closed+=(s,e)=>{
            dock.Children.Remove(view);floating.Remove(id);
            view.Visibility=activeTab==id?Visibility.Visible:Visibility.Collapsed;
            if(!pages.Children.Contains(view))pages.Add(view);
        };
        SelectPage(go);view.Visibility=Visibility.Visible;win.Show();
    }
    static IEnumerable<T> Kids<T>(DependencyObject parent) where T:DependencyObject{
        if(parent==null)yield break;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++){
            var child=VisualTreeHelper.GetChild(parent,i);if(child is T t)yield return t;
            if(child is not (System.Windows.Controls.Primitives.ScrollBar or TextBox or ComboBox))foreach(var item in Kids<T>(child))yield return item;
        }
    }
    Visit99 CurrentVisit(){
        var pos=Kids<ScrollViewer>(views[activeTab]).Take(16).Select(v=>v.VerticalOffset).ToArray();
        var restore=capturePage.GetValueOrDefault(activeTab)?.Invoke();
        return new(activeTab,restore,pos);
    }
    void RecordVisit(){
        if(!replaying&&activeTab>=0&&Exists(activeTab)&&scopeReady){
            back99.Add(CurrentVisit());forward99.Clear();UpdateArrows();
        }
    }
    void UpdateArrows(){
        if(backNav==null)return;
        backNav.IsEnabled=back99.Count>0;nextNav.IsEnabled=forward99.Count>0;
        backNav.Opacity=backNav.IsEnabled?1:.42;nextNav.Opacity=nextNav.IsEnabled?1:.42;
    }
    void History99(bool forward){
        var trail=forward?forward99:back99;
        if(trail.Count==0||activeTab<0)return;
        (forward?back99:forward99).Add(CurrentVisit());var visit=trail.Pop();
        replaying=true;
        try{
            SelectPage(visit.Tab,false);
            visit.Restore?.Invoke();
            Repaint();var token=visitToken;
            Later(()=>{
                if(activeTab!=visit.Tab||visitToken!=token)return;
                foreach(var pair in Kids<ScrollViewer>(views[visit.Tab]).Zip(visit.Offsets))pair.First.ScrollToVerticalOffset(pair.Second);
            });
        }finally{replaying=false;UpdateArrows();}
    }
    void VisitPage(int id,bool draw){
        if(activeTab>=0&&(activeTab!=id||!draw))RecordVisit();
        if(activeTab!=id&&activeTab==Breeding)CaptureRecentDraft();
        DockPage(id);visitToken++;
        recentPages.Remove(id);recentPages.Insert(0,id);
        UpdateArrows();
    }
}
