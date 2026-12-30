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

    static ReaderPrefs Reader=>Appearance.ReaderOptions;
    Shelf10 Shelf=>journal.Library;
    FieldCard[] reference10;
    Dictionary<string,FieldCard> cards10;
    ILookup<string,FieldCard> names10;
    ILookup<string,string> prefixes10;
    int articleCount10=-1;
    FieldData indexedAtlas;
    Action<FieldCard> read10;
    Action redraw10;
    void ResetIndex10(){indexedAtlas=null;reference10=null;browserRevision++;}
    void Index10(){
        if(indexedAtlas==atlas&&articles.Count==articleCount10&&reference10!=null)return;
        reference10=atlas.Pals.Concat(atlas.Items).Concat(atlas.Skills).Concat(atlas.Reading).Concat(atlas.Chapters).Concat(articles)
            .DistinctBy(CardKey).ToArray();
        cards10=reference10.ToDictionary(CardKey);
        names10=reference10.ToLookup(c=>ArticleStore.Key(c.Name));
        prefixes10=reference10.Where(c=>c.Section is "Pals" or "Items" or "Skills" or "Wiki")
            .Select(c=>c.Name).Where(s=>s.Length>=3&&s.Length<90).Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(s=>s.Length).ToLookup(s=>s[..3],StringComparer.OrdinalIgnoreCase);
        indexedAtlas=atlas;articleCount10=articles.Count;
    }
    void Read10(FieldCard card){
        if(card==null)return;
        if(activeTab!=Wiki)SelectPage(Wiki,false);else RecordVisit();
        read10?.Invoke(card);
    }
    string ArticleLabel(FieldCard c)=>c.Name+(c.Section=="Items"&&c.Rarity!=""?"  ·  "+c.Rarity:"");
    static string Kind10(FieldCard c)=>c.Section switch{
        "Pals"=>c.Group+"   ·   #"+c.Number,"Wiki"=>"Imported article",_=>c.Group+(c.Rarity==""?"":"   ·   "+c.Rarity)};
    static string Shade10(FieldCard card){
        if(card.Rarity!="")return S10.Rarity(card.Rarity);
        if(card.Section=="Pals")return S10.Element(card.Group.Split(' ')[0]);
        if(card.Group=="Farming run")return S10.Stage(card.Facts["Stage"]);
        if(card.Group=="Passive skill")return card.Note.Contains("Rank  -")?S10.Red:S10.Green;
        if(card.Group=="Active skill")return S10.Element(Regex.Match(card.Note,@"Element\s+(\w+)").Groups[1].Value);
        return Ink;
    }
    static string Cut10(string text,int max=34){
        if(text.Length<=max)return text;
        int end=max-1;
        if(end>0&&char.IsHighSurrogate(text[end-1]))end--;
        return text[..end]+"…";
    }
    static string Icon10(FieldCard c)=>c.Group switch{
        "Weapon" or "Raid" or "Tower" or "Active skill"=>"\uE945","Vendor"=>"\uE7BF","Farming run"=>"\uE707",
        "Structure" or "Workshop"=>"\uE80F","Technology" or "Research"=>"\uE9D9","Blueprint"=>"\uE8A5",
        _=>c.Section=="Items"?"\uE7B8":"\uE82D"};
    FrameworkElement Thumb10(FieldCard c,int size){
        if(Portrait(c,size) is {} p)return p;
        if(CachedArt10(c,size) is {} a)return a;
        var glyph=I(Icon10(c),Math.Min(size*.55,32),Shade10(c)).At(HorizontalAlignment.Center);
        var frame=Box(glyph,Card,Math.Min(12,size/3));frame.Width=frame.Height=size;
        return frame;
    }
    FrameworkElement EncyclopediaPage(){
        Index10();
        var left=new DockPanel{Background=B(Side)};
        var top=left.Place(Col(),Dock.Top);
        var footer=left.Place(new DockPanel().Sp(12,4,12,10),Dock.Bottom);
        var results=Col();var sideScroll=left.Add(Scroll(results.Sp(12,2,12,0)));
        var body=Col();var right=new DockPanel();
        var bar=right.Place(Col().Sp(16,10,14,0),Dock.Top);
        var scroll=right.Add(Scroll(body.Sp(20,12,22,22)));
        var header=top.Add(new DockPanel().Sp(13,13,12,9));
        var wikiSite=header.Place(new Border(),Dock.Right);
        header.Add(T("Library",19,Ink,true));
        int topic=-1,page=0;string collection="",chosen="",profile=deskFile;
        const int all=-1,pins=-2,recent=-3,sets=-4,notes=-5,imported=-6,home=-7;
        bool editing=false;
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(125)};
        var search=searches[Wiki]=Field("Search the encyclopedia",text=>{
            if(editing)return;
            page=0;chosen="";if(topic==home)topic=all;
            timer.Stop();timer.Start();
        },out var frame);
        top.Add(frame.Sp(12,0,12,7));
        void SetText(string s){editing=true;search.Text=s??"";editing=false;timer.Stop();}
        void Topic(int id,string label=""){
            RecordVisit();topic=id;collection=label;SetText("");chosen="";page=0;Draw(true);
        }
        var line=T("",12,Dim,true,true);
        var category=MenuButton("\uE700","Browse categories",b=>OpenMenu(b,m=>{
            Menu99(m,"All entries",()=>Topic(all));
            for(int n=0;n<Topics10.All.Length;n++){int i=n;Menu99(m,Topics10.All[i].Name,()=>Topic(i),i==topic);}
            Menu99(m,"Imported wiki",()=>Topic(imported));Menu99(m,"Personal notes",()=>Topic(notes));
        }));
        var more=Small("Lists",()=>{});
        more.Click+=(s,e)=>OpenMenu(more,m=>{
            Menu99(m,"My notes",()=>Topic(notes));
            Menu99(m,"Manage collections",()=>Collections10(null));
            foreach(string name in Shelf.Collections.Keys.Order())Menu99(m,name,()=>Topic(sets,name));
        });
        top.Add(Buttons(category.Sp(0,0,5),Small("Home",()=>Topic(home)),Small("Pinned",()=>Topic(pins)),
            Small("Recent",()=>Topic(recent)),more).Sp(12,1,8,5));
        top.Add(line.Sp(14,2,12,9));
        void Show(FieldCard c,bool typeName=false){
            if(c==null)return;
            if(typeName){topic=all;SetText(c.Name);page=0;}
            timer.Stop();chosen=CardKey(c);
            if(!replaying){
                PlayerJournal.Touch(Shelf.Tabs,chosen,8);PlayerJournal.Touch(Shelf.Recent,chosen,80);
                RememberHit(c,search.Text);
            }
            Draw(true);
        }
        read10=c=>Show(c,true);
        openCard[Wiki]=read10;
        setSearch[Wiki]=s=>{topic=string.IsNullOrWhiteSpace(s)?home:all;page=0;chosen="";SetText(s);Draw(true);};
        readPlace[Wiki]=()=>new(search.Text,topic,false,topic==pins,page,chosen);
        void Restore(ReadingPlace place,string list){
            topic=place.Category;page=place.Page;chosen=place.Card??"";collection=list;
            if(topic==sets&&!Shelf.Collections.ContainsKey(collection))topic=all;
            SetText(place.Query);Draw(true);
        }
        restorePlace[Wiki]=p=>Restore(p,"");
        capturePage[Wiki]=()=>{var state=readPlace[Wiki]();string list=collection;return ()=>Restore(state,list);};
        void ListTabs(){
            bar.Children.Clear();
            var tools=bar.Add(new DockPanel());
            tools.Place(MenuButton("\uE713","Reading, color and image settings",_=>ReaderSetup10()).Sp(4,0,0),Dock.Right);
            tools.Place(Small("Compare",()=>CompareArticles10(chosen)),Dock.Right);
            tools.Place(Small("Import",()=>SelectPage(DataTab)),Dock.Right);
            var tabs=Row();
            foreach(string k in Shelf.Tabs.ToArray()){
                if(!cards10.TryGetValue(k,out var item))continue;
                var btn=Small(Cut10(ArticleLabel(item),21),()=>{RecordVisit();Show(item,true);},k==chosen).Tip(ArticleLabel(item));
                var x=Small("×",()=>{
                    Shelf.Tabs.Remove(k);SaveJournal();
                    if(chosen==k){
                        if(Shelf.Tabs.FirstOrDefault(cards10.ContainsKey) is {} next)Show(cards10[next],true);
                        else Topic(home);
                    }else ListTabs();
                }).Tip("Close "+item.Name);
                tabs.Add(btn.Sp(0,0,1));tabs.Add(x);
            }
            if(tabs.Children.Count==0)tabs.Add(T("Encyclopedia",20,Ink,true));
            var rack=tools.Add(Scroll(tabs));rack.HorizontalScrollBarVisibility=ScrollBarVisibility.Hidden; rack.VerticalScrollBarVisibility=ScrollBarVisibility.Disabled;
            rack.PreviewMouseWheel+=(s,e)=>{rack.ScrollToHorizontalOffset(rack.HorizontalOffset-e.Delta);e.Handled=true;};
            if(Shelf.Tabs.Count>1){
                var list=MenuButton("\uE70D","All open articles",b=>OpenMenu(b,m=>{
                    foreach(string k in Shelf.Tabs.ToArray())if(cards10.TryGetValue(k,out var item))
                        Menu99(m,ArticleLabel(item),()=>{RecordVisit();Show(item,true);},chosen==k);
                }));
                DockPanel.SetDock(list,Dock.Right);tools.Children.Insert(0,list);
            }
        }
        void Landing(){
            body.Add(T("What are you looking for?",25,Ink,true,true));
            body.Add(Note($"Palworld {atlas.Info.Game}    ·    {reference10.Length:N0} entries    ·    {articles.Count:N0} imported wiki pages").Sp(0,3,0,14));
            var grid=body.Add(new UniformGrid{Columns=2});
            foreach(int n in Enumerable.Range(0,Topics10.All.Length)){
                var info=Topics10.All[n];
                var line=new DockPanel();line.Place(I(info.Icon,19,Mint).Sp(1,0,11),Dock.Left);
                line.Add(Col(T(info.Name,16,Ink,true),T(info.Hint,12,Dim,false,true).Sp(0,3)));
                var tile=Btn(line,()=>Topic(n),Side,Line,13,84).Sp(0,0,9,9);
                tile.HorizontalContentAlignment=HorizontalAlignment.Stretch;grid.Add(tile);
            }
            var jump=Buttons(Small("Palpedia",()=>SelectPage(Dex)),Small("Item finder",()=>SelectPage(Items)),
                Small($"Wiki articles   {articles.Count:N0}",()=>Topic(imported)),Small("Reading settings",ReaderSetup10));
            body.Add(jump.Sp(0,5,0,8));
            foreach(var pair in new[]{("Continue reading",Shelf.Recent),("Pinned",prefsBook.Saved)}){
                var links=Buttons();
                foreach(string k in pair.Item2.Where(cards10.ContainsKey).Take(6))links.Add(Tag10(cards10[k]));
                if(links.Children.Count>0){body.Add(Heading(pair.Item1));body.Add(links);}
            }
            if(articles.Count==0)body.Add(Note("The bundled field guide works offline. Add wiki articles in Data Center to read those pages here too."));
        }
        void Draw(bool reset){
            timer.Stop();Index10();
            if(profile!=deskFile){profile=deskFile;topic=home;chosen=collection="";page=0;SetText("");}
            string raw=search.Text.Trim(),q=Fold(raw);
            wikiSite.Child=WikiButton(WikiLink.Search(raw),raw==""?"Wiki home":"Search wiki");
            var items=topic switch{
                pins=>reference10.Where(c=>prefsBook.Saved.Contains(CardKey(c))),
                recent=>Shelf.Recent.Where(cards10.ContainsKey).Select(k=>cards10[k]),
                sets=>reference10.Where(c=>Shelf.Collections.GetValueOrDefault(collection)?.Contains(CardKey(c))==true),
                notes=>reference10.Where(c=>Shelf.Notes.ContainsKey(CardKey(c))),
                imported=>articles.AsEnumerable(),
                home=>reference10.Where(c=>c.Section=="Guide"&&Topics10.In(9,c)),
                _=>reference10.Where(c=>Topics10.In(topic,c))
            };
            string label=topic switch{pins=>"Pinned",recent=>"Recent",sets=>collection,notes=>"Personal notes",imported=>"Wiki articles",home=>"Meadow guides",
                _=>topic>=0&&topic<Topics10.All.Length?Topics10.All[topic].Name:"All entries"};
            if(raw.Length!=0){
                HashSet<string> hits=[];
                try{hits=ArticleStore.Search(raw);}catch(Exception e)when(ArticleStore.Unavailable(e)){infoMessage=e.Message;}
                string alias=Search99.Alias(q);
                items=items.Where(c=>hits.Contains(ArticleStore.DocKey(c))||c.Search.Contains(q)||alias!=q&&c.Search.Contains(alias)||
                        Shelf.Notes.TryGetValue(CardKey(c),out var note)&&Fold(note).Contains(q))
                    .OrderBy(c=>MatchRank(c.FoldedName,q)).ThenBy(c=>c.Name).ThenBy(c=>c.Rarity);
            }else if(topic!=recent)items=items.OrderBy(c=>c.Name);
            var matches=items.ToArray();
            page=Math.Clamp(page,0,Math.Max(0,(matches.Length-1)/24));
            line.Text=$"{label}   ·   {matches.Length:N0}";
            results.Children.Clear();footer.Children.Clear();
            foreach(var hit in matches.Skip(page*24).Take(24)){
                bool on=CardKey(hit)==chosen;
                var d=new DockPanel();d.Place(Thumb10(hit,29).Sp(0,0,9),Dock.Left);
                d.Add(Col(T(hit.Name,14,on?Mint:Ink,true),T(Kind10(hit),12,Shade10(hit)).Sp(0,2)));
                var b=Btn(d,()=>{RecordVisit();Show(hit);},on?"Selected":Side,on?"SelectedEdge":Side,9,55).Sp(0,0,0,3);
                b.HorizontalContentAlignment=HorizontalAlignment.Stretch;Preview10(b,hit);
                if(hit.Section=="Pals")CompareMenu(b,hit);
                results.Add(b);
            }
            if(matches.Length>24){
                void Move(int step){RecordVisit();page+=step;chosen="";Draw(true);sideScroll.ScrollToTop();}
                footer.Place(Small("›",()=>Move(1)),Dock.Right).IsEnabled=(page+1)*24<matches.Length;
                footer.Place(Small("‹",()=>Move(-1)),Dock.Right).IsEnabled=page>0;
                footer.Add(T($"Page {page+1} of {(matches.Length+23)/24}",12,Dim));
            }
            ListTabs();body.Children.Clear();
            if(reset){scroll.ScrollToTop();if(chosen=="")sideScroll.ScrollToTop();}
            if(cards10.TryGetValue(chosen,out var card)){Describe(body,card);return;}
            if(topic==home){Landing();return;}
            if(matches.Length==0){
                string advice=topic==imported?"Import an XML export or update an article in Data Center.":topic==pins?"Pin any article to keep it here.":"Try a shorter search or look in every category.";
                body.Add(Banner("No entries here yet",advice));
                if(raw!="")body.Add(Small("Search all categories",()=>{topic=all;Draw(true);}));
                body.Add(Buttons(Small("Browse categories",()=>Topic(home)),Small("Data Center",()=>SelectPage(DataTab))));
                if(q.Length>=4)foreach(var suggestion in reference10.Where(c=>Search99.Distance(c.FoldedName,q)<=1).Take(4))body.Add(Tag10(suggestion));
                return;
            }
            body.Add(T(raw==""?label:"Results for “"+raw+"”",23,Ink,true,true));
            body.Add(Note($"{matches.Length:N0} entries    ·    Pick a result to read it or open two entries with Compare.").Sp(0,3,0,12));
            foreach(var found in matches.Skip(page*24).Take(8)){
                var preview=Col(T(ArticleLabel(found),16,Shade10(found),true),T(Cut10(found.Note.Replace('\n',' ').Trim() is {Length:>0} desc?desc:Kind10(found),115),13,Dim,false,true));
                var b=Btn(preview,()=>{RecordVisit();Show(found);},Side,Line,13,86).Sp(0,0,0,8);
                b.HorizontalContentAlignment=HorizontalAlignment.Stretch;body.Add(b);
            }
        }
        topic=home;
        timer.Tick+=(s,e)=>Draw(true);
        search.KeyDown+=(s,e)=>{
            if(e.Key!=Key.Enter)return;
            e.Handled=true;Draw(true);
            if(results.Children.Count>0&&results.Children[0] is Button b)b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        };
        redraw10=()=>Draw(false);
        paint[Wiki]=redraw10;
        return Split(326,left,right);
    }
}
