using System;
using System.IO;
using System.Linq;
namespace Meadow;

internal partial class Planner
{
    static void CheckLoaders()
    {
        var basic=new LoaderOptions();
        Expect(basic.Style==LoaderStyle.Tree && basic.Notify && !basic.Details,"loader defaults");
        Expect(Enum.GetValues<LoaderStyle>().Length==LoaderOptions.Names.Distinct().Count(),"unique loader labels");
        Expect(Enum.GetValues<LoaderMotion>().Length==LoaderOptions.Qualities.Length,"motion labels");
        int choices=0;
        foreach(var style in Enum.GetValues<LoaderStyle>())
        foreach(var motion in Enum.GetValues<LoaderMotion>())
        foreach(bool details in new[]{false,true})
        foreach(bool notify in new[]{false,true})
        {
            var prefs=new LoaderOptions{Style=style,Motion=motion,Details=details,Notify=notify};
            Expect(LoaderOptions.Parse(prefs.Serialize())==prefs,"settings round trip");
            Expect(!prefs.Animate(false,false)&&!prefs.Animate(true,true),"respect system motion settings");
            Expect(prefs.Animate(true,false)==(motion!=LoaderMotion.Off),"motion preference");
            choices++;
        }
        foreach(var json in new[]{"null","{","{}","[]","{\"Style\":99}","{\"Motion\":-2}","{\"Style\":\"Broken\"}","{\"Version\":2,\"Notify\":false}"})
            Expect(LoaderOptions.Parse(json)==basic,"unreadable loader settings");
        var pass=new LoaderFrame(LoaderPhase.Searching,2,47,100,300,4,false,false,TimeSpan.FromSeconds(65));
        Expect(pass.Fraction==.47 && pass.Clock=="01:05" && pass.Percent=="47%","pass and elapsed");
        Expect((pass with{Elapsed=TimeSpan.FromHours(49)}).Clock=="49:00:00","multi-day clock");
        Expect((pass with{Size=0}).Fraction==null && (pass with{Size=-1}).Percent=="","no work");
        Expect((pass with{Checked=long.MaxValue}).Fraction==1 && (pass with{Checked=-1}).Fraction==0,"count bounds");
        Expect((pass with{Checked=99999,Size=100000}).Percent=="99%","avoid rounding up unfinished work");
        Expect((pass with{Checked=29}).Percent=="29%" && (pass with{Checked=long.MaxValue-1,Size=long.MaxValue}).Percent=="99%","integer boundaries");
        Expect((pass with{Depth=1,Budget=5,Checked=0}).Fraction==0,"new search budget resets the pass");
        Expect((pass with{Paused=true}).Stage=="Paused" && (pass with{Paused=true,Cancelling=true}).Stage=="Stopping search","cancel wins over pause");
        foreach(var phase in Enum.GetValues<LoaderPhase>().Where(p=>p!=LoaderPhase.Searching)){
            var other=pass with{Phase=phase};
            Expect(other.Fraction==null && !other.Brief.Contains('%'),"no guessed percentages");
        }
        Expect(LoaderFrame.Rate(8,TimeSpan.Zero)==0 && LoaderFrame.Rate(100,TimeSpan.FromSeconds(2))==50,"average rate");
        Say($"PASS | Six breeding loaders, {choices} preferences, progress bounds, budget restarts, motion, cancellation and cache states.");
    }
}
