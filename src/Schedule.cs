using System.Windows;
using System.Windows.Controls;
using System.IO;
using Microsoft.Win32;

namespace OrclGANTT;
public static class Schedule
{
    internal static DateTime First(Row r)=>new[]{r.Start,r.Job.BaseStart??r.Start,r.Job.Deadline??r.Start}.Min();
    internal static DateTime Last(Row r)=>new[]{r.Finish,r.Job.BaseFinish??r.Finish,r.Job.Deadline??r.Finish}.Max();
    internal static bool EveryDay(Job job,Prefs p)=>job.Elapsed||job.DayRule=="Calendar days"||job.DayRule=="Project default"&&p.AllDays;
    internal static Prefs DaysFor(Job job,Prefs p)=>EveryDay(job,p)?p with{Week="1111111",Holidays=[],ExcludePublic=false}:job.Pattern==""?p:p with{Week=job.Pattern};
    internal static WorkWeek Week(Job job,Prefs prefs)=>new(DaysFor(job,prefs));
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
        Group(Tracking,"Baseline",("Compare baselines",0xE8EF,()=>{var f=ComparePlansForm(out var go);f.ShowForm(go);}));
        Group(Formats,"Grid",("Formula",0xE943,EditFormula));
        Group(Reports,"Budget",("Earned value",0xE9D2,Finance));
        Group(Reports,"My report",("Design report",0xE70F,DesignTable),("My report",0xE8A1,ShowTable));
        Group(Projects,"Subprojects",("Link project",0xE71B,()=>SourceProject(false)),("Refresh source",0xE72C,()=>SourceProject(true)),("Detach",0xE711,DetachSource));
        Group(Tracking,"Schedule",("Working time",0xE823,WorkingTime));
        Group(Projects,"Automation",("Check project",0xE73E,InspectPlan));
        Group(Reports,"Report",("Statistics",0xE9D2,Stats),("Group by",0xE8A1,Grouped),("Network",0xE8CE,Network),("Calendar view",0xE787,MonthView));
        Group(Reports,"Tables",("Tracking table",0xE9D5,()=>Preset(0)),("Schedule table",0xE823,()=>Preset(1)),("Deadline table",0xE787,()=>Preset(3)),("Cost table",0xE8A1,()=>Preset(2)));
        Group(Files,"Templates",("Save template",0xE74E,()=>ProjectTemplate(true)),("From template",0xE8DA,()=>ProjectTemplate(false)),("Copy project",0xE8C8,Append));
    }
    DateTime DefaultStart=>Plan.Settings.ProjectStart??(Plan.Rows.Length==0?DateTime.Today:Plan.Rows.Min(r=>r.Start));
    internal static readonly string[] DayRules=["Project default","Working days","Calendar days"];
    void OptionsDialog()
    {
        var s=Plan.Settings;var f=new Form(this,"Project information"){Width=585};
        var original=DefaultStart;
        var title=f.Text("Project title",s.ProjectTitle);
        var manager=f.Text("Manager",s.Manager);
        var direction=f.Pick("Schedule from",s.Target==null?"Project start":"Project finish",["Project start","Project finish"]);
        var start=f.Field("Project start",new DatePicker{SelectedDate=original});
        var target=f.Field("Project finish",new DatePicker{SelectedDate=s.Target??(Plan.Rows.Length==0?original:Plan.Rows.Max(r=>r.Finish))});
        void Direction(){bool back=(string)direction.SelectedValue=="Project finish";start.IsEnabled=!back;target.IsEnabled=back;}
        direction.SelectionChanged+=(_,_)=>Direction();Direction();
        var current=f.Field("Current date",new DatePicker{SelectedDate=s.CurrentDate??DateTime.Today});
        var status=f.Field("Status date",new DatePicker{SelectedDate=s.StatusDate});
        var priority=f.Text("Priority",s.Priority.ToString());
        var mode=f.Pick("Count days",s.AllDays?"Calendar days":"Working days",["Working days","Calendar days"]);
        var calendar=f.Pick("Calendar",s.Week switch{"1111100"=>"Mon–Fri","1111110"=>"Mon–Sat","1111111"=>"Every day",_=>"Custom"},["Mon–Fri","Mon–Sat","Every day","Custom"]);
        var bg=f.Check(L.T("BG holiday rules","БГ празници от 2017 г."),s.BulgarianCalendar);
        var skip=f.Check(L.T("Skip public holidays","Пропускай празници"),s.ExcludePublic);
        f.Hint(L.T("Working days use the workweek and exceptions. Calendar days count every date. Project → BG holidays checks online. Priority 0–1000 is informational.",
            "Работните дни следват седмицата и изключенията. Календарните дни включват всяка дата. За онлайн проверка отворете Проект → БГ празници. Приоритетът от 0 до 1000 е за справка."));
        var hourly=f.Check("Hourly scheduling",s.Hourly);
        var line=f.Check("Progress line",s.ProgressLine);
        var threshold=f.Text("Critical threshold",s.Threshold.ToString());
        f.Hint(L.T("Moving the start shifts constraints and deadlines but preserves baselines. Finish scheduling respects earliest dates. Blank current date follows the system clock.",
        "Преместването на началото измества ограниченията и сроковете. Базовите планове се запазват. При планиране от края важат най-ранните дати. Празна текуща дата следва системната."));
        f.ShowForm(()=>{
            bool back=(string)direction.SelectedValue=="Project finish";
            var chosen=back?original:start.SelectedDate??throw new FormatException(L.Tr("Project start"));
            int delta=(chosen-original).Days;
            string week=(string)calendar.SelectedValue switch{"Mon–Fri"=>"1111100","Mon–Sat"=>"1111110","Every day"=>"1111111",_=>s.Week};
            int i=Index;
            Plan.Set(delta==0?Plan.Jobs:Schedule.MoveStart(Plan.Jobs,delta),false,s with{
                ProjectTitle=title.Text.Trim(),Manager=manager.Text.Trim(),Priority=int.Parse(priority.Text),
                ProjectStart=chosen,CurrentDate=current.SelectedDate==DateTime.Today?null:current.SelectedDate,
                Week=week,AllDays=(string)mode.SelectedValue=="Calendar days",BulgarianCalendar=bg.IsChecked==true,
                ExcludePublic=skip.IsChecked==true,Hourly=hourly.IsChecked==true,StatusDate=status.SelectedDate,
                Target=back?target.SelectedDate??throw new FormatException(L.Tr("Project finish")):null,Threshold=int.Parse(threshold.Text),ProgressLine=line.IsChecked==true});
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
        var dayRule=f.Pick("Count days",j.DayRule,DayRules);
        var pattern=f.Text("Task calendar",j.Pattern);
        f.Hint(L.T("Leave blank for the project calendar. Use 1111100 for Monday–Friday or 1111111 for every day. Project holidays apply.","Празно поле използва календара на проекта. 1111100 означава понеделник–петък, а 1111111 — всеки ден. Празниците важат и тук."));
        var breaks=f.Text("Split",string.Join(", ",j.Pauses.Select(p=>$"{p.After}+{p.Gap}")));
        f.Hint(L.T("2+3, 5+1 pauses work for three days after day two, then one after day five. Actual dates are recorded separately. An actual finish sets 100%.","2+3, 5+1 прекъсва работата за три дни след втория и за един ден след петия работен ден. Реалните дати се записват отделно. Реален край задава 100%."));
        f.ShowForm(()=>{
            if(finish.SelectedDate!=null&&actual.SelectedDate==null)throw new FormatException(L.T("Enter an actual start first.","Първо въведете реално начало."));
            Plan.Change(i,j with{Progress=finish.SelectedDate!=null?100:int.Parse(pct.Text.TrimEnd('%')),ActualStart=actual.SelectedDate,ActualFinish=finish.SelectedDate,
                Deadline=due.SelectedDate,Cost=Rules.Numeric(cost.Text),Spent=string.IsNullOrWhiteSpace(spent.Text)?null:Rules.Numeric(spent.Text),DayRule=(string)dayRule.SelectedValue,Pattern=pattern.Text.Trim(),Pauses=Schedule.ParseBreaks(breaks.Text)});Refresh(i);
        });
    }
    void UpdateProgress(bool move){var f=ProgressForm(move,out var apply);f.ShowForm(apply);}
    internal Form ProgressForm(bool move,out Action apply)
    {
        var selected=Selection().Where(r=>!r.Summary).Select(r=>r.Id).ToHashSet();
        var visible=VisibleJobs().Where(r=>!r.Summary).Select(r=>r.Id).ToHashSet();
        var f=new Form(this,move?"Reschedule":"Update tasks");
        var date=f.Field("Status date",new DatePicker{SelectedDate=Plan.Settings.StatusDate??Plan.Settings.CurrentDate??DateTime.Today});
        string[] scopes=[L.T("Selected tasks","Избрани задачи")+" ("+selected.Count+")",L.T("Visible tasks","Видими задачи")+" ("+visible.Count+")",
            L.T("Entire project","Целият проект")+" ("+Plan.Rows.Count(r=>!r.Summary)+")"];
        var scope=f.Pick(L.T("Scope","Обхват"),scopes[selected.Count>0?0:1],scopes);
        string[] modes=[L.T("Planned percentage","Планиран процент"),L.T("Complete finished tasks only","Само задачи с настъпил край")];
        var mode=move?null:f.Pick(L.T("Update method","Начин на актуализация"),modes[0],modes);
        f.Hint(move?L.T("Move unfinished work after this date. Whole days only. Clear a project finish target first.","Премества оставащата работа след датата в цели дни. Първо изчистете целевия край на проекта."):
            L.T("Raise progress to plan or mark 100% only if the planned finish is on or before this date. Higher progress is kept. Actual dates are unchanged.","Увеличете напредъка до плана или задайте 100% само при планиран край до датата включително. Запазват се по-високият напредък и реалните дати."));
        f.Hint(L.T("The status date applies to the whole project. Summary rows are calculated automatically.",
            "Датата на отчета важи за целия проект. Обобщаващите редове се изчисляват автоматично."));
        Project Candidate(){
            var d=date.SelectedDate?.Date??throw new FormatException(L.Tr("Status date"));
            var ids=scope.SelectedIndex switch{0=>selected,1=>visible,_=>Plan.Rows.Where(r=>!r.Summary).Select(r=>r.Id).ToHashSet()};
            if(ids.Count==0)throw new FormatException(L.T("No tasks in this scope.","Няма задачи в този обхват."));
            var prefs=Plan.Settings with{StatusDate=d};
            if(move&&prefs.Target!=null)throw new InvalidOperationException(L.Tr("Project finish"));
            var rows=Calendar.Calculate(Plan.Jobs,prefs);
            var jobs=Plan.Jobs.Select((j,k)=>rows[k].Summary||!ids.Contains(k+1)?j:
                move?Schedule.Resume(rows[k],d.AddDays(1),prefs):j with{Progress=Math.Max(j.Progress,
                    mode?.SelectedIndex==1?(rows[k].Finish.Date<=d?100:0):rows[k].Expected)}).ToArray();
            return new(jobs,prefs);
        }
        var changes=new ListBox{Height=154,Visibility=Visibility.Collapsed};
        var info=new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,6,0,6)};
        void Clear(){info.Text="";changes.ItemsSource=null;changes.Visibility=Visibility.Collapsed;}
        void Preview(){
            Clear();
            try{
                var p=Candidate();
                var rows=Calendar.Calculate(p.Jobs,p.Settings);
                var items=new List<string>();
                string Dates(Row r)=>r.Start.ToString("dd.MM.yyyy")+" – "+r.Finish.ToString("dd.MM.yyyy");
                foreach(var after in rows){
                    var before=Plan.Rows[after.Id-1];
                    if(after.Summary)continue;
                    string delta=before.Job.Progress==after.Job.Progress?"":before.Percent+" → "+after.Percent;
                    if(before.Start!=after.Start||before.Finish!=after.Finish)delta+=(delta==""?"":"  ·  ")+Dates(before)+" → "+Dates(after);
                    if(delta!="")items.Add("#"+after.Id+"  "+delta+"  ·  "+after.Job.Name);
                }
                info.Text=L.T("Tasks with changed dates or progress: ","Задачи с промяна на датите или напредъка: ")+items.Count;
                changes.ItemsSource=items;
                if(items.Count>0)changes.Visibility=Visibility.Visible;
            }catch(Exception ex){info.Text=ex.Message;}
        }
        date.SelectedDateChanged+=(_,_)=>Clear();
        scope.SelectionChanged+=(_,_)=>Clear();
        if(mode!=null)mode.SelectionChanged+=(_,_)=>Clear();
        f.Buttons((L.T("Preview changes","Преглед на промените"),Preview));
        f.Add(info);f.Add(changes);
        apply=()=>{
            var p=Candidate();
            if(p.Settings==Plan.Settings&&p.Jobs.SequenceEqual(Plan.Jobs))return;
            int i=Index;
            Plan.Set(p.Jobs,false,p.Settings);
            Refresh(i);
        };
        return f;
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
    static string PresetColumns(int id)=>id switch{
            0=>"Name:164,Progress:50,Expected:86,Status:104,Remaining:90,Actual start:112,Actual finish:112",
            1=>"Name:164,Start:85,Finish:85,Slack:64,Free slack:110,Late start:96,Late finish:96,Deadline:99,Successors:125",
            3=>"Name:152,Deadline:106,Deadline variance:162,Finish:86,Actual finish:128,Progress:56",
            4=>new Prefs().Columns,
            5=>"Name:164,Start:92,Baseline start:132,Start variance:142,Finish:92,Baseline finish:132,Variance:130",
            _=>"Name:196,Fixed cost:126,Actual cost:126,Baseline cost:126,Cost variance:126,Progress:54"};
    void Preset(int id)
    {
        string columns=PresetColumns(id);
        if(Plan.Settings.Columns!=columns)Configure(Plan.Settings with{Columns=columns});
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
        f.ShowForm(()=>Reset(Schedule.Template(Calendar.Calculate(p.Jobs,p.Settings),date.SelectedDate??throw new FormatException()),null,false,p.Settings with{ProjectStart=date.SelectedDate}));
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
