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

    internal static (double Hunger,double San,double? Trust) TrialRates(double seconds,int bars,double food,double san,double? first,double? last,int steps){
        if(seconds<=0||bars<1||food<0||san<0)throw new ArgumentException("Check how long you timed your Pal and how much hunger and SAN it lost.");
        double? trust=null;
        if(first.HasValue||last.HasValue){
            if(first is not >0||last==null||last<first||steps<1)throw new ArgumentException("Compare the same worker at two Trust levels. Use the higher level for the second reading.");
            trust=100*(last/first-1)/steps;
        }
        return (3600*food/(seconds*bars),3600*san/seconds,trust);
    }
    FrameworkElement WorkTrial(List<(string Name,TextBox Box,double High,Action<double> Apply)> keys,Action update){
        var panel=Col(Note("Choose a worker without food or partner bonuses. Time only the work between meals or breaks. If the Pal lost 5 SAN, enter 5."));
        var controls=new List<TextBox>();
        TextBox Add(string name,string fallback=""){
            var label=name switch{
                "Working seconds"=>"Time spent working (s)", "Hunger bars"=>"Hunger rating (1–10)",
                "Max satiety"=>"Maximum fullness (points)", "Food lost"=>"Fullness lost (points)",
                "Round trip seconds"=>"Round trip to the feed box (s)", "Bath seconds"=>"Time in the hot spring (s)",
                "Speed at 0"=>"Work speed at Trust 0", "Speed after"=>"Work speed after gaining Trust",
                _=>name
            };
            var box=Edit(SavedOpt("trial-"+name,fallback),12,label);
            box.Tag=name;controls.Add(box);panel.Add(Form(label,box));return box;
        }
        var seconds=Add("Working seconds","300");var bars=Add("Hunger bars","5");
        var capacity=Add("Max satiety");var food=Add("Food lost");var san=Add("SAN lost");var trip=Add("Round trip seconds");
        panel.Add(Note("Enter the Pal’s maximum fullness in points. Meadow updates all three hunger rates but only uses the one you selected."));
        var breakTime=Add("Bath seconds");var gain=Add("SAN recovered");
        panel.Add(Note("To measure Trust, check the same Pal’s speed at Trust 0 and again after it gains Trust. Keep everything else the same."));
        var first=Add("Speed at 0");var last=Add("Speed after");var steps=Add("Trust levels gained","10");
        var msg=Note("",Gold);
        panel.Add(Small("Use these measurements",()=>{
            try{
                double? Maybe(TextBox t)=>t.Text.Trim()==""?null:Num(t.Text,0,1000000,"Reading");
                var rates=TrialRates(Num(seconds.Text,1,86400,"Seconds"),Integer(bars.Text,1,10,"Hunger"),Num(food.Text,0,100000,"Food loss"),Num(san.Text,0,100,"SAN loss"),Maybe(first),Maybe(last),Integer(steps.Text,1,10,"Levels"));
                var changes=new Dictionary<string,double?>{{"Food/bar/h",rates.Hunger},{"SAN/h",rates.San},{"Feed trip sec",Maybe(trip)},{"Work % per Trust level",rates.Trust}};
                var observed=rates.Hunger*Integer(bars.Text,1,10,"Hunger")/60;
                changes["Points/min"]=observed;
                if(capacity.Text.Trim()!="")changes["Capacity %/min"]=100*observed/Num(capacity.Text,1,100000,"Maximum fullness");
                else if(desk.Work.DrainMode==0)throw new ArgumentException("Enter the Pal’s maximum fullness to calculate hunger as a percentage.");
                if(breakTime.Text!=""||gain.Text!="")changes["Sec / 40 SAN"]=Num(breakTime.Text,0,86400,"Time in the hot spring")*40/Num(gain.Text,.01,100,"SAN recovered");
                foreach(var k in keys)if(changes.GetValueOrDefault(k.Name)>k.High)throw new ArgumentException("The estimate for “"+InputLabel(k.Name)+"” is too high. Check your measurements.");
                foreach(var k in keys)if(changes.GetValueOrDefault(k.Name) is double x)k.Box.Text=x.ToString("0.######",CultureInfo.InvariantCulture);
                foreach(var e in controls)desk.Options["trial-"+e.Tag]=e.Text;
                msg.Text=$"{observed:N2} pts/min   ·   {rates.San:N2} SAN/h";update();
            }catch(ArgumentException ex){msg.Text=ex.Message;}
        },true));panel.Add(msg);return panel;
    }
}

