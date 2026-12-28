using System.IO;
namespace OrclGANTT;

// Positions are working minutes in each task's own calendar. An interval's
// exclusive end belongs to the previous shift when it lands on a boundary.
internal static class MinutePlan
{
    internal static void Solve(Job[] jobs,Prefs prefs,Axis[] clocks,int[] degree,
        List<(int Target,Edge Relation)>[] next,Queue<int> ready,Row[] rows)
    {
        int n=jobs.Length;
        var begin=new int[n];var late=new int[n];var depth=new int[n];
        var limit=Enumerable.Repeat(int.MaxValue,n).ToArray();
        var span=new int[n];var order=new List<int>();
        var periods=new Intervals?[n];
        var shared=new Dictionary<(Axis,string,int,int),Intervals>();
        for(int i=0;i<n;i++){
            var job=jobs[i];
            if(job.Intervals==""||Calendar.Group(jobs,i))continue;
            if(job.Elapsed)throw new FormatException(L.T("Elapsed tasks cannot have working intervals.","Непрекъснатите задачи не могат да имат работни интервали."));
            var key=(clocks[i],job.Intervals,job.ShiftStart,job.ShiftMinutes);
            if(!shared.TryGetValue(key,out var schedule))shared[key]=schedule=new Intervals(job,clocks[i]);
            periods[i]=schedule;
        }
        int DayStart(int i,DateTime d)=>periods[i]?.Start(d)??clocks[i].Index(d)*jobs[i].ShiftMinutes;
        DateTime At(int i,int pos,bool end=false)
        {
            if(periods[i] is Intervals calendar)return calendar.At(pos,end);
            var j=jobs[i];int length=j.ShiftMinutes;
            int k=end&&pos>0?pos-1:pos;
            return clocks[i].At(k/length).AddMinutes(j.ShiftStart+pos%length+
                (k!=pos&&pos%length==0?length:0));
        }
        // Minimum position for an event at or after d. For a finish in
        // a closed period the first valid finish is one minute into the next shift.
        int Position(int i,DateTime d,bool finish)
        {
            if(periods[i] is Intervals calendar)return calendar.Position(d,finish);
            var j=jobs[i];int length=j.ShiftMinutes;
            var axis=clocks[i];int day=axis.Index(d);
            int offset=axis.Working(d)?(int)d.TimeOfDay.TotalMinutes-j.ShiftStart:-1;
            if(d.TimeOfDay==TimeSpan.Zero&&j.ShiftStart+length==1440&&axis.Working(d.AddDays(-1))&&finish)
                return day*length;
            return day*length+Math.Clamp(offset,0,length)+(finish&&(offset<=0||offset>length)?1:0);
        }
        int Required(int i,int pos,int t,Edge edge)
        {
            bool fromEnd=edge.Type[0]=='F'&&span[i]>0;
            bool toEnd=edge.Type[1]=='F'&&span[t]>0;
            var date=At(i,pos+(fromEnd?span[i]:0),fromEnd);
            long lag=edge.Percentage?(long)Math.Round((double)edge.Lag*Shifts.Minutes(jobs[i])/100,MidpointRounding.AwayFromZero):
                edge.Lag*(edge.HourLag?60:jobs[t].ShiftMinutes);
            long result=Position(t,date,toEnd&&lag==0)+lag-(toEnd?span[t]:0);
            return (int)Math.Clamp(result,0,60000000);
        }
        InvalidDataException Conflict(int i)=>new(L.T("Date conflict on task ","Конфликт на датите за задача ")+(i+1));
        for(int i=0;i<n;i++)
        {
            if(Calendar.Group(jobs,i))continue;
            var j=jobs[i];int length=j.ShiftMinutes;
            span[i]=Shifts.Minutes(j)+j.Pauses.Sum(p=>p.Gap)*length;
            begin[i]=DayStart(i,j.Earliest)+j.StartOffset;
            if(j.Rule is "Flexible" or "As late as possible")continue;
            var d=j.Limit!.Value.Date;
            bool exact=j.Rule.StartsWith("Must");
            int adjust=j.Rule.Contains("finish",StringComparison.OrdinalIgnoreCase)?Math.Max(0,span[i]-1):0;
            int lower=DayStart(i,d)-adjust,upper=DayStart(i,d.AddDays(1))-1-adjust;
            if(exact||!j.Rule.Contains("no later"))begin[i]=Math.Max(begin[i],lower);
            if(exact||j.Rule.Contains("no later"))limit[i]=upper;
        }
        DateTime end=DateTime.MinValue;
        while(ready.TryDequeue(out int i))
        {
            order.Add(i);
            if(begin[i]>limit[i])throw Conflict(i);
            var d=At(i,begin[i]+span[i],span[i]>0);
            if(end<d)end=d;
            foreach(var (target,edge) in next[i])
            {
                depth[target]=Math.Max(depth[target],depth[i]+1);
                begin[target]=Math.Max(begin[target],Required(i,begin[i],target,edge));
                if(--degree[target]==0)ready.Enqueue(target);
            }
        }
        Calendar.CheckCycles(jobs,degree);
        if(prefs.Target is DateTime targetDate)end=targetDate.Date.AddDays(1);
        int Latest(int i,int cap,int[] bounds)
        {
            int lo=begin[i],hi=cap;
            foreach(var (t,edge) in next[i])
            {
                int left=lo;
                while(left<hi)
                {
                    int mid=left+(hi-left+1)/2;
                    if(Required(i,mid,t,edge)<=bounds[t])left=mid;else hi=mid-1;
                }
            }
            return hi;
        }
        foreach(int i in order.AsEnumerable().Reverse())
        {
            int last=Position(i,end,false);
            if(span[i]==0&&(prefs.Target!=null||At(i,last)>end))last--;
            late[i]=Latest(i,Math.Min(limit[i],last-span[i]),late);
            if(late[i]<begin[i])throw Conflict(i);
        }
        var status=prefs.StatusDate??prefs.CurrentDate??DateTime.Today;
        foreach(int i in order)
        {
            var j=jobs[i];int length=j.ShiftMinutes;
            if(j.Rule=="As late as possible"||prefs.Target!=null&&j.Rule=="Flexible")begin[i]=late[i];
            foreach(var (t,edge) in next[i])begin[t]=Math.Max(begin[t],Required(i,begin[i],t,edge));
            var start=At(i,begin[i]);var finish=At(i,begin[i]+span[i],span[i]>0);
            int done=status.Date<start.Date?0:status.Date>=finish.Date?span[i]:
                Math.Clamp(DayStart(i,status.Date.AddDays(1))-begin[i],0,span[i]);
            int gap=0,work=done;
            var pauses=new List<(DateTime,DateTime)>();
            int progress=(int)Math.Round(Shifts.Minutes(j)*j.Progress/100d);
            foreach(var p in j.Pauses)
            {
                int pos=p.After*length+gap;
                pauses.Add((At(i,begin[i]+pos),At(i,begin[i]+pos+p.Gap*length,true)));
                if(progress>pos)progress+=p.Gap*length;
                work-=Math.Clamp(done-pos,0,p.Gap*length);gap+=p.Gap*length;
            }
            int slack=late[i]-begin[i];
            DateTime LastDay(DateTime d)=>span[i]==0?d.Date:d.AddTicks(-1).Date;
            rows[i]=new(i+1,j,start.Date,LastDay(finish),slack/length){
                ClockStart=start,ClockFinish=finish,ProgressAt=At(i,begin[i]+progress,progress>0),
                SlackMinutes=slack,LateStart=At(i,late[i]).Date,LateFinish=LastDay(At(i,late[i]+span[i],span[i]>0)),
                AsOf=status,Threshold=prefs.Threshold,Depth=depth[i],Breaks=pauses.ToArray(),
                Expected=j.Days==0?(start.Date<=status?100:0):(int)(100L*work/Shifts.Minutes(j)),
                Successors=next[i].Select(x=>x.Target+1).ToArray()};
        }
        foreach(int i in order){
            int free=Latest(i,late[i],begin)-begin[i];
            rows[i]=rows[i] with{FreeSlack=free/jobs[i].ShiftMinutes,FreeMinutes=free};
        }
    }
}
