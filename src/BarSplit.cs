namespace OrclGANTT;

internal static class BarSplit
{
    // Both endpoints are dates in the chart. The resume date is excluded from a new pause.
    internal static Job? Preview(Row row,Prefs settings,DateTime from,DateTime to,out string label)
    {
        label="";
        var job=row.Job;
        if(row.Summary||job.Elapsed||job.Days<2||row.ClockStart!=null||from<row.Start||from>row.Finish)return null;
        var week=Schedule.Week(job,settings);
        int gapIndex=Array.FindIndex(row.Breaks,b=>from>=b.From&&from<=b.To);
        var pauses=job.Pauses.ToList();
        int position=week.Count(row.Start,from.AddDays(-1));
        for(int i=0;i<row.Breaks.Length;i++)
            if(row.Breaks[i].To<from)position-=job.Pauses[i].Gap;
        int gap;
        if(gapIndex>=0)
        {
            var old=pauses[gapIndex];
            pauses.RemoveAt(gapIndex);
            if(to<row.Start||to>row.Finish)return null;
            if(to>=row.Breaks[gapIndex].From&&to<=row.Breaks[gapIndex].To)return null;
            int delta=to<from?-week.Count(to,from.AddDays(-1)):week.Count(from,to.AddDays(-1));
            position=old.After+delta;gap=old.Gap;
            if(to==row.Start||to==row.Finish)
            {
                label=L.T("Join segments","Съедини частите");
                return job with{Pauses=pauses.ToArray()};
            }
        }
        else
        {
            if(!week.Working(from)||to<=from||position<1||position>=job.Days||pauses.Count>=100)return null;
            gap=week.Count(from,to.AddDays(-1));
        }
        if(position<1||position>=job.Days||gap is <1 or >10000||pauses.Any(p=>p.After==position))return null;
        pauses.Add(new Pause(position,gap));
        label=L.T($"After day {position} · {gap} d break",$"След ден {position} · пауза {gap} д");
        return job with{Pauses=pauses.OrderBy(p=>p.After).ToArray()};
    }
}
