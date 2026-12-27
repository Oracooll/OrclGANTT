using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace OrclGANTT;
internal record Metrics(decimal Budget,decimal Planned,decimal Earned,decimal? Actual)
{
    internal decimal? Cpi=>Actual>0?Earned/Actual:null;
    internal decimal? Spi=>Planned>0?Earned/Planned:null;
    internal decimal? Forecast=>Earned>0&&Actual>0?Budget*Actual/Earned:null;
    internal static Metrics For(Job job,Snapshot baseline,DateTime date)
    {
        int span=Math.Max(1,(baseline.Finish-baseline.Start).Days+1);
        decimal part=Math.Clamp((date-baseline.Start).Days+1,0,span)/(decimal)span;
        return new(baseline.Cost,baseline.Cost*part,baseline.Cost*job.Progress/100,job.Spent);
    }
}
public partial class MainWindow
{
    void Finance()
    {
        var p=Plan.Settings;
        var panel=new StackPanel{Width=1000};
        var tasks=Plan.Rows.Where(x=>!x.Summary).ToArray();
        var rows=tasks.Where(x=>x.Job.Plans[p.Slot]!=null).Select(x=>(Task:x,M:Metrics.For(x.Job,x.Job.Plans[p.Slot]!,p.StatusDate??p.CurrentDate??DateTime.Today))).ToArray();
        panel.Children.Add(LabelOf(L.Tr("Baseline")+" "+p.Slot+"    •    "+rows.Length+" / "+tasks.Length+" "+L.T("tasks with a saved budget","задачи със запазен бюджет"),16,true));
        panel.Children.Add(LabelOf(L.T("PV spreads baseline cost evenly across calendar days. EV uses reported progress. Enter actual costs in Tracking → Details. A dash means unavailable.",
            "PV разпределя бюджета равномерно по календарни дни. EV отчита напредъка. Въведете реалните разходи в Отчитане → Детайли. Тире означава липса на данни.")));
        void Line(string name,Metrics? m,Row? row=null)
        {
            string N(decimal? n)=>n?.ToString("N2")??"—";
            string[] cells=m==null?[L.Tr("Name"),L.Tr("Budget"),"PV","EV","AC","CV","SV","CPI","SPI","EAC"]:
                [name,N(m.Budget),N(m.Planned),N(m.Earned),N(m.Actual),N(m.Earned-m.Actual),N(m.Earned-m.Planned),N(m.Cpi),N(m.Spi),N(m.Forecast)];
            var line=new StackPanel{Orientation=Orientation.Horizontal,Background=row==null?Ice:Brushes.White};
            for(int i=0;i<cells.Length;i++){
                var cell=LabelOf(cells[i],13,row==null,i==0?Sea:Navy);cell.Width=i==0?162:76;
                if(i>0)cell.TextAlignment=TextAlignment.Right;
                line.Children.Add(cell);
            }
            if(row!=null){line.Cursor=System.Windows.Input.Cursors.Hand;line.MouseLeftButtonUp+=(_,_)=>Jump(row,line);}
            panel.Children.Add(line);
        }
        Line("",null);
        if(rows.Length>0)Line(L.Tr("Totals"),new(rows.Sum(x=>x.M.Budget),rows.Sum(x=>x.M.Planned),rows.Sum(x=>x.M.Earned),rows.All(x=>x.M.Actual.HasValue)?rows.Sum(x=>x.M.Actual):null));
        foreach(var x in rows)Line(x.Task.Job.Name,x.M,x.Task);
        Report("Earned value",panel).ShowDialog();
    }
}
