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

internal static class Handbook {
    internal static FieldCard[] Build(FieldData db){
        var book=db.Strategy??StrategyBook.Bundled.Value;
        var list=new List<FieldCard>();
        void Page(string title,string kind,string body,IEnumerable<string> links){
            var c=new FieldCard{Id="library-"+kind+"-"+title,Name=title,Group=kind,Note=body,
                Links=links.Where(s=>!string.IsNullOrWhiteSpace(s)).Distinct().Order().ToArray()};
            c.Init("Guide");list.Add(c);
        }
        foreach(var e in book.Expeditions){
            var items=e.Drops.OrderByDescending(x=>x.Value);
            Page(e.Name+"  ·  "+e.Tier,"Expedition",
                $"How to unlock   ·   {e.Unlock.TrimEnd('.')}. A trip takes about {e.Minutes} minutes. Aim for at least {e.Power:N0} power."+
                (e.Count>0?$" Bring {e.Count} {e.Type} Pals.":"")+
                "\n\nBase reward estimates per trip\n"+string.Join("\n",items.Select(p=>$"•  {p.Key}   ×{p.Value:0.##}"))+
                "\n\nOpen Expeditions to compare teams, plan repeat trips and check your past rewards. Decimals show the average per trip.",e.Drops.Keys);
        }
        foreach(var group in book.Trades.GroupBy(x=>x.Shop)){
            Page(group.Key,"Vendor",
                $"There are {group.Count():N0} offers listed here. Each price covers the quantity shown. Check which currency to bring, since stock can change.\n\n"+
                string.Join("\n\n",group.GroupBy(x=>x.Currency).Select(g=>g.Key+"\n"+string.Join("\n",g.OrderBy(x=>x.Price).Select(x=>$"•  {x.Name} ×{x.Qty}    {x.Price:N0}")))),
                group.Select(x=>x.Name));
        }
        foreach(var group in book.Progress.GroupBy(x=>x.Group)){
            foreach(var section in group.Chunk(18).Select((rows,i)=>(rows,i))){
                Page($"{group.Key}  ·  {section.i*18+1}–{section.i*18+section.rows.Length}","Progress reference",
                    "Track these milestones for your player in Progress. You may need to complete other steps before you can unlock some of them.\n\n"+
                    string.Join("\n\n",section.rows.Select(x=>x.Name+"\n"+x.Hint+(x.Cost.Count>0?"\n"+string.Join("   ·   ",x.Cost.Select(k=>k.Key+" ×"+k.Value)):""))),
                    section.rows.SelectMany(x=>x.Cost.Keys));
            }
        }
        foreach(var g in db.Items.SelectMany(c=>c.Chests.Select(t=>(t,c.Name))).GroupBy(x=>x.t)){
            var points=db.LootTables[g.Key];
            var titles=g.Select(x=>x.Name).Distinct().Order().ToArray();
            Page(g.Key,"Chest tables",$"You can find {titles.Length} different items in this region. Open an item to plan a route and see possible locations. Nearby chests can have different grades. Log your finds on the map.\n\n"+
                string.Join(", ",titles)+"\n\nPlaces to check\n"+string.Join("   ·   ",points.Select(p=>p.Coords)),titles);
        }
        foreach(var job in db.Pals.SelectMany(x=>x.Jobs.Keys).Distinct()){
            var eligible=db.Pals.Where(x=>x.Jobs.ContainsKey(job)).OrderByDescending(x=>x.Jobs[job]).ThenBy(x=>x.Name);
            Page(job+" at base","Work reference",
                $"{eligible.Count()} Pals can help with {job.ToLowerInvariant()}. To save handbooks, start with a Pal whose natural level is already high. Open Workers to compare fully upgraded teams, including night shifts, SAN, breaks and partner skills.\n\n"+
                string.Join("\n\n",eligible.GroupBy(x=>x.Jobs[job]).Select(g=>"Level "+g.Key+"\n"+string.Join(", ",g.Select(x=>x.Name+(x.Facts.GetValueOrDefault("Nocturnal")=="Yes"?" (night)":""))))),eligible.Select(x=>x.Name));
        }
        foreach(var g in db.Recipes.SelectMany(f=>f.At.Select(station=>(station,f))).GroupBy(x=>x.station)){
            var products=g.Select(x=>db.Goods[x.f.Id]).Distinct().OrderBy(x=>x.Name).ToList();
            var inputs=g.SelectMany(x=>x.f.Cost.Keys).GroupBy(x=>x).OrderByDescending(x=>x.Count()).Take(6).Select(x=>db.Title(x.Key));
            Page(g.Key+" recipes","Workshop",
                $"This station has {products.Count} recipes. Common ingredients include {string.Join(", ",inputs)}. Open an item to see what you still need after using your supplies. Check in game whether you need an upgraded bench.\n\n"+
                string.Join("\n",products.Select(x=>"•  "+x.Name)),products.Select(x=>x.Name));
        }
        return list.ToArray();
    }
}

