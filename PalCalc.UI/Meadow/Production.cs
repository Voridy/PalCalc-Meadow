using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using PalCalc.Model;
using static Meadow.UI;
namespace Meadow;

internal partial class Planner {
    static readonly (string Name,int Rate)[] appliances=[("Crude Oil Extractor",2000),("Electric Furnace",500),("Electric Kitchen",50),
        ("Production Assembly Line II",400),("Weapon Assembly Line II",400),("Sphere Assembly Line II",400),("Electric Medicine Workbench",50),
        ("Electric Heater",100),("Electric Cooler",100),("Electric Egg Incubator",200),("Refrigerated Crusher",300),("Custom load",0)];
    static string Duration(double h)=>double.IsPositiveInfinity(h)?"Sustainable":h==0?"Now":h<1?$"{h*60:N1} min":h>240?$"{h/24:N1} days":$"{h:N2} h";
    FrameworkElement ProductionPage(){
        var left=TitleBar("Production","See what you’ll run out of first and how long your supplies will last.");
        var right=Col();var scroll=Scroll(right);var error=Note("",Gold);
        var time=Edit(SavedOpt("hours","8"),7,"Hours you plan to play");
        var generator=Edit(SavedOpt("gen","0"),12,"Energy per second from all your generators");
        var stored=Edit(SavedOpt("buffer","0"),14,"Current stored energy");
        var people=Edit(SavedOpt("people","0"),3,"Number eating");
        var perPal=Edit(SavedOpt("meals","2"),8,"Meals per Pal per hour");
        bool constrained=SavedOpt("supply-limit","1")=="1";
        bool auto=SavedOpt("link","1")=="1";
        int mode=0,startIndex=1,offset=0;
        var itemCell=Col();var message=Note("",Mint);
        string item=SavedOpt("focus","Cake");
        if(!atlas.Goods.ContainsKey(item))item="Cake";
        TextBox made=Edit("0",11,"Production per hour"),used=Edit("0",11,"Consumption per hour");
        var baseStock=Edit(SavedOpt("stock-"+item,""),12,"How much you have now (optional)");
        var recipe=Edit("100",7,"Product units per hour");
        TextBox count=Edit("1",4,"Device count"),rate=Edit("2000",10,"Energy each device uses per second while running"),duty=Edit("100",5,"Active percentage");
        var name=Edit(appliances[0].Name,52,"Name");
        var widgets=Col();var tips=Note("");
        ComboBox panel=null;TextBox search=null;
        var materials=Col();var power=Col();var meals=Col();var history=Col();
        var panels=new[]{materials,meals,power,history};
        panel=Pick(["Supply plan","Food budget","Electricity","Measured trends"],0,i=>{mode=i;offset=0;Draw();scroll.ScrollToTop();});
        left.Add(UndoBar());
        left.Add(Form("View",panel));
        capturePage[ProductionTab]=()=>{int prior=panel.SelectedIndex;return ()=>panel.SelectedIndex=prior;};
        left.Add(Cells(Form("Hours",time),Col(Label("Forecast").Sp(0,4,0,5),Small("Calculate",Draw,true))));
        
        left.Add(Tick("Pause crafting when ingredients run out",constrained,b=>{constrained=b;SaveOpt("supply-limit",b?"1":"0");Draw();}));
        left.Add(error);
        void Focus(string id){
            item=id;var line=desk.Lines.FirstOrDefault(r=>r.Item==id);
            made.Text=Fmt(line?.Made??0);used.Text=Fmt(line?.Spent??0);baseStock.Text=SavedOpt("stock-"+id,"");
            message.Text=atlas.Title(id);SaveOpt("focus",id);
        }
        void Search(string query){
            var f=Fold(query);
            var list=atlas.Items.Where(x=>Fold(x.Name).Contains(f)||Fold(x.Id).Contains(f))
                .OrderByDescending(x=>f==""?x.Id==item:Fold(x.Name)==f).ThenByDescending(x=>Fold(x.Name).StartsWith(f)).ThenBy(x=>x.Name).Take(120).ToArray();
            itemCell.Children.Clear();
            if(list.Length==0){itemCell.Add(Note("No items found.",Gold));return;}
            itemCell.Add(Pick(list.Select(x=>x.Name),0,i=>Focus(list[i].Id)));Focus(list[0].Id);
        }
        search=Field("Search every item",Search,out var frame);
        materials.Add(frame);materials.Add(itemCell.Sp(0,5,0,2));materials.Add(message);Search("");
        materials.Add(Cells(Form("Make / h",made),Form("Use / h",used)));
        materials.Add(Form("Starting amount (blank uses your save)",baseStock));
        void Attempt(Action edit){
            error.Text="";
            try{edit();PersistDesk();offset=0;Draw();}
            catch(Exception ex)when(ex is ArgumentException or InvalidOperationException or OverflowException){error.Text=ex.Message;}
        }
        void Replace(string id,double plus,double minus){
            var reserved=SupplyNetwork.Demand(desk.Processes).FirstOrDefault(r=>r.Item==id);
            if(reserved!=null&&(plus<reserved.Made||minus<reserved.Spent))throw new ArgumentException($"Your recipes need at least {reserved.Made:N1} made and {reserved.Spent:N1} used per hour. Remove the linked recipe to enter lower amounts.");
            desk.Lines.RemoveAll(r=>r.Item==id);desk.Lines.Add(new(id,plus,minus));
        }
        materials.Add(Buttons(Small("Set rates",()=>Attempt(()=>{
            double gain=Num(made.Text,0,1e9,"Made"),loss=Num(used.Text,0,1e9,"Used");
            if(baseStock.Text.Length>0)Integer(baseStock.Text,0,2000000000,"Starting stock");
            Replace(item,gain,loss);desk.Options["stock-"+item]=baseStock.Text;
        }),true),Small("Find stock",()=>ViewStock(item))));
        materials.Add(Heading("Add a recipe run"));
        materials.Add(Form("Requested output / h",recipe));
        void RunRecipe(bool nested)=>Attempt(()=>{
            var qty=Integer(recipe.Text,1,1000000,"Production target");
            var plan=OrderSheet.Plan(atlas,item,qty,new(),prefsBook.Recipes,false);
            var root=plan.Steps.First();if(root.Method==null)throw new ArgumentException("Pick an item and choose how to make it in Craft first.");
            if(nested&&plan.Steps.Any(r=>r.Cycle))throw new ArgumentException("These recipes need each other. In Craft, choose Gather for one ingredient to break the loop.");
            var entries=(nested?plan.Steps.Where(x=>x.Method!=null):plan.Steps.Take(1)).ToList();
            var runs=entries.Select(r=>new ProcessLine(r.Item,r.Made,r.Method.Cost.ToDictionary(input=>input.Key,input=>input.Value*(double)r.Batches))).ToList();
            var additions=SupplyNetwork.Demand(runs);
            SupplyNetwork.Simulate(desk.Lines.Concat(additions),desk.Processes.Concat(runs).ToList(),1,new());
            desk.Processes.AddRange(runs);
            desk.Lines=desk.Lines.Concat(additions).GroupBy(v=>v.Item,FieldData.CI).Select(g=>new Flow(g.Key,g.Sum(x=>x.Made),g.Sum(x=>x.Spent))).ToList();
            Focus(item);message.Text=$"Added {root.Made:N0} {atlas.Title(item)} per hour and the ingredients you’ll need.";
        });
        materials.Add(Buttons(Small("Direct inputs",()=>RunRecipe(false)),Small("Full chain",()=>RunRecipe(true)),Small("Edit in Craft",()=>SetOrder(item))));
        materials.Add(Note("Choose Direct inputs if you already have ingredients like Flour or plan to buy them. Choose Full chain to make them using your settings in Craft. Use Set rates to add more than the recipes need. For older plans, add the recipes again to link them."));
        materials.Add(Small("Remove recipes for this item",()=>Attempt(()=>{
            var linked=SupplyNetwork.Demand(desk.Processes.Where(r=>r.Item==item)).ToDictionary(r=>r.Item);
            desk.Lines=desk.Lines.Select(r=>linked.TryGetValue(r.Item,out var l)?new Flow(r.Item,r.Made-l.Made,r.Spent-l.Spent):r).ToList();
            desk.Processes.RemoveAll(r=>r.Item==item);Focus(item);
        })));
        var reset=Btn("Clear supply plan",null);bool confirm=false;
        reset.Click+=(sender,e)=>{if(!confirm){confirm=true;reset.Content="Confirm clear";return;}
            desk.Processes.Clear();desk.Lines.Clear();foreach(string k in desk.Options.Keys.Where(k=>k.StartsWith("stock-")).ToList())desk.Options.Remove(k);
            confirm=false;reset.Content="Clear supply plan";Focus(item);PersistDesk();Draw();};
        materials.Add(reset);
        meals.Add(Tick("Use my team from Workers",auto,b=>{auto=b;SaveOpt("link",b?"1":"0");Draw();}));
        meals.Add(Cells(Form("Manual count",people),Form("Meals / Pal / h",perPal)));
        meals.Add(Note("Your meals per Pal setting covers helpers without a job, or everyone if you haven’t built a team yet. Enter the food you make in Supply plan. Meadow already counts what your team eats."));
        meals.Add(Buttons(Small("Update food",Draw,true),Small("Choose food or crew",()=>SelectPage(WorkerTab))));
        power.Add(Form("Generation / sec",generator));power.Add(Form("Available stored energy",stored));
        power.Add(Note("Time all your generators together, including cooling and breaks. For example, if a generator holds 250,000 units and fills by 10% in 10 seconds with everything switched off, it produces 2,500 units per second."));
        power.Add(Form("Load preset",Pick(appliances.Select(r=>r.Name),0,i=>{name.Text=appliances[i].Name;rate.Text=appliances[i].Rate.ToString();})));
        power.Add(Form("Device",name));power.Add(Cells(Form("Count",count),Form("Units / sec",rate)));power.Add(Form("Time active %",duty));
        power.Add(Small("Add load",()=>Attempt(()=>{
            var label=name.Text.Trim();if(label.Length==0)throw new ArgumentException("Name this load.");
            if(desk.Devices.Count>=200)throw new ArgumentException("Group identical devices together and enter how many you have.");
            desk.Devices.Add(new(label,Integer(count.Text,1,999,"Count"),Num(rate.Text,0,1e8,"Energy"),Num(duty.Text,0,100,"Duty")));
        }),true));
        history.Add(tips);history.Add(widgets);
        history.Add(Note("Meadow needs two different saves to show changes. Pickups, transfers, spoilage and time offline all count. Meadow keeps the last 24 readings for each group of players."));
        if(save!=null)history.Add(Small("Scan storage",()=>_=ScanStock(),true));
        left.Add(materials);left.Add(meals);left.Add(power);left.Add(history);
        void Draw(){
            for(int i=0;i<panels.Length;i++)panels[i].Visibility=i==mode?Visibility.Visible:Visibility.Collapsed;
            right.Children.Clear();error.Text="";
            try{
                double h=Num(time.Text,.01,8760,"Hours");desk.Options["hours"]=time.Text;
                if(mode==2){
                    double output=Num(generator.Text,0,1e10,"Output"),charge=Num(stored.Text,0,1e12,"Stored");
                    desk.Options["gen"]=generator.Text;desk.Options["buffer"]=stored.Text;
                    var (avg,peak)=Forecast.Demand(desk.Devices);
                    double gap=output-avg;
                    right.Add(Banner($"{gap:+#,##0.##;-#,##0.##;0} energy / s",$"Generating {output:N1}/s   ·   Average use {avg:N1}/s   ·   Peak use {peak:N1}/s",gap<0?Gold:Mint));
                    right.Add(Block(Col(Heading("Energy budget"),Gauge(peak==0?1:output/peak),Note($"In {h:g} hours, you’ll use {avg*h*3600:N0} units and generate {output*h*3600:N0}.",Ink),
                        Note(gap<0?$"Stored power will run out in {Duration(charge/-gap/3600)}. To last {h:g} h, generate another {Math.Max(0,-gap-charge/(3600*h)):N2} units per second on average.":"You generate enough power for average use.",gap<0?Gold:Mint),
                        Note(peak>output?$"If everything runs at once, you’ll need another {peak-output:N2} units per second or enough stored power to cover the gap.":"You have enough power to run everything at once."))));
                    foreach(var d in desk.Devices){
                        var line=new DockPanel();line.Place(Small("Remove",()=>{desk.Devices.Remove(d);PersistDesk();Draw();}),Dock.Right);
                        line.Add(Col(T($"{d.Count} × {d.Name}",15,Ink,true,true),Note($"{d.Watts:N1}/s each   ·   {d.Duty:g}% active    /    {d.Count*d.Watts*d.Duty/100:N1}/s average")));right.Add(Block(line));
                    }
                    right.Add(Note("The presets use listed power costs while devices are running. Check yours in game. Generator capacity tells you how much energy it stores. For Ancient Power Generators, allow time for Watering and cooling."));
                    PersistDesk();return;
                }
                List<Balance> data;
                var food=desk.Work.Food;
                if(mode==3){
                    var list=desk.History;widgets.Children.Clear();tips.Text=$"{list.Count} samples    /    {stockMessage}";
                    if(list.Count<2){right.Add(Banner("Waiting for another save","Refresh after your world saves again. Meadow needs two different saves to measure how fast your supplies change."));return;}
                    startIndex=Math.Clamp(startIndex,1,list.Count-1);
                    var last=list.Last();var first=list[^(startIndex+1)];
                    widgets.Add(Form("Compare latest to",Pick(list.SkipLast(1).Reverse().Select(t=>t.Time.ToLocalTime().ToString("g")),startIndex-1,i=>{startIndex=i+1;offset=0;Draw();})));
                    data=Forecast.Changes(first,last,h);
                    right.Add(Banner($"{data.Count} changed items",$"{first.Time.ToLocalTime():g} → {last.Time.ToLocalTime():g}   ·   Net change over {(last.Time-first.Time).TotalMinutes:N1} min"));
                }else{
                    var supply=new Dictionary<string,long>(available,FieldData.CI);
                    foreach(var k in desk.Options.Where(k=>k.Key.StartsWith("stock-")))if(Whole(k.Value,0,2000000000,out int value))supply[k.Key[6..]]=value;
                    int heads=Integer(people.Text,0,999,"Pal count");double each=Num(perPal.Text,0,10000,"Meals / h");
                    desk.Options["people"]=people.Text;desk.Options["meals"]=perPal.Text;
                    if(auto&&crew.Count==0&&SavedOpt("allocated","0")=="1")crew=MakeCrew(desk.Work,desk.Seats,out supportSeats);
                    bool linked=auto&&crew.Count>0;
                    double eats=linked?crew.Sum(r=>r.E.Meals)+supportSeats.Length*each:heads*each;
                    IEnumerable<Flow> plan=desk.Lines;
                    if(eats>0||mode==1)plan=plan.Append(new Flow(food,0,eats));
                    data=Forecast.Model(plan,h,supply);
                    var requestedFood=data.FirstOrDefault(x=>x.Id==food)?.Used??0;
                    var limited=constrained&&desk.Processes.Count>0;
                    if(limited){
                        var outcome=SupplyNetwork.Simulate(plan,desk.Processes,h,supply);
                        data=outcome.Balances;
                        right.Add(Heading($"{desk.Processes.Count} recipe steps   ·   {outcome.Products.Count} goals short of supplies"));
                        foreach(var hit in outcome.Products){
                            var info=hit.Delivered+.00001<hit.Requested?$"Made {hit.Delivered:N1} of {hit.Requested:N1}. Supplies started running low after {BriefHours(hit.FirstStop)}.":"";
                            if(hit.Missing>0)info+=$"   Still needed   {hit.Missing:N1}";
                            right.Add(Note(atlas.Title(hit.Item)+"    "+info,Gold));
                        }
                        right.Add(Note("Meadow sets aside items for other uses first, then splits what’s left among recipes based on how much each needs. These averages leave out travel and the timing of individual batches."));
                    }
                    if(mode==1){
                        data=data.Where(x=>x.Id==food).ToList();var f=data.Single();
                        right.Add(Banner(atlas.Title(food),$"{(linked?crew.Count+supportSeats.Length:heads)} Pals    ·    {eats:N2} crew meals/h   ·   {Math.Ceiling(h*eats):N0} meals over {h:g} h",f.Net<0?Gold:Mint));
                        right.Add(Note(linked?$"Your team has {crew.Count} workers and {supportSeats.Length} helpers without a job. Helpers use the meal rate you entered.":"Set up a team in Workers to estimate how much each Pal will eat."));
                        right.Add(Note($"Minimum sustainable output {requestedFood:N2}/h    ·    Current production covers {(requestedFood>0?(f.Made/requestedFood).ToString("P0"):"no demand")}.",Ink));
                        right.Add(Buttons(Small("Plan this food",()=>{search.Text=atlas.Title(food);Focus(food);panel.SelectedIndex=0;},true),Small("Stock locations",()=>ViewStock(food))));
                        right.Add(Note("This total includes all the storage Meadow found for the selected players. To plan for one base, enter its starting amount. Add spoiled food to your hourly use."));
                    }else{
                        var bad=data.FirstOrDefault(b=>b.Empty<=h);
                        right.Add(Banner(bad==null?(data.Count==0?"Start a supply plan":"You have enough for this session"):"First shortage   /   "+atlas.Title(bad.Id),
                            bad==null?(data.Count==0?"Try making 100 Cake per hour. Choose Full chain to see how much Wheat, Flour, Milk and other ingredients you’ll need.":$"You have enough of all {data.Count} items in your plan."):$"You’ll run out in {Duration(bad.Empty)}. Items that run out within {h:g} h   ·   {data.Count(b=>b.Empty<=h)}",bad==null?Mint:Gold));
                        right.Add(Note((storeData==null?"Meadow counts any stock it couldn’t check as zero.":stockMessage)+$" Your team eats {eats:N2} meals per hour."+(limited?" Crafting slows down when ingredients run low.":" Flat rates show outstanding demand even after stock runs out.")));
                    }
                }
                PersistDesk();
                if(data.Count==0)return;
                offset=Math.Clamp(offset,0,(data.Count-1)/25);
                var controls=new DockPanel();
                controls.Place(Small("Copy rates",()=>Clipboard.SetText("Item\tStock\tNet/h\tClosing balance\n"+string.Join("\n",data.Select(x=>$"{atlas.Title(x.Id)}\t{x.Stock}\t{x.Net:F3}\t{x.Future:F3}")))),Dock.Right);
                if(data.Count>25){controls.Place(Small("›",()=>{offset++;Draw();}),Dock.Right);controls.Place(Small("‹",()=>{offset--;Draw();}),Dock.Right);}
                controls.Add(Heading($"Balances after {h:g} h   /   {offset+1} of {(data.Count+24)/25}"));right.Add(controls);
                foreach(var row in data.Skip(offset*25).Take(25)){
                    var line=new DockPanel();line.Place(Small("Find",()=>ViewStock(row.Id)),Dock.Right);
                    if(mode==0&&desk.Lines.Any(l=>l.Item==row.Id)){
                        if(!desk.Processes.Any(r=>r.Item==row.Id||r.Inputs.ContainsKey(row.Id)))
                        line.Place(Small("Remove",()=>{desk.Lines.RemoveAll(l=>l.Item==row.Id);PersistDesk();if(item==row.Id)Focus(item);Draw();}),Dock.Right);
                        line.Place(Small("Edit",()=>{search.Text=atlas.Title(row.Id);Focus(row.Id);}),Dock.Right);
                    }
                    line.Add(T(atlas.Title(row.Id),16,Ink,true,true));
                    var card=Col(line,Pair($"Stock {row.Stock:N0}    /    {(row.Future<0?$"Need {Math.Ceiling(-row.Future):N0}":$"End {row.Future:N1}")}",$"{row.Net:+#,##0.##;-#,##0.##;0} / h",row.Net<0?Gold:Mint),
                        Note((mode==3?"Observed net change":$"Made {row.Made:N2}/h    ·    Used {row.Used:N2}/h")+"    /    "+(row.Depletion.HasValue&&double.IsPositiveInfinity(row.Empty)?"Covers session":Duration(row.Empty))));
                    if(row.Net<0)card.Add(Gauge(row.Empty/h,row.Future<0?Gold:Mint));right.Add(Block(card));
                }
            }catch(ArgumentException ex){error.Text=ex.Message;}
        }
        foreach(var control in new[]{time,stored,generator,people,perPal})control.KeyDown+=(sender,key)=>{if(key.Key==Key.Enter)Draw();};
        paint[ProductionTab]=Draw;return WorkPanel(left,scroll,304);
    }
}

