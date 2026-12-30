using System.Text.Json;
namespace Meadow;
internal partial class Planner {
    static void CheckLibrary(){
        var here=Directory.GetCurrentDirectory();
        var tmp=Directory.CreateTempSubdirectory("Meadow-library-");
        try{
            var atlas=FieldData.Load(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory,FieldData.BuiltIn)));
            Directory.SetCurrentDirectory(tmp.FullName);Directory.CreateDirectory("data");
            var legacy=WikiPages.Article("Flower Test","Old text","20");
            File.WriteAllText(WikiPages.FileName,JsonSerializer.Serialize(new[]{legacy}));
            var first=ArticleStore.Start(atlas);
            Expect(first.Single().RevisionId==20&&File.Exists(WikiPages.FileName),"preserve legacy articles");
            const string sample="== Gathering ==\n[[File:Flower.png|thumb]]\n[[Beautiful Flower|Flowers]] and [[Ore]]\n* One\n{|\n! Item !! Qty\n|-\n| [[Flour|Wheat flour]] || 15\n|-\n| Eggs || 2\n|}";
            var page=WikiPages.FromSource("Flower_Test",sample,"20");
            Expect(ArticleStore.Save([page],"1.1")==1&&ArticleStore.Save([page],"1.1")==0,"same revision recovers original once");
            var newer=WikiPages.FromSource("Flower Test",sample+"\n\nAfter harvest","21");
            Expect(ArticleStore.Save([newer,legacy],"1.1")==1&&ArticleStore.Save([legacy],"1.1")==0,"preserve newer revision");
            Expect(ArticleStore.History("flower test").Count==2,"revision archive");
            Expect(ArticleStore.Load().Single().Original==newer.Original,"raw markup round trip");
            var blocks=WikiText.Parse(sample);
            Expect(blocks.First().Text=="Gathering"&&WikiText.Media(sample)=="File:Flower.png","headings and image names");
            var table=blocks.Single(b=>b.Kind=="table").Rows;
            Expect(table.Count==3&&WikiText.Plain(table[1][0])=="Wheat flour"&&WikiText.Sort(table.Skip(1),1,false).First()[1]=="2","table links and numeric order");
            Expect(ArticleStore.Search("harvest flower").Contains(ArticleStore.DocKey(newer)),"multiword article");
            Expect(ArticleStore.Search("rifl plasma").Contains("Items:ElectricArcAssaultRifle_5"),"prefix search");
            Expect(ArticleStore.Search("beautiful flower").Contains("Items:Poppy"),"catalog index");
            Expect(new[]{0,1,2,3,4,5,6,7,8,9}.All(t=>atlas.Items.Concat(atlas.Pals).Concat(atlas.Reading).Concat(atlas.Chapters).Concat(atlas.Skills).Any(c=>Topics10.In(t,c))),"all categories populated");
            bool cancelled=false;
            try{ArticleStore.Save([WikiPages.Article("Other","text","45")],"1.1",new CancellationToken(true));}catch(OperationCanceledException){cancelled=true;}
            Expect(cancelled&&ArticleStore.Start(atlas).Count==1,"cancelled import");
            try{ArticleStore.Save([WikiPages.Article("Inserted first","text","40"),WikiPages.Article("Invalid","bad\0","42")],"1.1");}catch(InvalidDataException){}
            Expect(ArticleStore.Load().Count==1&&ArticleStore.Search("inserted first").Count==0,"failed batch rolled back");
            for(int i=22;i<=29;i++)ArticleStore.Save([WikiPages.Article("Flower Test","replacement"+i,i.ToString())],"1.1");
            Expect(ArticleStore.History("Flower test").Count==5&&!ArticleStore.Search("flower harvest").Contains(ArticleStore.DocKey(newer)),"pruned history and no stale results");
            Expect(Signals10.Supply(null,4).Color==Signals10.Grey&&Signals10.Supply(0,4).Color==Signals10.Red&&Signals10.Supply(1,4).Color==Signals10.Orange&&Signals10.Supply(2,4).Color==Signals10.Gold&&Signals10.Supply(4,4).Color==Signals10.Green,"stock states");
            Expect(Signals10.Effect("Hunger decreases +15.0% slower.")==Signals10.Green&&
                Signals10.Effect("SAN drops +10.0% faster.")==Signals10.Red&&Signals10.Effect("Defense -20%")==Signals10.Red&&
                Signals10.Effect("Active skill cooldown reduction 30%")==Signals10.Green,"positive and negative effects");
            File.Delete(ArticleStore.FileName);
            Expect(ArticleStore.Start(atlas,true).Count==1&&ArticleStore.Search("rifl plasma").Contains("Items:ElectricArcAssaultRifle_5"),"search without FTS");
            Expect(ArticleStore.Save([newer],"1.1")==1&&ArticleStore.Search("harv flow").Contains(ArticleStore.DocKey(newer))&&
                !ArticleStore.Search("old test").Contains(ArticleStore.DocKey(newer)),"word index replacement");
            int checks=0;
            foreach(var theme in ThemeSpec.BuiltIn)foreach(bool oled in new[]{false,true}){
                var colors=theme.Paints(oled);
                foreach(int palette in Enumerable.Range(0,4))foreach(bool enabled in new[]{true,false}){
                    var prefs=new ReaderPrefs{Palette=palette,Enabled=enabled};
                    foreach(var color in Signals10.Colors(prefs,colors))foreach(string key in new[]{"Side","Card","Selected","Bg","Hover"}){
                        Expect(color.Value.Contrast(colors[key])>=4.5&& (enabled||color.Value==colors["Ink"]),"semantic contrast "+theme.Name);
                        checks++;
                    }
                }
            }
            Say($"PASS | Encyclopedia migration, SQLite and fallback search, duplicate protection, rollback, revisions, ten categories, wiki tables, links, five availability states and {checks:N0} color checks.");
        }finally{Directory.SetCurrentDirectory(here);tmp.Delete(true);}
    }
}
