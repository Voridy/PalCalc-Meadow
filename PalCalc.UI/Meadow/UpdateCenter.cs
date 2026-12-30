using System;
using System.IO;
using System.Net.Http;
using System.Text.RegularExpressions;
using Microsoft.Win32;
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

    sealed class Feed {
        public string Address{get;set;}="";
        public bool Auto{get;set;}
        public DateTime LastCheck{get;set;}
        internal const string FileName="data/updates.json";
        public static Feed Read(){
            try{return JsonSerializer.Deserialize<Feed>(FieldData.SmallFile(FileName,16000))??new();}catch{return new();}
        }
        public void Store()=>DiskBudget.TrySave(FileName,JsonSerializer.Serialize(this));
    }
    readonly Feed updates=Feed.Read();
    static readonly HttpClient network=new(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false,AutomaticDecompression=System.Net.DecompressionMethods.GZip}){Timeout=TimeSpan.FromSeconds(45)};
    static readonly SemaphoreSlim updateGate=new(1);
    CancellationTokenSource pendingUpdate;
    TextBlock updateNotice,wikiCount;
    void Say(string s){infoMessage=s;if(updateNotice!=null)updateNotice.Text=s;}
    void CheckUpdatesIfDue(){
        if(updates.Auto&&(DateTime.UtcNow-updates.LastCheck).TotalDays>=1)FetchRelease();
    }
    async void ChangeData(Func<CancellationToken,Task<string>> work){
        if(!updateGate.Wait(0)){Say("Another update is running. Let it finish and try again.");return;}
        using var stop=new CancellationTokenSource();
        pendingUpdate=stop;Say("Checking data…");
        try{Say(await work(stop.Token));}
        catch(OperationCanceledException){Say("The update stopped. You can still use your existing data.");}
        catch(Exception e){Say("Update stopped. "+e.Message);}
        finally{pendingUpdate=null;updateGate.Release();}
    }
    static async Task<byte[]> Download(string url,string agent,int max,CancellationToken cancel){
        if(!Uri.TryCreate(url,UriKind.Absolute,out var uri)||uri.Scheme!="https"||uri.UserInfo.Length>0)throw new IOException("Paste a link that starts with https:// and points directly to the file.");
        // ResponseHeadersRead ends HttpClient's timer once the headers arrive.
        // Keep the same deadline while streaming the actual data as well.
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(cancel);
        deadline.CancelAfter(network.Timeout);cancel=deadline.Token;
        using var request=new HttpRequestMessage(HttpMethod.Get,uri);
        request.Headers.UserAgent.ParseAdd(agent);
        using var r=await network.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,cancel).ConfigureAwait(false);
        r.EnsureSuccessStatusCode();
        if(r.Content.Headers.ContentLength>max)throw new IOException("This download is too large. Try a smaller file.");
        await using var s=await r.Content.ReadAsStreamAsync(cancel).ConfigureAwait(false);
        using var buffer=new MemoryStream();
        byte[] piece=new byte[65536];int n;
        while((n=await s.ReadAsync(piece,cancel).ConfigureAwait(false))>0){
            if(buffer.Length+n>max)throw new InvalidDataException("Received too much data.");
            buffer.Write(piece,0,n);
        }
        return buffer.ToArray();
    }
    void FetchRelease()=>ChangeData(async cancel=>{
        updates.LastCheck=DateTime.UtcNow;updates.Store();
        if(string.IsNullOrWhiteSpace(updates.Address))return await SyncCatalog(cancel);
        var bytes=await Download(updates.Address.Trim(),"Meadow/10.2",FieldData.Max,cancel);
        updates.LastCheck=DateTime.UtcNow;updates.Store();
        return await Task.Run(()=>Install(bytes,cancel));
    });
    const string resumeFile="data/wiki-sync.json";
    sealed class Resume {
        public string Next{get;set;}="";
        public string Cursor{get;set;}="";
        public int Batches{get;set;}
    }
    async Task<string> SyncWiki(string contact,CancellationToken cancel){
        if(!Regex.IsMatch(contact,@"^[a-zA-Z0-9_.-]{1,64}$"))throw new ArgumentException("Enter your wiki.gg username so the wiki can identify your request.");
        var last=File.Exists(resumeFile)?JsonSerializer.Deserialize<Resume>(FieldData.SmallFile(resumeFile,1024)):new Resume();
        var progress=new Progress<string>(Say);
        var pages=await Task.Run(async ()=>{
            var pending=new List<FieldCard>();int changed=0;
            var next=last.Next;
            do{
                cancel.ThrowIfCancellationRequested();
                string url="https://palworld.wiki.gg/api.php?action=query&format=json&formatversion=2&generator=allpages&gapnamespace=0&gapfilterredir=nonredirects&gaplimit=20&prop=revisions&rvprop=ids%7Ccontent&rvslots=main&maxlag=5";
                if(next.Length>0&&last.Cursor.Length>0)url+="&continue="+Uri.EscapeDataString(last.Cursor);
                if(next.Length>0)url+="&gapcontinue="+Uri.EscapeDataString(next);
                var json=await Download(url,"Meadow/10.2 (User:"+contact+")",8000000,cancel);
                using var doc=JsonDocument.Parse(json);
                var r=doc.RootElement;
                if(r.TryGetProperty("error",out var err))throw new IOException(err.GetProperty("info").GetString());
                var batch=r.GetProperty("query").GetProperty("pages").EnumerateArray();
                int parsed=0;
                foreach(var p in batch){
                    if(!p.TryGetProperty("revisions",out var revisions)||revisions.GetArrayLength()==0)continue;
                    var revision=revisions[0];
                    string content=revision.GetProperty("slots").GetProperty("main").GetProperty("content").GetString();parsed++;
                    if(string.IsNullOrWhiteSpace(content)||content.Length>300000)continue;
                    pending.Add(WikiPages.FromSource(p.GetProperty("title").GetString(),content,revision.GetProperty("revid").ToString()));
                }
                if(parsed==0)throw new IOException("The wiki didn’t return article text. Try importing an XML export instead.");
                var continuation=r.TryGetProperty("continue",out var ct)&&ct.TryGetProperty("gapcontinue",out var n)?n.GetString():"";
                last.Cursor=ct.ValueKind==JsonValueKind.Object&&ct.TryGetProperty("continue",out var c)?c.GetString()??"":"";
                if(next.Length>0&&next==continuation)throw new IOException("The wiki didn’t send the next page of results. Try again later.");
                next=continuation;last.Batches++;
                if(next==""||last.Batches%10==0){
                    changed+=ArticleStore.Save(pending,atlas.Info.Game,cancel);pending.Clear();last.Next=next;
                    DiskBudget.Write(resumeFile,JsonSerializer.Serialize(last));
                }
                ((IProgress<string>)progress).Report($"Offline wiki   ·   {changed:N0} updated   ·   Progress saved every 10 batches");
                if(next!="")await Task.Delay(2000,cancel);
            }while(next!="");
            return ArticleStore.Load();
        },cancel);
        articles=pages;RefreshWiki();
        return $"Offline wiki updated   ·   {articles.Count:N0} articles";
    }
    void RefreshWiki(){
        browserRevision++;
        if(wikiCount!=null)wikiCount.Text=$"{articles.Count:N0} imported articles   •   {atlas.Guides.Length} guides   •   {atlas.HandbookPages.Length} reference pages";
        ResetIndex10();
        foreach(var i in new[]{Discover,Dex,Items,Wiki})if(activeTab==i&&paint.TryGetValue(i,out var draw))draw();
    }
    FrameworkElement UpdatePage(){
        var left=Col(T("Data Center",22,Ink,true),Note("Local edition   /   "+atlas.Info.Release,Mint),Note("Reference version   ·   Palworld "+atlas.Info.Game+"\nBreeding database   ·   PalCalc v29"));
        foreach(var info in new (string Name,int Count)[]{("Pal profiles",atlas.Pals.Length),("Skills",atlas.Skills.Length),("Item IDs",atlas.Items.Length),("Recipes",atlas.Recipes.Length),("Map points",atlas.Points.Count(x=>x.Kind!="Habitats")),("Habitat zones",atlas.Points.Count(x=>x.Kind=="Habitats"))})
            left.Add(Pair(info.Name,info.Count.ToString("N0"),Mint).Sp(0,7,0,7));
        left.Add(Note($"Catalog source   ·   {atlas.Info.ReferenceDate??"bundled"}\n{Book8.Trades.Length} shop listings   ·   {Book8.Expeditions.Length} expeditions\n{Book8.Progress.Length} progression entries"));
        left.Add(Heading("Storage"));
        var usage=left.Add(Note(""));left.Add(Note("Meadow folder limit   ·   4 GB\nData pack limit   ·   64 MB\nOffline wiki text   ·   128 MB"));
        left.Add(Heading("Credits"));
        left.Add(Small("Credits and licenses",ShowCredits));
        left.Add(Note("PalSphere   ·   https://palsphere.app\nPal Atlas   ·   Ryexha and JenAri\nPalCalc   ·   Tyler Camp and contributors\nDrop notes   ·   helios57\nPalworld Wiki contributors\nPalworld   ·   Pocketpair, Inc."));
        left.Add(Note("Community reference for personal, non-commercial use. See Notices for the data terms."));
        var main=new DockPanel();
        var row=main.Place(new DockPanel(),Dock.Top);
        row.Place(Small("Cancel",()=>pendingUpdate?.Cancel()),Dock.Right);
        updateNotice=row.Add(Note(infoMessage==""?"Your data is ready to use offline.":infoMessage,Mint));
        var right=Col();main.Add(Scroll(right));
        var files=new WrapPanel();
        files.Add(Small("Install .meadow",()=>{
            var f=new OpenFileDialog{Filter="Meadow full or incremental pack|*.meadow"};
            if(f.ShowDialog()==true)ChangeData(ct=>Task.Run(()=>Install(FieldData.SmallFile(f.FileName),ct)));
        },true));
        files.Add(Small("Roll back",()=>ChangeData(ct=>Task.Run(()=>Install(FieldData.SmallFile(FieldData.Rollback),ct,true)))));
        files.Add(Small("Restore bundled",()=>ChangeData(ct=>Task.Run(()=>Install(FieldData.SmallFile(FieldData.BuiltIn),ct,true)))));
        files.Add(Small("Verify",()=>ChangeData(ct=>Task.Run(()=>FieldData.Load(FieldData.SmallFile(FieldData.Current)).Info.Release+" passed validation."))));
        var url=Edit(updates.Address,1000,"Optional HTTPS update URL");
        var modes=new WrapPanel();
        modes.Add(Small("Save address",()=>{updates.Address=url.Text.Trim();updates.Store();Say("Saved locally.");}));
        modes.Add(Small("Check now",()=>{updates.Address=url.Text.Trim();updates.Store();FetchRelease();}));
        var auto=Tick("Check for updates once a day at startup",updates.Auto,b=>{updates.Auto=b;updates.Address=url.Text.Trim();updates.Store();});
        right.Add(Block(Col(T("Offline database",20,Ink,true),Note("Choose a full pack or an update for your current version. Meadow checks the format, file integrity and recipe links. Only install packs you trust. Restart Meadow to use the new data."),files,
            Form("Optional update address",url),Note("Leave this blank to check PalSphere for updates to known 1.1 items, recipes and Pals. To include strategy guides, paste a direct HTTPS link to a full .meadow pack. Meadow only requests public files."),auto,modes)));
        var user=Edit("",64,"Your wiki.gg username");
        wikiCount=Note("",Mint);RefreshWiki();
        var actions=new WrapPanel();
        actions.Add(Small("Import XML / gzip",()=>{
            var f=new OpenFileDialog{Filter="English Palworld Wiki export|*.xml;*.xml.gz"};
            if(f.ShowDialog()==true)ChangeData(async ct=>{
                var pages=await Task.Run(()=>{
                    ArticleStore.Save(WikiPages.Import(f.FileName),atlas.Info.Game,ct);
                    return ArticleStore.Load();
                });
                articles=pages;RefreshWiki();return "You can now search the wiki offline.";
            });
        }));
        actions.Add(Small("Download / resume",()=>ChangeData(ct=>SyncWiki(user.Text.Trim(),ct))));
        actions.Add(Small("Update one article",()=>UpdateOne10(user.Text.Trim(),"")));
        actions.Add(Small("Read offline",()=>SelectPage(Wiki)));
        actions.Add(WikiButton(WikiLink.Home,"Wiki home"));
        right.Add(Block(Col(T("English wiki text",20,Ink,true),wikiCount,
            Note("Import an XML file from the Palworld Wiki’s Special:Export page or download articles from wiki.gg when the site is available. Meadow keeps article text, headings, tables and internal links. Import older articles again to restore their formatting. Artwork is optional. Templates are simplified."),
            Form("Public wiki.gg username for online updates",user),Note("The wiki receives your public username with each request. Meadow doesn’t save it. If you cancel, you can resume from the last checkpoint."),actions,
            Note("Palworld Wiki contributors  •  CC BY-SA 4.0 where applicable. Read the byline on each imported page. https://creativecommons.org/licenses/by-sa/4.0/"))));
        right.Add(Block(Col(T("Coverage",18,Ink,true),Note("Markers show where to look. Use the map to record what you found and when it might return. Base levels, hunger and movement use PalCalc data where available. Updating this pack leaves the breeding tables unchanged."))));
        paint[DataTab]=()=>{
            try{
                long bytes=new DirectoryInfo(Entry.root).EnumerateFiles("*",new EnumerationOptions{RecurseSubdirectories=true,AttributesToSkip=FileAttributes.ReparsePoint}).Sum(f=>f.Length);
                usage.Text=$"{bytes/1000000d:N1} MB in App";
            }catch(IOException){usage.Text="Storage estimate unavailable.";}
        };
        return WorkPanel(left,main,315);
    }
}
