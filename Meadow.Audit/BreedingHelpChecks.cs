using PalCalc.Model;
using System.Text.Json;
namespace Meadow;
internal partial class Planner {
    void CheckBreedingHelp(){
        var species=PassiveCatalog.Species;
        var db=PassiveCatalog.Db;
        var options=HatchGuide.Parents([]);
        Expect(options.Select(x=>x.Name).SequenceEqual(["Jetragon","Aegidron","Dandilord"])&&options.All(p=>!p.Ready&&atlas.Species.ContainsKey(p.Id)),"same-species choices");
        Expect(PassiveCatalog.NoEgg.Contains(HatchGuide.Golden)&&atlas.Species.ContainsKey(HatchGuide.Golden),"special target");
        Expect(atlas.Goods["PalEgg_SpecialMutationPal_03"].Name==HatchGuide.Egg&&atlas.Goods["Cake04"].Name=="Extravagant Vegetable Cake"&&atlas.Goods.ContainsKey("MultiElectricHatchingPalEggWithBreed"),"egg and recipe IDs");
        Expect(HatchGuide.Missions.All(m=>m.Steps.Length>=5&&atlas.Chapters.Count(c=>c.Id==m.Id)==1),"offline quest pages");
        foreach(bool v in new[]{false,true})foreach(bool cake in new[]{false,true}){
            var odds=HatchGuide.Estimate(v,cake);
            double mult=1+(v?2:0)+(cake?2:0);
            Expect(Math.Abs(odds.Mutation-.01*mult)<1e-10&&Math.Abs(odds.Radiant-.006*mult)<1e-10&&Math.Abs(odds.Target-.006*mult*5/265)<1e-10,"optional boosts");
        }
        var jet=species["JetDragon"];
        var male=new PalInstance{Pal=jet,Gender=PalGender.MALE,Level=1,PassiveSkills=[],ActiveSkills=[]};
        var female=new PalInstance{Pal=jet,Gender=PalGender.FEMALE,Level=1,PassiveSkills=[],ActiveSkills=[]};
        var second=new PalInstance{Pal=species["FlowerPrince"],Gender=PalGender.FEMALE,Level=1,PassiveSkills=[]};
        Expect(HatchGuide.Parents([male,second]).All(x=>!x.Ready),"mismatched pair");
        Expect(HatchGuide.Parents([male,second,female]).Single(x=>x.Ready).Caption=="Male Jetragon + Female Jetragon","complete pair");
        var art=PassiveCatalog.Named["Artisan"];var lucky=PassiveCatalog.Named["Lucky"];
        var move=db.ActiveSkills.First(x=>x.CanInherit&&x.HasSkillFruit&&atlas.Goods.ContainsKey("SkillCard_"+x.InternalName)
            &&!jet.InternalAttackLeveling.Any(y=>y.AttackInternalId==x.InternalName));
        var none=BreedingHelp.Check(jet,[],[art,lucky],[move],6);
        Expect(none.All.All(x=>x.State==BreedingHelp.Availability.Missing)&&none.Passives[0].Implant==art.SurgeryRequiredItem&&none.Passives[1].Implant==null&&none.Moves[0].Fruit=="SkillCard_"+move.InternalName,"missing skill sources");
        foreach(var entry in PassiveCatalog.Named.Values){
            var test=BreedingHelp.Check(jet,[],[entry],[],6).Passives.Single();
            Expect((test.Implant!=null)==(entry.SupportsSurgery&&entry.SurgeryRequiredItem!=null),"implant eligibility "+entry.Name);
        }
        female.IsOnExpedition=true;female.PassiveSkills=[art];female.ActiveSkills=[move];
        Expect(HatchGuide.Parents([male,female]).First().Away==1&&!HatchGuide.Parents([male,female]).First().Ready,"away pair");
        Expect(BreedingHelp.Check(jet,[male,female],[art],[move],6).All.All(x=>x.State==BreedingHelp.Availability.Away),"away carriers");
        female.IsOnExpedition=false;
        var got=BreedingHelp.Check(jet,[male,female],[art,lucky],[move],6);
        Expect(got.All.Count(x=>x.Lacking)==1&&got.Closest.Score==2&&got.Closest.Missing.Single()=="Lucky","closest match");
        female.PassiveSkills.Add(lucky);
        Expect(BreedingHelp.Check(jet,[female],[art],[],6,0).Passives[0].State==BreedingHelp.Availability.Filtered,"extra passives limit");
        var attack=jet.AttackLeveling(db).First(t=>t.Level>1&&t.Attack!=null);
        Expect(BreedingHelp.Check(jet,[male],[],[attack.Attack],6).Moves[0].State==BreedingHelp.Availability.Learn,"leveling");
        male.Level=attack.Level;
        Expect(BreedingHelp.Check(jet,[male],[],[attack.Attack],6).Moves[0].State==BreedingHelp.Availability.Present,"learned");
        var pair=PassiveCatalog.Pairs.Breeding.First(r=>r.Parent1.Pal!=r.Child&&PassiveCatalog.CanReach(r.Parent1.Pal,r.Child));
        male.Pal=pair.Parent1.Pal;male.PassiveSkills=[lucky];
        Expect(BreedingHelp.Check(pair.Child,[male],[lucky],[],0).Passives.Single().State==BreedingHelp.Availability.TooFar,"generation cap");
        var original=ThemeBook.Parse("{}");
        var names=original.All.Select(x=>x.Name).ToArray();
        var saved=ThemeBook.Parse(JsonSerializer.Serialize(original with{PaletteHidden=[names[0],names[0],"unknown"],PaletteOrder=[names[2],names[1]],PinPalette=true}));
        Expect(!original.PinPalette&&original.ShowPalette&&saved.PinPalette&&saved.Swatches.First().Name==names[2]&&saved.Swatches.Count()==names.Length-1&&saved.All.Count()==names.Length&&saved.PaletteHidden.Length==1,"non-destructive palette controls");
        Say($"PASS | Breeding help. Three same-species pairs, four boost combinations, quest links, carrier status, active skills, closest matches, {PassiveCatalog.Named.Count} implant checks and theme visibility.");
    }
}
