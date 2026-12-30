using System.Text.Json;
namespace Meadow;

internal partial class Planner {
    void CheckThemes(){
        var start=ThemeBook.Parse("{}");
        Expect(start.ShowPalette&&start.Active.Name=="Meadow"&&start.TransitionMs==250,"first launch");
        Expect(ThemeSpec.BuiltIn.Length==15&&ThemeSpec.BuiltIn.Select(t=>t.Name).Distinct().Count()==15,"presets");
        var random=new Random(98);
        string Color()=>$"#{random.Next(0x1000000):X6}";
        var test=ThemeSpec.BuiltIn.Concat(Enumerable.Range(0,256).Select(i=>new ThemeSpec("Grey",new SwatchRgb((byte)i,(byte)i,(byte)i).Hex,i%2==0?"#000000":"#FFFFFF")))
            .Concat(Enumerable.Range(0,512).Select(x=>new ThemeSpec("Random",Color(),Color()))).ToArray();
        int count=0;
        foreach(var theme in test){
            Expect(ThemeBook.Import(ThemeBook.Export(theme))==theme,"theme round trip");
            var sample=SwatchRgb.Read(theme.Background);
            var (h,s,v)=sample.Hsv();
            Expect(SwatchRgb.FromHsv(h,s,v)==sample,"picker round trip");
            foreach(bool black in new[]{false,true}){
                var colors=theme.Paints(black);
                Expect(colors["Bg"]==(black?SwatchRgb.Black:sample)&&colors["Fill"].Hex==theme.Accent,"raw colors");
                Expect(colors["Fill"].Contrast(colors["OnFill"])>=4.5,"button label contrast");
                foreach(string label in new[]{"Ink","Dim","Mint","Danger","Blue","Lilac","Positive","Rose","Gold","Jade","Water"})
                    foreach(string panel in new[]{"Bg","Side","Card","Selected","Header","Dusk","Warm","Cool","Violet","Hover"}){
                        if(colors[label].Contrast(colors[panel])<4.5)
                            throw new Exception($"Unreadable {label} on {panel} in {theme} OLED {black}");
                        count++;
                    }
            }
        }
        void Reject(Action action,string label){
            try{action();}catch(Exception ex)when(ex is InvalidDataException or JsonException){return;}
            throw new Exception("Accepted "+label);
        }
        var custom=new ThemeSpec("Citrus","111111","Ff8900");
        var user=(start with{Oled=true,ShowPalette=false,TransitionMs=400}).Choose(custom,null);
        var restored=ThemeBook.Parse(user.Serialize());
        Expect(restored.Active==custom.Validate()&&restored.Oled&&!restored.ShowPalette&&restored.TransitionMs==400,"preferences");
        var edited=restored.Choose(custom with{Accent="#876543"},"Citrus");
        Expect(edited.Saved.Length==1&&edited.Active.Accent=="#876543"&&edited.FreeName("Citrus")=="Citrus 2","edit");
        Expect(edited.Remove("Citrus").Selected=="Meadow"&&edited.Saved.Length==1,"delete is reversible until commit");
        Reject(()=>edited.Choose(custom,null),"implicit overwrite");
        Reject(()=>start.Choose(custom with{Name="eMbER"},null),"builtin overwrite");
        Reject(()=>start.Remove("Ember"),"builtin removal");
        Reject(()=>ThemeBook.Parse("{\"Saved\":[null]}"),"null slot");
        Reject(()=>ThemeBook.Parse("{\"TransitionMs\":-1}"),"invalid speed");
        Reject(()=>ThemeBook.Parse("{\"Selected\":\"missing\"}"),"unknown choice");
        Reject(()=>ThemeBook.Import("{\"Name\":\"Demo\",\"Background\":\"#000000\",\"Accent\":\"#FF7700\",\"Uri\":\"file\"}"),"unknown fields");
        Reject(()=>ThemeBook.Import("{}"),"missing data");
        Reject(()=>ThemeBook.Import("<Window/>"),"markup");
        Reject(()=>ThemeBook.Export(custom with{Name="  "}),"empty title");
        foreach(var bad in new[]{"#abcd","7fFF7g","FFFFFFFF","16777215","11 223","123456\0","https://example.com",null})
            Reject(()=>ThemeBook.Export(custom with{Accent=bad}),"bad RGB");
        Say($"PASS | 15 themes, {count:N0} contrast checks, picker, OLED, preferences, custom edits, import and export.");
    }
}
