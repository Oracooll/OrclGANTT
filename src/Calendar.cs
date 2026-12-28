using System.IO;
namespace OrclGANTT;
internal sealed class Axis(DateTime origin,Prefs prefs)
{
    readonly WorkWeek week=new(prefs);
    readonly List<DateTime> dates=[];
    public bool Working(DateTime d)=>week.Working(d);
    public DateTime At(int i)
    {
        while(dates.Count<=i)
        {
            var d=week.Work(dates.Count==0?origin:dates[^1].AddDays(1));
            if((d-origin).Days>36540)throw new InvalidDataException(L.T("Schedule exceeds 100 years.","Графикът надхвърля 100 години."));
            dates.Add(d);
        }
        return dates[i];
    }
    public int Index(DateTime d)
    {
        d=d.Date;if(d<origin)return -1;
        while(dates.Count==0||dates[^1]<d)At(dates.Count);
        int k=dates.BinarySearch(d);return k<0?~k:k;
    }
}
public static class Calendar
{
    internal static void CheckCycles(Job[] jobs,int[] degree)
    {
        int node=Array.FindIndex(degree,d=>d!=0);
        if(node<0)return;
        var visited=new Dictionary<int,int>();
        var path=new List<int>();
        while(!visited.ContainsKey(node))
        {
            visited[node]=path.Count;path.Add(node);
            node=jobs[node].After.First(id=>degree[id-1]>0)-1;
        }
        path.Add(node);
        var cycle=path.Skip(visited[node]).Reverse().Select(k=>(k+1).ToString());
        throw new InvalidDataException(L.T("Circular dependency","Циклична зависимост")+"   "+string.Join(" → ",cycle));
    }
    public static DateTime Work(DateTime d)=>new WorkWeek(new()).Work(d);
    public static DateTime Shift(DateTime d,int n){while(n-->0)d=Work(d.AddDays(1));return d;}
    public static bool Group(Job[] jobs,int i)=>i+1<jobs.Length&&jobs[i+1].Level>jobs[i].Level;
    public static int End(Job[] jobs,int i){int j=i+1;while(j<jobs.Length&&jobs[j].Level>jobs[i].Level)j++;return j;}
    public static Row[] Calculate(Job[] jobs,Prefs? prefs=null)
    {
        prefs??=new();prefs.Validate();
        int n=jobs.Length;if(n==0)return [];
        if(n>10000)throw new InvalidDataException(L.T("Maximum 10,000 tasks.","Максимум 10 000 задачи."));
        var cal=Schedule.Week(jobs[0] with{DayRule="Project default",Elapsed=false,Pattern=""},prefs);
        var rows=new Row[n];var origin=jobs.Min(j=>j.Earliest.Date);
        var axes=new Dictionary<string,Axis>();
        var clocks=new Axis[n];
        var degree=new int[n];var next=jobs.Select(_=>new List<(int Target,Edge Relation)>()).ToArray();
        var starts=new int[n];var late=new int[n];var depth=new int[n];
        var caps=Enumerable.Repeat(int.MaxValue,n).ToArray();
        var ready=new Queue<int>();var order=new List<int>();
        for(int i=0;i<n;i++)
        {
            var j=jobs[i];
            if(j.DayRule is not ("Project default" or "Calendar days" or "Working days")||j.StartOffset<0||j.StartOffset>=j.ShiftMinutes||j.ShiftStart is <0 or >1439||j.ShiftMinutes is <1 or >1440||j.ShiftStart+j.ShiftMinutes>1440||j.TailMinutes<0||j.TailMinutes>=j.ShiftMinutes||j.Elapsed&&(j.ShiftStart!=0||j.ShiftMinutes!=1440||j.Pauses.Length>0)||j.Plans.Length!=11||j.ActualStart>j.ActualFinish||j.ActualFinish!=null&&(j.ActualStart==null||j.Progress!=100)||
                j.ActualStart?.Year is <1900 or >9800||j.ActualFinish?.Year is <1900 or >9800||j.Deadline?.Year is <1900 or >9800||
                Math.Abs(((j.Deadline??j.Earliest)-j.Earliest).Days)>36525||j.Spent is <0 or >1000000000000m||j.Cost is <0 or >1000000000000m||
                j.Pattern!=""&&!System.Text.RegularExpressions.Regex.IsMatch(j.Pattern,"^[01]{7}$")||j.Pattern=="0000000"||
                j.Pauses.Length>100||j.Pauses.Any(p=>p.After<1||p.After>=j.Days||p.Gap is <1 or >10000)||
                j.Pauses.Length>1&&!j.Pauses.Select(p=>p.After).SequenceEqual(j.Pauses.Select(p=>p.After).Distinct().Order()))
                throw new InvalidDataException(L.T("Check tracking, calendar and splits on task ","Проверете отчета, календара и прекъсванията на задача ")+(i+1));
            if(j.Labels is {IsValid:false}||string.IsNullOrWhiteSpace(j.Name)||j.Days is <0 or >10000||j.Progress is <0 or >100||j.Level is <0 or >30||
               j.Level>(i==0?0:jobs[i-1].Level+1)||j.Earliest.Year is <1900 or >9800||j.BaseStart?.Year is <1900 or >9800||j.BaseFinish?.Year is <1900 or >9800||j.BaseStart>j.BaseFinish||Math.Abs(((j.BaseStart??j.Earliest)-j.Earliest).Days)>36525||Math.Abs(((j.BaseFinish??j.Earliest)-j.Earliest).Days)>36525||j.After.Length>1&&j.After.Distinct().Count()!=j.After.Length||
               j.Relations!=null&&!j.Relations.Select(e=>e.Id).SequenceEqual(j.After)||j.Color!=""&&!System.Text.RegularExpressions.Regex.IsMatch(j.Color,"^#[0-9a-fA-F]{6}$"))
                throw new InvalidDataException(L.T("Invalid task ","Невалидна задача ")+(i+1));
            if(Group(jobs,i)&&j.After.Length!=0)throw new InvalidDataException(L.T("Remove summary links first.","Първо премахнете връзките на обобщаващата задача."));
            if(Group(jobs,i))continue;
            var pattern=j.Pattern==""?prefs.Week:j.Pattern;
            string key=Schedule.EveryDay(j,prefs)?"elapsed":pattern;
            if(!axes.TryGetValue(key,out var axis))axes[key]=axis=new Axis(origin,Schedule.DaysFor(j,prefs));
            clocks[i]=axis;starts[i]=axis.Index(j.Earliest);
            if(j.Rule!="Flexible"&&j.Rule!="As late as possible")
            {
                if(j.Limit is not DateTime limit||limit.Year is <1900 or >9800||!Rules.Types.Contains(j.Rule))
                    throw new InvalidDataException(L.T("Check constraint date on task ","Проверете датата на ограничението за задача ")+(i+1));
                bool exact=j.Rule.StartsWith("Must"),upper=j.Rule.Contains("no later");
                if(exact&&!axis.Working(limit))throw new InvalidDataException(L.T("An exact date must be a working day.","Точната дата трябва да е работен ден."));
                int ix=upper?axis.Index(limit.AddDays(1))-1:axis.Index(limit);
                if(j.Rule.Contains("finish",StringComparison.OrdinalIgnoreCase))ix-=Math.Max(0,j.Span-1);
                if(!upper)starts[i]=Math.Max(starts[i],ix);
                if(exact||upper)caps[i]=ix;
            }
            foreach(var e in j.Edges)
            {
                int a=e.Id-1;
                if(a<0||a>=n||a==i||Group(jobs,a)||e.Type is not ("FS" or "FF" or "SS" or "SF")||e.Lag is <-10000 or >10000)
                    throw new InvalidDataException(L.T("Invalid link or summary predecessor for task ","Невалидна връзка или обобщаващ предшественик за задача ")+(i+1));
                next[a].Add((i,e));
            }
            if((degree[i]=j.After.Length)==0)ready.Enqueue(i);
        }
        if(prefs.Hourly||jobs.Any(j=>j.Intervals!=""||j.StartOffset!=0||j.Relations?.Any(e=>e.HourLag)==true))
            MinutePlan.Solve(jobs,prefs,clocks,degree,next,ready,rows);
        else
        {
        // Each task uses its own working-day index. Transfer link events through calendar dates.
        int Required(int i,int start,int target,Edge e)
        {
            var pred=jobs[i];var dest=jobs[target];var axis=clocks[target];
            bool finish=e.Type[0]=='F'&&pred.Days>0;
            int lag=e.Percentage?(int)Math.Round(e.Lag*pred.Days/100d,MidpointRounding.AwayFromZero):e.Lag;
            // On a shared calendar each extra working day shifts both events by one index.
            if(axis==clocks[i])return start+(finish?pred.Span:0)+lag-(e.Type[1]=='F'?dest.Span:0);
            DateTime d=clocks[i].At(start+(finish?pred.Span-1:0));
            int k=axis.Index(d.AddDays(finish?1:0));
            if(finish&&e.Type[1]=='F'&&dest.Days>0&&!axis.Working(d))k++;
            return k+lag-(e.Type[1]=='F'?dest.Span:0);
        }
        var end=origin;
        while(ready.TryDequeue(out int i))
        {
            order.Add(i);
            var d=clocks[i].At(starts[i]+Math.Max(0,jobs[i].Span-1)).AddDays(jobs[i].Days==0?0:1);
            if(end<d)end=d;
            foreach(var (target,e) in next[i])
            {
                depth[target]=Math.Max(depth[target],depth[i]+1);
                starts[target]=Math.Max(starts[target],Required(i,starts[i],target,e));
                if(--degree[target]==0)ready.Enqueue(target);
            }
        }
        CheckCycles(jobs,degree);
        if(prefs.Target is DateTime targetDate)end=targetDate.Date.AddDays(1);
        int Latest(int i,int allowed,int[] bounds)
        {
            int lo=starts[i],hi=allowed;
            foreach(var (target,e) in next[i])
            {
                if(hi<=lo)break;
                if(clocks[i]==clocks[target]){
                    hi=Math.Max(lo,Math.Min(hi,bounds[target]-Required(i,0,target,e)));
                    continue;
                }
                int left=lo;
                while(left<hi)
                {
                    int mid=(left+hi+1)/2;
                    if(Required(i,mid,target,e)<=bounds[target])left=mid;else hi=mid-1;
                }
            }
            return hi;
        }
        foreach(int i in order.AsEnumerable().Reverse())
        {
            var j=jobs[i];int max=clocks[i].Index(end)-j.Span;
            if(j.Days==0&&(prefs.Target!=null||!clocks[i].Working(end)))max--;
            late[i]=Latest(i,Math.Min(caps[i],max),late);
            if(late[i]<starts[i])throw new InvalidDataException(L.T("Date conflict on task ","Конфликт на датите за задача ")+(i+1));
        }
        var asOf=prefs.StatusDate??prefs.CurrentDate??DateTime.Today;
        foreach(int i in order)
        {
            var j=jobs[i];var axis=clocks[i];
            if(j.Rule=="As late as possible"||prefs.Target!=null&&j.Rule=="Flexible")starts[i]=late[i];
            foreach(var (target,e) in next[i])starts[target]=Math.Max(starts[target],Required(i,starts[i],target,e));
            var s=axis.At(starts[i]);var finish=axis.At(starts[i]+Math.Max(0,j.Span-1));
            int done=asOf<s?0:asOf>=finish?j.Span:axis.Index(asOf.AddDays(1))-starts[i];
            var breaks=new List<(DateTime,DateTime)>();int gap=0,work=done;
            foreach(var p in j.Pauses)
            {
                int pos=p.After+gap;
                breaks.Add((axis.At(starts[i]+pos),axis.At(starts[i]+pos+p.Gap-1)));
                work-=Math.Clamp(done-pos,0,p.Gap);gap+=p.Gap;
            }
            rows[i]=new(i+1,j,s,finish,late[i]-starts[i]){
                LateStart=axis.At(late[i]),LateFinish=axis.At(late[i]+Math.Max(0,j.Span-1)),
                AsOf=asOf,Threshold=prefs.Threshold,Depth=depth[i],Breaks=breaks.ToArray(),
                Expected=j.Days==0?(s<=asOf?100:0):Shifts.Expected(j,work),Successors=next[i].Select(x=>x.Target+1).ToArray()};
        }
        foreach(int i in order)rows[i]=rows[i] with{FreeSlack=Latest(i,late[i],starts)-starts[i]};
        }
        for(int i=n-1;i>=0;i--)if(Group(jobs,i))
        {
            var leaves=rows[(i+1)..End(jobs,i)].Where(r=>!r.Summary).ToArray();
            var s=leaves.Min(r=>r.Start);var f=leaves.Max(r=>r.Finish);
            int weight=leaves.Sum(r=>r.Job.Days);
            int p=(int)Math.Round(weight==0?leaves.Average(r=>r.Job.Progress):leaves.Sum(r=>(double)r.Job.Days*r.Job.Progress)/weight);
            rows[i]=new(i+1,jobs[i] with{Progress=p,Days=cal.Count(s,f),Spent=leaves.All(x=>x.Job.Spent.HasValue)?leaves.Sum(x=>x.Job.Spent):null,Cost=leaves.Sum(x=>x.Job.Cost)},s,f,0,true){ClockStart=leaves.Min(x=>x.ClockStart),ClockFinish=leaves.Max(x=>x.ClockFinish)};
        }
        for(int i=0;i<n;i++)if(jobs[i].Plans[prefs.Slot] is Snapshot baseline)
            rows[i]=rows[i] with{ReferenceCost=baseline.Cost,Reference=baseline};
        int[] levels=new int[32];
        foreach(var r in rows){int l=r.Job.Level;levels[l]++;Array.Clear(levels,l+1,31-l);r.Wbs=l==0?levels[0].ToString():string.Join(".",levels.Take(l+1));}
        var expression=Calculation.Parse(prefs);
        foreach(var row in rows)Calculation.Apply(row,prefs,expression);
        return rows;
    }
}
