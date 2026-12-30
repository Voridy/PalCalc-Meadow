using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Meadow;

internal enum LoaderStyle { Tree, Orbital, Minimalist, Technical, Incubation, Original }
internal enum LoaderMotion { Off, Gentle, Full }
internal enum LoaderPhase { Preparing, Searching, Ranking, Publishing, Cached }

internal sealed record LoaderOptions
{
    internal const string FileName="data/meadow-loaders.json";
    internal static readonly string[] Names=["Breeding Tree","Orbital","Minimalist","Technical","Egg Incubation","Original"];
    internal static readonly string[] Qualities=["Off","Gentle","Full"];
    public int Version {get;init;}=1;
    [JsonConverter(typeof(JsonStringEnumConverter<LoaderStyle>))]
    public LoaderStyle Style {get;init;}=LoaderStyle.Tree;
    [JsonConverter(typeof(JsonStringEnumConverter<LoaderMotion>))]
    public LoaderMotion Motion {get;init;}=LoaderMotion.Gentle;
    public bool Notify {get;init;}=true;
    public bool Details {get;init;}

    internal string Serialize()=>JsonSerializer.Serialize(this);
    internal static LoaderOptions Parse(string json)
    {
        try
        {
            var value=JsonSerializer.Deserialize<LoaderOptions>(json);
            if(value?.Version==1 && Enum.IsDefined(value.Style) && Enum.IsDefined(value.Motion))return value;
        }
        catch(JsonException){}
        return new();
    }
    internal static LoaderOptions Load()
    {
        try
        {
            if(File.Exists(FileName) && new FileInfo(FileName).Length<=8192)return Parse(File.ReadAllText(FileName));
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){}
        return new();
    }
    internal bool Store()=>DiskBudget.TrySave(FileName,Serialize());
    internal bool Animate(bool windowsMotion,bool highContrast)=>Motion!=LoaderMotion.Off && windowsMotion && !highContrast;
}

// Pass size is known once expansion starts. Future frontiers, retries and
// simplification time are unknown, so this fraction never measures the whole job.
internal readonly record struct LoaderFrame(LoaderPhase Phase,int Depth,long Checked,long Size,
    long Pairs,int Budget,bool Paused,bool Cancelling,TimeSpan Elapsed)
{
    internal double? Fraction=>Phase==LoaderPhase.Searching && Size>0 ?
        Math.Clamp((double)Checked/Size,0,1) : null;
    internal string Percent=>Fraction.HasValue
        ? $"{decimal.Floor(100m*Math.Clamp(Checked,0,Size)/Size):0}%" : "";
    internal string Clock=>Elapsed.TotalHours>=1 ? $"{(long)Elapsed.TotalHours}:{Elapsed.Minutes:00}:{Elapsed.Seconds:00}"
        : $"{Elapsed.Minutes:00}:{Elapsed.Seconds:00}";
    internal string Stage=>Cancelling?"Stopping search":Paused?"Paused":Phase switch
    {
        LoaderPhase.Searching when Size<=0=>"Checking which Pals can breed",
        LoaderPhase.Searching when Checked>=Size=>"Comparing possible paths",
        LoaderPhase.Searching=>$"Checking parent pairs  ·  Pass {Depth}",
        LoaderPhase.Ranking=>"Ranking breeding paths",
        LoaderPhase.Publishing=>"Preparing results",
        LoaderPhase.Cached=>"Opening saved results",
        _=>"Preparing the search"
    };
    internal string Progress=>Fraction.HasValue
        ? $"Pass {Depth}   ·   {Math.Clamp(Checked,0,Size):N0} of {Size:N0} pairs checked   ·   {Percent}"
        : Phase==LoaderPhase.Cached?"Found the same search in your recent results":$"{Pairs:N0} pairs checked";
    internal string Brief=>Fraction.HasValue?$"{Stage}   ·   {Percent} of this pass":Stage;
    internal bool Still=>Paused || Cancelling;
    internal int Ring=>Phase switch {LoaderPhase.Preparing=>0,LoaderPhase.Searching=>1,_=>2};
    internal static double Rate(long pairs, TimeSpan t)=>pairs>0 && t>TimeSpan.Zero ? pairs/t.TotalSeconds : 0;
}
