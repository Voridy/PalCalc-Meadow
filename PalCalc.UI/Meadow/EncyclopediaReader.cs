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

    bool StockKnown10=>storeData?.Bins.Count>0&&scanning==null;
    long? Amount10(string id)=>StockKnown10?available.GetValueOrDefault(id):null;
    string Count10(string id)=>Amount10(id) is long n?$"{n:N0} in scanned storage":"Storage unknown";
    IEnumerable<FieldCard> Resolve10(string title){
        Index10();
        var key=ArticleStore.Key(title.Split('#')[0]);
        return names10[key].OrderBy(c=>c.Section switch{"Pals"=>0,"Items"=>1,"Skills"=>2,"Wiki"=>3,_=>4})
            .ThenBy(c=>Array.IndexOf(new[]{"common","uncommon","rare","epic","legendary"},c.Rarity.ToLowerInvariant()));
    }
    void Follow10(string link,FieldCard item){
        if(item!=null)Read10(item);else Go(Wiki,link.Replace('_',' '));
    }
    string Hint10(FieldCard c){
        if(c.Section=="Pals")return c.Group+"   ·   "+(live==null?"Open a save to check your Pals":$"{roster.Count(r=>Species(r.Pal)==c.Id)} owned");
        if(c.Section!="Items")return Kind10(c);
        var list=new List<string>();
        if(atlas.Methods.ContainsKey(c.Id))list.Add("Craft");
        if(atlas.Drops[c.Name].Any())list.Add("Pal drops");
        if(FieldData.Nodes.ContainsKey(c.Id)||RunCatalog.Source(c.Id)!=null)list.Add("Farm");
        if(c.Chests.Length>0)list.Add("Chests");
        if(Book8.Trades.Any(t=>t.Name==c.Name&&!t.Pal))list.Add("Trade");
        return Count10(c.Id)+(list.Count>0?"\n"+string.Join("   ·   ",list):"");
    }
    void Preview10(FrameworkContentElement owner,FieldCard item){
        if(!Reader.Preview)return;
        owner.ToolTip=ArticleLabel(item);
        owner.ToolTipOpening+=(s,e)=>owner.ToolTip=PreviewBody10(item);
    }
    void Preview10(FrameworkElement owner,FieldCard item){
        if(!Reader.Preview)return;
        owner.ToolTip=ArticleLabel(item);
        owner.ToolTipOpening+=(s,e)=>owner.ToolTip=PreviewBody10(item);
    }
    ToolTip PreviewBody10(FieldCard item){
        var line=new DockPanel();
        line.Place(Thumb10(item,44).Sp(0,0,12),Dock.Left);
        line.Add(Col(T(item.Name,16,Ink,true,true),T(Kind10(item),13,Shade10(item),true,true)));
        var pane=Col(line);
        if(item.Note.Length>0)pane.Add(Note(Cut10(item.Note.Replace('\n',' '),184),Ink).Sp(0,7));
        if(item.Section is "Items" or "Pals")pane.Add(Note(Hint10(item),Dim).Sp(0,7));
        return new ToolTip{Content=pane,Background=B(Side),BorderBrush=B(Line),Padding=new Thickness(13),MaxWidth=345};
    }
    Button Tag10(FieldCard c,string title=null){
        string s=title??ArticleLabel(c);
        var b=Btn(T(Cut10(s,44),13,Shade10(c),true),()=>Read10(c),Card,Line,10,32).Sp(0,0,6,6);
        Preview10(b,c);return b;
    }
    // Longest whole names first. Never replace a substring in a longer word,
    // or run another automatic linking pass over a wiki editor’s explicit link.
    static bool Word10(char c)=>char.IsLetterOrDigit(c)||c=='_';
    IEnumerable<Span10> Links10(string s,string own){
        foreach(var part in WikiText.Inlines(s)){
            if(part.Link!=""||!Reader.LinkWords){yield return part;continue;}
            string t=part.Label;int start=0;
            for(int j=0;j+2<t.Length;j++){
                if(!Word10(t[j])||j>0&&Word10(t[j-1]))continue;
                string name=null;
                foreach(string a in prefixes10[t.Substring(j,3)]){
                    if(a.Length+j>t.Length||j+a.Length<t.Length&&Word10(t[j+a.Length])||a.Equals(own,StringComparison.OrdinalIgnoreCase))continue;
                    if(t.AsSpan(j,a.Length).Equals(a,StringComparison.OrdinalIgnoreCase)){
                        if(a.Length<=4&&char.IsLower(t[j])&&a!="Ore")continue;
                        name=a;break;
                    }
                }
                if(name==null)continue;
                if(j>start)yield return new(t[start..j]);
                yield return new(t.Substring(j,name.Length),name);j+=name.Length-1;start=j+1;
            }
            if(start<t.Length)yield return new(t[start..]);
        }
    }
    TextBlock Rich10(string text,FieldCard owner,string color=Ink,int size=0,Action<string> jump=null){
        Index10();
        var b=T("",size==0?Reader.Size:size,color,false,true);
        b.LineHeight=(size==0?Reader.Size:size)*1.52;
        int count=0;
        foreach(var part in Links10(text,owner?.Name)){
            if(string.IsNullOrEmpty(part.Label))continue;
            if(part.Link==""||++count>90){b.Inlines.Add(new Run(part.Label));continue;}
            var found=Resolve10(part.Link).ToArray();
            var item=found.FirstOrDefault();
            var h=new Hyperlink(new Run(part.Label)){Foreground=B(item==null?Blue:Shade10(item)),Cursor=Cursors.Hand};
            h.Click+=(s,e)=>{
                e.Handled=true;
                if(part.Link.StartsWith('#')&&jump!=null)jump(part.Link[1..].Replace('_',' '));
                else Follow10(part.Link,item);
            };
            if(item!=null){
                Preview10(h,item);
                var menu=new ContextMenu();
                foreach(var variant in found.Take(30))Menu99(menu,Cut10(ArticleLabel(variant)+"  ·  "+variant.Group,72),()=>Read10(variant));
                Menu99(menu,"Compare with this article",()=>CompareArticles10(CardKey(owner),CardKey(item)));
                h.ContextMenu=menu;
            }else h.ToolTip=part.Link.StartsWith('#')?"Jump to section":"Search the offline library for "+part.Link;
            b.Inlines.Add(h);
        }
        return b;
    }
    FrameworkElement Table10(string[] titles,List<string[]> rows,Func<string[],int,FrameworkElement> renderer){
        var frame=Col();var cells=Col();
        var horizontal=frame.Add(Scroll(cells));horizontal.VerticalScrollBarVisibility=ScrollBarVisibility.Disabled;
        horizontal.HorizontalScrollBarVisibility=ScrollBarVisibility.Auto;
        var pager=frame.Add(Buttons().Sp(0,5));
        int page=0,by=-1;bool reverse=false;
        void Render(){
            cells.Children.Clear();pager.Children.Clear();
            const int size=14;
            var active=by<0?rows:WikiText.Sort(rows,by,reverse).ToList();
            Grid RowGrid(){
                var line=new Grid();
                for(int j=0;j<titles.Length;j++)line.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(j==0?213:157)});
                cells.Add(line);return line;
            }
            var head=RowGrid();
            for(int i=0;i<titles.Length;i++){
                int j=i;
                string name=string.IsNullOrWhiteSpace(titles[i])?"Column "+(i+1):WikiText.Plain(titles[i]);
                var btn=Btn(T(Cut10(name,22)+(i==by?reverse?"   ↓":"   ↑":""),13,i==by?Mint:Ink,true),()=>{
                    reverse=by==j&&!reverse;by=j;page=0;Render();
                },Card,Line,7,35).Tip("Sort by "+name);
                btn.HorizontalContentAlignment=HorizontalAlignment.Left;Grid.SetColumn(head.Add(btn),i);
            }
            int k=0;
            foreach(var row in active.Skip(page*size).Take(size)){
                var g=RowGrid();g.Background=B(k++%2==0?Side:Card);
                for(int j=0;j<Math.Min(titles.Length,row.Length);j++){
                    var cell=renderer(row,j);cell.Margin=new Thickness(9,6,8,7);Grid.SetColumn(g.Add(cell),j);
                }
            }
            if(active.Count>size){
                var back=pager.Add(Small("Previous",()=>{page--;Render();}));back.IsEnabled=page>0;
                var next=pager.Add(Small("Next",()=>{page++;Render();}));next.IsEnabled=(page+1)*size<active.Count;
                pager.Add(T($"Page {page+1} of {(active.Count+size-1)/size}    ·    {active.Count:N0} rows",12,Dim));
            }
        }
        Render();return frame;
    }
    FrameworkElement WikiTable10(List<string[]> source,FieldCard card,bool header){
        int n=Math.Max(1,Math.Min(24,source.Max(row=>row.Length)));
        string[] titles=Enumerable.Range(0,n).Select(i=>header?source[0].ElementAtOrDefault(i)??"":(i==0?"Entry":"Value "+i)).ToArray();
        var data=source.Skip(header?1:0).Select(row=>row.Length<=n?row:row.Take(n-1).Append(string.Join(" · ",row.Skip(n-1))).ToArray()).ToList();
        return Table10(titles,data,(row,i)=>Rich10(row[i],card,Ink,Math.Max(12,Reader.Size-1)));
    }
    void RenderWiki10(StackPanel pane,FieldCard card){
        var meta=Col(Note("Palworld Wiki contributors   ·   CC BY-SA 4.0   ·   Formatting adapted",Dim));
        string rev=card.RevisionId>0?$"Revision {card.RevisionId}":"Revision unknown";
        if(DateTime.TryParse(card.Imported,out var at))rev+=$"    ·    Saved {at.ToLocalTime():g}";
        meta.Add(Note(rev,Blue));
        if(card.GameAtImport!="")meta.Add(Note("Imported with catalog "+card.GameAtImport+". The wiki may describe a different game update."));
        meta.Add(Buttons(Small("Update article",()=>UpdateOne10("",card.Name)),Small("History",()=>Revisions10(card))));
        pane.Add(meta);
        if(card.Original==""){
            pane.Add(Note("This copy has plain text only. Update it to recover headings, links and tables.",Gold));
            pane.Add(Rich10(card.Note,card));return;
        }
        List<Passage> blocks;
        try{blocks=WikiText.Parse(card.Original);}
        catch(RegexMatchTimeoutException){pane.Add(Note(card.Note,Ink,Reader.Size));return;}
        var intro=new List<Passage>();var parts=new List<(string Title,List<Passage> List)>();
        var current=intro;
        foreach(var value in blocks){
            if(value.Kind=="heading"&&value.Text.Length>0){
                current=new();parts.Add((value.Text,current));
            }else current.Add(value);
        }
        var chapters=new List<(string Name,Expander Pane)>();
        void Jump(string title){
            var chapter=chapters.FirstOrDefault(t=>t.Name.Equals(title,StringComparison.OrdinalIgnoreCase)).Pane;
            if(chapter==null)return;
            chapter.IsExpanded=true;Later(()=>chapter.BringIntoView(new Rect(0,0,1,1)));
        }
        void Fill(StackPanel dest,List<Passage> lines){
            int start=0;
            void More(){
                int end=Math.Min(start+60,lines.Count);
                while(start<end){
                    var p=lines[start++];
                    if(p.Kind=="table"){
                        if(p.Text!="")dest.Add(Heading(p.Text));
                        dest.Add(WikiTable10(p.Rows,card,p.Depth==1));continue;
                    }
                    if(p.Kind=="label"){dest.Add(Heading(p.Text));continue;}
                    var label=Rich10(p.Text,card,Ink,0,Jump);dest.Add(label.Sp(p.Kind=="list"?10:0,1,0,p.Kind=="list"?3:9));
                }
                if(start<lines.Count){
                    Button b=null;b=Small("Continue section",()=>{dest.Children.Remove(b);More();});dest.Add(b);
                }
            }
            More();
        }
        if(parts.Count>0){
            var toc=Buttons();
            foreach(var part in parts)toc.Add(Small(Cut10(part.Title,36),()=>Jump(part.Title)).Tip(part.Title));
            pane.Add(ExpandArea($"Contents    ·    {parts.Count} sections",toc,parts.Count<=8));
        }
        Fill(pane,intro);
        for(int i=0;i<parts.Count;i++){
            var part=parts[i];var content=Col();var exp=ExpandArea(part.Title,content,Reader.Expand&&i<5);
            chapters.Add((part.Title,exp));
            exp.Expanded+=(s,e)=>{if(content.Children.Count==0)Fill(content,part.List);};
            if(exp.IsExpanded)Fill(content,part.List);
            pane.Add(exp);
        }
        pane.Add(ExpandArea("Original wiki markup",T(card.Original,13,Dim,false,true)));
    }
}
