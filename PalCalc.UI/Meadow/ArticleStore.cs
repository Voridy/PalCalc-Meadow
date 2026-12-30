using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Globalization;
using System.Threading;

namespace Meadow;

// Windows ships this API. The audit uses the system SQLite on Linux so we can
// exercise the same statements without adding a second database to the package.
internal sealed class GuideSql : IDisposable {
#if MEADOW_LINUX_TEST
    const string Lib="libsqlite3.so.0";
#else
    const string Lib="winsqlite3.dll";
#endif
    [DllImport(Lib)]static extern int sqlite3_open_v2(byte[] path,out IntPtr db,int flags,IntPtr vfs);
    [DllImport(Lib)]static extern int sqlite3_close(IntPtr db);
    [DllImport(Lib)]static extern int sqlite3_busy_timeout(IntPtr db,int ms);
    [DllImport(Lib)]static extern IntPtr sqlite3_errmsg(IntPtr db);
    [DllImport(Lib)]static extern int sqlite3_prepare_v2(IntPtr db,byte[] sql,int size,out IntPtr stmt,IntPtr end);
    [DllImport(Lib)]static extern int sqlite3_bind_text(IntPtr stmt,int i,byte[] text,int size,IntPtr destructor);
    [DllImport(Lib)]static extern int sqlite3_step(IntPtr stmt);
    [DllImport(Lib)]static extern int sqlite3_reset(IntPtr stmt);
    [DllImport(Lib)]static extern int sqlite3_column_count(IntPtr stmt);
    [DllImport(Lib)]static extern IntPtr sqlite3_column_text(IntPtr stmt,int index);
    [DllImport(Lib)]static extern int sqlite3_finalize(IntPtr stmt);
    IntPtr db;
    internal bool WordIndex;
    readonly Dictionary<string,IntPtr> queries=new();
    static byte[] Bytes(string s)=>Encoding.UTF8.GetBytes(s+"\0");
    IOException Error()=>new("Offline encyclopedia · "+Marshal.PtrToStringUTF8(sqlite3_errmsg(db)));
    internal GuideSql(bool readOnly=false){
        if(!readOnly)Directory.CreateDirectory("data");
        int code=sqlite3_open_v2(Bytes(Path.GetFullPath(ArticleStore.FileName)),out db,readOnly?1:6,IntPtr.Zero);
        if(code!=0){Dispose();throw new IOException("Couldn’t open the encyclopedia. Check the App folder’s permissions.");}
        try{
            sqlite3_busy_timeout(db,readOnly?200:3000);
            Query("PRAGMA trusted_schema=OFF");
            if(!readOnly)Query("PRAGMA max_page_count=131072");
        }catch{Dispose();throw;}
    }
    internal List<string[]> Query(string sql,params string[] args){
        if(!queries.TryGetValue(sql,out var stmt)){
            if(sqlite3_prepare_v2(db,Bytes(sql),-1,out stmt,IntPtr.Zero)!=0)throw Error();
            queries[sql]=stmt;
        }
        var rows=new List<string[]>();
        try{
            for(int i=0;i<args.Length;i++){
                var a=Bytes(args[i]??"");
                if(sqlite3_bind_text(stmt,i+1,a,a.Length-1,new IntPtr(-1))!=0)throw Error();
            }
            for(;;){
                int status=sqlite3_step(stmt);
                if(status==101)return rows;
                if(status!=100)throw Error();
                var row=new string[sqlite3_column_count(stmt)];
                for(int j=0;j<row.Length;j++)row[j]=Marshal.PtrToStringUTF8(sqlite3_column_text(stmt,j))??"";
                rows.Add(row);
            }
        }finally{sqlite3_reset(stmt);}
    }
    internal string Get(string sql,params string[] args)=>Query(sql,args).FirstOrDefault()?[0]??"";
    public void Dispose(){
        foreach(var stmt in queries.Values)sqlite3_finalize(stmt);
        queries.Clear();
        if(db!=IntPtr.Zero){sqlite3_close(db);db=IntPtr.Zero;}
    }
}

internal static class ArticleStore {
    internal const string FileName="data/encyclopedia.sqlite";
    const long MaxText=128000000;
    internal static string Key(string title)=>Regex.Replace((title??"").Replace('_',' ').Trim(),@"\s+"," ").Normalize().ToUpperInvariant();
    internal static string DocKey(FieldCard c)=>c.Section=="Wiki"?"wiki:"+Key(c.Name):c.Section+":"+c.Id;
    internal static bool Unavailable(Exception e)=>e is IOException or UnauthorizedAccessException or InvalidDataException or DllNotFoundException or EntryPointNotFoundException;
    static string Stamp()=>DateTime.UtcNow.ToString("O",CultureInfo.InvariantCulture);
    internal static string[] Terms(string query)=>Regex.Matches(query,@"[\p{L}\p{Nd}]+").Select(m=>m.Value.ToLowerInvariant()).Distinct().Take(8).ToArray();
    static void Setup(GuideSql db,bool basicIndex=false){
        db.Query("CREATE TABLE IF NOT EXISTS prefs(k TEXT PRIMARY KEY,v TEXT NOT NULL)");
        db.Query("CREATE TABLE IF NOT EXISTS articles(k TEXT PRIMARY KEY,title TEXT,rev TEXT,body TEXT,original TEXT,stamp TEXT,game TEXT)");
        db.Query("CREATE TABLE IF NOT EXISTS previous(k TEXT,title TEXT,rev TEXT,body TEXT,original TEXT,stamp TEXT,game TEXT)");
        db.Query("CREATE INDEX IF NOT EXISTS bypage ON previous(k,stamp)");
        db.Query("CREATE TABLE IF NOT EXISTS docs(id INTEGER PRIMARY KEY,k TEXT UNIQUE,source TEXT)");
        string version=db.Get("SELECT v FROM prefs WHERE k='format'");
        if(version!=""&&version!="1")throw new InvalidDataException("Open this encyclopedia with a newer version of Meadow.");
        if(version==""){
            if(!basicIndex){
                try{db.Query("CREATE VIRTUAL TABLE fulltext USING fts5(title,body,tokenize='unicode61')");}
                catch(IOException){
                    try{db.Query("CREATE VIRTUAL TABLE fulltext USING fts4(title,body,tokenize=unicode61)");}
                    catch(IOException){basicIndex=true;}
                }
            }
            // Some system SQLite builds omit both full-text extensions.
            // The compact index supports the same prefix and multiword lookups.
            if(basicIndex){
                db.Query("CREATE TABLE fulltext(token TEXT,doc INTEGER,PRIMARY KEY(token,doc)) WITHOUT ROWID");
                db.Query("CREATE INDEX bydoc ON fulltext(doc)");
                db.Query("INSERT INTO prefs VALUES('backend','words')");
            }
            db.Query("INSERT INTO prefs VALUES('format','1')");
        }
        db.WordIndex=db.Get("SELECT v FROM prefs WHERE k='backend'")=="words";
    }
    static void Index(GuideSql db,FieldCard c){
        string key=DocKey(c);
        db.Query("INSERT OR IGNORE INTO docs(k,source) VALUES(?,?)",key,c.Section);
        string id=db.Get("SELECT id FROM docs WHERE k=?",key);
        string body=string.Join(" ",c.Note,c.Partner,c.Group,c.Rarity,c.Id,string.Join(" ",c.Aliases.Concat(c.Drops).Concat(c.Jobs.Keys)));
        if(db.WordIndex){
            db.Query("DELETE FROM fulltext WHERE doc=?",id);
            var words=Regex.Matches(c.Name+" "+body,@"[\p{L}\p{Nd}]+").Select(m=>m.Value.ToLowerInvariant()).Distinct();
            foreach(string word in words)db.Query("INSERT INTO fulltext VALUES(?,?)",word,id);
        }else{
            db.Query("DELETE FROM fulltext WHERE rowid=?",id);
            db.Query("INSERT INTO fulltext(rowid,title,body) VALUES(?,?,?)",id,c.Name,body);
        }
    }
    static void Transaction(GuideSql db,Action work){
        db.Query("BEGIN IMMEDIATE");
        try{work();db.Query("COMMIT");}
        catch{try{db.Query("ROLLBACK");}catch(IOException){}throw;}
    }
    internal static List<FieldCard> Start(FieldData atlas,bool basicIndex=false){
        using var db=new GuideSql();
        Transaction(db,()=>{
            Setup(db,basicIndex);
            if(db.Get("SELECT v FROM prefs WHERE k='legacy'")!="done"){
                if(File.Exists(WikiPages.FileName))Put(db,WikiPages.Legacy(),"",default);
                db.Query("INSERT OR REPLACE INTO prefs VALUES('legacy','done')");
            }
            string pack=atlas.Info.Game+"/"+atlas.Info.Release+"/"+string.Join("-",atlas.Info.Hashes.OrderBy(k=>k.Key).Select(x=>x.Value))+"/10.2";
            if(db.Get("SELECT v FROM prefs WHERE k='pack'")==pack)return;
            DiskBudget.CheckRoom(32000000);
            db.Query("DELETE FROM fulltext WHERE "+(db.WordIndex?"doc":"rowid")+" IN(SELECT id FROM docs WHERE source<>'Wiki')");
            db.Query("DELETE FROM docs WHERE source<>'Wiki'");
            foreach(var c in atlas.Pals.Concat(atlas.Items).Concat(atlas.Skills).Concat(atlas.Reading).Concat(atlas.Chapters))Index(db,c);
            db.Query("INSERT OR REPLACE INTO prefs VALUES('pack',?)",pack);
        });
        return Read(db);
    }
    static FieldCard FromRow(string[] v){
        var c=WikiPages.Article(v[0],v[2],v[1]);
        c.Original=v[3];c.Imported=v[4];c.GameAtImport=v[5];
        return c;
    }
    static List<FieldCard> Read(GuideSql db)=>db.Query("SELECT title,rev,body,original,stamp,game FROM articles ORDER BY title").Select(FromRow).ToList();
    internal static List<FieldCard> Load(){
        using var db=new GuideSql(true);
        return Read(db);
    }
    internal static List<FieldCard> History(string title){
        using var db=new GuideSql(true);
        return db.Query("SELECT title,rev,body,original,stamp,game FROM previous WHERE k=? ORDER BY stamp DESC",Key(title)).Select(FromRow).ToList();
    }
    internal static HashSet<string> Search(string query){
        var words=Terms(query);
        if(words.Length==0||!File.Exists(FileName))return [];
        using var db=new GuideSql(true);
        if(db.Get("SELECT v FROM prefs WHERE k='backend'")=="words"){
            var parts=words.Select(_=>"SELECT doc FROM fulltext WHERE token>=? AND token<?");
            var keys=words.SelectMany(w=>new[]{w,w+"\U0010ffff"}).ToArray();
            return db.Query("SELECT k FROM docs WHERE id IN("+string.Join(" INTERSECT ",parts)+")",keys).Select(r=>r[0]).ToHashSet();
        }
        var sql="SELECT k FROM docs WHERE id IN(SELECT rowid FROM fulltext WHERE fulltext MATCH ?)";
        return db.Query(sql,string.Join(" ",words.Select(s=>s+"*"))).Select(r=>r[0]).ToHashSet();
    }
    internal static int Save(IEnumerable<FieldCard> updates,string game,CancellationToken token=default){
        using var db=new GuideSql();
        int count=0;
        Transaction(db,()=>{Setup(db);count=Put(db,updates,game,token);});
        return count;
    }
    static int Put(GuideSql db,IEnumerable<FieldCard> data,string game,CancellationToken token){
        var batch=data.GroupBy(x=>Key(x.Name)).Select(g=>g.OrderByDescending(c=>c.RevisionId).ThenByDescending(c=>c.Original.Length).First()).ToList();
        long bytes=batch.Sum(c=>(long)Encoding.UTF8.GetByteCount(c.Note)+Encoding.UTF8.GetByteCount(c.Original));
        if(bytes>MaxText)throw new InvalidDataException("This update exceeds 128 MB of article text. Import fewer pages at a time.");
        DiskBudget.CheckRoom(bytes*3+1000000);
        int changed=0;
        foreach(var c in batch){
            token.ThrowIfCancellationRequested();
            string k=Key(c.Name);
            if(k==""||c.Section!="Wiki"||c.Name.Length>512||c.Note.Length>300000||c.Original.Length>300000||c.Original.Contains('\0')||c.Note.Contains('\0'))throw new InvalidDataException("A wiki article is missing its title or contains unsupported text.");
            var old=db.Query("SELECT rev,body,original FROM articles WHERE k=?",k).FirstOrDefault();
            if(old!=null){
                long.TryParse(old[0],out long known);
                // A fresh export of the very same revision can recover markup 9.9 stripped.
                if(known>c.RevisionId||known==c.RevisionId&&(known>0&&old[2].Length>0||old[1]==c.Note&&old[2]==c.Original))continue;
                db.Query("INSERT INTO previous SELECT * FROM articles WHERE k=?",k);
                db.Query("DELETE FROM previous WHERE k=? AND rowid NOT IN(SELECT rowid FROM previous WHERE k=? ORDER BY stamp DESC LIMIT 5)",k,k);
            }
            db.Query("INSERT OR REPLACE INTO articles VALUES(?,?,?,?,?,?,?)",k,c.Name,c.RevisionId>0?c.RevisionId.ToString(CultureInfo.InvariantCulture):"",c.Note,c.Original,Stamp(),game);
            Index(db,c);changed++;
        }
        if(changed>0){
            long Size(string table)=>long.TryParse(db.Get("SELECT sum(length(cast(body as blob))+length(cast(original as blob))) FROM "+table),out var n)?n:0;
            if(Size("articles")>MaxText)throw new IOException("Your wiki exceeds the 128 MB text limit. The previous version is still available.");
            if(Size("previous")>48000000){
                long used=0;
                foreach(var row in db.Query("SELECT rowid,length(cast(body as blob))+length(cast(original as blob)) FROM previous ORDER BY stamp DESC")){
                    used+=long.Parse(row[1]);
                    if(used>48000000)db.Query("DELETE FROM previous WHERE rowid=?",row[0]);
                }
            }
        }
        token.ThrowIfCancellationRequested();return changed;
    }
}
