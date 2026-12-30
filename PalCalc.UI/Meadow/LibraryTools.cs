using S10=Meadow.Signals10;
using System.IO;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Documents;
using System.Windows.Media.Imaging;
using System.Windows.Controls.Primitives;
using System.Text.RegularExpressions;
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

    void ReaderSetup10(){
        var win=Popup99("Reading settings",515,690);
        var body=Col();
        void Apply(){
            Reader.Save();Appearance.Recolor();browserRevision++;
            Repaint();
        }
        body.Add(Heading("Text and links"));
        body.Add(Form("Text size",Pick(Enumerable.Range(12,13).Select(n=>n+" px"),Reader.Size-12,i=>{Reader.Size=i+12;Apply();})));
        body.Add(Tick("Highlight names in articles",Reader.LinkWords,b=>{Reader.LinkWords=b;Apply();}));
        body.Add(Tick("Preview entries on hover",Reader.Preview,b=>{Reader.Preview=b;Apply();}));
        body.Add(Tick("Open the first few wiki sections",Reader.Expand,b=>{Reader.Expand=b;Apply();}));
        body.Add(Heading("Colors"));
        body.Add(Tick("Color-code the encyclopedia",Reader.Enabled,b=>{Reader.Enabled=b;Apply();}));
        body.Add(Form("Palette",Pick(S10.Names,Reader.Palette,n=>{Reader.Palette=n;Apply();})));
        var samples=Buttons();
        foreach(string tag in new[]{"Common","Uncommon","Rare","Epic","Legendary"})samples.Add(T(tag,13,S10.Rarity(tag),true).Sp(0,0,11,6));
        body.Add(samples);
        var stock=Buttons();
        foreach(var n in new long?[]{6,3,1,0,null}){
            var mark=S10.Supply(n,6);stock.Add(T(mark.Text,13,mark.Color,true).Sp(0,1,12,6));
        }
        body.Add(stock);
        body.Add(Note("Stock compares scanned quantities with a single recipe batch. Low means less than half the required amount. Unknown means Meadow couldn’t verify storage."));
        body.Add(Heading("Offline artwork"));
        var sizes=new[]{0,32,64,96,128,256,512};
        body.Add(Form("Image cache",Pick(sizes.Select(x=>x==0?"Off":x+" MB"),Math.Max(0,Array.IndexOf(sizes,Reader.CacheMb)),i=>{
            Reader.CacheMb=sizes[i];Apply();
        })));
        body.Add(Note("Only pictures you choose are cached. Lowering the limit stops new pictures until there’s room. Clearing pictures leaves your notes and wiki text intact."));
        body.Add(Small("Clear cached pictures",()=>{
            if(!Confirm99("Remove the cached copies of pictures you added? Your original image files will stay where they are."))return;
            try{ArtCache10.Clear();Apply();}catch(Exception e){Notice99(e.Message);}
        }));
        var p=new DockPanel();p.Place(Small("Done",win.Close,true),Dock.Bottom);p.Add(Scroll(body));win.Content=p.Sp(20,12,16,12);win.ShowDialog();
    }
    void Collections10(FieldCard entry){
        var win=Popup99("Collections",484,542);var pane=Col();
        string key=entry==null?"":CardKey(entry);
        var edit=Edit("",48,"Collection name");var msg=Note("",Gold);
        var list=Col();
        void Draw(){
            list.Children.Clear();
            foreach(var pair in Shelf.Collections.OrderBy(p=>p.Key)){
                var members=pair.Value;var label=pair.Key+"   ·   "+members.Count;
                var row=new DockPanel();list.Add(row.Sp(0,0,0,6));
                row.Place(Small("Delete",()=>{
                    if(!Confirm99("Delete “"+pair.Key+"”? Its articles and your notes will stay in the encyclopedia."))return;
                    Shelf.Collections.Remove(pair.Key);SaveJournal();Draw();
                }),Dock.Right);
                if(entry!=null)row.Add(Tick(label,members.Contains(key),yes=>{
                    members.Remove(key);if(yes)members.Add(key);SaveJournal();Draw();
                }));
                else row.Add(T(label,14,Ink,true,true));
            }
        }
        void AddList(){
            string name=edit.Text.Trim();
            if(name==""||Shelf.Collections.Keys.Any(x=>string.Equals(x,name,StringComparison.OrdinalIgnoreCase))){
                msg.Text="Choose a new collection name.";return;
            }
            Shelf.Collections.Add(name,entry==null?[]:[key]);SaveJournal();edit.Clear();msg.Text="";Draw();
        }
        var dock=new DockPanel();
        dock.Place(Small("Done",win.Close,true),Dock.Bottom);
        dock.Place(Col(Heading(entry==null?"My collections":"Save "+entry.Name+" in…"),Form("New collection",edit),
            Small(entry==null?"Create collection":"Create and add article",AddList),msg),Dock.Top);
        dock.Add(Scroll(list));Draw();win.Content=dock.Sp(18,10,18,12);
        edit.KeyDown+=(s,e)=>{if(e.Key==Key.Enter)AddList();};
        win.ShowDialog();redraw10?.Invoke();
    }
    void Note10(FieldCard item){
        var w=Popup99("My notes",560,430);string key=CardKey(item);
        var panel=new DockPanel();
        var edit=new TextBox{Text=Shelf.Notes.GetValueOrDefault(key)??"",AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,MaxLength=6000,
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Foreground=B(Ink),Background=B(Card),BorderBrush=B(Line),Padding=new Thickness(12),FontSize=Reader.Size};
        panel.Place(Col(Heading(ArticleLabel(item)),Note("Saved for this player selection. Clear the text and save to remove the note.")).Sp(0,0,0,10),Dock.Top);
        panel.Place(Buttons(Small("Save note",()=>{
            Shelf.Notes.TryGetValue(key,out var prior);
            string text=edit.Text.Trim();if(text=="")Shelf.Notes.Remove(key);else Shelf.Notes[key]=text;
            if(SaveJournal()){w.Close();browserRevision++;Repaint();}
            else if(prior!=null)Shelf.Notes[key]=prior;else Shelf.Notes.Remove(key);
        },true),Small("Cancel",w.Close)).Sp(0,10),Dock.Bottom);
        panel.Add(edit);w.Content=panel.Sp(17,8,17,12);w.Loaded+=(s,e)=>edit.Focus();w.ShowDialog();
    }
    void Revisions10(FieldCard item){
        var w=Popup99("Article history",670,590);var body=Col(Heading(item.Name));
        body.Add(Note("Up to five previous copies are kept locally, within a shared 48 MB history limit."));
        try{
            var old=ArticleStore.History(item.Name);
            foreach(var v in new[]{item}.Concat(old)){
                string when=DateTime.TryParse(v.Imported,out var d)?d.ToLocalTime().ToString("g"):"Imported earlier";
                string title=(item==v?"Current   ·   ":"")+when+(v.RevisionId>0?"   ·   #"+v.RevisionId:"");
                var content=Col(Note("Palworld Wiki contributors    ·    CC BY-SA 4.0    ·    Simplified text",Blue),
                    v.GameAtImport==""?null:Note("Catalog at import    ·    "+v.GameAtImport),
                    WikiLink.Revision(v) is {} link?WikiButton(link,"View saved revision"):null,
                    T(v.Note,Reader.Size,Ink,false,true));
                body.Add(ExpandArea(title,content,false));
            }
        }catch(Exception e)when(ArticleStore.Unavailable(e)){body.Add(Note(e.Message,Gold));}
        w.Content=Scroll(body.Sp(17,12,17,20));w.ShowDialog();
    }
    void CompareArticles10(string key,string second=""){
        Index10();var win=Popup99("Compare articles",1140,795);
        var initial=new[]{key,second}.Concat(Shelf.Tabs).Concat(Shelf.Recent).Concat(prefsBook.Saved).Concat(reference10.Select(CardKey))
            .Where(k=>k!=null&&cards10.ContainsKey(k)).Distinct().Take(2).Select(k=>cards10[k]).ToArray();
        var root=new Grid();var items=reference10.OrderBy(c=>c.Name).ThenBy(c=>c.Rarity).ToArray();
        var chosen=initial.ToArray();
        var scrolls=new ScrollViewer[2];var panes=new StackPanel[2];
        string LabelFor(FieldCard c)=>ArticleLabel(c)+"   ·   "+c.Group;
        void Render(){
            for(int n=0;n<2;n++){
                var c=chosen[n];var other=chosen[1-n];var p=panes[n];p.Children.Clear();
                var heading=new DockPanel();heading.Place(Thumb10(c,55).Sp(0,0,13),Dock.Left);
                heading.Add(Col(T(c.Name,20,Ink,true,true),Note(Kind10(c),Shade10(c))));
                p.Add(heading);p.Add(Note(Hint10(c),Dim).Sp(0,6,0,9));
                p.Add(Small("Open full entry",()=>{win.Close();Read10(c);},true));
                if(c.Partner!="")p.Add(Heading(c.Partner));
                var facts=c.Facts.Concat(c.Jobs.Select(j=>new KeyValuePair<string,string>(j.Key,j.Value.ToString()))).GroupBy(x=>x.Key).ToDictionary(g=>g.Key,g=>g.First().Value);
                var otherFacts=other.Facts.Concat(other.Jobs.Select(j=>new KeyValuePair<string,string>(j.Key,j.Value.ToString()))).GroupBy(x=>x.Key).ToDictionary(g=>g.Key,g=>g.First().Value);
                foreach(string name in facts.Keys.Union(otherFacts.Keys).Order()){
                    var a=facts.GetValueOrDefault(name)??"—";var b=otherFacts.GetValueOrDefault(name);
                    string color=Ink;
                    if(WikiText.SortValue(a) is double x&&WikiText.SortValue(b) is double y&&x!=y){
                        double Δ=x-y;a+="   ("+Δ.ToString("+#,##0.##;-#,##0.##")+")";
                        color=(name is "Weight" or "Cooldown"?Δ<0:Δ>0)?S10.Green:S10.Red;
                    }
                    var row=new DockPanel();row.Place(T(a,14,color,true,true).Sp(8,0,4),Dock.Right);row.Add(Note(name));p.Add(row.Sp(4,3,4,5));
                }
                if(c.Note!="")p.Add(T(c.Note,Reader.Size,Ink,false,true).Sp(0,10,0,12));
                if(c.Drops.Length!=0)p.Add(Note("Reported drops    ·    "+string.Join(", ",c.Drops),Blue));
                if(c.Section=="Items"&&atlas.Methods.TryGetValue(c.Id,out var mm))
                    foreach(var m in mm)p.Add(Note("Batch of "+m.Qty+"   ·   "+string.Join(", ",m.Cost.Select(x=>x.Value+" × "+atlas.Title(x.Key)))));
                if(c.Section=="Wiki")p.Add(Note("Palworld Wiki contributors   ·   CC BY-SA 4.0   ·   Simplified excerpt",Dim));
            }
        }
        foreach(int i in new[]{0,1}){
            root.ColumnDefinitions.Add(new ColumnDefinition());
            var pane=new DockPanel().Sp(10,12,10,12);
            var list=items;bool syncing=false;
            var picker=Pick(list.Select(LabelFor),Array.IndexOf(list,chosen[i]),j=>{if(!syncing){chosen[i]=list[j];Render();scrolls[i].ScrollToTop();}});
            Field("Filter by name, group or rarity",q=>{
                syncing=true;
                try{
                    list=items.Where(c=>Fold(LabelFor(c)).Contains(Fold(q))).ToArray();
                    picker.ItemsSource=list.Select(LabelFor).ToArray();picker.SelectedIndex=Array.IndexOf(list,chosen[i]);
                    picker.IsDropDownOpen=list.Length>0;
                }finally{syncing=false;}
            },out var frame);
            pane.Place(Col(frame.Sp(0,0,0,6),picker).Sp(0,0,0,10),Dock.Top);
            panes[i]=Col();scrolls[i]=pane.Add(Scroll(panes[i].Sp(10,11,12,14)));Grid.SetColumn(root.Add(pane),i);
        }
        Render();win.Content=root;win.ShowDialog();
    }
}
