using System.Windows;
using System.Windows.Controls;
using System.IO;
using Microsoft.Win32;

namespace OrclGANTT;
public static class Schedule
{
    internal static DateTime First(Row r)=>new[]{r.Start,r.Job.BaseStart??r.Start,r.Job.Deadline??r.Start}.Min();
    internal static DateTime Last(Row r)=>new[]{r.Finish,r.Job.BaseFinish??r.Finish,r.Job.Deadline??r.Finish}.Max();
    internal static WorkWeek Week(Job job,Prefs prefs)=>new(job.Elapsed?prefs with{Week="1111111",Holidays=[]}:job.Pattern==""?prefs:prefs with{Week=job.Pattern});
    internal static Pause[] ParseBreaks(string value)=>value.Split(',',StringSplitOptions.RemoveEmptyEntries).Select(x=>{
        var parts=x.Split('+');if(parts.Length!=2)throw new FormatException(L.T("Use 2+3, 5+1.","Използвайте 2+3, 5+1."));
        return new Pause(int.Parse(parts[0]),int.Parse(parts[1]));
    }).OrderBy(p=>p.After).ToArray();
    internal static Job[] Series(string name,DateTime start,int days,int count,int every,string unit)
    {
        if(count is <2 or >1000||every is <1 or >365||string.IsNullOrWhiteSpace(name))throw new FormatException(L.T("Use a name and 2–1000 occurrences.","Въведете име и 2–1000 повторения."));
        var tasks=new List<Job>{new(name,start,1,0,[])};
        for(int i=0;i<count;i++)
        {
            var d=unit switch{"Daily"=>start.AddDays(i*every),"Weekly"=>start.AddDays(i*every*7),"Monthly"=>start.AddMonths(i*every),_=>start.AddYears(i*every)};
            tasks.Add(new Job(name+" · "+(i+1),d,days,0,[]){Level=1});
        }
        return tasks.ToArray();
    }
    internal static Job Resume(Row r,DateTime date,Prefs prefs)
    {
        var j=r.Job;
        if(r.Summary||j.Progress==100||r.Start>=date)return j;
        if(j.Progress==0||j.Days<2)return j with{Earliest=date};
        int completed=Math.Clamp((int)Math.Round(j.Progress*j.Days/100d),1,j.Days-1);
        var week=Week(j,prefs);
        int gap=week.Count(r.Start,date.AddDays(-1))-completed-j.Pauses.Where(p=>p.After<=completed).Sum(p=>p.Gap);
        if(gap<=0)return j;
        var pauses=j.Pauses.ToList();var k=pauses.FindIndex(p=>p.After==completed);
        if(k<0)pauses.Add(new(completed,gap));else pauses[k]=new(completed,pauses[k].Gap+gap);
        return j with{Pauses=pauses.OrderBy(p=>p.After).ToArray()};
    }
    internal static Job[] MoveStart(Job[] jobs,int delta)
    {
        if(jobs.Any(j=>j.ActualStart!=null||j.ActualFinish!=null))throw new InvalidOperationException(L.T("Use a template to reschedule a project with actual dates.","При въведени реални дати използвайте шаблон за нов график."));
        return jobs.Select(j=>j with{Earliest=j.Earliest.AddDays(delta),Limit=j.Limit?.AddDays(delta),Deadline=j.Deadline?.AddDays(delta)}).ToArray();
    }
    internal static Job[] Template(Row[] rows,DateTime date)
    {
        int move=(date.Date-rows.Min(r=>r.Start)).Days;
        return rows.Select(r=>r.Job with{Progress=0,ActualStart=null,ActualFinish=null,Source="",Spent=null,BaseStart=null,BaseFinish=null,Plans=new Snapshot?[11],
            Earliest=r.Job.Earliest.AddDays(move),Deadline=r.Job.Deadline?.AddDays(move),Limit=r.Job.Limit?.AddDays(move),Fold=false}).ToArray();
    }
}
public partial class MainWindow
{
    void AddPlanningTools()
    {
        Group(Tracking,"Schedule",("Project options",0xE713,OptionsDialog),("Details",0xE70F,Track),("Recurring",0xE895,Repeat));
        Group(Tracking,"Status",("Update tasks",0xE73E,()=>UpdateProgress(false)),("Reschedule",0xE72A,()=>UpdateProgress(true)));
        Group(Tracking,"Baseline",("Baseline slot",0xE8DA,Slots),("Set snapshot",0xE74E,()=>Baseline(false)),("Compare",0xE8EF,Compare));
        Group(Formats,"Grid",("Formula",0xE943,EditFormula));
        Group(Reports,"Budget",("Earned value",0xE9D2,Finance));
        Group(Reports,"My report",("Design report",0xE70F,DesignTable),("My report",0xE8A1,ShowTable));
        Group(Projects,"Subprojects",("Link project",0xE71B,()=>SourceProject(false)),("Refresh source",0xE72C,()=>SourceProject(true)),("Detach",0xE711,DetachSource));
        Group(Tracking,"Schedule",("Working time",0xE823,WorkingTime));
        Group(Projects,"Automation",("Check project",0xE73E,InspectPlan));
        Group(Reports,"Report",("Statistics",0xE9D2,Stats),("Group by",0xE8A1,Grouped),("Network",0xE8CE,Network),("Calendar view",0xE787,MonthView));
        Group(Reports,"Tables",("Tracking table",0xE9D5,()=>Preset(0)),("Schedule table",0xE823,()=>Preset(1)),("Cost table",0xE8A1,()=>Preset(2)));
        Group(Files,"Templates",("Save template",0xE74E,()=>ProjectTemplate(true)),("From template",0xE8DA,()=>ProjectTemplate(false)),("Copy project",0xE8C8,Append));
    }
    void OptionsDialog()
    {
        var s=Plan.Settings;var f=new Form(this,"Project options");
        var original=Plan.Rows.Length==0?DateTime.Today:Plan.Rows.Min(r=>r.Start);
        var start=f.Field("Project start",new DatePicker{SelectedDate=original,IsEnabled=Plan.Rows.Length>0});
        var status=f.Field("Status date",new DatePicker{SelectedDate=s.StatusDate});
        var hourly=f.Check("Hourly scheduling",s.Hourly);
        f.Hint(L.T("Hourly links (1FS+2h) also enable minute precision across the project.","Връзки с часове (1FS+2h) също включват точност до минута за целия проект."));
        var line=f.Check("Progress line",s.ProgressLine);
        var threshold=f.Text("Critical threshold",s.Threshold.ToString());
        var target=f.Field("Project finish",new DatePicker{SelectedDate=s.Target});
        f.Hint(L.T("Leave finish blank to schedule forward. A finish date schedules flexible tasks as late as possible. Earliest starts still apply. The critical threshold is in working days.","Без крайна дата планирането е напред. При зададен край свободните задачи се планират възможно най-късно. Най-ранните начални дати се запазват. Критичният резерв е в работни дни."));
        f.Hint(L.T("Changing start shifts task dates, constraints and deadlines. Baselines stay fixed.","Промяна на началото измества задачите, ограниченията и крайните срокове. Базовите планове остават фиксирани."));
        f.ShowForm(()=>{
            int delta=((start.SelectedDate??original)-original).Days;
            if(delta!=0&&target.SelectedDate!=null)throw new FormatException(L.T("Clear the finish target before moving start.","Изчистете целевия край преди преместване на началото."));
            int i=Index;
            Plan.Set(delta==0?Plan.Jobs:Schedule.MoveStart(Plan.Jobs,delta),false,s with{Hourly=hourly.IsChecked==true,StatusDate=status.SelectedDate,Target=target.SelectedDate,Threshold=int.Parse(threshold.Text),ProgressLine=line.IsChecked==true});
            Refresh(i);
        });
    }
    void Track()
    {
        int i=Index;if(i<0||Plan.Rows[i].Summary)return;
        var j=Plan.Jobs[i];var f=new Form(this,"Details");f.Hint(j.Name);
        var actual=f.Field("Actual start",new DatePicker{SelectedDate=j.ActualStart});
        var finish=f.Field("Actual finish",new DatePicker{SelectedDate=j.ActualFinish});
        var pct=f.Text("Progress",j.Progress.ToString());
        var due=f.Field("Deadline",new DatePicker{SelectedDate=j.Deadline});
        var cost=f.Text("Fixed cost",j.Cost.ToString());
        var spent=f.Text("Actual cost",j.Spent?.ToString()??"");
        var pattern=f.Text("Task calendar",j.Pattern);
        f.Hint(L.T("Leave blank for the project calendar. Use 1111100 for Monday–Friday or 1111111 for every day. Project holidays apply.","Празно поле използва календара на проекта. 1111100 означава понеделник–петък, а 1111111 — всеки ден. Празниците важат и тук."));
        var breaks=f.Text("Split",string.Join(", ",j.Pauses.Select(p=>$"{p.After}+{p.Gap}")));
        f.Hint(L.T("2+3, 5+1 pauses work for three days after day two, then one after day five. Actual dates are recorded separately. An actual finish sets 100%.","2+3, 5+1 прекъсва работата за три дни след втория и за един ден след петия работен ден. Реалните дати се записват отделно. Реален край задава 100%."));
        f.ShowForm(()=>{
            if(finish.SelectedDate!=null&&actual.SelectedDate==null)throw new FormatException(L.T("Enter an actual start first.","Първо въведете реално начало."));
            Plan.Change(i,j with{Progress=finish.SelectedDate!=null?100:int.Parse(pct.Text.TrimEnd('%')),ActualStart=actual.SelectedDate,ActualFinish=finish.SelectedDate,
                Deadline=due.SelectedDate,Cost=Rules.Numeric(cost.Text),Spent=string.IsNullOrWhiteSpace(spent.Text)?null:Rules.Numeric(spent.Text),Pattern=pattern.Text.Trim(),Pauses=Schedule.ParseBreaks(breaks.Text)});Refresh(i);
        });
    }
    void UpdateProgress(bool move)
    {
        var selected=Selection().Select(r=>r.Id).ToHashSet();var f=new Form(this,move?"Reschedule":"Update tasks");
        var date=f.Field("Status date",new DatePicker{SelectedDate=Plan.Settings.StatusDate??DateTime.Today});
        var all=f.Check("All",selected.Count==0);
        f.Hint(move?L.T("Move unfinished work after this date. Whole days only. Clear a project finish target first.","Премества оставащата работа след датата в цели дни. Първо изчистете целевия край на проекта."):
            L.T("Raise progress to the planned percentage through this date. Existing higher values stay unchanged. Actual dates are not inferred.","Увеличава процента до планираното изпълнение към датата. Запазва по-високите стойности. Не попълва реални дати."));
        f.ShowForm(()=>{
            var d=date.SelectedDate??throw new FormatException(L.Tr("Status date"));
            var prefs=Plan.Settings with{StatusDate=d};
            if(move&&prefs.Target!=null)throw new InvalidOperationException(L.Tr("Project finish"));
            var rows=Calendar.Calculate(Plan.Jobs,prefs);
            int i=Index;
            Plan.Set(Plan.Jobs.Select((j,k)=>rows[k].Summary||all.IsChecked!=true&&!selected.Contains(k+1)?j:
                move?Schedule.Resume(rows[k],d.AddDays(1),prefs):j with{Progress=Math.Max(j.Progress,rows[k].Expected)}).ToArray(),false,prefs);
            Refresh(i);
        });
    }
    void Repeat()
    {
        var f=new Form(this,"Recurring");var name=f.Text("Name","");
        var start=f.Field("Start",new DatePicker{SelectedDate=DateTime.Today});
        var days=f.Text("Days","1");var unit=f.Pick("Recurring","Weekly",["Daily","Weekly","Monthly","Yearly"]);
        var interval=f.Text("Every","1");var count=f.Text("Occurrences","5");
        f.Hint(L.T("Creates a summary and individually editable tasks. Nonworking dates move forward.","Създава група с отделни задачи. Неработните дати се преместват напред."));
        f.ShowForm(()=>{
            int i=Plan.Jobs.Length;var added=Schedule.Series(name.Text.Trim(),start.SelectedDate??throw new FormatException(),int.Parse(days.Text),int.Parse(count.Text),int.Parse(interval.Text),(string)unit.SelectedValue);
            Plan.Set([..Plan.Jobs,..added]);query=new();Refresh(i);GoToTask();
        });
    }
    void Slots()
    {
        var f=new Form(this,"Baseline slot");
        var names=Enumerable.Range(0,11).Select(i=>L.Tr("Baseline")+" "+i+(Plan.Jobs.Any(j=>j.Plans[i]!=null||i==Plan.Settings.Slot&&j.BaseStart!=null)?"  ✓":"")).ToArray();
        var pick=f.Pick("Baseline slot",names[Plan.Settings.Slot],names);
        f.Hint(L.T("Select the baseline to display, set or clear. A check mark indicates stored dates.","Изберете план за показване, запис или изчистване. Отметката показва запазени дати."));
        f.ShowForm(()=>{int i=Index;Plan.SelectSlot(pick.SelectedIndex);Refresh(i);});
    }
    void Preset(int id)
    {
        string columns=id switch{
            0=>"Name:164,Progress:50,Expected:86,Status:104,Remaining:90,Actual start:112,Actual finish:112",
            1=>"Name:164,Start:85,Finish:85,Slack:64,Free slack:110,Late start:96,Late finish:96,Deadline:99,Successors:125",
            _=>"Name:196,Fixed cost:126,Actual cost:126,Baseline cost:126,Cost variance:126,Progress:54"};
        Configure(Plan.Settings with{Columns=columns});
    }
    void ProjectTemplate(bool save)
    {
        FileDialog dialog=save?new SaveFileDialog():new OpenFileDialog();
        dialog.Filter="OrclGANTT |*.ogtemplate";dialog.DefaultExt=".ogtemplate";
        if(dialog.ShowDialog(this)!=true||!dialog.FileName.EndsWith(".ogtemplate",StringComparison.OrdinalIgnoreCase))return;
        if(save)
        {
            if(Plan.Rows.Length==0)return;
            Store.Write(dialog.FileName,Schedule.Template(Plan.Rows,Plan.Rows.Min(r=>r.Start)),Plan.Settings with{StatusDate=null,Slot=0,Target=null});return;
        }
        var p=Store.Load(dialog.FileName);if(!Discard())return;
        var f=new Form(this,"From template");var date=f.Field("Start",new DatePicker{SelectedDate=DateTime.Today});
        f.Hint(L.T("Dates shift together. Check holidays and exact constraints.","Датите се преместват заедно. Проверете празниците и точните ограничения."));
        f.ShowForm(()=>Reset(Schedule.Template(Calendar.Calculate(p.Jobs,p.Settings),date.SelectedDate??throw new FormatException()),null,false,p.Settings));
    }
    void Append()
    {
        var dialog=new OpenFileDialog{Filter="OrclGANTT |*.ogantt"};if(dialog.ShowDialog(this)!=true)return;
        var p=Store.Load(dialog.FileName);if(p.Jobs.Length==0)return;
        if(MessageBox.Show(this,L.T("Append an independent copy under the current calendar? No live links will be created.","Добавяне на независимо копие с текущия календар? Няма да се създава динамична връзка."),L.Tr("Copy project"),MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
        int n=Plan.Jobs.Length;var group=new Job(Path.GetFileNameWithoutExtension(dialog.FileName),p.Jobs.Min(j=>j.Earliest),1,0,[]);
        var sub=new Plan();sub.Set(p.Jobs,true,p.Settings);sub.SelectSlot(Plan.Settings.Slot);
        Plan.Set([..Plan.Jobs,group,..sub.Jobs.Select(j=>(j with{Source=""}).Link(j.Edges.Select(e=>e with{Id=e.Id+n+1}).ToArray()) with{Level=j.Level+1})]);
        query=new();Refresh(n);
    }
}
