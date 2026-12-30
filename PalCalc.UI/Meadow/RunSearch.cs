using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace Meadow;

internal sealed record RunRequest(Spot[] Starts,Spot[] Stops,int Goal,int Limit,double Speed,double ActionSeconds,
    double LoadSeconds,int Units,bool Bounty,int Mode,Spot[] Travel,Spot Finish,Flight Flight,
    bool Return=false,bool Repeat=false,double Budget=0);
internal sealed record StartChoice(Spot Point,double Time,double Meters,int Units);

// For short runs we can compare entire trips, including the last leg, at every
// permitted start. Huge habitat layers use a bounded search to keep the UI responsive.
internal sealed class RunSearch {
    readonly RunRequest opt;
    readonly CancellationToken cancel;
    readonly Dictionary<Spot,(Spot point,double meters,double seconds,double rest)> nearest=new();
    readonly record struct Edge(double Meters,double Time,double Rest,Spot Via,Spot Landing,double Wait=0);
    readonly record struct Cost(double Time,double Meters){
        public static Cost operator +(Cost a,Edge b)=>new(a.Time+b.Time,a.Meters+b.Meters);
    }
    sealed record Pick(Spot Origin,Spot[] Order,Cost Cost,int Units);
    readonly bool distance;
    RunSearch(RunRequest request,CancellationToken token){
        opt=request;cancel=token;
        distance=opt.Mode==1;
    }
    internal static Itinerary Plan(RunRequest request,CancellationToken cancel)=>
        new RunSearch(request,cancel).Find();

    static Spot Entry(Spot p)=>p.Id=="bounty_gnaw"?RunCatalog.Tunnel:p;
    int Units(Spot p)=>opt.Bounty?p.Tokens:opt.Units;
    double Score(Cost c)=>distance?c.Meters:c.Time;
    Spot End(Spot origin,Spot first)=>opt.Finish??(opt.Return?origin:opt.Repeat?first:null);
    bool Better(int units,Cost cost,int oldUnits,Cost oldCost){
        int diff=Math.Min(units,opt.Goal)-Math.Min(oldUnits,opt.Goal);
        if(diff!=0)return diff>0;
        return Score(cost)<Score(oldCost)||Score(cost)==Score(oldCost)&&cost.Time<oldCost.Time;
    }
    (Spot point,double meters,double seconds,double rest) Nearest(Spot p){
        if(nearest.TryGetValue(p,out var best))return best;
        best=(null,0,double.PositiveInfinity,0);
        foreach(var t in opt.Travel){
            if(!RunCatalog.SameRegion(t,p))continue;
            var leg=opt.Flight.Fly(p,t,opt.Speed);
            if(leg.seconds<best.seconds)best=(t,leg.distance,leg.seconds,leg.rest);
        }
        return nearest[p]=best;
    }
    Edge Outside(Spot a,Spot b){
        var (meters,time,rest)=opt.Flight.Fly(a,b,opt.Speed);
        if(!distance&&opt.Travel.Length>1&&time>opt.LoadSeconds){
            var x=Nearest(a);var y=Nearest(b);
            double warp=x.seconds+y.seconds+opt.LoadSeconds;
            if(x.point!=y.point&&warp<time)return new(x.meters+y.meters,warp,x.rest+y.rest,x.point,y.point);
        }
        return new(meters,time,rest,null,null);
    }
    // Until tunnel geometry is measured we price the interior separately as a
    // straight ground segment. No teleport or high-speed flight inside the cave.
    Edge Inside(Spot p){
        double meters=Entry(p).Distance(p);
        return new(meters,meters/Math.Min(6,opt.Speed),0,null,null);
    }
    Edge Move(Spot a,Spot b){
        if(a==b)return default;
        var e=Outside(Entry(a),Entry(b));
        var x=Inside(a);var y=Inside(b);
        return e with{Meters=e.Meters+x.Meters+y.Meters,Time=e.Time+x.Time+y.Time};
    }
    Edge Visit(Edge trip,Spot p,double elapsed){
        double wait=opt.Flight.Wait(p.Id,elapsed+trip.Time);
        return trip with{Time=trip.Time+wait+opt.ActionSeconds,Wait=wait};
    }
    void Append(Itinerary result,Spot from,Spot to,bool final){
        void Add(Spot dest,Edge leg,bool visit){
            if(visit)leg=Visit(leg,dest,result.Time);
            result.Trips.Add(new(from,dest,leg.Meters,leg.Time,visit?Units(dest):0,leg.Via,leg.Landing,leg.Wait,leg.Rest));
            from=dest;
        }
        if(from==to){if(!final)Add(to,default,true);return;}
        if(Entry(from)!=from)Add(Entry(from),Inside(from),false);
        var gate=Entry(to);
        if(from!=gate||gate==to)Add(gate,Outside(from,gate),gate==to&&!final);
        if(gate!=to)Add(to,Inside(to),!final);
    }
    Itinerary Find(){
        cancel.ThrowIfCancellationRequested();
        if(opt.Speed<=0||opt.Goal<1||opt.Limit is <1 or >200||opt.Units<1||opt.ActionSeconds<0||opt.LoadSeconds<0||opt.Budget<0)
            throw new ArgumentException("Check your route settings and try again.");
        if(distance&&opt.Budget>0)throw new ArgumentException("Choose a route that uses travel time to set a time limit.");
        var result=new Itinerary{Short=true};
        if(opt.Starts.Length==0)return result;
        var area=opt.Starts[0];
        var points=opt.Stops.Where(p=>RunCatalog.SameRegion(area,p)&&(!opt.Bounty||p.Tokens>0))
            .DistinctBy(p=>p.Id).OrderBy(p=>p.Id,StringComparer.Ordinal).ToArray();
        if(points.Length==0)return result;
        var starts=opt.Starts.Where(a=>RunCatalog.SameRegion(area,a)).DistinctBy(p=>p.Id).ToArray();
        var picks=new List<Pick>();
        result.Exact=points.Length<=9;
        if(result.Exact)Exact(points,starts,picks);
        else Large(points,starts,picks);
        if(picks.Count==0)return result;
        var ordered=picks.OrderByDescending(p=>Math.Min(p.Units,opt.Goal)).ThenBy(p=>Score(p.Cost))
            .ThenBy(p=>p.Cost.Time).ThenBy(p=>p.Origin.Id,StringComparer.Ordinal).ToArray();
        result.Choices=ordered.Take(4).Select(p=>new StartChoice(p.Origin,p.Cost.Time,p.Cost.Meters,p.Units)).ToArray();
        var best=ordered[0];var here=best.Origin;
        foreach(var stop in best.Order){Append(result,here,stop,false);here=stop;}
        var last=End(best.Origin,best.Order[0]);
        if(last!=null&&here!=last)Append(result,here,last,true);
        result.Short=result.Yield<opt.Goal;
        return result;
    }

    void Exact(Spot[] p,Spot[] starts,List<Pick> picks){
        int n=p.Length,size=1<<n;
        var edges=new Edge[n,n];
        for(int i=0;i<n;i++)for(int j=0;j<n;j++)edges[i,j]=Move(p[i],p[j]);
        int[] yield=new int[size],count=new int[size];
        for(int mask=1;mask<size;mask++){
            int prev=mask&(mask-1);
            yield[mask]=yield[prev]+Units(p[System.Numerics.BitOperations.TrailingZeroCount((uint)mask)]);
            count[mask]=count[prev]+1;
        }
        var costs=new Cost[size*n];var back=new int[size*n];
        foreach(var origin in starts){
            Pick winner=null;
            // A repeat run closes at its first check, so the first check must
            // remain part of the state. Normal tours share one table per origin.
            for(int seed=0;seed<(opt.Repeat?n:1);seed++){
                cancel.ThrowIfCancellationRequested();
                var end=End(origin,p[seed]);
                var exits=p.Select(x=>end==null?default:Move(x,end)).ToArray();
                Array.Fill(back,-2);
                for(int i=0;i<n;i++){
                    if(opt.Repeat&&i!=seed)continue;
                    int slot=(1<<i)*n+i;
                    costs[slot]=new Cost()+Visit(Move(origin,p[i]),p[i],0);
                    back[slot]=-1;
                }
                int chosen=-1,bestUnits=0;Cost best=default;
                for(int mask=1;mask<size;mask++){
                    if(count[mask]>opt.Limit)continue;
                    for(int i=0;i<n;i++){
                        int slot=mask*n+i;
                        if(back[slot]==-2)continue;
                        var at=costs[slot];var full=at+exits[i];
                        if((opt.Budget==0||full.Time<=opt.Budget)&&
                            (chosen<0||Better(yield[mask],full,bestUnits,best))){
                            best=full;bestUnits=yield[mask];chosen=slot;
                        }
                        if(yield[mask]>=opt.Goal||count[mask]==opt.Limit)continue;
                        for(int j=0;j<n;j++){
                            if((mask&(1<<j))!=0)continue;
                            int next=(mask|1<<j)*n+j;
                            // Earliest arrival dominates because waiting for an
                            // opening never rewards arriving later than that opening.
                            var cost=at+Visit(edges[i,j],p[j],at.Time);
                            if(opt.Budget>0&&cost.Time>opt.Budget)continue;
                            if(back[next]!=-2&&!Better(0,cost,0,costs[next]))continue;
                            back[next]=slot;costs[next]=cost;
                        }
                    }
                }
                if(chosen<0||winner!=null&&!Better(bestUnits,best,winner.Units,winner.Cost))continue;
                var path=new List<Spot>();
                for(int k=chosen;k>=0;k=back[k])path.Add(p[k%n]);
                path.Reverse();winner=new(origin,path.ToArray(),best,bestUnits);
            }
            if(winner!=null)picks.Add(winner);
        }
    }

    void Large(Spot[] points,Spot[] starts,List<Pick> picks){
        // Avoid multiplying a 5,000-point scan by every statue and every leg.
        // Use nearby opening opportunities to seed the long-route heuristic.
        if(points.Length>100&&starts.Length>12){
            starts=starts.Select(a=>{
                cancel.ThrowIfCancellationRequested();
                return (a,first:points.Min(p=>a.Distance(Entry(p))));
            }).OrderBy(x=>x.first).Take(12).Select(x=>x.a).ToArray();
        }
        foreach(var origin in starts){
            var list=points.ToList();var order=new List<Spot>();
            var here=origin;int total=0;Cost cost=default;
            while(total<opt.Goal&&order.Count<opt.Limit&&list.Count>0){
                cancel.ThrowIfCancellationRequested();
                int best=-1;double low=double.PositiveInfinity;
                for(int i=0;i<list.Count;i++){
                    var item=list[i];var trip=Visit(Move(here,item),item,cost.Time);
                    var end=End(origin,order.Count==0?item:order[0]);
                    if(opt.Budget>0&&cost.Time+trip.Time+(end==null?0:Move(item,end).Time)>opt.Budget)continue;
                    double score=distance?trip.Meters:trip.Time;
                    if(opt.Mode==0)score/=Math.Min(Units(item),opt.Goal-total);
                    if(score<low){low=score;best=i;}
                }
                if(best<0)break;
                var to=list[best];cost+=Visit(Move(here,to),to,cost.Time);
                order.Add(to);list.RemoveAt(best);here=to;total+=Units(to);
            }
            if(order.Count==0)continue;
            var finish=End(origin,order[0]);
            if(opt.Flight.Day<=0&&opt.Budget==0&&!opt.Repeat){
                // With symmetric travel and no time gates only the boundary
                // edges change when we reverse a segment.
                double D(Spot x,Spot y)=>y==null?0:Score(new Cost()+Move(x,y));
                for(int round=0;round<5;round++){
                    bool changed=false;
                    for(int i=0;i<order.Count-1;i++){
                        cancel.ThrowIfCancellationRequested();
                        for(int j=i+1;j<order.Count;j++){
                            var prev=i==0?origin:order[i-1];var next=j+1==order.Count?finish:order[j+1];
                            if(D(prev,order[j])+D(order[i],next)+.001<D(prev,order[i])+D(order[j],next)){
                                order.Reverse(i,j-i+1);changed=true;
                            }
                        }
                    }
                    if(!changed)break;
                }
            }
            here=origin;total=0;cost=default;
            int take=0;
            foreach(var to in order){
                cost+=Visit(Move(here,to),to,cost.Time);here=to;total+=Units(to);take++;
                if(total>=opt.Goal)break;
            }
            if(finish!=null)cost+=Move(here,finish);
            picks.Add(new(origin,order.Take(take).ToArray(),cost,total));
        }
    }
}
