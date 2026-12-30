namespace Meadow;
internal partial class Planner {
    static void CheckNavigation(){
        var original=Environment.CurrentDirectory;
        var folder=Directory.CreateTempSubdirectory("Meadow-views-");
        try{
            Directory.SetCurrentDirectory(folder.FullName);
            Directory.CreateDirectory("data");
            int[] order=Enumerable.Range(0,22).ToArray();
            var hidden=new bool[22];
            var groups=NavigationOptions.Groups;
            Expect(groups.Length==6&&groups.SelectMany(g=>g.Pages).Order().SequenceEqual(order.Except([3,4,11])),"main tools must have exactly one group");
            var prefs=new NavigationOptions();
            bool Available(int n)=>n>=4;
            foreach(int id in order.Concat([22,23,24])){
                for(int preset=0;preset<6;preset++){
                    prefs.Choose(preset);
                    int[] all=prefs.Visible(id,order,hidden,_=>true).ToArray();
                    Expect(all.Contains(id)&&all.Distinct().Count()==all.Length&&prefs.Pins.All(all.Contains),"active tab lost or repeated");
                    if(Available(id))Expect(prefs.Visible(id,order,hidden,Available).All(Available),"save-only tools in offline view");
                }
            }
            prefs.Toggle(15);prefs.Toggle(8);prefs.Choose(1);prefs.Choose(5);
            Expect(prefs.Pins.SequenceEqual(new[]{15,8}),"custom pins changed after a preset");
            prefs.Scale=125;prefs.HiddenCards.Add("Recent changes");prefs.Advanced[8]=true;prefs.Widths[1]=340;
            prefs.Store();var again=NavigationOptions.Read();
            Expect(again.Scale==125&&again.Advanced[8]&&again.Widths[1]==340&&again.HiddenCards.Contains("Recent changes")&&again.Pins.SequenceEqual(prefs.Pins),"navigation preferences");
            again.Choose(0);Expect(again.Advanced.Count==0,"beginner");
            again.Pins=[-1,4,4,400];again.Scale=-3;again.Normalize();
            Expect(again.Scale==100&&again.Pins.SequenceEqual(new[]{4}),"invalid preferences");
            prefs.Classic=true;hidden[1]=true;
            Expect(prefs.Visible(0,order,hidden,_=>true).SequenceEqual(order.Where(n=>n!=1)),"classic visibility");
            Expect(prefs.Visible(1,order,hidden,_=>true).SequenceEqual(order),"active hidden tool");
            var trail=new BoundedTrail<int>(3);
            for(int n=0;n<12;n++)trail.Add(n);
            Expect(trail.Count==3&&trail.Pop()==11&&trail.Pop()==10&&trail.Pop()==9&&trail.Count==0,"bounded history");
            Expect(Search99.Distance("jetargon","jetragon")==1&&Search99.Distance("jetragon","jetragon")==0&&
                   Search99.Distance("mimogg","mimog")==1&&Search99.Distance("coal","ore")>2&&Search99.Distance(new string('x',100),"abc")==3,"search suggestions");
            Expect(Search99.Alias("jetdragon")=="jetragon"&&Search99.Alias("dc")=="dogcoin","aliases");
            const string name="data/a.json";
            var journal=PlayerJournal.Read(name);
            foreach(string s in new[]{"Mimog","Ore","Flower","mimog"})PlayerJournal.Touch(journal.Recent,s,3);
            var t=new DateTime(2026,1,1);
            journal.Observe([new("a","One",1,0,[80,90,100],["Swift"]),new("b","Old",5,0,[1,2,3],[])],t);
            Expect(journal.Changes.Count==0,"first roster isn’t a change");
            journal.Checkpoint=new(t,journal.Roster.ToList(),new(){{"Money",4}});
            journal.Observe([new("a","One",2,0,[100,100,100],["Swift","Artisan"]),new("c","Other",5,0,[1,2,3],[])],t.AddDays(1));
            Expect(journal.Changes.Count==4&&journal.Changes.Any(x=>x.Contains("perfect IVs"))&&journal.Changes.Any(x=>x.Contains("Artisan")),"roster changes");
            journal.Filters["Mine"]=new("test","","",[1],true,false);
            journal.Projects.Add("raid",new(){Mission="raid",Page=8,Route="B13",Runs=["B13"],Compare=[new("foo","key")],
                WorkerOptions=new(){Scope=1},Finder=journal.Filters["Mine"],Draft=new("foo",["Swift"],[],[],[99,96,90],"F"),
                RouteFields=["T15"],UpgradeFields=["T10"],CombatInputs=["C4"],Books=new(){[4]=new("ore",0,false,false,0,"item")}});
            journal.Library.Tabs.AddRange(["Guide-run/H1","Guide-run/H3"]);
            journal.Library.Notes["Guide-run/H1"]="Ribbuny";
            journal.Library.Notes["Guide-run/H3"]="Petallia";
            journal.Library.Collections["Gather"]=["Guide-run/V2","Guide-run/V3"];
            journal.Effigies.Add("example-check");
            Expect(journal.Store(name),"save workspace");
            var restored=PlayerJournal.Read(name);
            Expect(restored.Checkpoint.Items["Money"]==4&&restored.SinceCheckpoint().SequenceEqual(restored.Changes),"checkpoint comparison");
            Expect(restored.Library.Tabs.SequenceEqual(["Guide-run/H3"])&&restored.Library.Notes["Guide-run/H3"]=="Petallia\n\nRibbuny"&&
                restored.Library.Collections["Gather"].SequenceEqual(["Guide-run/V1"])&&restored.Effigies.Contains("example-check"),"journal links and collection migration");
            var raid=restored.Projects["raid"];
            Expect(!restored.Guard.ReadOnly&&restored.Recent.SequenceEqual(new[]{"mimog","Flower","Ore"})&&raid.Route=="B13"&&raid.WorkerOptions.Scope==1&&
                raid.Compare[0].Key=="key"&&raid.Draft.IVs[1]==96&&raid.Finder.Estimated&&raid.Books[4].Query=="ore"&&raid.RouteFields[0]=="T15"&&
                raid.UpgradeFields[0]=="T10"&&raid.CombatInputs[0]=="C4","restore workspace");
            Expect(PlayerJournal.Read("data/another.json").Projects.Count==0,"player isolation");
            File.WriteAllText(name,"{}");
            Expect(!restored.Store(name)&&File.ReadAllText(name)=="{}","external changes protected");
            Say("PASS | Six navigation groups, six presets, 150 page and preset combinations, offline tools, Classic, history, search, roster changes, workspace recovery and player isolation.");
        }finally{
            Directory.SetCurrentDirectory(original);
            folder.Delete(true);
        }
    }
}
