using System.Windows;
using System.Windows.Controls;
namespace OrclGANTT;
public partial class MainWindow
{
    void EditJob(int days,bool insert=false)
    {
        int i=days<0||insert?Index:Plan.Jobs.Length;if(i<0)return;
        var job=days<0?Plan.Jobs[i]:new Job("",Plan.Rows.Length==0?DateTime.Today:Plan.Rows.Min(r=>r.Start),days,0,[]){Level=insert?Plan.Jobs[i].Level:0};
        var f=new Form(this,days<0?"Edit":"Add task");
        var name=f.Text("Name",job.Name);f.Loaded+=(_,_)=>{name.Focus();name.SelectAll();};
        bool summary=days<0&&Plan.Rows[i].Summary;
        var date=f.Field(L.T("Earliest start","Най-ранно начало"),new DatePicker{SelectedDate=job.Earliest});
        var duration=f.Text("Days",job.Days.ToString());var progress=f.Text("Progress",job.Progress.ToString());
        var links=f.Text("Links",string.Join(", ",job.Edges.Select(e=>e.ToString())));
        if(summary){duration.IsEnabled=date.IsEnabled=progress.IsEnabled=links.IsEnabled=false;duration.Text=Plan.Rows[i].Job.Days.ToString();progress.Text=Plan.Rows[i].Percent.TrimEnd('%');date.SelectedDate=Plan.Rows[i].Start;}
        f.Hint(L.T("0 days = milestone. Links: 2FS, 3SS+1, 4FF-2, 5SF. Lag is in working days.","0 дни = етап. Връзки: 2FS, 3SS+1, 4FF-2, 5SF. Отместването е в работни дни."));
        var color=f.Text(L.T("Bar colour (#RRGGBB)","Цвят (#RRGGBB)"),job.Color);
        var notes=f.Text("Notes",job.Notes);notes.AcceptsReturn=true;notes.Height=70;notes.TextWrapping=TextWrapping.Wrap;notes.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
        f.ShowForm(()=>{
            var value=job with{Name=name.Text.Trim(),Notes=notes.Text,Color=color.Text.Trim()};
            if(!summary)value=(value with{Days=int.Parse(duration.Text),Progress=int.Parse(progress.Text.TrimEnd('%')),Earliest=date.SelectedDate??throw new FormatException(L.T("Choose a date.","Изберете дата."))}).Link(links.Text);
            if(days<0)Plan.Change(i,value);
            else if(insert)Plan.Insert(i,value);
            else Plan.Set([..Plan.Jobs,value]);
            Refresh(i);GoToTask();
        });
    }
}
