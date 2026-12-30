using PalCalc.UI.ViewModel.Mapped;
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

    string sessionSpace="";
    TextBox workerSearch99;
    Func<string[]> collectBattle,collectRoute,collectUpgrade;
    Action<string[]> loadBattle,loadRoute,loadUpgrade;
    // Traverse only the input panel. WPF templates also contain editors, including the one
    // in each combo box, and their visual tree changes with the installed Windows theme.
    static IEnumerable<FrameworkElement> FormFields(FrameworkElement item){
        if(item is ComboBox or CheckBox or TextBox){yield return item;yield break;}
        if(item is Panel panel){
            foreach(var child in panel.Children.OfType<FrameworkElement>().ToArray())
                foreach(var el in FormFields(child))yield return el;
        }else if((item as Decorator)?.Child is FrameworkElement d){
            foreach(var el in FormFields(d))yield return el;
        }else if(item is Expander exp&&exp.Content is FrameworkElement body){
            foreach(var el in FormFields(body))yield return el;
        }
    }
    static string[] ReadForm(FrameworkElement panel)=>ReadFields(FormFields(panel));
    static string[] ReadFields(IEnumerable<FrameworkElement> inputs)=>inputs.Select(el=>el switch{
        TextBox t=>"T"+t.Text,ComboBox b=>"C"+b.SelectedIndex,CheckBox c=>c.IsChecked==true?"B1":"B0",_=>""
    }).ToArray();
    static void ApplyForm(FrameworkElement panel,string[] values)=>ApplyFields(FormFields(panel),values);
    static void ApplyFields(IEnumerable<FrameworkElement> inputs,string[] values){
        if(values==null)return;
        var fields=inputs.ToArray();
        if(fields.Length!=values.Length)return;
        foreach(var (field,value) in fields.Zip(values)){
            if(string.IsNullOrEmpty(value))continue;
            if(field is ComboBox c&&value[0]=='C'&&int.TryParse(value[1..],out int i)&&i>=0&&i<c.Items.Count)c.SelectedIndex=i;
            else if(field is TextBox t&&value[0]=='T'&&value.Length<=Math.Max(t.MaxLength,256)+1)t.Text=value[1..];
            else if(field is CheckBox check&&value[0]=='B'&&(value=="B1")!=check.IsChecked){
                check.IsChecked=value=="B1";check.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
            }
        }
    }
    Draft99 ReadDraft(){
        if(save==null||spec?.TargetPal?.ModelObject is not {} p)return null;
        return new(p.InternalName,req.AsModelEnumerable().Select(t=>t.InternalName).ToArray(),
            spec.OptionalPassives.AsModelEnumerable().Select(t=>t.InternalName).ToArray(),
            spec.RequiredAttacks.AsModelEnumerable().Select(t=>t.InternalName).ToArray(),
            [spec.MinIv_HP,spec.MinIv_Attack,spec.MinIv_Defense],spec.RequiredGender?.Value.ToString());
    }
    bool RestoreDraft(Draft99 d,bool jump){
        if(save==null||solverInUse||goalSolving||spec==null)return false;
        if(d==null){New();return true;}
        if(!portraits.TryGetValue(d.Species??"",out var pal)||d.IVs?.Length!=3||d.Required==null||d.Optional==null||d.Moves==null)return false;
        var db=PalDB.LoadEmbedded();
        var required=db.StandardPassiveSkills.Where(t=>d.Required.Contains(t.InternalName)).ToArray();
        var optional=db.StandardPassiveSkills.Where(t=>d.Optional.Contains(t.InternalName)).ToArray();
        var moves=db.ActiveSkills.Where(t=>d.Moves.Contains(t.InternalName)).ToArray();
        if(required.Length!=d.Required.Length||optional.Length!=d.Optional.Length||moves.Length!=d.Moves.Length||
            required.Length>4||optional.Length>4||moves.Length>6||d.IVs.Any(v=>v<0||v>100))return false;
        New();spec.TargetPal=pal;
        req.CopyFrom(new(required));spec.OptionalPassives.CopyFrom(new(optional));
        spec.RequiredAttacks.CopyFrom(new(moves));
        spec.RequiredGender=PalGenderViewModel.AllValid.FirstOrDefault(x=>x.Value.ToString()==d.Gender)??PalGenderViewModel.Wildcard;
        spec.MinIv_HP=d.IVs[0];spec.MinIv_Attack=d.IVs[1];spec.MinIv_Defense=d.IVs[2];
        mode="Skills";query="";dirty=false;completed=false;Refresh();
        if(jump)SelectPage(Breeding);
        return true;
    }
    void CaptureRecentDraft(){
        if(!scopeReady||goalSolving||ReadDraft() is not {} d)return;
        string json=JsonSerializer.Serialize(d);
        if(journal.Drafts.Count>0&&JsonSerializer.Serialize(journal.Drafts[0])==json)return;
        journal.Drafts.RemoveAll(x=>JsonSerializer.Serialize(x)==json);
        journal.Drafts.Insert(0,d);journal.Drafts=journal.Drafts.Take(8).ToList();SaveJournal();
    }
    string[] SaveSouls(){
        if(conversions==null)return null;
        return new[]{useRoster?"1":"0",palAmount.Text,conversions.SelectedIndex.ToString()}.Concat(Enumerable.Range(0,4).SelectMany(i=>
            new[]{currentRank[i].SelectedIndex.ToString(),goalRank[i].SelectedIndex.ToString(),inventoryFields[i].Text,enabledStats[i].IsChecked==true?"1":"0"})).ToArray();
    }
    void LoadSouls(string[] fields){
        if(conversions==null||fields?.Length!=19)return;
        int GetRank(int i,int max)=>int.TryParse(fields[i],out int n)?Math.Clamp(n,0,max):0;
        suspendSoul=true;
        try{
            useRoster=fields[0]=="1";palAmount.Text=fields[1]??"1";conversions.SelectedIndex=GetRank(2,1);
            for(int i=0;i<4;i++){
                int j=3+4*i;currentRank[i].SelectedIndex=GetRank(j,20);goalRank[i].SelectedIndex=GetRank(j+1,20);
                inventoryFields[i].Text=fields[j+2]??"0";enabledStats[i].IsChecked=fields[j+3]=="1";
            }
        }finally{suspendSoul=false;}
        ShowSouls();
    }
    Space99 CaptureSpace(string key){
        var previous=journal.Projects.GetValueOrDefault(key);
        var stash=new Space99{
            Mission=key,Updated=DateTime.Now,Page=activeTab==SpacesTab||activeTab==HomeTab?recentPages.FirstOrDefault(p=>p<LayoutPrefs.Count&&p!=Preferences,GoalsTab):activeTab,
            Recent=recentPages.Where(i=>i!=SpacesTab&&i!=HomeTab).Take(10).ToArray(),
            Draft=goalSolving?previous?.Draft:ReadDraft(),Finder=CurrentFilter(true),Job=chosenJob,
            Worker=jobFocus,WorkerQuery=workerSearch99?.Text??"",WorkerOptions=desk.Work.Copy(),Seats=desk.Seats.ToArray(),
            CombatInputs=collectBattle?.Invoke(),Books=readPlace.ToDictionary(k=>k.Key,k=>k.Value()),
            Runs=previous?.Runs??[],Route=prefsBook.Run,RouteFields=collectRoute?.Invoke(),RouteName=prefsBook.Preset,Region=prefsBook.Region,
            Compare=journal.Comparison.ToList(),CompareJob=compareJob,Product=prefsBook.Craft,Quantity=prefsBook.Order,
            Souls=SaveSouls(),Note=previous?.Note??"",UpgradeBuild=plannedBuild,UpgradeId=plannedSpecies,UpgradeOwner=currentPlanKey,
            UpgradeTrust=plannedTrust,UpgradeJob=plannedJob,UpgradeFields=collectUpgrade?.Invoke()
        };
        if(previous==null&&!string.IsNullOrEmpty(stash.Route))stash.Runs=stash.Runs.Append(stash.Route).Distinct().TakeLast(24).ToArray();
        return stash;
    }
    void StoreActive(){
        if(!scopeReady||atlas==null||desk==null||journal.Guard.ReadOnly)return;
        CaptureRecentDraft();
        if(sessionSpace!=""&&desk.Missions.Any(m=>m.Id==sessionSpace)){
            journal.Projects[sessionSpace]=CaptureSpace(sessionSpace);SaveJournal();
        }
    }
    void SaveAsSpace(Mission m){
        if(atlas==null)return;
        if(m==null){SelectPage(SpacesTab);return;}
        if(sessionSpace!=m.Id&&journal.Projects.ContainsKey(m.Id)&&!Confirm99("Replace this workspace’s saved tools and breeding choices with the ones you have open?"))return;
        if(sessionSpace!=m.Id)StoreActive();
        sessionSpace=journal.Active=m.Id;
        journal.Projects[m.Id]=CaptureSpace(m.Id);
        activeMission=m.Id;desk.Options["lastMission"]=activeMission;PersistDesk();
        if(SaveJournal()){paint.Remove(GoalsTab);SelectPage(SpacesTab);}
    }
    void ResumeSpace(Mission m){
        if(save!=null&&solverInUse||goalSolving){Notice99("Wait for the current breeding search to finish before switching workspaces.");return;}
        if(!journal.Projects.TryGetValue(m.Id,out var state))return;
        if(sessionSpace==m.Id){SelectPage(state.Page==SpacesTab||!Exists(state.Page)?GoalsTab:state.Page);return;}
        StoreActive();CloseFloats();
        if(save!=null&&!RestoreDraft(state.Draft,false)){Notice99("Couldn’t open this breeding target. Check its passives and moves against the current game data.");return;}
        replaying=true;
        try{
            pendingCrew?.Cancel();pendingBattle?.Cancel();crew.Clear();supportSeats=[];
            recentPages.Clear();recentPages.AddRange(state.Recent.Where(Exists).Distinct());back99.Clear();forward99.Clear();
            sessionSpace=activeMission=journal.Active=m.Id;desk.Options["lastMission"]=m.Id;
            if(state.WorkerOptions!=null){
                var data=JsonSerializer.SerializeToUtf8Bytes(new Desk{Work=state.WorkerOptions});
                desk.Work=ProfileGuard.ParseDesk(data).Item1.Work;
            }
            if(state.Seats?.Length==12&&state.Seats.All(n=>n>=0&&n<=99))desk.Seats=state.Seats.ToArray();
            chosenJob=Math.Clamp(state.Job,0,11);jobFocus=state.Worker??"";
            journal.Comparison=state.Compare.Where(c=>c?.Species!=null&&atlas.Species.ContainsKey(c.Species)).Take(4).ToList();
            compareJob=Math.Clamp(state.CompareJob,0,11);currentPlanKey=state.UpgradeOwner;plannedBuild=state.UpgradeBuild;
            plannedSpecies=state.UpgradeId;workerQuote=null;plannedJob=Math.Clamp(state.UpgradeJob,-1,11);plannedTrust=Math.Clamp(state.UpgradeTrust,0,10);
            foreach(var page in new[]{GoalsTab,WorkerTab,BattleTab,CompareTab,Routes,UpgradeTab,Craft}){
                paint.Remove(page);capturePage.Remove(page);
            }
            collectBattle=collectRoute=collectUpgrade=null;loadBattle=loadRoute=loadUpgrade=null;workerSearch99=null;
            if(state.Finder!=null)ApplyFilter(state.Finder);
            LoadSouls(state.Souls);
            foreach(var id in new[]{Discover,Dex,Wiki,Items}){
                if(state.Books.TryGetValue(id,out var place)){ShowFieldPage(id,false);restorePlace[id](place);}
                else if(setSearch.TryGetValue(id,out var clear))clear("");
            }
            if(atlas.Methods.ContainsKey(state.Product??""))prefsBook.Craft=state.Product;
            if(Whole(state.Quantity,1,1000000000,out _))prefsBook.Order=state.Quantity;
            prefsBook.Run=state.Route??"";prefsBook.Preset=state.RouteName??Guided;
            prefsBook.Region=state.Region=="worldtree"?"worldtree":"palpagos";ClearTrip();routeStart=null;
            if(state.RouteFields!=null){ShowFieldPage(Routes,false);loadRoute?.Invoke(state.RouteFields);}
            if(state.CombatInputs!=null){ShowFieldPage(BattleTab,false);loadBattle?.Invoke(state.CombatInputs);}
            if(state.UpgradeFields!=null){ShowFieldPage(UpgradeTab,false);loadUpgrade?.Invoke(state.UpgradeFields);}
            if(!string.IsNullOrEmpty(state.WorkerQuery)){
                ShowFieldPage(WorkerTab,false);workerSearch99.Text=state.WorkerQuery;jobFocus=state.Worker??"";
            }
            Remember();SaveJournal();PersistDesk();
            SelectPage(Exists(state.Page)&&state.Page!=SpacesTab?state.Page:GoalsTab);
        }finally{replaying=false;}
    }
    FrameworkElement SpacesPage(){
        var left=TitleBar("Workspaces","A workspace links a goal to your open tools, breeding choices, routes and filters for these players.");
        var name=Edit("",65,"Workspace name");
        left.Add(Form("New workspace",name));
        var hint=Note("",Gold);
        left.Add(Small("Create from current tools",()=>{
            if(string.IsNullOrWhiteSpace(name.Text)){hint.Text="Give this workspace a name.";return;}
            if(desk.Missions.Any(m=>string.Equals(m.Name,name.Text.Trim(),StringComparison.OrdinalIgnoreCase))){hint.Text="That name is already taken.";return;}
            var m=new Mission{Name=name.Text.Trim()};desk.Missions.Insert(0,m);name.Clear();SaveAsSpace(m);
        },true));
        left.Add(hint);left.Add(Small("Open Goals",()=>SelectPage(GoalsTab)));left.Add(UndoBar());
        left.Add(Note("Use Save workspace to keep your current settings. Switching workspaces also saves the one you’re leaving. Goal edits save as you go."));
        left.Add(Note("Inventory follows your latest save. Production plans and visit history are shared across workspaces for these players."));
        var list=Col();var scroll=Scroll(list);
        void Draw(){
            list.Children.Clear();
            if(desk.Missions.Count==0){list.Add(Banner("What are you working on?","Enter a name like Raid team or Main base. Add the Pals and items you need in Goals."));return;}
            foreach(var m in desk.Missions.OrderByDescending(x=>x.Id==sessionSpace).ThenByDescending(x=>journal.Projects.GetValueOrDefault(x.Id)?.Updated)){
                var open=m.Id==sessionSpace;
                var body=Col(T(m.Name,20,Ink,true,true),Note($"{m.Tasks.Count} objectives   ·   {m.Tasks.Where(x=>x.Kind=="Pal").Sum(t=>(long)t.Count):N0} Pals requested"));
                var row=Buttons(Small("Goals",()=>ShowMission(m)));
                if(journal.Projects.TryGetValue(m.Id,out var p)){
                    string target=p.Draft!=null&&atlas.Species.TryGetValue(p.Draft.Species??"",out var pal)?pal.Name:"No breeding target";
                    body.Add(Note($"{(open?"Active   ·   ":"")}{target}   ·   Saved {p.Updated:g}",open?Mint:Blue));
                    row.Add(Small(open?"Return to tools":"Resume",()=>ResumeSpace(m),true));
                    if(open)row.Add(Small("Save workspace",()=>SaveAsSpace(m)));
                    row.Add(Small("Remove workspace",()=>{
                        if(!Confirm99("Remove the saved tools for “"+m.Name+"”? Your goal and tasks will stay in Goals."))return;
                        journal.Projects.Remove(m.Id);if(open)sessionSpace="";SaveJournal();Draw();
                    }));
                    body.Add(row);
                    var tools=Buttons();foreach(int id in p.Recent.Where(Exists).Take(6)){
                        tools.Add(Small(PageTitle(id),()=>{if(!open)ResumeSpace(m);if(sessionSpace==m.Id)SelectPage(id);}));
                    }
                    body.Add(tools);
                    foreach(string code in p.Runs){
                        var run=RunCatalog.Runs.FirstOrDefault(r=>r.Key==code);if(run==null)continue;
                        body.Add(Buttons(Small(run.Title,()=>{if(!open)ResumeSpace(m);if(sessionSpace==m.Id)Farm(code);}),
                            Small("Unlink",()=>{p.Runs=p.Runs.Where(c=>c!=code).ToArray();if(p.Route==code)p.Route="";SaveJournal();Draw();})));
                    }
                    var notes=Edit(p.Note??"",500,"Workspace notes");
                    body.Add(Cells(notes,Small("Save note",()=>{p.Note=notes.Text;SaveJournal();})));
                }else{
                    row.Add(Small("Save current tools here",()=>SaveAsSpace(m),true));body.Add(row);
                }
                list.Add(Block(body));
            }
        }
        paint[SpacesTab]=Draw;return WorkPanel(left,scroll);
    }
}
