using System.Windows;
using System.Windows.Controls;
namespace OrclGANTT;
public partial class MainWindow
{
    void EditJob(int days,bool insert=false,bool below=false,bool notesOnly=false)
    {
        int i=days<0||insert?Index:Plan.Jobs.Length;if(i<0)return;
        var job=days<0?Plan.Jobs[i]:new Job("",DefaultStart,days,0,[]){Level=insert?Plan.Jobs[i].Level:0};
        if(notesOnly)
        {
            var dialog=new Form(this,"Notes");
            dialog.Hint(job.Name);
            var body=dialog.Text("Notes",job.Notes);
            body.AcceptsReturn=true;
            body.TextWrapping=TextWrapping.Wrap;
            body.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
            body.Height=230;
            dialog.Loaded+=(_,_)=>{body.Focus();body.CaretIndex=body.Text.Length;};
            dialog.ShowForm(()=>{if(job.Notes!=body.Text){Plan.Change(i,job with{Notes=body.Text});Refresh(i);}});
            return;
        }
        if(below)i=Calendar.End(Plan.Jobs,i);
        var f=new Form(this,days<0?"Edit":"Add task");
        var name=f.Text("Name",job.Name);f.Loaded+=(_,_)=>{name.Focus();name.SelectAll();};
        bool summary=days<0&&Plan.Rows[i].Summary;
        var date=f.Field(L.T("Earliest start","Най-ранно начало"),new DatePicker{SelectedDate=job.Earliest});
        var duration=f.Text("Days",job.Days.ToString());var progress=f.Text("Progress",job.Progress.ToString());
        var links=f.Text("Links",string.Join(", ",job.Edges.Select(e=>e.ToString())));
        if(summary){duration.IsEnabled=date.IsEnabled=progress.IsEnabled=links.IsEnabled=false;duration.Text=Plan.Rows[i].Job.Days.ToString();progress.Text=Plan.Rows[i].Percent.TrimEnd('%');date.SelectedDate=Plan.Rows[i].Start;}
        f.Hint(L.T("0 days = milestone. Links: 2FS, 3SS+1, 4FF-2, 5SF, 6FS-50%, 7FS+2h. Use h for hours or omit the unit for working days.","0 дни = етап. Връзки: 2FS, 3SS+1, 4FF-2, 5SF, 6FS-50%, 7FS+2h. Използвайте h за часове или число без единица за работни дни."));
        var rule=f.Pick("Constraint",job.Rule,Rules.Types);
        var limit=f.Field("Constraint date",new DatePicker{SelectedDate=job.Limit});
        rule.IsEnabled=limit.IsEnabled=!summary;
        f.Hint(L.T("The earliest start still applies. Exact dates must be working days.","Най-ранното начало остава в сила. Точните дати трябва да са работни дни."));
        var dayRule=f.Pick("Count days",job.DayRule,DayRules);dayRule.IsEnabled=!summary;
        var deadline=f.Field("Deadline",new DatePicker{SelectedDate=job.Deadline,IsEnabled=!summary});
        var cost=f.Text("Fixed cost",job.Cost.ToString());cost.IsEnabled=!summary;
        var actual=f.Field("Actual start",new DatePicker{SelectedDate=job.ActualStart,IsEnabled=!summary});
        var completed=f.Field("Actual finish",new DatePicker{SelectedDate=job.ActualFinish,IsEnabled=!summary});
        var spent=f.Text("Actual cost",job.Spent?.ToString()??"");spent.IsEnabled=!summary;
        var offset=f.Text(L.T("Minutes into shift","Минути след начало на смяната"),job.StartOffset.ToString());offset.IsEnabled=!summary;
        if(days<0&&!summary){
            var row=Plan.Rows[i];
            f.Hint($"{L.Tr("Start")}  {row.Start:dd.MM.yyyy}  {row.Text("Start time")}      {L.Tr("Finish")}  {row.Finish:dd.MM.yyyy}  {row.Text("Finish time")}");
        }
        var color=f.Text(L.T("Bar colour (#RRGGBB)","Цвят (#RRGGBB)"),job.Color);
        var notes=f.Text("Notes",job.Notes);notes.AcceptsReturn=true;notes.Height=70;notes.TextWrapping=TextWrapping.Wrap;notes.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
        var custom=Rules.Extra.Select(k=>f.Text(Header(k),new Row(0,job,default,default).Text(k))).ToArray();
        f.ShowForm(()=>{
            var selected=(string)rule.SelectedValue;
            var value=job with{Deadline=deadline.SelectedDate,Cost=Rules.Numeric(cost.Text),Rule=summary?"Flexible":selected,Limit=summary||selected is "Flexible" or "As late as possible"?null:limit.SelectedDate,
                Text1=custom[0].Text,Text2=custom[1].Text,Text3=custom[2].Text,Number=Rules.Numeric(custom[3].Text),Name=name.Text.Trim(),Notes=notes.Text,Color=color.Text.Trim()};
            if(!summary)value=(value with{DayRule=(string)dayRule.SelectedValue,StartOffset=int.Parse(offset.Text),Spent=string.IsNullOrWhiteSpace(spent.Text)?null:Rules.Numeric(spent.Text),ActualStart=actual.SelectedDate,ActualFinish=completed.SelectedDate,Days=int.Parse(duration.Text),Progress=completed.SelectedDate!=null?100:int.Parse(progress.Text.TrimEnd('%')),Earliest=date.SelectedDate??throw new FormatException(L.T("Choose a date.","Изберете дата."))}).Link(links.Text);
            if(days<0)Plan.Change(i,value);
            else if(insert)Plan.Insert(i,value);
            else Plan.Set([..Plan.Jobs,value]);
            Refresh(i);GoToTask();
        });
    }
}
