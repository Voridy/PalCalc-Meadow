using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Text.Json;
using System.Globalization;
using PalCalc.UI.ViewModel.Mapped;
using static Meadow.UI;
namespace Meadow;
internal partial class Planner {

    Action<string> craftSelect;
    Action<string,int> planQuantity;
    void CraftGoal(string id,int count){SelectPage(Craft);planQuantity(id,count);}
    void SetOrder(string id){SelectPage(Craft);craftSelect(id);}
    FrameworkElement CraftPage(){
        var left=Col(T("Crafting calculator",21,Ink,true).Sp(0,0,0,13));
        var body=Col();
        var info=T("",12,Dim,false,true);
        var options=Col();
        var choices=atlas.Items.Where(c=>atlas.Methods.ContainsKey(c.Id)).OrderBy(c=>c.Name).ToArray();
        var targetId=atlas.Methods.ContainsKey(prefsBook.Craft)?prefsBook.Craft:"Cake";
        bool use=save!=null,deduct=false;
        var scope=Col();
        string useBase=null;
        bool withShared=true;
        var qty=Edit(prefsBook.Order,10,"Target quantity");var speed=Edit("1000",10,"How many work units your production line completes per second");
        var product=left.Add(T("",17,Mint,true,true).Sp(0,0,0,7));
        var search=Field("Search products",LookupProducts,out var box);
        left.Add(box);left.Add(options);
        left.Add(Form("How many to make",qty).Sp(0,11));left.Add(Form("Work units per second",speed));
        left.Add(Note("Enter the speed you measured on your production line. This estimate covers one queue and leaves out travel and breaks."));
        if(save!=null){
            left.Add(Tick("Use supplies from my save",use,b=>{use=b;Draw();}));
            left.Add(scope);
            left.Add(info.Sp(0,4,0,7));left.Add(Small("Rescan storage",()=>_=ScanStock()));
        }
        left.Add(Tick("Count finished items I already own",deduct,b=>{deduct=b;Draw();}));
        left.Add(Small("Recalculate",Draw,true));
        left.Add(Small("Reset material choices",()=>{prefsBook.Recipes.Clear();Remember();Draw();}));
        left.Add(Small("Clear manual amounts",()=>{prefsBook.Stock.Clear();Remember();Draw();}));
        left.Add(Note("Enter an amount to use it in place of your save. Choose Gather for anything you’ll collect or buy. Leftovers from one batch go toward the next."));
        void LookupProducts(string s){
            options.Children.Clear();
            var q=Fold(s);if(q.Length==0)return;
            foreach(var choice in choices.Where(c=>Fold(c.Name).Contains(q)||Fold(c.Id).Contains(q)).OrderByDescending(c=>Fold(c.Name)==q).ThenByDescending(c=>Fold(c.Name).StartsWith(q)).Take(8)){
                var b=Btn(choice.Name+"   ·   "+choice.Rarity,()=>craftSelect(choice.Id),Side,Line,8,31).Tip(choice.Id);
                b.HorizontalContentAlignment=HorizontalAlignment.Left;options.Add(b.Sp(0,3));
            }
        }
        capturePage[Craft]=()=>{
            string id=targetId,term=search.Text,amount=qty.Text,rate=speed.Text;
            return ()=>{targetId=id;qty.Text=amount;speed.Text=rate;search.Text=term;Draw();};
        };
        craftSelect=id=>{targetId=id;search.Clear();Draw();};
        planQuantity=(id,n)=>{qty.Text=n.ToString(CultureInfo.InvariantCulture);craftSelect(id);};
        left.Add(Small("Add order to goal",()=>{if(Whole(qty.Text,1,999999999,out int n))AppendTask(ItemTask(atlas.Goods[targetId],n));}));
        qty.KeyDown+=(s,e)=>{if(e.Key==Key.Enter)Draw();};speed.KeyDown+=(s,e)=>{if(e.Key==Key.Enter)Draw();};
        void Draw(){
            var stock=use?new Dictionary<string,long>(available,FieldData.CI):new(FieldData.CI);
            scope.Children.Clear();
            if(use&&storeData!=null){
                var places=storeData.Bins.Select(b=>b.Base).Distinct().Order().Prepend("All selected storage").ToList();
                if(!places.Contains(useBase))useBase=null;
                scope.Add(Form("Stock location",Pick(places,Math.Max(0,places.IndexOf(useBase)),n=>{useBase=n>0?places[n]:null;Later(Draw);})));
                if(useBase!=null){
                    bool baseOnly=useBase.StartsWith("Base ");
                    if(baseOnly)scope.Add(Tick("Include Guild Chest",withShared,on=>{withShared=on;Draw();}));
                    stock=storeData.Bins.Where(b=>b.Base==useBase||baseOnly&&withShared&&b.Name=="Guild Chest")
                        .SelectMany(b=>b.Contents).GroupBy(s=>s.Item,FieldData.CI).ToDictionary(g=>g.Key,g=>g.Sum(s=>(long)s.Amount),FieldData.CI);
                }
            }
            foreach(var kv in prefsBook.Stock)stock[kv.Key]=kv.Value;
            body.Children.Clear();product.Text=atlas.Title(targetId);info.Text=stockMessage;
            if(!int.TryParse(qty.Text,NumberStyles.None,CultureInfo.InvariantCulture,out var count)||count<1||count>1000000000||
                !double.TryParse(speed.Text,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var rate)||!double.IsFinite(rate)||rate<.001||rate>1e10){
                body.Add(Note("Enter between 1 and 1,000,000,000 items and a work rate above zero.",Gold));return;
            }
            prefsBook.Craft=targetId;prefsBook.Order=qty.Text;Remember();
            OrderSheet plan;
            try{plan=OrderSheet.Plan(atlas,targetId,count,stock,prefsBook.Recipes,deduct);}
            catch(Exception ex){body.Add(Note("This order is too large to plan. "+ex.Message,Gold));return;}
            body.Add(T($"{count:N0} × {product.Text}",24,Ink,true,true));
            if(use&&storeData==null)body.Add(Note("Meadow is still checking storage. For now, only the amounts you entered count.",Gold));
            if(prefsBook.Stock.Count>0)body.Add(Note($"You’ve entered amounts for {prefsBook.Stock.Count} items in this world. Choose Clear manual amounts to use your save instead.",Gold));
            body.Add(Note($"About {TimeText(plan.Work/rate)} in the queue   ·   {plan.Work:N0} work units   ·   {plan.Steps.Sum(x=>(double)x.Batches):N0} batches",Mint,15));
            if(plan.Steps.Any(x=>x.Cycle))body.Add(Note("Two recipes depend on each other. You’ll need to gather or buy the ingredient they both need.",Gold));
            if(plan.Steps.Any(x=>x.Batches>0&&x.Method.Work==0))body.Add(Note("The time estimate leaves out steps with unknown crafting times.",Gold));
            body.Add(Heading("Gather or buy"));
            if(plan.Missing.Count==0)body.Add(Note("You already have the remaining materials.",Mint));
            string ListText(Dictionary<string,long> pool)=>string.Join("\n",pool.Where(x=>x.Value>0).Select(x=>$"{x.Value:N0} × {atlas.Title(x.Key)}"));
            var collect=Col();
            foreach(var line in plan.Missing.OrderByDescending(x=>x.Value)){
                var row=new DockPanel();collect.Add(row);
                if(RunCatalog.Source(line.Key) is string routeKey)row.Place(Small("Runs",()=>Farm(routeKey)),Dock.Right);
                if(FieldData.Nodes.TryGetValue(line.Key,out var source))row.Place(Small("Route",()=>{UseSource(source);routeGoal.Text=Math.Min(9999999,line.Value).ToString();}),Dock.Right);
                row.Place(Small("Find",()=>Open(atlas.Goods[line.Key])),Dock.Right);
                row.Add(T($"{line.Value:N0} × {atlas.Title(line.Key)}",14,Ink,true,true).Sp(0,0,5,6));
            }
            if(plan.Missing.Count>0)body.Add(Block(collect));
            var actions=body.Add(new WrapPanel());
            actions.Add(Small("Copy shopping list",()=>Clipboard.SetText(product.Text+" × "+count+"\n"+ListText(plan.Missing))));
            actions.Add(Small("Product details",()=>Open(atlas.Goods[targetId])));
            actions.Add(WikiButton(atlas.Goods[targetId]));
            if(plan.Spent.Count>0)body.Add(Note("Using stock\n"+ListText(plan.Spent),Blue));
            if(plan.Extra.Values.Any(x=>x>0))body.Add(Note("Batch surplus\n"+ListText(plan.Extra),Gold));
            body.Add(Heading("Production tree"));
            int loaded=0;
            void More(){
                foreach(var step in plan.Steps.Skip(loaded).Take(45)){
                    var item=step.Item;
                    var title=(step.Depth==0?"":"↳   ")+atlas.Title(item);
                    var d=Col(T(title,15,Ink,true,true),Note($"Need {step.Needed:N0}   •   Stock used {step.Used:N0}   •   Make {step.Made:N0}   •   Batches {step.Batches:N0}"));
                    if(step.Method!=null&&step.Batches>0)d.Add(Note(string.Join(", ",step.Method.At)+$"   ·   {TimeText(step.Method.Work*step.Batches/rate)}",Blue));
                    if(step.Cycle)d.Add(Note("Gather or buy the rest to break the loop",Gold));
                    if(atlas.Methods.TryGetValue(item,out var methods)&&!step.Cycle){
                        var names=methods.Select(m=>m.Qty+" out   /   "+string.Join(" + ",m.Cost.Select(x=>x.Value+" "+atlas.Title(x.Key)))).Append("Gather or buy").ToArray();
                        int pick=prefsBook.Recipes.GetValueOrDefault(item);
                        var menu=Pick(names,pick<0?methods.Length:Math.Min(pick,methods.Length-1),n=>{prefsBook.Recipes[item]=n==methods.Length?-1:n;Later(Draw);});
                        d.Add(menu.Sp(0,1,0,8));
                    }
                    var entry=Edit(stock.GetValueOrDefault(item).ToString(),10,"Stock available for "+title,100);
                    void Apply(){
                        if(long.TryParse(entry.Text,NumberStyles.None,CultureInfo.InvariantCulture,out long n)){prefsBook.Stock[item]=n;Draw();}
                        else entry.BorderBrush=B("Danger");
                    }
                    entry.KeyDown+=(s,e)=>{if(e.Key==Key.Enter)Apply();};
                    var line=d.Add(new WrapPanel());
                    line.Add(entry.Sp(0,0,6,6));line.Add(Small("Set stock",Apply));line.Add(Small("Item",()=>Open(atlas.Goods[item])));
                    if(prefsBook.Stock.ContainsKey(item))line.Add(Small("Reset",()=>{prefsBook.Stock.Remove(item);Draw();}));
                    body.Add(Block(d).Sp(Math.Min(75,step.Depth*14),0,0,8));
                }
                loaded+=45;
                if(loaded<plan.Steps.Count){Button b=null;b=Small("More steps",()=>{body.Children.Remove(b);More();});body.Add(b);}
            }
            More();
        }
        paint[Craft]=Draw;
        return WorkPanel(left,Scroll(body),314);
    }
}
