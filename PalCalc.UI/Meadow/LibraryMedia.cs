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

    // Cached copies are normalized to a single PNG frame. Neither file names in
    // articles nor user-provided paths are used as destinations.
    static class ArtCache10 {
        const string Root="data/encyclopedia-art";
        static string FileFor(FieldCard c){
            var id=System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(ArticleStore.DocKey(c)));
            return Path.Combine(Root,Convert.ToHexString(id)+".png");
        }
        internal static bool Has(FieldCard c)=>Reader.CacheMb>0&&File.Exists(FileFor(c));
        internal static string Source(FieldCard c){
            string file=FileFor(c)+".source";
            if(!Has(c)||!File.Exists(file))return "";
            try{return Encoding.UTF8.GetString(FieldData.SmallFile(file,4096));}catch(Exception){return "";}
        }
        static BitmapImage Decode(byte[] raw,int width){
            using var stream=new MemoryStream(raw,false);
            var decoder=BitmapDecoder.Create(stream,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);
            if(decoder is not (PngBitmapDecoder or JpegBitmapDecoder)||decoder.Frames.Count!=1)
                throw new InvalidDataException("Choose a single PNG or JPEG image.");
            int x=decoder.Frames[0].PixelWidth,y=decoder.Frames[0].PixelHeight;
            if(x<1||y<1||x>8192||y>8192||(long)x*y>18000000)throw new InvalidDataException("Choose an image up to 18 megapixels.");
            stream.Position=0;
            var bitmap=new BitmapImage();bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;
            bitmap.StreamSource=stream;
            if(x>=y)bitmap.DecodePixelWidth=Math.Min(width,x);else bitmap.DecodePixelHeight=Math.Min(width,y);
            bitmap.EndInit();bitmap.Freeze();return bitmap;
        }
        internal static BitmapImage Read(FieldCard c,int width)=>Decode(FieldData.SmallFile(FileFor(c),6400000),width);
        internal static void Put(FieldCard c,byte[] raw,string origin){
            if(Reader.CacheMb==0)throw new IOException("Enable the image cache in Reading settings first.");
            var decoded=Decode(raw,1024);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(decoded));
            using var dest=new MemoryStream();png.Save(dest);
            string file=FileFor(c);
            Directory.CreateDirectory(Root);
            long bytes=new DirectoryInfo(Root).EnumerateFiles().Where(f=>f.Name!=Path.GetFileName(file)).Sum(f=>f.Length);
            if(bytes+dest.Length+4096>Reader.CacheMb*1000000L)throw new IOException("The image cache is full. Remove a picture or increase the limit in Reading settings.");
            DiskBudget.WriteBytes(file,dest.ToArray());
            DiskBudget.Write(file+".source",origin);
        }
        internal static void Remove(FieldCard c){File.Delete(FileFor(c));File.Delete(FileFor(c)+".source");}
        internal static void Clear(){
            if(!Directory.Exists(Root))return;
            foreach(string name in Directory.EnumerateFiles(Root))
                if(Regex.IsMatch(Path.GetFileName(name),@"^[0-9A-F]{64}\.png(?:\.source)?$"))File.Delete(name);
        }
    }
    Image CachedArt10(FieldCard c,int size){
        if(!ArtCache10.Has(c))return null;
        try{return new Image{Source=ArtCache10.Read(c,size*2),Stretch=Stretch.Uniform,Height=size,Width=size};}
        catch(Exception){return null;}
    }
    Button Picture10(FieldCard c){
        var b=Small("Artwork",null);
        b.Click+=(s,e)=>OpenMenu(b,m=>{
            if(Reader.CacheMb!=0){
                Menu99(m,"Choose a local PNG or JPEG…",()=>{
                    var picker=new Microsoft.Win32.OpenFileDialog{Filter="Images|*.png;*.jpg;*.jpeg"};
                    if(picker.ShowDialog()!=true)return;
                    try{ArtCache10.Put(c,FieldData.SmallFile(picker.FileName,12000000),"Local image");browserRevision++;Repaint();}
                    catch(Exception ex){Notice99("Couldn’t cache this image. "+ex.Message);}
                });
                var source=c.Section=="Wiki"?c:articles.FirstOrDefault(a=>ArticleStore.Key(a.Name)==ArticleStore.Key(c.Name));
                string file=WikiText.Media(source?.Original);
                if(file!="")Menu99(m,"Cache wiki image…",()=>UpdateOne10("",source.Name,c,file));
                if(ArtCache10.Has(c))Menu99(m,"Remove cached copy",()=>{
                    try{ArtCache10.Remove(c);browserRevision++;Repaint();}catch(Exception ex){Notice99(ex.Message);}
                });
            }
            Menu99(m,"Image cache settings",ReaderSetup10);
        });
        return b;
    }
    void UpdateOne10(string user,string name,FieldCard imageFor=null,string imageName=""){
        bool media=imageFor!=null;
        var w=Popup99(media?"Get wiki picture":"Update one article",500,440);
        var title=Edit(media?imageName:name,300,"Article title");title.IsEnabled=!media;
        var account=Edit(user,64,"Public wiki.gg username");
        var info=Note("Enter the public wiki.gg username you want to send with this request. Meadow doesn’t save it.");
        var msg=Note("",Gold);
        var act=Small(media?"Get picture":"Update article",null,true);
        var stop=Small("Close",null);
        using var cts=new CancellationTokenSource();
        bool busy10=false;
        act.Click+=async(s,e)=>{
            if(busy10)return;
            string who=account.Text.Trim(),target=title.Text.Trim();
            if(target==""||target.Contains('|')||target.Any(char.IsControl)){msg.Text="Enter one article title.";return;}
            if(!Regex.IsMatch(who,@"^[a-zA-Z0-9_.-]{1,64}$")){msg.Text="Enter your public wiki.gg username.";return;}
            if(!updateGate.Wait(0)){msg.Text="Wait for the current data update to finish.";return;}
            busy10=true;act.IsEnabled=false;msg.Text="Contacting the Palworld Wiki…";
            try{
                string agent="Meadow/10.2 (User:"+who+")";
                string url="https://palworld.wiki.gg/api.php?action=query&format=json&formatversion=2&redirects=1&titles="+Uri.EscapeDataString(target)+
                    (media?"&prop=imageinfo&iiprop=url&iiurlwidth=512":"&prop=revisions&rvprop=ids%7Ccontent&rvslots=main");
                var token=cts.Token;
                using var doc=JsonDocument.Parse(await Download(url,agent,3000000,token));
                var p=doc.RootElement.GetProperty("query").GetProperty("pages")[0];
                if(media){
                    if(!p.TryGetProperty("imageinfo",out var variants))throw new IOException("This image isn’t available. You can still choose a local picture.");
                    var file=variants[0];
                    string link=file.TryGetProperty("thumburl",out var thumb)?thumb.GetString():file.GetProperty("url").GetString();
                    if(!Uri.TryCreate(link,UriKind.Absolute,out var uri)||uri.Scheme!="https"||!uri.IsDefaultPort||uri.UserInfo!=""||
                       !(uri.Host=="wiki.gg"||uri.Host.EndsWith(".wiki.gg",StringComparison.OrdinalIgnoreCase)))
                        throw new IOException("This image is hosted outside wiki.gg. Choose a local copy instead.");
                    var bytes=await Download(uri.AbsoluteUri,agent,12000000,token);token.ThrowIfCancellationRequested();
                    ArtCache10.Put(imageFor,bytes,imageName);browserRevision++;Repaint();msg.Text="Saved the picture for offline reading.";
                }else{
                    if(!p.TryGetProperty("revisions",out var history)||p.GetProperty("ns").GetInt32()!=0)throw new IOException("No matching English article was found.");
                    var revision=history[0];
                    string raw=revision.GetProperty("slots").GetProperty("main").GetProperty("content").GetString();
                    if(string.IsNullOrWhiteSpace(raw)||raw.Length>300000)throw new IOException("This revision is empty or too large to import.");
                    var page=WikiPages.FromSource(p.GetProperty("title").GetString(),raw,revision.GetProperty("revid").ToString());
                    int count=await Task.Run(()=>ArticleStore.Save([page],atlas.Info.Game,token),token);
                    articles=await Task.Run(ArticleStore.Load);RefreshWiki();
                    msg.Text=count>0?"Article updated. Open the encyclopedia to read it.":"You already have this revision or a newer one.";
                }
            }catch(OperationCanceledException){msg.Text="Update canceled.";}
            catch(Exception ex){msg.Text="Couldn’t update this entry. "+ex.Message;}
            finally{updateGate.Release();busy10=false;act.IsEnabled=true;}
        };
        stop.Click+=(s,e)=>w.Close();w.Closing+=(s,e)=>cts.Cancel();
        w.Content=Scroll(Col(Form(media?"Wiki file":"English article title",title),Form("Your wiki.gg username",account),info,msg,
            Buttons(act,stop).Sp(0,10),Note(media?"The image request goes to wiki.gg. Check the file page for its creator and usage terms.":"Only the selected article will be updated. Other saved revisions stay in History.")).Sp(20,15,18,10));
        w.ShowDialog();
    }
}
