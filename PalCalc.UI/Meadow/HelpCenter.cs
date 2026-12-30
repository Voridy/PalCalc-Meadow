using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using static Meadow.UI;

namespace Meadow;

internal partial class Planner {
    internal string HelpPage=>activeTab switch{
        Breeding when spec?.TargetPal?.ModelObject.InternalName=="ChickenPal_Gold"=>"gold",
        Breeding when busy=>"motion",Breeding when results?.Results?.Any(x=>x.HasValue)==false=>"missing",
        Breeding=>"breed",Finder or BoxTab or Souls or UpgradeTab=>"find",MapTab or Routes=>"route",
        WorkerTab or ProductionTab or Craft=>"work",Wiki or Dex or Items or DataTab=>"wiki",
        GoalsTab or SpacesTab or BattleTab=>"plan",_=>"move"
    };
}

// Draw the examples using the same theme and controls as the workspace.
// The guide never needs a screenshot of a player's save.
internal sealed class HelpCenter : Window {
    internal sealed record Lesson(string Key,string Topic,string Context,string Intro,string[] Buttons,string[] Steps,string Tip);
    static readonly Lesson[] Lessons=[
        new("world","Open a world","Choose a world","Use your own Pals and supplies, or browse the field guide without loading a save.",
            ["Sources","Add Level.sav","Your world","Open Meadow"],
            ["Select a source on the left. For a local game, choose the detected world and skip to step 3.",
             "For a downloaded server world, choose Add Level.sav. Keep the matching Players and storage folders beside the file.",
             "Select the world and check the player list. An unexpected roster often means you opened another copy of the save.",
             "Choose Open Meadow. Use Players to narrow the roster before you start a search."],
            "No world handy? Explore offline opens the maps, guides and planning tools. Breeding searches need a loaded save."),
        new("move","Find your way around","Navigation","Switch tools and get back to the exact page you were reading.",
            ["Home","My Pals","Ctrl + K","Alt + Left"],
            ["Use the house icon to return to Home. Open the tool list if a shortcut is hidden.",
             "Choose a group, then a tool. My Pals includes Pal Finder. Try Exploration for Routes or Library for the encyclopedia.",
             "Press Ctrl + K and type the name of a tool, material or Pal. Select a result to open it.",
             "Press Alt + Left to go back or Alt + Right to go forward. Ctrl + Tab switches to the last tool."],
            "Open Settings and choose Layout and shortcuts to rearrange your tabs. F1 opens help for the current tool."),
        new("breed","Find a breeding path","Breeding","Start with one target and a short list of requirements. Add stricter conditions after the first search.",
            ["Choose target","+  Passive","Target options","Find path"],
            ["Select the target tile on the left, then search by species. Check the player and source selection first.",
             "Pick up to four required passives. Hover over a passive to see possible sources. Leave these slots empty for any result.",
             "Add inherited attacks, gender and IV requirements here. Use Settings for generation limits, wild parents and surgery costs.",
             "Select Find path or press Ctrl + Enter. Follow the parents through each generation. Switch to Detailed tree for individual breeding steps."],
            "A previous path can stay visible after changes. Run the search again to update it. The estimate counts attempts, not a promised hatch."),
        new("missing","When no path turns up","Breeding","Check what is missing before spending time on a larger search.",
            ["Required skills","Sources","Closest match","Settings"],
            ["Read the passive and active skill sections. A provider may be missing from the selected sources, on an expedition or too far from your target.",
             "Use the implant, merchant, donor or Skill Fruit links when available. Teaching a move after hatching will not satisfy an inheritance requirement.",
             "Compare nearby matches in your collection or try a new search without missing requirements. Your original criteria can be restored.",
             "Check the step limit, wild catches, excluded species, gender, IVs and surgery budget. Change one restriction at a time."],
            "A stopped or canceled search does not establish whether a path exists. A completed search only covers its selected settings."),
        new("gold","Hatch Golden Chikipi","Special breeding","Plan attempts at a Large Radiant Mutated Egg. The hatch outcome is random.",
            ["Golden Chikipi","Parent pairs","Victor","Cake"],
            ["Select Golden Chikipi in Breeding to open the hatchery guide. The guide also works from the offline encyclopedia.",
             "Choose one row. Use a male and a female of that species at an Ancient Hatchery. Hover over either portrait for the pair.",
             "Select Victor’s quest guide for recruitment, prerequisites and map markers. Assign solo Victor to the breeding base for his optional mutation bonus.",
             "Regular Cake works. Compare it with Extravagant Vegetable Cake. Hatch the Large Radiant Mutated Egg and repeat if another Pal hatches."],
            "The odds are community estimates per attempt. A mutation, a Radiant egg and a Golden Chikipi hatch are separate outcomes."),
        new("motion","Refresh and animation","World toolbar","Update your save and choose what to show while a breeding search runs.",
            ["Refresh Level.sav","Auto","Animation","Motion"],
            ["Use Refresh Level.sav or F5 to read a changed local save. Make sure the game has saved your latest changes.",
             "Open Auto beside Refresh to choose how often Meadow checks for changes. For server copies, update the local files first.",
             "Open Animation to preview and switch styles. You can change it during a search. The progress display refers to the current pass.",
             "Choose Gentle, Full or Off. For the simplest view, select Minimalist and turn motion off. Windows accessibility settings take priority."],
            "Switch tabs while a search runs. The compact progress bar lets you pause, resume or cancel it."),
        new("look","Customize the palette","Appearance","Keep your favorite themes within reach without leaving the color bar open.",
            ["Palette icon","Appearance","Customize palette","Apply"],
            ["Hover over the palette at the top right, then move across the swatches and select a theme. Click the icon to open Appearance.",
             "Choose a theme, edit colors or set the transition speed. Turn off Show quick palette to hide the icon and bar together.",
             "Uncheck a color to hide it. Use the arrows to change the order, or Keep colors expanded to pin the bar. Restore colors brings them back.",
             "Select Done, then Apply in Appearance to save your choices. Cancel discards the pending edits."],
            "You can always reopen Appearance from the top menu. Hiding a built-in color leaves the theme in the library."),
        new("route","Follow a farming run","Exploration  /  Routes","Pick a run, choose a starting point and follow each step on the map.",
            ["Browse runs","Start","View on map","Done"],
            ["Open Browse farming runs. Search for a resource such as ore and read the walkthrough above the stops.",
             "Leave Start on Auto or choose an unlocked statue, base or coordinates. Rebuild the route after changing the starting point.",
             "Choose View on map. S is your start. Hover over each number for directions. Click it to keep the instructions open.",
             "Check off each step as you go. Enter actual loot in the optional timer to compare runs."],
            "A visit reminder is an estimate. If the next area is empty, try the suggested alternative or change the interval."),
        new("find","Locate and compare Pals","My Pals  /  Pal Finder","Locate a specific Pal, narrow the results and plan upgrades.",
            ["Players","Pal Finder","Select a Pal","Calculate Souls"],
            ["Check Players first. Include storage areas you want to search and check when the save was last read.",
             "Search by species or nickname. Add passives and other filters as needed. Clear filters if the list goes blank.",
             "Inspect the matching Pal. Right-click a result for shortcuts to its Palbox entry, upgrades and breeding tools.",
             "Choose Calculate Souls to plan upgrades for your selection. Check current levels before setting a goal."],
            "If two Pals have the same name, compare their location, owner, gender and stats before choosing."),
        new("work","Choose base workers","Base Management  /  Workers","Compare Pals under your own base conditions.",
            ["Work suitability","Pals to compare","Food","Build a crew"],
            ["Choose the job you want filled. Select the station when the job offers one.",
             "Compare all species for a theoretical build, or choose your current Pals to see who can start now.",
             "Match the meal to your feed box. For example, choose Mozzarina Hamburger if that is what your base uses. Review work time and travel settings.",
             "Set the number of slots, review the proposed crew and check which upgrades each Pal needs."],
            "Keep food, station and travel settings the same when comparing two candidates."),
        new("wiki","Use the offline wiki","Library  /  Encyclopedia","Open related entries, compare them and jump to the map.",
            ["Search","Open entry","Compare","Map"],
            ["Search for a Pal, item, skill, farming run or quest. Try typing Victor or Large Radiant Mutated Egg.",
             "Select the matching article and follow related topics. Hover over highlighted references for extra context.",
             "Choose Compare to keep a second entry beside the first. Use the reader settings to change text size or colors.",
             "Use a map shortcut when one is present. Move back with Alt + Left to return to the article."],
            "The bundled guides work offline. Import in Data Center is optional. Old plain-text imports need to be imported again to recover formatting."),
        new("plan","Save a plan","Planning  /  Goals","Keep a breeding path and its supplies together.",
            ["Breeding path","Save path","Goals","Workspaces"],
            ["Find the path you want to use. If several paths are available, compare their steps, time and Cake estimates.",
             "Use the save icon on the path. Review the parents, breeding tasks and ingredients that Meadow adds.",
             "Open Goals to review supplies and mark work complete. If a path has no result, open Breeding to investigate the requirements.",
             "Use Workspaces to switch between projects without manually rebuilding all your filters."],
            "Rescan after using items in game. An unread inventory means the quantity is unknown.")
    ];
    readonly StackPanel topics=Col(),article=Col();
    readonly ScrollViewer view;
    readonly object toolbar;
    Lesson selected;
    string filter="";
    int step;
    internal static void ShowFor(FrameworkElement host,object vm){
        var owner=Window.GetWindow(host);
        if(owner==null)return;
        Planner Find(DependencyObject root){
            if(root is FrameworkElement el){
                if(!el.IsVisible)return null;
                if(el.Tag is Planner p)return p;
            }
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)
                if(Find(VisualTreeHelper.GetChild(root,i)) is {} found)return found;
            return null;
        }
        new HelpCenter(owner,vm,Find(owner)?.HelpPage??"world").ShowDialog();
    }
    internal HelpCenter(Window owner,object vm,string key){
        toolbar=vm;Owner=owner;WindowStartupLocation=WindowStartupLocation.CenterOwner;ShowInTaskbar=false;
        Background=B(Bg);Foreground=B(Ink);FontFamily=new FontFamily("Segoe UI");Title="Meadow Help";
        Width=Math.Min(990,SystemParameters.WorkArea.Width*.95);Height=Math.Min(725,SystemParameters.WorkArea.Height*.94);
        MinWidth=690;MinHeight=485;
        selected=Lessons.FirstOrDefault(t=>t.Key==key)??Lessons[0];
        var rail=new DockPanel().Sp(14,16,14,12);
        var head=Col(Row(I("\uE897",19,Mint),T("Meadow Help",20,Ink,true).Sp(9)).Sp(2,0,0,14));
        var search=Field("Search help",s=>{filter=Fold(s);ListTopics();},out var field);
        head.Add(field);rail.Place(head.Sp(0,0,0,13),Dock.Top);
        var support=Btn("Support and legacy help",Support,Side,UI.Line,8,33);
        rail.Place(support.Sp(0,10),Dock.Bottom);
        rail.Add(Scroll(topics));
        view=Scroll(article.Sp(22,17,21,17));
        Content=Split(255,Box(rail,Side,0,0),view);
        PreviewKeyDown+=(s,e)=>{
            if(e.Key==Key.Escape){e.Handled=true;Close();}
            if(e.Key==Key.F&&Keyboard.Modifiers==ModifierKeys.Control){search.Focus();search.SelectAll();e.Handled=true;}
        };
        Read(selected);
    }
    void ListTopics(){
        topics.Children.Clear();
        foreach(var lesson in Lessons){
            var text=Fold(lesson.Topic+" "+lesson.Context+" "+lesson.Intro+" "+lesson.Tip+" "+string.Join(" ",lesson.Steps));
            if(!filter.Split(' ',StringSplitOptions.RemoveEmptyEntries).All(text.Contains))continue;
            var btn=Btn(T(lesson.Topic,13,selected==lesson?Mint:Ink,true,true),()=>Read(lesson),
                selected==lesson?"Selected":Side,selected==lesson?"SelectedEdge":Side,9,42);
            btn.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            topics.Add(btn.Sp(0,0,1,3));
        }
        if(topics.Children.Count==0)topics.Add(T("Try a shorter search or clear the filter.",13,Dim,false,true));
    }
    void HeadingBar(string title,string label){
        article.Children.Clear();
        var h=article.Add(new DockPanel());
        h.Place(IconBtn("\uE711","Close help",Close),Dock.Right);
        h.Add(Col(Label(label),T(title,23,Ink,true,true).Sp(0,4,0,11)));
        view.ScrollToTop();ListTopics();
    }
    void Support(){
        selected=null;HeadingBar("Help and troubleshooting","Meadow  /  Support");
        void Command(string text,string command){
            var b=Btn(text,null,Card,UI.Line,14,36);
            b.Command=Get<ICommand>(toolbar,command);
            article.Add(b.At().Sp(0,8));
        }
        article.Add(T("Missing Pals or supplies?",17,Ink,true));
        article.Add(T("Check the selected world and player, then refresh the save. For a server copy, keep the matching Players folder and storage files with Level.sav. Try clearing any filters.",14,Dim,false,true).Sp(0,6,0,16));
        article.Add(T("Reporting a problem",17,Ink,true));
        article.Add(T("Make a note of the steps that led to it. You can export a log for review. Check the contents for private information before sharing.",14,Dim,false,true).Sp(0,6,0,7));
        var logging=new CheckBox{Content="Enable debug logging",Foreground=B(Ink)};
        logging.Bind(CheckBox.IsCheckedProperty,"IsDebugLoggingEnabled",toolbar,true);article.Add(logging);
        Command("Export crash log","ExportCrashLogCommand");
        Command("Check for updates","ForceCheckForUpdatesCommand");
        Command("Reset window layout","ResetUiLayoutCommand");
        article.Add(T("Meadow is based on Tyler Camp’s PalCalc. The original information and links are still available here.",13,Dim,false,true).Sp(0,22,0,2));
        var legacy=Link("Legacy PalCalc help  ↗",null);
        legacy.Command=Get<ICommand>(toolbar,"OpenAboutWindowCommand");article.Add(legacy.At());
    }
    void Read(Lesson chapter,int index=0){
        selected=chapter;step=index;HeadingBar(chapter.Topic,chapter.Context);
        article.Add(T(chapter.Intro,14,Dim,false,true).Sp(0,0,0,14));
        article.Add(Diagram(chapter));
        var nav=article.Add(new DockPanel().Sp(0,13,0,13));
        bool end=step==chapter.Buttons.Length-1;
        var next=nav.Place(Btn(end?"Start again":"Next  →",()=>Read(chapter,end?0:step+1),Mint,null,13,34),Dock.Right);
        nav.Place(Btn("Back",()=>Read(chapter,Math.Max(0,step-1)),Card,UI.Line,12,34).Sp(0,0,6),Dock.Right).IsEnabled=step>0;
        nav.Add(T($"Step {step+1} of {chapter.Steps.Length}    ·    {chapter.Buttons[step]}",15,Mint,true,true));
        for(int i=0;i<chapter.Steps.Length;i++){
            int j=i;
            var number=Box(T((j+1).ToString(),13,step==j?OnFill:Dim,true).At(HorizontalAlignment.Center),j==step?"Fill":Card,13);
            number.Width=number.Height=26;
            var row=Split(36,number.At(HorizontalAlignment.Left,VerticalAlignment.Top),T(chapter.Steps[j],14,Ink,false,true));
            var b=Btn(row,()=>Read(chapter,j),step==j?"Selected":Bg,step==j?"SelectedEdge":Bg,10,0);
            b.Padding=new Thickness(10);b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            article.Add(b.Sp(0,0,0,3));
        }
        article.Add(Box(T(chapter.Tip,13,Dim,false,true),Side,10,13,UI.Line).Sp(0,10));
    }
    // A scalable, interactive schematic. Number and outline carry the focus
    // even when the selected theme or Windows removes color cues.
    FrameworkElement Diagram(Lesson chapter){
        var paper=new Canvas{Width=590,Height=225,Background=B(Side)};
        void Place(FrameworkElement e,double x,double y){paper.Add(e);Canvas.SetLeft(e,x);Canvas.SetTop(e,y);}
        void Rect(int x,int y,int w,int h,string fill,int radius=6){
            Place(new Border{Width=w,Height=h,Background=B(fill),CornerRadius=new CornerRadius(radius)},x,y);
        }
        Rect(12,10,566,204,Bg,10);Rect(13,11,564,39,Card,9);
        Place(Row(I("\uE8A5",15,Mint),T(chapter.Context,14,Ink,true).Sp(9)),28,21);
        Place(T("ILLUSTRATION",11,Dim,true),476,23);
        bool bar=chapter.Key is "motion" or "move" or "look";
        Rect(23,bar?108:60,184,bar?96:144,Side);
        Rect(216,bar?108:60,351,bar?96:144,Side);
        for(int i=0;i<3;i++){
            Rect(36,(bar?164:151)+i*13,140-i*22,6,UI.Line,3);
            int xx=(bar?235:255)+i*(bar?50:37);
            Rect(xx,bar?160:110,33,34,Card);
            Place(I((i,chapter.Key) switch{(0,"route")=>"\uE707",(1,"gold")=>"\uE7EE",(_, "wiki")=>"\uE736",_=>i==0?"\uE8D4":i==1?"\uE7C3":"\uE8B7"},19,i==0?Mint:Dim),xx+7,bar?167:117);
        }
        var positions=bar?new[]{(23,61),(161,61),(299,61),(437,61)}:new[]{(35,70),(35,111),(409,72),(409,157)};
        for(int i=0;i<4;i++){
            int j=i;var (x,y)=positions[j];
            int width=bar?130:j<2?159:144;
            var b=Btn(T(chapter.Buttons[j],13,j==step?OnFill:Ink,true),()=>Read(chapter,j),j==step?Mint:Card,j==step?Mint:UI.Line,5,32);
            b.Width=width;Place(b,x,y);
            if(j!=step)continue;
            bool down=bar||j<2;
            var arrow=new Path{Stroke=B(Gold),StrokeThickness=2.5,StrokeLineJoin=PenLineJoin.Round,
                Data=Geometry.Parse(bar?"M0 0 L0 -27 M-6 -21 L0 -27 6 -21":down?"M0 0 L-39 0 M-33 -6 L-39 0 -33 6":"M0 0 L27 0 M21 -6 L27 0 21 6")};
            int px=bar?x+width/2:down?x+width+48:x-35,py=bar?y+67:y+16;
            if(down&&!bar&&j==0){px=x+width+40;arrow.Data=Geometry.Parse("M0 0 L-34 0 M-28 -6 L-34 0 -28 6");}
            Place(arrow,px,py);
            Place(new Border{CornerRadius=new CornerRadius(13),Background=B(Gold),Width=26,Height=26,
                Child=new TextBlock{Text=(j+1).ToString(),FontSize=14,FontWeight=FontWeights.Bold,Foreground=B(Gold).Color.R>155?Brushes.Black:Brushes.White}.At(HorizontalAlignment.Center)},bar?px-13:down?px:px-26,bar?py:py-13);
        }
        return Box(new Viewbox{Child=paper,Stretch=Stretch.Uniform,MaxHeight=252},Side,11,0,UI.Line);
    }
}
