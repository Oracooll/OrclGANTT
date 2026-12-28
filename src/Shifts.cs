using System.Globalization;
namespace OrclGANTT;
internal static class Shifts
{
    internal static int Minutes(Job j)=>j.Days==0?0:j.Days*j.ShiftMinutes-(j.TailMinutes==0?0:j.ShiftMinutes-j.TailMinutes);
    internal static decimal Hours(Job j)=>Minutes(j)/60m;
    internal static int Expected(Job j,int days)=>days>=j.Days?100:(int)(100L*days*j.ShiftMinutes/Minutes(j));
    internal static string Time(int minutes)=>$"{minutes/60:00}:{minutes%60:00}";
    internal static Job Assign(Job j,decimal hours,int start,decimal shift,bool elapsed)
    {
        if(elapsed){start=0;shift=24;}
        int total=decimal.ToInt32(Math.Round(hours*60)),length=decimal.ToInt32(Math.Round(shift*60));
        if(hours<0||hours>0&&total==0||length is <1 or >1440||start<0||start+length>1440||elapsed&&j.Pauses.Length>0)
            throw new FormatException(L.T("Check duration and shift. Remove splits before selecting elapsed time.","Проверете продължителността и смяната. Премахнете паузите преди непрекъснат режим."));
        return j with{StartOffset=start==j.ShiftStart&&length==j.ShiftMinutes?j.StartOffset:0,ShiftStart=start,ShiftMinutes=length,TailMinutes=total%length,Days=(total+length-1)/length,Elapsed=elapsed};
    }
}
public partial class MainWindow
{
    void WorkingTime()
    {
        int i=Index;
        if(i<0||Plan.Rows[i].Summary)throw new InvalidOperationException(L.T("Choose an individual task.","Изберете отделна задача."));
        var job=Plan.Jobs[i];var f=new Form(this,"Working time");
        f.Hint(job.Name);
        var hours=f.Text("Hours",Shifts.Hours(job).ToString("0.####"));
        var start=f.Text("Shift start",Shifts.Time(job.ShiftStart));
        var length=f.Text("Shift hours",(job.ShiftMinutes/60m).ToString("0.####"));
        var elapsed=f.Check("Elapsed",job.Elapsed);
        var intervals=f.Text(L.T("Working intervals","Работни интервали"),job.Intervals);
        intervals.AcceptsReturn=true;intervals.Height=100;intervals.VerticalScrollBarVisibility=System.Windows.Controls.ScrollBarVisibility.Auto;
        f.Hint(L.T("Optional. One rule per line for working days. Date overrides weekday (1 Monday – 7 Sunday), then *. Shift hours define one day of effort. Empty uses the original shift.",
            "По желание. По едно правило на ред за работните дни. Датата има предимство пред деня (1 понеделник – 7 неделя), после *. Часовете на смяната определят един ден труд. Празно поле запазва обичайната смяна.")+
            "\n*=08:00-12:00,13:00-17:00\n5=08:00-14:00\n2027-01-07=09:00-12:00");
        var show=f.Check("Show columns",true);
        f.ShowForm(()=>{
            bool continuous=elapsed.IsChecked==true;
            int minutes=continuous?0:(int)TimeOnly.ParseExact(start.Text,"HH:mm",CultureInfo.InvariantCulture).ToTimeSpan().TotalMinutes;
            var jobs=(Job[])Plan.Jobs.Clone();
            jobs[i]=Shifts.Assign(job,Rules.Numeric(hours.Text),minutes,continuous?24:Rules.Numeric(length.Text),continuous) with{Intervals=intervals.Text.Trim()};
            var cols=Plan.Settings.Columns;
            if(show.IsChecked==true)foreach(var key in new[]{"Hours","Start time","Finish time","Elapsed"})
                if(!Fields.Parse(cols).Any(c=>c.Key==key))cols+=","+key+":105";
            Plan.Set(jobs,false,Plan.Settings with{Columns=cols});Refresh(i);
        });
    }
}
