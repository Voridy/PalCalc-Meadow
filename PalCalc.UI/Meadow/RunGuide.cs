using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace Meadow;

// Directions belong to the solved trip. A change of statue, a token limit or a
// tunnel detour can change both the order and the number of instructions.
internal sealed record GuideText(string Goal,string Prep,string Method,string Again,string Unit);
internal sealed record StepText(int Number,string Name,string Move,string Action,string Detail){
    internal string Hover=>$"{Number}.  {Name}\n{Action}\n{Move}"+(Detail==""?"":"\n"+Detail);
}
internal sealed class LapGuide {
    internal readonly FarmRun Run;
    internal readonly GuideText Text;
    internal readonly StepText[] Steps;
    internal readonly string Name;
    internal readonly HashSet<int> Checked=new();
    internal readonly Stopwatch Watch=new();
    internal bool Started,Reminders;
    internal string Loot="";
    internal LapGuide(Itinerary route,FarmRun run,int preset,string title,bool officer=false){
        Run=run;Text=RunGuide.Explain(run,preset);Name=title;
        Steps=route.Trips.Select((l,i)=>RunGuide.Step(run,l,i+1,officer&&i==route.Trips.Count-1)).ToArray();
        if(run?.Shuttle==true){
            var turns=route.Trips.Count(l=>l.Yield>0);
            if(turns==1)Steps[0]=Steps[0] with{Action=Steps[0].Action+" This is a single check. Include both turns for the full pass."};
            if(turns==2){
                Steps[0]=Steps[0] with{Action=Steps[0].Action+" Start flying toward the second turn."};
                Steps[1]=Steps[1] with{Action=Steps[1].Action+(Steps.Length>2&&route.Trips[^1].To==route.Trips[0].To?
                    " Turn here and scan the opposite side on the return.":" The strip ends here. Reverse if you want another pass.")};
            }
        }
    }
    internal int Next=>Array.FindIndex(Steps,s=>!Checked.Contains(s.Number));
    internal bool Complete=>Steps.Length>0&&Checked.Count==Steps.Length;
    internal void Toggle(int index){
        if(!Checked.Add(index+1))Checked.Remove(index+1);
        if(Complete)Watch.Stop();
    }
    internal void Reset(){Watch.Reset();Started=false;Checked.Clear();Loot="";}
    internal string Progress(){
        var t=Watch.Elapsed;
        string clock=$"{(int)t.TotalHours:00}:{t.Minutes:00}:{t.Seconds:00}";
        string pace=long.TryParse(Loot,out long count)&&count>=0&&t.TotalSeconds>=1?$"    ·    {count/t.TotalHours:N1} per hour":"";
        return $"{Checked.Count} of {Steps.Length} steps    ·    {clock}{pace}";
    }
}

internal static class RunGuide {
    internal const string AuraAction="Look for a level 80 Pal with a blue aura. Catch or defeat it, then check for a Glistening Ancient Relic. Move on if the area is empty.";
    internal static GuideText Explain(FarmRun run,int preset){
        if(run!=null)return new(run.Tip,run.Prep,run.Method,run.Repeat,run.Loot);
        return preset switch {
            0=>new("Collect Successful Bounty Tokens for a reward.","Enter the price, your current tokens and the toughest opponent you want to face.",
                "Follow the numbers to the named enemies. Defeat each target and pick up the tokens. Tunnel entrances and the officer add travel, never extra tokens.",
                "Check your new balance and skip recent fights. If the remaining targets are down, wait for their in-game resets.","Tokens"),
            1=>new("Search for wild Mimog to collect Dog Coins.","Pick a region and bring a fast mount. Area counts are possible sightings.",
                "Look for a chest in disguise. Sweep each circle once, catch or defeat Mimog and collect the coins. Butchering a bred Mimog gives no Dog Coins.",
                "Return after the area repopulates. Try a different region if several circles are empty.","Dog Coins"),
            2=>new("Search the World Tree chest locations for loot, including a chance at a Glistening Ancient Relic.", "Bring a mount, keys and bag space. A marker shows a chest location even when it is empty.",
                "Check the indicated height, open the chest if available and take the contents. Skip missing chests and ones you cannot open.",
                "Mark the ones you opened. Revisit when they refill or try a blue-aura hunt while you wait.","Chests opened"),
            3=>new("Hunt for Glistening Ancient Relics in shared World Tree aura areas.","Choose how many areas to search. Prepare for a level 80 fight.",
                AuraAction+" Anubis is one possible species. The marker identifies the area, and relic odds vary by species.",
                "Loop back once you have searched the other areas. There is no reliable timer for the next aura spawn. Try the chest route between passes.","Glistening relics"),
            4=>new("Collect the resources selected on the left.","Bring a mining tool for rock deposits and keep space free. Set the expected yield to one to count locations.",
                "Follow the numbered stops. Mine rocks, pick plants and inspect survey areas as indicated. An oil field needs an extractor. Unload before your next pickup would make you too heavy.",
                "Return when each resource has regenerated. For ore, try checking after about 30 minutes at default settings. Adjust the reminder to your world.","Items gathered"),
            5=>new("Visit your saved locations in travel order.","Check the region and names of the pins you want to include.",
                "Use the note at each pin to complete your task. Mark it done and continue to the next number. Return to your start if you selected a round trip.",
                "Clear the temporary visit reminders before running the same errands again.","Tasks finished"),
            _=>new("Combine different kinds of stops in one trip.","Choose your layers and region. Filter by name to narrow the results.",
                "Follow the numbered instructions for each location. Several Pals can share one area, so search that area once. Pick one type of loot to measure for the run.",
                "Each kind of stop refreshes separately. Rebuild with recent visits skipped to work through the remaining stops.","Items gathered")
        };
    }
    internal static string Heading(Spot a,Spot b){
        int sector=(int)Math.Round(Math.Atan2(b.Y-a.Y,b.X-a.X)*4/Math.PI);
        return new[]{"north","northeast","east","southeast","south","southwest","west","northwest"}[(sector+8)%8];
    }
    static string Walk(Spot from,Spot to){
        var meters=from.Distance(to);
        if(meters<1)return "You’re at the marker.";
        string text=$"Head {Heading(from,to)} about {meters:N0} m.";
        if(from.Z.HasValue&&to.Z.HasValue){
            double rise=(to.Z.Value-from.Z.Value)/100;
            if(Math.Abs(rise)>=8)text+=$" Look {Math.Abs(rise):N0} m {(rise>0?"higher":"lower")}.";
        }
        return text;
    }
    internal static string Label(Spot p){
        if(p.Aura)return p.Kind=="Aura habitats"?p.Name:"World Tree aura area";
        return p.Kind switch{
            "Chest"=>p.World=="worldtree"?"World Tree chest":"Treasure chest",
            "Egg"=>"Wild egg nest","Skill Fruit"=>"Skill Fruit tree","Dungeon"=>"Dungeon entrance",
            "Survey" or "Visitor site" or "Entrance"=>p.Name,
            "Habitats" when p.Pal!=""=>p.Name+" search area",
            "Nightstar Sand survey"=>"Nightstar Sand search",
            _=>p.Name
        };
    }
    internal static string At(FarmRun run,Spot p){
        string key=run?.Key??"";
        if(p.Aura)return AuraAction;
        if(p.Tokens>0){
            string hint=RunCatalog.BountyHint(p.Name);
            if(p.Name=="Dyna and Mite")return "Defeat Dyna and Mite together. Collect one token from each.";
            return (hint==""?"":hint+" ")+$"Defeat {p.Name} (level {p.Level}) and pick up {p.Tokens} token{(p.Tokens==1?"":"s")}.";
        }
        if(p.Kind=="Visitor site")return key=="V1"?"Check Palbox coverage here. Face east-southeast toward 259, −494 and watch for a visitor.":"Check the Palbox position and keep the path from the woods open. Watch for an approaching visitor.";
        if(p.Kind=="Observation")return "Watch this approach from the base. Players reported visitors here. It’s not a second Palbox location.";
        if(run?.Shuttle==true)return "Scan both sides for a disguised Mimog as you approach. Catch or defeat it and pick up the Dog Coins.";
        if(key is "F1" or "F2")return "Search the "+p.Name.Replace(" survey","").ToLowerInvariant()+" side of the sanctuary. Pick the flowers growing across the grass and ledges.";
        if(key is "S1" or "S2" or "S3" or "S4" or "S5")return key switch{
            "S1"=>"Land on the nearest platform and mine the Soralite group with the Plasma Multicutter. Check lower ledges too.",
            "S4"=>"Look around this area for rainbow-colored Hexolite Quartz. Mine the visible group.",
            "S5"=>"Enter the cave here. Reveal hidden Chromite with a Metal Detector or Smokie, mine the deposits and exit through this door.",
            _=>"Check your Holy Water or Homeostasis effect before approaching. Cut the Paloxite group and collect the ore."
        };
        if(key is "L1" or "L2")return "Clear the approach and check the large outpost chest. Look for a treasure map in the rewards. The dig site is elsewhere.";
        if(p.Kind=="Habitats"){
            if(p.Name=="Mimog")return "Sweep the circle for a lone chest in disguise. Catch or defeat Mimog for Dog Coins. Don’t wait at an empty pin.";
            if(key=="H3")return "Look for Petallia for Beautiful Flowers and Potato Seeds. Ribbuny can also drop a flower occasionally.";
            if(key=="H9")return "Check for Dumud for High Quality Pal Oil and Dazzi for Electric Organs. Leave once you have swept the circle.";
            if(key=="H18")return "Look between the graves at night. Catch or defeat Sootseer and check for Crude Oil and Medium Pal Souls.";
            if(p.Pal=="")return "Search the shared ground once. "+p.Note;
            return "Sweep the circle for "+p.Name+". Catch or defeat your target"+(run==null?"":" for "+run.Loot)+". Skip an empty area.";
        }
        if(p.Kind=="Alpha Pals")return "Check the boss icon and elevation. Catch or defeat "+p.Name+" and take the drops."+(key=="W5"?" A Glistening relic is possible.":"");
        if(p.Kind=="Pal Effigy")return "Collect the "+p.Name+" if you still need it. "+(p.Note.StartsWith("Stat = ")?p.Note[7..]+" upgrade. ":"")+"Mark it collected once.";
        if(p.Kind=="Merchant"&&p.Name.Contains("Medal"))return "Look inside and behind the church for the Medal Merchant. Spend Dog Coins here. Stop once you have your purchase.";
        return p.Kind switch{
            "Mining survey"=>"Walk around the center of the "+p.Name.ToLowerInvariant()+". Count or mine the nearby rocks and check the ground for storage space.",
            "Ore" when Math.Abs(p.East-71)<1&&Math.Abs(p.North+403)<1=>"Mine the entire ore patch behind the church. Unload at base and come back for any rocks you left.",
            "Ore"=>"Mine the copper-colored deposit and pick up the ore. Unload if needed.",
            "Coal"=>"Mine the black coal deposit. Collect the coal for refined ingots.",
            "Sulfur"=>"Mine the yellow deposit. Keep sulfur for gunpowder or your next recipe.",
            "Pure Quartz"=>"Mine the white crystal deposit and collect the Pure Quartz.",
            "Paldium"=>"Look for blue seams and mine the Paldium. Pick up loose fragments nearby.",
            "Crude Oil"=>"Inspect the oil seep. Preview an extractor over it and check base coverage, clearance and power.",
            "Nightstar Sand survey"=>"Scan the sand after dark. Walk over each bright glint and pick up Nightstar Sand by hand.",
            "Mushrooms"=>"Look low in the grass and pick the mushrooms around this point.",
            "Red Berries"=>"Harvest all ripe berry bushes in this patch.",
            "Chest"=>"Check for a chest at this height. Open it if available and take the loot."+(p.World=="worldtree"?" Check for a Glistening relic.":""),
            "Egg"=>"Check this ledge or clearing for a nest. Take the wild egg to incubate later.",
            "Skill Fruit"=>"Inspect both sides of the tree. Pick all hanging Skill Fruit and check the skills.",
            "Dungeon"=>"Check the cave entrance. If open, check its level and time remaining. If closed, continue to the next entrance.",
            "Pal Merchant"=>"Find the Pal seller and check the current selection of Pals.",
            "Merchant"=>"Check the Wandering Merchant’s stock and prices. Buy the supplies you need.",
            "Fast Travel"=>"Approach the statue and interact to unlock it or travel onward.",
            "Bases" or "Base storage"=>"Unload your supplies or retrieve the items needed for your next stop.",
            "My pins" or "Coordinate"=>string.IsNullOrWhiteSpace(p.Note)?"Complete your task at this saved location, then check it off.":p.Note,
            "Syndicate Tower"=>"Check your party and interact with the tower entrance when you’re ready.",
            "NPC"=>"Find "+p.Name+" and speak with them. Check the nearby paths if they have moved.",
            _=>"Look around the marker for "+p.Name+". Check the location details before continuing."
        };
    }
    internal static StepText Step(FarmRun run,Leg leg,int number,bool officer){
        Spot p=leg.To;
        string name=Label(p),move=Walk(leg.From,p);
        if(leg.Via!=null)move=$"Travel from {leg.Via.Name} to {leg.Landing.Name} by statue. "+Walk(leg.Landing,p);
        string action;
        if(leg.Yield>0){
            action=At(run,p);
        }else if(p.Kind=="Entrance"){
            bool exit=leg.From.Id=="bounty_gnaw";name=exit?"Exit Cannibal’s Mine":"Enter Cannibal’s Mine";
            action=exit?"Walk back out through the same tunnel. Resume the surface route at the entrance.":"Enter here and follow the tunnel on foot to Gnaw. The bounty marker is underground.";
        }else if(officer){
            name="Small Settlement · turn in tokens";
            action="Walk from the statue to the Vigilante Bounty Officer and choose your reward.";
        }else{
            name="Return · "+name;
            action=run?.Shuttle==true&&p.Kind=="Survey"?"Finish the pass here. Reverse again for another lap.":"Return to the indicated point. This leg adds no extra loot.";
        }
        if(leg.From.Kind=="Entrance"&&p.Id=="bounty_gnaw")move="Follow the tunnel inside. Map distance is approximate.";
        if(leg.From.Id=="bounty_gnaw"&&p.Kind=="Entrance")move="Retrace the tunnel to the surface.";
        string detail=p.Radius>0?$"Search radius about {p.Radius/100:N0} m.":p.Z.HasValue?$"Map elevation {p.Z.Value/100:N0} m.":"";
        if(leg.Wait>0)detail+=$" Wait about {Math.Ceiling(leg.Wait/60):N0} min for the time window.";
        return new(number,name,move,action,detail.Trim());
    }
}
