using System.Windows;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Globalization;
namespace OrclGANTT;
public partial class App:Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        _=L.Bg;
        CultureInfo.CurrentCulture=CultureInfo.GetCultureInfo("en-GB");
        CultureInfo.CurrentUICulture=CultureInfo.CurrentCulture;
        if(e.Args.FirstOrDefault()=="--batch")
        {
            ShutdownMode=ShutdownMode.OnExplicitShutdown;
            try{Batch.Run(e.Args[1..]);Shutdown(0);}
            catch(Exception ex){Console.Error.WriteLine(ex.GetBaseException().Message);Shutdown(1);}
            return;
        }
        if(!e.Args.Contains("--audit")){
            Palette.Start();
            try{if(!e.Args.Contains("--selected")&&OrclGANTT.MainWindow.Forward()){Shutdown();return;}}catch(Exception ex){MessageBox.Show(ex.Message);}
            var window=new MainWindow{history=new Recent(L.Home)};window.Show();window.EnableRecovery();return;
        }
        L.Bg=false;
        ShutdownMode=ShutdownMode.OnExplicitShutdown;
        try{Audit();Shutdown(0);}catch(Exception ex){File.AppendAllText("audit.log",ex.ToString());Shutdown(1);}
    }
    static IEnumerable<DependencyObject> Walk(IEnumerable<DependencyObject> roots)
    {
        foreach(var root in roots)
        {
            yield return root;
            foreach(var item in Walk(LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>()))yield return item;
        }
    }
    void Audit()
    {
        File.WriteAllText("audit.log","");
        void Log(string msg)=>File.AppendAllText("audit.log",msg+Environment.NewLine);
        void Check(bool success,string label){if(!success)throw new Exception(label);Log("PASS "+label);}
        var jobs=OrclGANTT.MainWindow.Demo();
        var p=new Plan();p.Set(jobs,true);
        var friday=new DateTime(2026,12,25);
        {
            var hourBaseline=new Plan();
            var initial=Shifts.Assign(J("Baseline",1),2,480,8,false);
            hourBaseline.Set([initial],true,new Prefs{Hourly=true,StatusDate=friday.AddDays(-1)});
            Check(hourBaseline.Rows[0].FinishDelta==null,"Missing hourly baseline stays blank");
            hourBaseline.Baseline(false);
            hourBaseline.Change(0,hourBaseline.Jobs[0] with{StartOffset=90});
            Check(hourBaseline.Rows[0].StartDelta==1.5&&hourBaseline.Rows[0].FinishDelta==1.5,"Hourly baseline records elapsed variance");
            Check(new Query(Status:"Delayed").Show(hourBaseline.Rows).Length==1,"Delayed filter includes late baseline");
            hourBaseline.SelectSlot(1);
            Check(hourBaseline.Rows[0].FinishDelta==null&&!hourBaseline.Rows[0].Delayed,"Switch to empty baseline");
            hourBaseline.SelectSlot(0);
            Check(hourBaseline.Rows[0].FinishDelta==1.5,"Restore hourly baseline slot");
        }
        {
            var intervalsJob=Shifts.Assign(J("Morning",1),3,480,8,false) with{
                Intervals="*=08:00-12:00,13:00-17:00\n5=08:00-12:00,13:00-16:00\n2026-12-28=09:00-11:00",StartOffset=180};
            var testPeriods=Calendar.Calculate([intervalsJob,intervalsJob.Link("1") with{StartOffset=0}]);
            Check(testPeriods[0].ClockStart==friday.AddHours(11)&&testPeriods[0].ClockFinish==friday.AddHours(15),"Working intervals skip lunch");
            Check(testPeriods[1].ClockStart==friday.AddHours(15)&&testPeriods[1].ClockFinish==friday.AddDays(3).AddHours(11),"Friday, weekend and partial Monday");
            var noon=Calendar.Calculate([intervalsJob with{TailMinutes=60},intervalsJob.Link("1") with{StartOffset=0}]);
            Check(noon[0].ClockFinish==friday.AddHours(12)&&noon[1].ClockStart==friday.AddHours(13),"Finish before lunch and resume after lunch");
            try{Calendar.Calculate([intervalsJob with{Intervals="*=08:00-13:00,12:00-16:00"}]);throw new Exception("Overlap accepted");}
            catch(FormatException){Log("PASS Overlapping intervals rejected");}
        }
        {
            foreach(var hourlyCycle in new[]{false,true}){
                try{Calendar.Calculate([J("A",1,"3"),J("B",1,"1"),J("C",1,"2")],new Prefs{Hourly=hourlyCycle});throw new Exception("Cycle accepted");}
                catch(InvalidDataException ex){Check(ex.Message.Contains("1 → 2 → 3 → 1"),"Cycle lists exact path "+hourlyCycle);}
            }
            foreach(var linkType in new[]{"FS","SS","FF","SF"}){
                var testLink=new OrclGANTT.MainWindow.LinkEntry{Id=1,Type=linkType,Offset="-2",Unit="Hours"};
                Check(testLink.Value()==new Edge(1,linkType,-2,false,true),"Link editor hour lead "+linkType);
                testLink.Unit="%";testLink.Offset="50";
                Check(testLink.Value()==new Edge(1,linkType,50,true,false),"Link editor percentage lag "+linkType);
            }
        }
        {
            var splitSettings=new Prefs{Holidays=[friday]};
            var unsplit=Calendar.Calculate([new Job("Split",friday.AddDays(-4),6,0,[])],splitSettings)[0];
            var paused=BarSplit.Preview(unsplit,splitSettings,friday.AddDays(-1),friday.AddDays(3),out var splitHint)!;
            Check(splitHint.Length>0&&paused.Days==6&&paused.Pauses.Single()==new Pause(3,1),"Split respects holiday and weekend");
            var splitRow=Calendar.Calculate([paused],splitSettings)[0];
            var movedGap=BarSplit.Preview(splitRow,splitSettings,friday.AddDays(-1),friday.AddDays(3),out _)!;
            Check(movedGap.Pauses.Single()==new Pause(4,1),"Move gap without changing duration");
            var joined=BarSplit.Preview(splitRow,splitSettings,friday.AddDays(-1),unsplit.Start,out _)!;
            Check(joined.Pauses.Length==0&&Calendar.Calculate([joined],splitSettings)[0].Finish==unsplit.Finish,"Join split restores finish");
            Check(BarSplit.Preview(unsplit,splitSettings,friday,friday.AddDays(4),out _)==null,"Reject split on holiday");
        }
        {
            var copyPlan=new Plan();
            var seed=J("Task",2) with{Progress=100,Spent=200,ActualStart=friday,ActualFinish=friday.AddDays(4),Notes="Line 1\nРед 2",Level=1};
            copyPlan.Set([J("Group",1),seed,J("Next",1).Link("2")],true);
            int after=Calendar.End(copyPlan.Jobs,0);
            copyPlan.Insert(after,J("New",1));
            Check(after==2&&copyPlan.Jobs[3].After.Single()==2,"Insert after entire summary");
            copyPlan.Back(false);
            int copyIndex=copyPlan.DuplicateTask(1);
            var copy=copyPlan.Jobs[copyIndex];
            Check(copyIndex==2&&copy.Level==1&&copy.Notes==seed.Notes&&copyPlan.Jobs[3].After.Single()==2,"Duplicate preserves notes and original successor");
            Check(copy.Progress==0&&copy.Spent==null&&copy.ActualStart==null&&copy.ActualFinish==null&&copy.Plans.All(s=>s==null),"Duplicate clears actuals and baselines");
            copyPlan.Back(false);
            Check(copyPlan.Jobs.Length==3&&copyPlan.Jobs[1].Progress==100,"Undo duplicate in one step");
        }
        {
            var mode=new Prefs{Hourly=true,StatusDate=friday};
            Job H(int hours,string link="")=>Shifts.Assign(new Job("Task "+hours,friday,1,0,[]).Link(link),hours,480,8,false);
            var hr=Calendar.Calculate([H(2),H(3,"1"),H(2,"2FS+1h"),H(1,"3")],mode);
            Check(hr[1].ClockStart==friday.AddHours(10)&&hr[2].ClockFinish==friday.AddHours(16)&&hr[3].Start==friday.AddDays(3),"Intraday chain and weekend");
            Check(Calendar.Calculate([H(4),H(3)],mode)[1].Text("Slack hours")=="1","Hour display");
            Check(Calendar.Calculate([H(3),H(3,"1") with{ShiftStart=720}],mode)[1].ClockStart==friday.AddHours(12),"Different shifts");
            Check(Calendar.Calculate([H(6),H(4,"1")],mode with{Holidays=[friday.AddDays(3)]})[1].ClockFinish==friday.AddDays(4).AddHours(10),"Holiday within task");
            Check(Calendar.Calculate([H(6),H(4,"1")],mode)[1].Expected==50,"Status progress for spillover");
            Check(Calendar.Calculate([H(10) with{Pauses=[new(1,1)]}],mode)[0].ClockFinish==friday.AddDays(4).AddHours(10),"Split by one shift");
            Check(Calendar.Calculate([H(2),H(3,"1") with{Limit=friday,Rule="Must finish on"}],mode)[1].ClockFinish==friday.AddHours(13),"Finish on same day");
            try{Calendar.Calculate([H(6),H(4,"1")],mode with{Target=friday});throw new Exception("Target ignored");}catch(InvalidDataException){Log("PASS Reject infeasible hourly target");}
            var continuous=Shifts.Assign(H(1),24,0,24,true);
            Check(Calendar.Calculate([continuous],mode)[0].Text("Finish time")=="24:00","Midnight elapsed finish");
            Check(Calendar.Calculate([H(8),H(1,"1FS-2h")],mode)[1].ClockStart==friday.AddHours(14),"Negative hour lag");
            Check(hr[3].Critical&&hr[0].Critical,"Minute reverse pass");
            Check(Calendar.Calculate([H(4),H(2,"1FF")],mode)[1].ClockStart==friday.AddHours(10),"Hourly FF");
            Check(Calendar.Calculate([H(4),H(1,"1SS+2h")])[1].ClockStart==friday.AddHours(10),"Hourly SS auto");
            Check(Calendar.Calculate([H(4),H(2,"1FS-25%")],mode)[1].ClockStart==friday.AddHours(11),"Minute percentage");
            Check(Calendar.Calculate([H(4),H(2,"1SF+4h")],mode)[1].ClockStart==friday.AddHours(10),"Hourly SF");
            Check(Calendar.Calculate([H(2),H(3,"1")],mode with{Target=friday})[0].ClockStart==friday.AddHours(11),"Hourly target");
            Check(Calendar.Calculate([H(2),H(3,"1")])[1].Start==friday.AddDays(3),"Legacy daily schedules unchanged");
            Check(Calendar.Calculate([H(4),H(3)],mode)[1].SlackMinutes==60,"One hour float");
            Check(Edge.Parse("1SS-2h").ToString()=="1SS-2h","Hour lag text");
        }
        {
            var shiftJob=Shifts.Assign(new Job("Shift",friday,1,0,[]),10.5m,540,8,false);
            var shiftRow=Calendar.Calculate([shiftJob],new Prefs{StatusDate=friday})[0];
            Check(shiftRow.Finish==friday.AddDays(3)&&shiftRow.Text("Finish time")=="11:30"&&shiftRow.Expected==76,"Partial final shift and weekend");
            var nonstop=Shifts.Assign(shiftJob,25,0,24,true);
            Check(Calendar.Calculate([nonstop],new Prefs{Holidays=[friday]})[0].Finish==friday.AddDays(1)&&Shifts.Hours(nonstop)==25,"Elapsed time bypasses holidays");
            try{Shifts.Assign(shiftJob,1,1200,8,false);throw new Exception("Invalid shift");}catch(FormatException){Log("PASS Shift boundary");}
        }
        {
            var node=new Job("Branch",friday,1,0,[]);
            var branch=new[]{node with{Source="child.ogantt"},node with{Level=1},node,node.Link("3")};
            var changed=Subprojects.Merge(branch,0,[node,node.Link("1")]);
            Check(changed.Length==5&&changed[2].After.Single()==2&&changed[4].After.Single()==4,"Refresh remaps branch and outer dependencies");
            branch[3]=node.Link("2");
            try{Subprojects.Merge(branch,0,[node]);throw new Exception("Cross link lost");}catch(InvalidDataException){Log("PASS Protect external links");}
        }
        {
            Check(Csv.Cell("a;\"b")=="\"a;\"\"b\"","CSV quote escaping");
            Check(Csv.Cell("  =X").StartsWith("\"'"),"CSV spreadsheet formula protection");
            try{new Prefs{ReportKeys=["Name","Name"]}.Validate();throw new Exception("Duplicate columns");}catch(FormatException){Log("PASS Unique columns");}
        }
        {
            var budgetTask=new Job("EVM",friday,3,50,[]){Spent=60,Cost=120};
            var metric=Metrics.For(budgetTask,new Snapshot(friday,friday.AddDays(3),2,200),friday);
            Check(metric.Earned==100&&metric.Planned==50&&metric.Cpi==100m/60&&metric.Spi==2,"Earned value ratios");
            Check(Metrics.For(budgetTask with{Spent=null},new Snapshot(friday,friday,0,50),friday).Cpi==null,"Missing actual cost stays unknown");
        }
        {
            var cfg=new Prefs{Expression="(Progress + 10) * 2 - Cost / 5",Low=5,High=20};
            var calcTask=new Job("Calc",friday,2,10,[]){Cost=50};
            var calcResult=Calendar.Calculate([calcTask],cfg)[0];
            Check(calcResult.Formula=="30"&&calcResult.Indicator=="▲","Formula precedence and high threshold");
            Check(Calendar.Calculate([calcTask],cfg with{Expression="1/0"})[0].Formula=="#DIV/0","Zero divisor");
            try{Calculation.Parse(cfg with{Expression="Name + 2"});throw new Exception("Invalid formula");}catch(FormatException){Log("PASS Invalid field rejected");}
        }
        Check(Calendar.Shift(friday,1)==friday.AddDays(3),"Weekend");
        Check(p.Rows[3].Start==p.Rows[4].Start,"Milestone");
        try{p.Set([jobs[0] with{After=[2]},jobs[1]]);throw new Exception("Cycle accepted");}catch(InvalidDataException){Log("PASS Cycle");}
        p.Delete(2);Check(p.Rows[2].Links=="2","Renumber");p.Back(false);Check(p.Jobs==jobs,"Undo");p.Back(true);Check(p.Rows.Length==7,"Redo");
        string dir=Directory.CreateTempSubdirectory("OrclAudit").FullName;
        string db=Path.Combine(dir,"test.ogantt"),xml=Path.Combine(dir,"test.xml");
        {
            string recoveryFile;
            using(var session=new Recovery(dir)){
                session.Capture(new(jobs,new()));recoveryFile=session.FileName;
                try{using var collision=Recovery.Lock(recoveryFile);throw new Exception("Recovery not locked");}
                catch(IOException){Log("PASS Live recovery excluded");}
            }
            using var next=Recovery.Lock(recoveryFile);
            Check(Store.Load(recoveryFile).Jobs.Length==jobs.Length,"Restore interrupted work");
            string? stamp=Recovery.Stamp(recoveryFile);
            Store.WriteChecked(recoveryFile,[],new(),true,stamp);
            Check(Recovery.Stamp(Directory.GetFiles(dir,"*.bak").Single())==stamp,"Backup previous bytes");
            try{Store.WriteChecked(recoveryFile,jobs,new(),true,stamp);throw new Exception("Conflict ignored");}
            catch(IOException){Check(Store.Read(recoveryFile).Length==0,"External change protected");}
            string damaged=Path.Combine(dir,"damaged.ogantt");File.WriteAllText(damaged,"corrupt");
            bool rejected=false;try{Store.Load(damaged);}catch{rejected=true;}
            Check(rejected&&File.ReadAllText(damaged)=="corrupt","Corrupt recovery retained");
        }
        Store.Write(db,[]);Store.Write(db,jobs);
        {
            var exportCsv=Path.Combine(dir,"report.csv");
            Batch.Run(["validate",db]);Batch.Run(["csv",db,exportCsv]);
            Check(File.ReadAllLines(exportCsv).Length==jobs.Length+1,"Automated CSV export");
            try{Batch.Run(["csv",db,exportCsv]);throw new Exception("Replaced file");}catch(IOException){Log("PASS Preserve existing output");}
            var batchXml=Path.Combine(dir,"tasks.xml");
            Batch.Run(["xml",db,batchXml]);
            Check(File.Exists(batchXml),"Automated XML export");
            var converted=Path.Combine(dir,"copy.ogantt");
            Batch.Run(["convert",batchXml,converted]);
            Check(Store.Read(converted).Length==jobs.Length,"Automated XML conversion");
            Check(Batch.Issues(Calendar.Calculate([new Job("Late",friday,1,0,[]){Deadline=friday.AddDays(-1)}])[0]).Any(),"Schedule warning");
        }
        Check(System.Text.Json.JsonSerializer.Serialize(Store.Read(db))==System.Text.Json.JsonSerializer.Serialize(jobs),"SQLite round trip");
        var prefs=new Prefs{Holidays=[friday.AddDays(3)],Critical=true,Left="ID",Columns="WBS:60,Name:175,Slack:64"};
        Job J(string name,int d,string links="")=>new Job(name,friday,d,0,[]).Link(links);
        Job[] net=[J("A",3),J("B",2,"1SS+1"),J("C",1,"1FF+1"),J("D",1,"1SF+3"),J("E",2,"1FS-1")];
        var calc=Calendar.Calculate(net,prefs);
        Check(calc[1].Start==friday.AddDays(4)&&calc[2].Start==friday.AddDays(6)&&calc[3].Start==friday.AddDays(5)&&calc[4].Start==friday.AddDays(5),"Calendar, SS FF SF FS, lead and lag");
        Check(calc[0].Critical&&calc[1].Slack==1&&calc[2].Critical,"Critical path and float");
        var demo=OrclGANTT.MainWindow.Example();p.Set(demo,true,prefs);
        Check(p.Rows[0].Summary&&p.Rows[4].Wbs=="1.4"&&p.Rows[0].Finish==p.Rows[4].Finish,"Outline rollup");
        p.Baseline(false);p.Change(1,p.Jobs[1] with{Days=8});
        Check(p.Rows[1].Finish>p.Jobs[1].BaseFinish,"Baseline variance");
        Store.Write(db,p.Jobs,p.Settings);
        Check(Store.Load(db).Settings.Columns==prefs.Columns&&Store.Load(db).Jobs[1].BaseFinish!=null,"Settings and baseline persistence");
        p.Set(net,true);p.Move(0,1);Check(p.Rows[0].Links=="2SS+1","Reorder links");p.Insert(0,J("New",1));Check(p.Rows[1].Links=="3SS+1","Insert links");
        p.Set([J("Group",1),J("Child",3)],true);p.Indent(1,1);Check(p.Rows[0].Summary&&p.Rows[0].Job.Days==3,"Indent");p.Indent(1,-1);Check(!p.Rows[0].Summary,"Outdent");
        var task=J("Fixed",3);
        foreach(var rule in Rules.Types)
        {
            var dated=task with{Rule=rule,Limit=friday.AddDays(7)};
            var result=Calendar.Calculate([dated,J("Other",10)])[0];
            bool ok=rule switch{
                "Must start on" or "Start no earlier than"=>result.Start==dated.Limit,
                "Must finish on" or "Finish no earlier than"=>result.Finish==dated.Limit,
                "As late as possible"=>result.Finish==Calendar.Shift(friday,9),
                _=>result.Start==friday};
            Check(ok,"Constraint "+rule);
        }
        try{Calendar.Calculate([task,J("Conflict",1,"1") with{Rule="Finish no later than",Limit=friday}]);throw new Exception("Missed date conflict");}
        catch(InvalidDataException){Log("PASS Infeasible date rejected");}
        var clipboard=ExcelRows.Parse("Task\tDays\nФаза\t2\t2026-12-25\t20%\t\t\"Two\nlines\"\tCode\tA\tB\t23,7\nReview\t1\t\t0\t1FS+2",friday,0,true);
        Check(clipboard[0].Number==23.7m&&clipboard[0].Text1=="Code"&&clipboard[0].Notes.Contains("lines"),"Excel multiline and decimal");
        var copied=ExcelRows.Parse(ExcelRows.Copy(Calendar.Calculate(clipboard)),friday,4);
        Check(copied[1].After.Single()==5&&copied[1].Edges[0].Lag==2,"Clipboard predecessor remap");
        var preview=new Query("Milestone",Sort:"Days",Desc:true).Show(Calendar.Calculate(demo));
        Check(preview.Select(x=>x.Id).SequenceEqual(new[]{1,5,9}),"Filter keeps ancestors");
        {
            var periodRows=Calendar.Calculate([J("Group",1) with{Fold=true},J("Start",0) with{Level=1},
                J("End",0) with{Level=1,Earliest=friday.AddDays(7)},J("All dates",8)]);
            var range=new Query(From:friday,Through:friday.AddDays(7));
            Check(range.Show(periodRows).Select(r=>r.Id).SequenceEqual(new[]{1,2,3,4}),"Both boundary milestones and folded parent");
            Check((range with{From=friday.AddDays(1),Through=friday.AddDays(5)}).Show(periodRows).Single().Id==4,"Spanning task and gap in summary");
            Check((range with{Through=null,From=friday.AddDays(1),Status="Milestone",Term="end"}).Show(periodRows).Last().Id==3,"Open end plus status and text");
            Check((range with{From=null,Through=friday.AddDays(-1)}).Show(periodRows).Length==0,"Open start before project");
            try{(range with{Through=friday.AddDays(-1)}).Show(periodRows);throw new Exception("Reversed dates accepted");}
            catch(FormatException){Log("PASS Invalid filter rejected");}
            Check(new Query().Show(periodRows).Length==2&&periodRows[0].Job.Fold,"Clearing dates restores original folds");
            var sundayDate=new DateTime(2023,12,31,18,0,0);
            var weekRange=OrclGANTT.MainWindow.QuickPeriod(sundayDate,"This week");
            Check(weekRange==(new DateTime(2023,12,25),sundayDate.Date),"Week ends on Sunday");
            Check(OrclGANTT.MainWindow.QuickPeriod(sundayDate,"Next week")==
                (new DateTime(2024,1,1),new DateTime(2024,1,7)),"Next week crosses New Year");
            Check(OrclGANTT.MainWindow.QuickPeriod(new DateTime(2024,2,9),"This month")==
                (new DateTime(2024,2,1),new DateTime(2024,2,29)),"Leap February");
            Check(OrclGANTT.MainWindow.QuickPeriod(sundayDate,"Today")== (sundayDate.Date,sundayDate.Date),"Project day strips time");
        }
        Check(new Query(Sort:"Days",Desc:true).Show(Calendar.Calculate(demo))[1].Id==3,"Sibling sort");
        var meta=new Prefs{Titles=["Zone","Code","Stage","Qty"],Columns="Name:152,Number:60",ScaleMode="Monthly",Zoom=4};
        Store.Write(db,clipboard,meta);
        Check(Store.Load(db).Settings.Titles[0]=="Zone"&&Store.Load(db).Jobs[0].Number==23.7m,"Custom fields and scale persistence");
        var restored=OrclGANTT.MainWindow.LoadView(OrclGANTT.MainWindow.SaveView(meta),prefs);
        Check(restored.Holidays.SequenceEqual(prefs.Holidays)&&restored.ScaleMode=="Monthly"&&restored.Columns==meta.Columns,"View template preserves calendar");
        var early=task with{Rule="Start no earlier than",Limit=friday.AddDays(-3)};
        Check(Calendar.Calculate([early])[0].Start==friday,"Inactive date lower bound");
        Check(ExcelRows.Copy(Calendar.Calculate([J("=1+1",1)])).StartsWith("'="),"Clipboard formula guard");
        Check(ExcelRows.Safe("  @sum")=="'  @sum"&&ExcelRows.Safe("A\t\"B\"")=="\"A\t\"\"B\"\"\"","Table quote escaping and formula guard");
        var oldFile=Environment.GetEnvironmentVariable("ORCL_OLD_PROJECT");
        if(!string.IsNullOrWhiteSpace(oldFile))Check(Store.Load(oldFile).Jobs.Length>0,"Open 0.2.0 database");
        var split=J("Split",5) with{Pauses=Schedule.ParseBreaks("2+1, 4+2"),Cost=420,Deadline=friday.AddDays(5)};
        var caseRows=Calendar.Calculate([split,J("Next",1,"1")],new Prefs{StatusDate=friday.AddDays(4)});
        Check(caseRows[0].Finish==Calendar.Shift(friday,7)&&caseRows[1].Start==Calendar.Shift(friday,8),"Splits move dependent tasks");
        Check(caseRows[0].Expected==40&&caseRows[0].Missed&&caseRows[0].State=="Behind","Expected progress excludes breaks and deadline does not constrain");
        var mixed=Calendar.Calculate([J("Friday",1),J("Saturday",1,"1") with{Pattern="1111111"},J("Monday",1,"2")]);
        Check(mixed[1].Start==friday.AddDays(1)&&mixed[2].Start==friday.AddDays(3),"Task calendars and weekend handoff");
        Check(mixed[0].Successors.SequenceEqual(new[]{2})&&mixed[1].FreeSlack==1,"Successors and cross-calendar float");
        var percentLink=Calendar.Calculate([J("Parent",4),J("Overlap",1,"1FS-50%")]);
        Check(percentLink[1].Start==Calendar.Shift(friday,2)&&percentLink[1].Links=="1FS-50%","Percentage lead");
        var reverse=Calendar.Calculate([J("A",2),J("B",2,"1")],new Prefs{Target=friday.AddDays(7)});
        Check(reverse[1].Finish==friday.AddDays(7)&&reverse[0].Start==friday.AddDays(4),"Schedule from finish");
        var series=Schedule.Series("Meeting",new DateTime(2028,1,31),1,3,1,"Monthly");
        Check(series[2].Earliest.Day==29&&series[3].Earliest.Day==31&&Calendar.Calculate(series)[0].Summary,"Month-end recurring series");
        var resume=Schedule.Resume(Calendar.Calculate([task with{Progress=33}])[0],friday.AddDays(5),new Prefs());
        Check(resume.Pauses.Single()==new Pause(1,2),"Reschedule incomplete work");
        p.Set([split],true);p.Baseline(false);p.SelectSlot(10);p.Change(0,split with{Plans=p.Jobs[0].Plans,Cost=600,Days=7});p.Baseline(false);
        p.SelectSlot(0);Check(p.Rows[0].ReferenceCost==420&&p.Rows[0].Text("Cost variance")=="180.00","Baseline cost variance");
        Store.Write(db,p.Jobs,p.Settings);
        var saved=Store.Load(db);p.Set(saved.Jobs,true,saved.Settings);p.SelectSlot(10);
        Check(p.Rows[0].ReferenceCost==600&&p.Jobs[0].BaseFinish==p.Rows[0].Finish,"Eleven-slot persistence");
        var shifted=Schedule.MoveStart(p.Jobs,7).Single();
        Check(shifted.Deadline==split.Deadline?.AddDays(7)&&shifted.BaseStart==p.Jobs[0].BaseStart,"Rebase keeps baseline");
        try{Schedule.MoveStart([task with{ActualStart=friday}],7);throw new Exception("Moved actuals");}catch(InvalidOperationException){Log("PASS Protect actuals on rebase");}
        var blank=Schedule.Template(p.Rows,friday.AddDays(7));
        Check(blank[0].Plans.All(x=>x==null)&&blank[0].Deadline==split.Deadline?.AddDays(7),"Template shifts deadlines and clears history");
        try{Calendar.Calculate([task with{Pauses=[new(3,1)]}]);throw new Exception("Invalid pause accepted");}catch(InvalidDataException){Log("PASS Invalid split rejected");}
        try{Calendar.Calculate([task with{Pattern="0000000"}]);throw new Exception("Empty calendar accepted");}catch(InvalidDataException){Log("PASS Empty calendar rejected");}
        var prior=Environment.GetEnvironmentVariable("ORCL_V03_PROJECT");
        if(!string.IsNullOrEmpty(prior))Check(Store.Load(prior).Jobs.Length==8,"Open 0.3.0 database");
        var bgPrefs=Prefs.Fresh();
        var may=new DateTime(2026,5,22);
        var weekendTask=new Job("Work",may,2,0,[]);
        Check(Calendar.Calculate([weekendTask],bgPrefs)[0].Finish==may.AddDays(4),"Default skips weekend and observed May holiday");
        Check(Calendar.Calculate([weekendTask],bgPrefs with{AllDays=true})[0].Finish==may.AddDays(1),"Project calendar day mode");
        Check(Calendar.Calculate([weekendTask with{DayRule="Calendar days"}],bgPrefs)[0].Finish==may.AddDays(1),"Task calendar day exception");
        Check(Calendar.Calculate([weekendTask with{DayRule="Working days"}],bgPrefs with{AllDays=true})[0].Finish==may.AddDays(4),"Task working day exception");
        Check(BulgarianDays.Local(2027).Any(x=>x.Date==new DateTime(2027,5,4)),"Easter and May Day substitute");
        Check(BulgarianDays.Local(2026).Any(x=>x.Date==new DateTime(2026,12,28)),"Christmas substitute");
        Check(BulgarianDays.Local(2026).Count(x=>x.Date.Month==4)==4,"No substitute for Easter");
        if(Environment.GetEnvironmentVariable("ORCL_BG_TEST")=="1"){
            var online=BulgarianDays.Download(2026,2027,default).GetAwaiter().GetResult();
            Check(online.Any(x=>x.Date==new DateTime(2027,5,4))&&online.Any(x=>x.Date==new DateTime(2026,1,2)),"Live Bulgaria holidays across years");
            Store.Write(db,[weekendTask],bgPrefs with{ProjectTitle="Мост",PublicDays=online,ImportYears=[2026,2027],Priority=900});
            var calendarFile=Store.Load(db);
            Check(calendarFile.Settings.ProjectTitle=="Мост"&&calendarFile.Settings.Priority==900&&calendarFile.Settings.PublicDays.Length==online.Length,"Project and offline holiday persistence");
        }
        var shownOnly=bgPrefs with{ExcludePublic=false};
        Check(Calendar.Calculate([weekendTask],shownOnly)[0].Finish==may.AddDays(3),"Holiday colour without exclusion");
        Check(Calendar.Calculate([weekendTask],bgPrefs with{Holidays=[may.AddDays(4)]})[0].Finish==may.AddDays(5),"Public and manual holidays combine");
        Check(Calendar.Calculate([weekendTask],bgPrefs with{Hourly=true})[0].Finish==may.AddDays(4),"Hourly calendar skips observed holiday");
        Check(Calendar.Calculate([weekendTask with{DayRule="Calendar days"}],bgPrefs with{Hourly=true})[0].Finish==may.AddDays(1),"Hourly calendar override");
        Check(BulgarianDays.Range(Calendar.Calculate([J("New year",7)],bgPrefs),bgPrefs)==(2026,2027),"Project holiday year span");
        var w=new MainWindow{Width=1180,Height=670,ShowInTaskbar=false,Left=-10000,Top=-10000,WindowStartupLocation=WindowStartupLocation.Manual};
        w.Show();
        void Capture(string name)
        {
            w.UpdateLayout();
            var img=new RenderTargetBitmap((int)w.ActualWidth,(int)w.ActualHeight,96,96,PixelFormats.Pbgra32);
            img.Render(w);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(img));
            using var stream=File.Create(name+".png");encoder.Save(stream);
        }
        void DpiAudit(MainWindow window,string prefix)
        {
            window.UpdateLayout();
            foreach(int dpi in new[]{96,144,192}){
                var screen=new RenderTargetBitmap((int)(window.ActualWidth*dpi/96),(int)(window.ActualHeight*dpi/96),dpi,dpi,PixelFormats.Pbgra32);
                screen.Render(window);
                var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(screen));
                using var output=File.Create(prefix+"-"+dpi+".png");png.Save(output);
                Check(output.Length>5000&&window.Table.ActualWidth>50&&window.Chart.ActualWidth>50,prefix+" render at "+dpi);
            }
        }
        Capture("empty");
        {
            Check(w.Tools.ActualHeight==74&&w.Table.RowHeight==28&&w.Chart.RowHeight==28,"Compact header and synchronized default rows");
            Check(w.Tools.Items.Cast<TabItem>().All(tab=>System.Windows.Shell.WindowChrome.GetIsHitTestVisibleInChrome(tab)),"All ribbon tabs accept clicks within caption");
            Check(System.Windows.Shell.WindowChrome.GetIsHitTestVisibleInChrome(w.ThemeButton)&&!System.Windows.Shell.WindowChrome.GetIsHitTestVisibleInChrome(w.Caption),"Theme control and draggable caption separated");
            w.ToggleRibbon();w.UpdateLayout();Check(w.Tools.ActualHeight==36,"Collapse command strip");
            w.ToggleRibbon();w.UpdateLayout();
            Check(w.CommandsMenu().Items.OfType<MenuItem>().Any(item=>item.Header.ToString()=="100%"),"Overflow includes progress buttons");
            Check(Palette.IsDark(Appearance.System,true)&&!Palette.IsDark(Appearance.System,false)&&!Palette.IsDark(Appearance.Light,true)&&Palette.IsDark(Appearance.Dark,false),"Three appearance modes");
            var modePath=Path.Combine(dir,"theme-test.txt");
            File.WriteAllText(modePath,"Unknown");Check(Palette.Load(modePath)==Appearance.System,"Theme fallback");
            File.WriteAllText(modePath,"Dark");Check(Palette.Load(modePath)==Appearance.Dark,"Read saved dark mode");
            w.Reset(OrclGANTT.MainWindow.Demo(),null,true);
            w.Table.SelectedIndex=2;w.Table.SelectedItems.Add(w.Table.Items[4]);
            var stateBeforeTheme=w.Plan.Current;
            w.UpdateLayout();
            var oldChart=OrclGANTT.MainWindow.Find<ScrollViewer>(w.Chart)!;
            oldChart.ScrollToHorizontalOffset(124);w.UpdateLayout();
            double expectedX=oldChart.HorizontalOffset;
            w.ChangeTheme(Appearance.Dark,false);w.UpdateLayout();
            Check(Palette.Dark&&w.ThemeMenu().Items.OfType<MenuItem>().Single(m=>m.IsChecked).Header.ToString()=="Dark","Dark option checked");
            Check(w.Table.SelectedItems.Count==2&&ReferenceEquals(w.Plan.Current,stateBeforeTheme),"Preserve selected tasks and project on theme change");
            var darkTable=OrclGANTT.MainWindow.Find<ScrollViewer>(w.Table)!;
            var darkChart=OrclGANTT.MainWindow.Find<ScrollViewer>(w.Chart)!;
            Check(Math.Abs(expectedX-darkChart.HorizontalOffset)<1,"Preserve chart offset on theme change");
            darkTable.ScrollToVerticalOffset(121);w.UpdateLayout();w.UpdateLayout();
            Check(darkTable.VerticalOffset>100&&Math.Abs(darkChart.VerticalOffset-darkTable.VerticalOffset)<1,"Dark scroll synchronization");
            darkTable.ScrollToVerticalOffset(0);w.UpdateLayout();w.UpdateLayout();
            Capture("compact-dark-en");
            w.ChangeTheme(Appearance.Light,false);w.UpdateLayout();
            Check(!Palette.Dark&&w.ThemeMenu().Items.Count==3,"Return to light mode");
            var oldZoomLevel=w.ZoomSlider.Value;
            w.ZoomSlider.Value++;
            Check(w.Plan.Settings.Zoom==32&&w.ZoomLabel.Text=="114%"&&!w.Plan.CanUndo,"Zoom slider changes view without task history");
            w.ZoomSlider.Value=oldZoomLevel;
            Check(w.Plan.Settings.Zoom==28&&w.ZoomLabel.Text=="100%","Zoom slider restore");
            var lightChart=OrclGANTT.MainWindow.Find<ScrollViewer>(w.Chart)!;
            lightChart.ScrollToVerticalOffset(85);w.UpdateLayout();w.UpdateLayout();
            Check(lightChart.VerticalOffset>70&&Math.Abs(OrclGANTT.MainWindow.Find<ScrollViewer>(w.Table)!.VerticalOffset-lightChart.VerticalOffset)<1,"Light scroll synchronization");
            w.Reset([],null,true,Prefs.Fresh());w.UpdateLayout();
        }
        var binaryVersion=typeof(App).Assembly.GetName().Version!.ToString(3);
        Check(binaryVersion==OrclGANTT.MainWindow.VersionText,"Binary and UI version "+binaryVersion);
        var beforeEmptyFit=w.Plan.Current;w.FitSchedule();
        Check(beforeEmptyFit==w.Plan.Current,"Fit empty schedule");
        w.FitSelection();Check(beforeEmptyFit==w.Plan.Current,"Fit ignores blank selection");
        Check(OrclGANTT.MainWindow.FitScale(1,510)==(432,true),"Fit single day");
        Check(OrclGANTT.MainWindow.FitScale(10000,500)==(2,false),"Fit warns at minimum zoom");
        Check(OrclGANTT.MainWindow.FitScale(20,608)==(28,true),"Fit exact threshold");
        {
            var marker=Calendar.Calculate([J("Окончателно приемане",0)]).Single();
            var margin=Strip.LabelMargins([marker],new Prefs{Left="Name"},marker.Start,1,10,1);
            Check(margin.Left>80&&margin.Right>80,"Measure Cyrillic milestone labels");
            Check(Strip.LabelMargins([marker],new Prefs{Left="None",Right="None"},marker.Start,1,10,1)==(24d,24d),"No labels keep minimum padding");
            var shortBar=Calendar.Calculate([J("A",1)]).Single();
            Check(Strip.LabelMargins([shortBar],new Prefs{Right="None"},shortBar.Start,1,4,1).Right>24,"Allow room for outside progress");
        }
        {
            var recent=new Recent(Path.Combine(dir,"history"));
            for(int i=1;i<=12;i++)recent.Remember(Path.Combine(dir,i+".ogantt"));
            Check(recent.Read().Length==10&&recent.Read()[0].EndsWith("12.ogantt"),"Recent ten projects");
            recent.Remember(Path.Combine(dir,"6.OGANTT"));
            recent.Remember(Path.Combine(dir,"example.mpp"));
            Check(recent.Read().First().EndsWith("6.OGANTT")&&recent.Read().Count(n=>n.EndsWith("6.ogantt",StringComparison.OrdinalIgnoreCase))==1,"Recent case insensitive promotion");
            var originalHash=Recovery.Stamp(db);recent.Remember(db);recent.Clear();
            Check(recent.Read().Length==0&&originalHash!=null&&Recovery.Stamp(db)==originalHash,"Clear history keeps projects");
        }
        {
            var testVersion=new Version(1,0,100);
            var fakeDigest="sha256:"+new string('a',64);
            var expectedUrl="https://github.com/Oracooll/OrclGANTT/releases/download/v1.0.100/OrclGANTT-1.0.100-win-x64.zip";
            System.Text.Json.JsonElement Package(string link,string hash,long bytes)=>System.Text.Json.JsonSerializer.SerializeToElement(new{
                assets=new[]{new{name="OrclGANTT-1.0.100-win-x64.zip",browser_download_url=link,digest=hash,size=bytes}}});
            var validPackage=Package(expectedUrl,fakeDigest,57000000);
            Check(OrclGANTT.MainWindow.ReleaseAsset(validPackage,testVersion).Size==57000000,"Update package size");
            Check(OrclGANTT.MainWindow.ReleaseDescription(validPackage).Length>5,"Missing release notes");
            var longBody=System.Text.Json.JsonSerializer.SerializeToElement(new{body=new string('Я',7000)});
            Check(OrclGANTT.MainWindow.ReleaseDescription(longBody).Length<6100,"Long release notes bounded");
            foreach(var badAsset in new[]{Package(expectedUrl+"x",fakeDigest,5),Package(expectedUrl,"sha256:0",5),Package(expectedUrl,fakeDigest,0)}){
                try{OrclGANTT.MainWindow.ReleaseAsset(badAsset,testVersion);throw new Exception("Invalid release accepted");}
                catch(InvalidDataException){Log("PASS Invalid release rejected");}
            }
            foreach(bool language in new[]{false,true}){
                L.Bg=language;
                var dialog=w.UpdateForm(testVersion,57000000,L.T("New navigation commands","Нови команди за навигация"));
                dialog.WindowStartupLocation=WindowStartupLocation.Manual;dialog.Left=-10000;dialog.Top=-10000;dialog.ShowInTaskbar=false;
                dialog.Loaded+=(_,_)=>dialog.Dispatcher.BeginInvoke(new Action(()=>{
                    dialog.UpdateLayout();
                    var shot=new RenderTargetBitmap((int)dialog.ActualWidth,(int)dialog.ActualHeight,96,96,PixelFormats.Pbgra32);
                    shot.Render(dialog);
                    var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(shot));
                    using var output=File.Create(language?"update-bg.png":"update-en.png");png.Save(output);
                    dialog.Close();
                }));
                Check(dialog.ShowDialog()!=true,"Closing update preview cancels "+language);
            }
            L.Bg=false;
        }
        {
            string backupPath=Directory.GetFiles(dir,"*.bak").Single();
            var oldPlan=w.Plan.Current;
            w.OpenBackup(backupPath,_=>false);
            Check(ReferenceEquals(w.Plan.Current,oldPlan),"Cancel backup restore without switching");
            string badCopy=Path.Combine(dir,"bad.bak");
            File.WriteAllText(badCopy,"bad");
            bool invalid=false;
            try{w.OpenBackup(badCopy,_=>true);}catch(Microsoft.Data.Sqlite.SqliteException){invalid=true;}
            Check(invalid&&ReferenceEquals(oldPlan,w.Plan.Current),"Damaged backup preserves project");
            foreach(var source in new[]{backupPath,backupPath+".RECOVERED"}){
                if(source!=backupPath)File.Copy(backupPath,source);
                var fingerprint=Recovery.Stamp(source);
                w.OpenBackup(source,_=>true);
                Check(w.Plan.Jobs.Length==jobs.Length&&w.Title.Contains("Unsaved")&&w.Title.Contains("Untitled")&&Recovery.Stamp(source)==fingerprint,"Restore without overwriting "+Path.GetExtension(source));
                w.Reset([],null,true,Prefs.Fresh());
            }
        }
        Check(w.Table.Items.Count>=30&&w.Plan.Jobs.Length==0&&w.Table.GridLinesVisibility==DataGridGridLinesVisibility.All,"Blank worksheet with grid lines");
        Check(((TabItem)w.Tools.Items[w.Tools.Items.Count-1]).Header.ToString()=="Help","Help is last");
        Check(w.Plan.Settings.BulgarianCalendar&&w.Plan.Settings.ExcludePublic&&!w.Plan.Settings.AllDays,"New project skips BG holidays by default");
        w.SelectCell(0,"Name");
        var typedInput=new System.Windows.Input.TextComposition(System.Windows.Input.InputManager.Current,w.Table,"Survey");
        w.Table.RaiseEvent(new System.Windows.Input.TextCompositionEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,typedInput){RoutedEvent=System.Windows.Input.TextCompositionManager.PreviewTextInputEvent});
        Check(w.Editor.IsVisible&&w.Editor.Text=="Survey","Type first task");Capture("entry");
        Check(w.EndCell(System.Windows.Input.Key.Enter)&&w.Plan.Jobs.Single().Name=="Survey"&&w.Table.SelectedIndex==1,"Enter to next empty row");
        Check(w.BeginCell("Design")&&w.EndCell(System.Windows.Input.Key.Tab)&&w.Table.CurrentColumn.SortMemberPath=="Days","Tab to duration");
        Check(w.BeginCell("3")&&w.EndCell(System.Windows.Input.Key.Enter)&&w.Plan.Jobs[1].Days==3,"Duration in grid");
        w.SelectCell(0,"Name");Check(w.BeginCell("Cancelled")&&w.EndCell(System.Windows.Input.Key.Escape)&&w.Plan.Jobs[0].Name=="Survey","Cancel cell edit");
        w.Reset([J("A",1),J("B",1,"1SS+1"),J("C",1,"2")],null,true);
        w.Reorder(0,2,true);
        Check(w.Plan.Jobs[2].Name=="A"&&w.Plan.Rows[0].Links=="3SS+1"&&w.Plan.Rows[1].Links=="1","Drag down preserves link type, offset and IDs");
        w.Reorder(2,0,false);
        Check(w.Plan.Jobs[0].Name=="A"&&w.Plan.Rows[1].Links=="1SS+1","Drag up renumbers links");
        w.Reset(demo,null,true);w.Reorder(0,5,true);
        Check(w.Plan.Rows[1].Summary&&w.Plan.Rows[2].Job.Name==demo[1].Name&&w.Plan.Rows[0].Links=="6","Move summary with all descendants");
        var saveOrder=w.Plan.Current;w.Reorder(1,3,true);Check(w.Plan.Current==saveOrder,"Refuse self drop");
        w.Plan.Back(false);w.Refresh(0);Check(w.Plan.Jobs==demo,"Undo drag in one step");
        w.Reset([J("A",1),J("B",1),J("C",1)],null,true);
        w.DropLevel(1,1);Check(w.Plan.Rows[0].Summary&&w.Plan.Jobs[1].Level==1,"Drag right indents");
        w.DropLevel(1,-1);Check(!w.Plan.Rows[0].Summary&&w.Plan.Jobs[1].Level==0,"Drag left outdents");
        w.Drag(w.Plan.Rows[0],3,false);Check(w.Plan.Rows[0].Start==friday.AddDays(3),"Bar right across weekend");
        w.Drag(w.Plan.Rows[0],-3,false);Check(w.Plan.Rows[0].Start==friday,"Bar left");
        w.MoveHours(w.Plan.Rows[0],2);Check(w.Plan.Rows[0].ClockStart==friday.AddHours(10),"Hourly drag forward");
        w.MoveHours(w.Plan.Rows[0],-1);Check(w.Plan.Rows[0].ClockStart==friday.AddHours(9),"Hourly drag backward");
        w.Reset([J("Detail",2)],null,true);
        bool dialogSeen=false;
        w.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle,new Action(()=>{
            if(Windows.OfType<Form>().FirstOrDefault() is Form detail){dialogSeen=detail.Title==L.Tr("Edit");detail.Close();}
        }));
        w.UpdateLayout();
        var nameCell=OrclGANTT.MainWindow.Find<DataGridCell>((DataGridRow)w.Table.ItemContainerGenerator.ContainerFromIndex(0))!;
        w.Table.RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice,0,System.Windows.Input.MouseButton.Left){RoutedEvent=Control.MouseDoubleClickEvent,Source=nameCell});
        Check(dialogSeen,"Double-click opens task details");
        w.Reset([],null,true);
        w.SelectCell(0,"Name");w.BeginCell("Първа задача");w.EndCell(System.Windows.Input.Key.Enter);
        w.BeginCell("Втора задача");w.EndCell(System.Windows.Input.Key.Enter);
        Check(w.Plan.Jobs.Length==2&&w.Plan.Jobs[1].Name=="Втора задача","Repeat Bulgarian name entry");
        Store.Write(db,w.Plan.Jobs,w.Plan.Settings);Check(Store.Read(db).Length==2,"Ignore blank rows in file");
        w.Table.SelectAll();w.ApplySelection(j=>j with{Progress=20});Check(w.Plan.Jobs.Length==2&&w.Plan.Jobs.All(x=>x.Progress==20),"Ignore blank rows in select all");
        w.Reset(jobs,null,true);Capture("preview");w.Width=960;w.Zoom(10);w.Tools.SelectedIndex=2;Capture("compact");
        {
            var unfiltered=w.Plan.Current;
            {
                var testRows=new[]{new Row(1,J("AA",2),friday,friday),new Row(2,J("AAA",12) with{Notes="X"},friday,friday)};
                var exactDays=new Query(Field:"Days",Term:"2",From:friday,Sort:"Name",Desc:true){Exact=true};
                Check(OrclGANTT.MainWindow.ColumnValues(testRows,"Notes").SequenceEqual(["","X"]),"Value list includes blank");
                Check(OrclGANTT.MainWindow.ColumnValues([testRows[0],testRows[0]],"Name").Length==1,"Value list removes duplicates");
                w.ApplyView(exactDays with{Term=w.Plan.Rows[0].Text("Days"),Exclude=true});
                var previousTip=((TextBlock)w.ChartTitle.ToolTip).Text;
                var valueForm=w.ValueFilter("Days",out var applyValue);
                applyValue();valueForm.Close();
                Check(((TextBlock)w.ChartTitle.ToolTip).Text==previousTip,"Value filter keeps exclusion, period and sort");
                var missingForm=w.ValueFilter("Name",out var applyMissing);
                try{applyMissing();throw new Exception("Applied missing selection");}
                catch(FormatException){Check(((TextBlock)w.ChartTitle.ToolTip).Text==previousTip,"Missing value keeps view");}
                missingForm.Close();
                var twoKeys=new Query(Sort:"Start"){Then="Days",ThenDesc=true};
                var networkRows=Calendar.Calculate([J("First",1),J("Middle",1,"1"),J("End",0,"2"),J("Alone",1)]);
                var isolated=new Query(Status:"No dependencies");
                Check(isolated.Show(networkRows).Single().Id==4,"Isolated task");
                Check(OrclGANTT.MainWindow.ChainIds(networkRows,2,true,false).SetEquals([1,2]),"Trace predecessors");
                Check(OrclGANTT.MainWindow.ChainIds(networkRows,1,false,true).SetEquals([1,2,3]),"Trace successors transitively");
                Check(OrclGANTT.MainWindow.ChainIds(networkRows,2,true,true).SetEquals([1,2,3]),"Trace both directions");
                var forked=Calendar.Calculate([J("Root",1),J("Left",1,"1"),J("Right",1,"1"),J("End",1,"2,3")]);
                Check(OrclGANTT.MainWindow.ChainIds(forked,2,true,true).SetEquals([1,2,4]),"Exclude parallel branch");
                Check(OrclGANTT.MainWindow.ChainIds(forked,4,true,false).Count==4,"Shared ancestors counted once");
                Check((isolated with{Status="No successors"}).Show(networkRows).Select(r=>r.Id).SequenceEqual(new[]{3,4}),"Terminal tasks include milestone");
                Check((isolated with{Status="No predecessors"}).Show(networkRows).Select(r=>r.Id).SequenceEqual(new[]{1,4}),"Starting tasks");
                Check((isolated with{Term="Middle"}).Show(networkRows).Length==0,"Hidden neighbors remain linked");
                Check((isolated with{From=friday.AddDays(4)}).Show(networkRows).Length==0,"Isolated filter respects period");
                var isolatedTree=Calendar.Calculate([J("Group",1) with{Fold=true},J("Child",1) with{Level=1}]);
                Check(isolated.Show(isolatedTree).Length==2&&(isolated with{Term="Group"}).Show(isolatedTree).Length==0,"Parents only shown as context");
                w.ApplyView(isolated);
                var isolatedForm=w.FilterForm(out var applyIsolated);applyIsolated();isolatedForm.Close();
                Check(w.ChartTitle.ToolTip is TextBlock networkTip&&networkTip.Text.Contains(L.Tr("No dependencies")),"Dependency filter dialog roundtrip");
                var january=new DateTime(2026,1,31);
                var numericRows=new[]{
                    testRows[0] with{LateStart=january,LateFinish=january,ReferenceCost=2m,SlackMinutes=120,FreeMinutes=120,Job=testRows[0].Job with{Cost=4m,BaseStart=friday.AddDays(2)}},
                    testRows[1] with{LateStart=january.AddDays(1),LateFinish=january.AddDays(1),ReferenceCost=12m,SlackMinutes=720,FreeMinutes=720,Job=testRows[1].Job with{Cost=24m,BaseStart=friday.AddDays(12)}}};
                foreach(string sortKey in new[]{"Remaining","Late start","Late finish","Baseline cost","Cost variance","Hours","Free hours","Slack hours","Start variance"}){
                    int firstId=sortKey=="Start variance"?2:1;
                    Check(new Query(Sort:sortKey).Show(numericRows.Reverse().ToArray()).First().Id==firstId&&
                        (twoKeys with{Then=sortKey}).Show(numericRows).Last().Id==firstId,"Typed sorting "+sortKey);
                }
                Check(new Query(Sort:"Baseline cost").Show([numericRows[0],testRows[1]]).First().Id==2,"Missing baseline stays blank");
                Check(twoKeys.Show(testRows).First().Id==2,"Sort ties numerically descending");
                Check((twoKeys with{ThenDesc=false}).Show(testRows).First().Id==1,"Independent secondary direction");
                Check(twoKeys.WithoutSort()==new Query()&&(twoKeys with{Term="AA"}).WithoutFilters()==twoKeys,"Clear two sort keys independently of filters");
                try{w.ApplyView(twoKeys with{Then="Start"});throw new Exception("Duplicate sort accepted");}
                catch(FormatException){Log("PASS Duplicate sort rejected");}
                w.ApplyView(twoKeys);
                var twoKeyForm=w.FilterForm(out var applyTwoKeys);applyTwoKeys();twoKeyForm.Close();
                Check(w.ChartTitle.ToolTip is TextBlock sortTip&&sortTip.Text.Contains(w.Header("Days")+" ↓"),"Secondary sort dialog roundtrip");
                var spanRows=new[]{testRows[0] with{Finish=friday.AddDays(3)},testRows[1] with{Start=friday.AddDays(-2),Job=testRows[1].Job with{Deadline=friday}}};
                var pointFilter=new Query(From:friday,Through:friday);
                Check(pointFilter.Show(spanRows).Length==2,"Overlap remains default");
                Check((pointFilter with{DateField="Start"}).Show(spanRows).Single().Id==1,"Starts on boundary");
                Check((pointFilter with{DateField="Finish"}).Show(spanRows).Single().Id==2,"Finishes on boundary");
                var dueFilter=pointFilter with{DateField="Deadline"};
                Check((dueFilter with{From=null}).Show(spanRows).Single().Id==2,"Deadline ignores missing values");
                Check((dueFilter with{Through=null,Term="AAA"}).Show(spanRows).Single().Id==2,"Deadline with open end and name");
                Check((dueFilter with{Through=null,From=null}).Show(spanRows).Length==2,"No dates disables deadline filter");
                w.ApplyView(dueFilter);
                var dateFieldForm=w.FilterForm(out var applyDates);applyDates();dateFieldForm.Close();
                Check(w.ChartTitle.ToolTip is TextBlock dateTip&&dateTip.Text.Contains(dueFilter.DateLabel()),"Date field dialog roundtrip");
                Check(exactDays.Show(testRows).Single().Id==1,"Exact days avoids partial matches");
                Check((exactDays with{Exact=false}).Show(testRows).First().Id==2,"Partial days retains sorting");
                Check((exactDays with{Field="Notes",Term=""}).Show(testRows).Single().Id==1,"Exact blank notes");
                var excluding=exactDays with{Exclude=true};
                Check(excluding.Show(testRows).Single().Id==2,"Exclude exact value");
                Check((excluding with{Field="Notes",Term=""}).Show(testRows).Single().Id==2,"Exclude blanks");
                Check((excluding with{Field="Name",Term="aa",Exact=false}).Show(testRows).Length==0,"Exclude partial matches");
                Check((excluding with{Status="Complete"}).Show(testRows).Length==0,"Exclusion respects status");
                Check((excluding with{From=friday.AddDays(1)}).Show(testRows).Length==0,"Exclusion respects dates");
                try{w.ApplyView(excluding with{Exact=false,Term=""});throw new Exception("Excluded blank substring");}
                catch(FormatException){Log("PASS Empty exclusion needs exact match");}
                w.ApplyView(excluding);
                var excludeForm=w.FilterForm(out var applyExclusion);applyExclusion();excludeForm.Close();
                Check(w.ChartTitle.ToolTip is TextBlock excludeTip&&excludeTip.Text.Contains(" ≠ 2"),"Exclusion dialog roundtrip");
                Check(excluding.WithoutFilters()==new Query(Sort:"Name",Desc:true),"Clear filter preserves descending sort");
                Check(excluding.WithoutSort()==(excluding with{Sort="ID",Desc=false}),"Clear sort preserves exclusion and dates");
                MenuItem ClearOptions()=>w.BuildMenu(false,true,w.Table.Columns[1],null,false,0).Items.OfType<MenuItem>().Single(m=>Equals(m.Header,L.T("Clear filters or sorting","Изчистване на филтри или сортиране")));
                var clearOptions=ClearOptions();
                Check(clearOptions.IsEnabled&&clearOptions.Items.OfType<MenuItem>().Take(2).All(m=>m.IsEnabled),"Both reset commands enabled");
                ((MenuItem)clearOptions.Items[0]).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Check(!((MenuItem)ClearOptions().Items[0]).IsEnabled&&((MenuItem)ClearOptions().Items[1]).IsEnabled,"Only sorting remains");
                ((MenuItem)ClearOptions().Items[1]).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Check(!ClearOptions().IsEnabled&&w.ClearFilter.Visibility==Visibility.Collapsed,"Reset commands disabled on default view");
                w.ApplyView(new Query("Incomplete","Notes","","Finish",true,null,friday){Then="Days",ThenDesc=true,DateField="Deadline",Exact=true,Exclude=true});
                MenuItem[] Parts()=>ClearOptions().Items.OfType<MenuItem>().Skip(2).ToArray();
                Check(Parts().Length==3&&Parts().All(m=>m.IsEnabled),"Three active conditions including blank exclusion");
                Parts()[1].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Check(Parts().Select(m=>m.IsEnabled).SequenceEqual([true,false,true])&&w.ChartTitle.ToolTip is TextBlock afterDates&&!afterDates.Text.Contains("…"),"Remove open period only");
                Parts()[0].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Check(Parts().Select(m=>m.IsEnabled).SequenceEqual([false,false,true])&&w.ChartTitle.ToolTip is TextBlock afterValue&&!afterValue.Text.Contains("≠"),"Remove blank exclusion only");
                Parts()[2].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Check(Parts().All(m=>!m.IsEnabled)&&w.ChartTitle.ToolTip is TextBlock afterStatus&&afterStatus.Text.Count(c=>c=='↓')==2&&afterStatus.Text.Contains(L.Tr("All")),"Removing status retains two sort keys");
                w.ApplyView(new());
                Check((exactDays with{Field="Name",Term="aa"}).Show(testRows).Single().Id==1,"Exact ignores case");
                var nestedRows=new[]{testRows[0] with{Job=testRows[0].Job with{Fold=true},Summary=true},testRows[1] with{Job=testRows[1].Job with{Level=1}}};
                Check((exactDays with{Term="12"}).Show(nestedRows).Length==2,"Exact filter retains folded parent");
                Check((twoKeys with{Term="A"}).Show(nestedRows).Select(r=>r.Id).SequenceEqual(new[]{1,2}),"Secondary sort preserves parent before child");
                w.ApplyView(exactDays);
                var exactForm=w.FilterForm(out var applyExact);applyExact();exactForm.Close();
                Check(w.ChartTitle.ToolTip is TextBlock exactTip&&exactTip.Text.Contains(" = 2")&&exactTip.Text.Contains(exactDays.PeriodLabel()),"Exact filter dialog and tooltip");
                w.ApplyView(new());
                Check(w.ClearFilter.Visibility==Visibility.Collapsed,"Clear exact filter");
            }
            w.ApplyView(new Query(Term:"Няма резултат",From:friday,Desc:true));w.UpdateLayout();
            Check(w.Table.Items.Count==0&&w.ChartTitle.Text.Contains("0/")&&w.ChartTitle.Text.EndsWith("…"),"No results and open end label");
            Check(w.ChartTitle.ToolTip is TextBlock viewTip&&viewTip.Text.Contains("Няма резултат")&&viewTip.Text.Contains("↓"),"Text and sort tooltip");
            Capture("filter-en");
            w.ClearFilter.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));w.UpdateLayout();
            Check(w.ClearFilter.Visibility==Visibility.Collapsed&&w.ChartTitle.ToolTip==null&&w.Plan.Current==unfiltered&&w.Table.Items.Cast<Row>().Count(r=>r.Id>0)==jobs.Length,"Clear from header without changing tasks");
            w.SelectCell(0,"Name");
        }
        DpiAudit(w,"en-grid");
        w.JumpBoundary(true);Check(w.Table.SelectedItem is Row lastRow&&lastRow.Id==jobs.Length,"Skip blank rows at end");
        w.JumpBoundary(false);Check(w.Table.SelectedItem is Row firstRow&&firstRow.Id==1,"First visible task");
        {
            var searchRows=Calendar.Calculate([J("План А",1),J("Мост",1),J("План Б",1)]);
            int Search(int id,bool back)=>OrclGANTT.MainWindow.MatchId(searchRows,id," план ",back);
            Check(Search(1,false)==3&&Search(3,false)==1,"Cyrillic forward wrap");
            Check(Search(1,true)==3&&Search(0,true)==3,"Previous match wraps");
            Check(OrclGANTT.MainWindow.MatchId(searchRows.Reverse().ToArray(),2,"план",false)==1,"Search respects sorting");
            var searchPlan=w.Plan.Current;var selected=w.Table.SelectedItem;
            foreach(var bad in new[]{"  ","does not exist"}){
                try{w.SearchId(bad,false,false);throw new Exception("Invalid search accepted");}
                catch(FormatException){Check(w.Plan.Current==searchPlan&&selected==w.Table.SelectedItem,"Search leaves view unchanged "+bad);}
            }
            w.RevealMatch(w.SearchId("cost",false,false));
            Check(w.Table.SelectedItem is Row{Id:3}&&w.Plan.Current==searchPlan,"Find visible task without changing project");
            w.JumpBoundary(false);
        }
        {
            var beforeJump=w.Plan.Current;
            int Locate(string input,IEnumerable<Row> rows)=>OrclGANTT.MainWindow.PositionById(input,rows);
            var reversed=new Query(Desc:true).Show(w.Plan.Rows);
            Check(Locate(" 1 ",reversed)==jobs.Length-1,"Locate task in reverse order");
            w.JumpToPosition(Locate("3",w.Table.Items.Cast<Row>()));
            Check(w.Table.SelectedItem is Row{Id:3}&&ReferenceEquals(w.Plan.Current,beforeJump),"Jump to task without editing");
            foreach(string input in new[]{"0","-1","abc","","99999999999","3"}){
                try{Locate(input,reversed.Where(r=>r.Id!=3));throw new Exception("Invalid task selected");}
                catch(FormatException){Check(w.Table.SelectedItem is Row{Id:3},"Keep selection for invalid or hidden ID "+input);}
            }
            w.Tools.SelectedIndex=5;Capture("navigate-en");w.Tools.SelectedIndex=2;w.JumpBoundary(false);
        }
        w.Zoom(4);w.Tools.SelectedIndex=0;Capture("file-tab");Check(w.Table.Items.Cast<Row>().Count(x=>x.Id>0)==8,"Grid row count");
        var viewer=OrclGANTT.MainWindow.Find<ScrollViewer>(w.Chart)!;
        var leftPane=OrclGANTT.MainWindow.Find<ScrollViewer>(w.Table)!;
        Check(w.Table.RowHeight==w.Chart.RowHeight&&ReferenceEquals(w.Table.ItemsSource,w.Chart.ItemsSource),"Shared rows and height");
        viewer.ScrollToVerticalOffset(137);w.UpdateLayout();w.UpdateLayout();
        Check(viewer.VerticalOffset>0&&Math.Abs(leftPane.VerticalOffset-viewer.VerticalOffset)<.1,"Chart scroll follows to sheet");
        leftPane.ScrollToVerticalOffset(50);w.UpdateLayout();w.UpdateLayout();
        Check(Math.Abs(viewer.VerticalOffset-50)<.1,"Sheet scroll follows to chart");
        leftPane.ScrollToVerticalOffset(0);w.UpdateLayout();w.UpdateLayout();
        leftPane.ScrollToHorizontalOffset(80);w.UpdateLayout();double taskOffset=leftPane.HorizontalOffset;
        Check(taskOffset>0,"Task pane horizontal scroll");
        {
            var oldChoice=w.Table.SelectedItem;var titleBefore=w.Title;
            w.FitSchedule();w.UpdateLayout();w.UpdateLayout();
            double fitBegin=(w.Plan.Rows.Min(Schedule.First)-Strip.Origin).Days*Strip.Zoom;
            double fitEnd=((w.Plan.Rows.Max(Schedule.Last)-Strip.Origin).Days+1)*Strip.Zoom;
            Check(fitBegin>=viewer.HorizontalOffset-1&&fitEnd<=viewer.HorizontalOffset+viewer.ViewportWidth+1,"Fit shows both schedule edges");
            var margins=Strip.LabelMargins(w.Plan.Rows,w.Plan.Settings,w.Plan.Rows.Min(Schedule.First),
                (w.Plan.Rows.Max(Schedule.Last)-w.Plan.Rows.Min(Schedule.First)).Days+1,Strip.Zoom,VisualTreeHelper.GetDpi(w.Chart).PixelsPerDip);
            Check(fitEnd+margins.Right<=viewer.HorizontalOffset+viewer.ViewportWidth+1,"Fit includes last milestone text");
            Check(oldChoice==w.Table.SelectedItem&&w.Title==titleBefore&&leftPane.HorizontalOffset==taskOffset,"Fit preserves table and caption");
            w.Tools.SelectedIndex=5;Capture("fit-en");w.Tools.SelectedIndex=0;
            w.Table.UnselectAll();w.Table.SelectedItems.Add(w.Plan.Rows[0]);w.Table.SelectedItems.Add(w.Plan.Rows[2]);
            var oldItems=w.Table.ItemsSource;var oldJobs=w.Plan.Jobs;
            int wholeZoom=Strip.Zoom;
            w.FitSelection();w.UpdateLayout();
            Check(ReferenceEquals(oldItems,w.Table.ItemsSource)&&ReferenceEquals(oldJobs,w.Plan.Jobs)&&
                w.Table.SelectedItems.Count==2&&Strip.Zoom>=wholeZoom,"Fit disjoint selection keeps project and rows");
            Check(w.Tip.Text.Contains("Selected rows   2")&&w.Tip.Text.Contains(w.Plan.Rows[0].Start.ToString("dd.MM.yyyy"))&&
                w.Tip.Text.EndsWith(w.Plan.Rows[2].Finish.ToString("dd.MM.yyyy")),"Selection date span");
            var blankRow=w.Table.Items.Cast<Row>().First(r=>r.Id==0);
            w.Status.Text="Saved";
            w.Table.SelectedItems.Add(blankRow);w.UpdateLayout();
            Check(w.Status.Text=="Saved"&&w.Tip.Text.Contains("Selected rows   2"),"Ignore blanks and preserve status");
            w.Table.SelectedItems.Remove(blankRow);w.FitSelection();
            w.Tools.SelectedIndex=5;Capture("selection-fit-en");w.Tools.SelectedIndex=0;
            w.Table.SelectedItem=w.Plan.Rows.Last();
            Check(w.Tip.Text.Contains("F2"),"Return to editing hint");
            w.FitSelection();w.UpdateLayout();
            double milestoneX=((w.Plan.Rows.Last().Start-Strip.Origin).Days+.5)*Strip.Zoom;
            Check(milestoneX>=viewer.HorizontalOffset&&milestoneX<=viewer.HorizontalOffset+viewer.ViewportWidth,"Fit selected milestone");
            w.Table.SelectedItem=oldChoice;
            w.Zoom(4);w.UpdateLayout();leftPane.ScrollToHorizontalOffset(taskOffset);w.UpdateLayout();
        }
        {
            var beforeDate=w.Plan.Current;var dateSelection=w.Table.SelectedItem;
            w.CenterDate(Strip.Origin.AddDays(200));w.UpdateLayout();w.UpdateLayout();
            Check(Math.Abs(viewer.HorizontalOffset+viewer.ViewportWidth/2-200.5*Strip.Zoom)<1.1,"Date at timeline center");
            Check(leftPane.HorizontalOffset==taskOffset&&w.Table.SelectedItem==dateSelection&&w.Plan.Current==beforeDate,"Date jump preserves table and selection");
            w.CenterDate(Strip.Origin);w.UpdateLayout();
            Check(viewer.HorizontalOffset==0,"First date clamps to left edge");
            foreach(var outside in new DateTime?[]{null,Strip.Origin.AddDays(-1),DateTime.MaxValue}){
                try{w.CenterDate(outside);throw new Exception("Invalid date accepted");}
                catch(FormatException){Check(viewer.HorizontalOffset==0,"Invalid date keeps position");}
            }
        }
        viewer.ScrollToHorizontalOffset(100);w.UpdateLayout();
        Check(viewer.HorizontalOffset>0&&leftPane.HorizontalOffset==taskOffset,"Timeline horizontal navigation");
        void Middle(DataGrid pane,RoutedEvent action)
        {
            if(action==System.Windows.Input.Mouse.PreviewMouseDownEvent){
                // WPF's simulated event also sees the physical buttons. Do not start a pan during a real drag.
                var until=Environment.TickCount64+5000;
                while(System.Windows.Input.Mouse.LeftButton==System.Windows.Input.MouseButtonState.Pressed||
                      System.Windows.Input.Mouse.RightButton==System.Windows.Input.MouseButtonState.Pressed){
                    if(Environment.TickCount64>until)throw new InvalidOperationException("Mouse in use during simulated pan");
                    System.Threading.Thread.Sleep(20);
                }
            }
            pane.RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(
                System.Windows.Input.Mouse.PrimaryDevice,0,System.Windows.Input.MouseButton.Middle){RoutedEvent=action});
        }

        var beforePan=w.Plan.Current;
        Middle(w.Chart,System.Windows.Input.Mouse.PreviewMouseDownEvent);
        w.PanBy(new Vector(-60,-75));w.UpdateLayout();w.UpdateLayout();
        Check(w.Chart.IsMouseCaptured&&viewer.HorizontalOffset==160&&leftPane.HorizontalOffset==taskOffset&&
            Math.Abs(viewer.VerticalOffset-75)<1&&viewer.VerticalOffset==leftPane.VerticalOffset,$"Middle drag on chart {w.Chart.IsMouseCaptured} {viewer.HorizontalOffset} {leftPane.HorizontalOffset} {taskOffset} {viewer.VerticalOffset} {leftPane.VerticalOffset}");
        Middle(w.Chart,System.Windows.Input.Mouse.PreviewMouseUpEvent);
        Check(!w.Chart.IsMouseCaptured,"Middle release stops pan");
        Middle(w.Table,System.Windows.Input.Mouse.PreviewMouseDownEvent);
        Check(w.Table.IsMouseCaptured,"Middle press captures table");
        w.PanBy(new Vector(200,150));w.UpdateLayout();w.UpdateLayout();
        for(int tick=0;tick<5&&(leftPane.HorizontalOffset!=0||viewer.VerticalOffset!=0||leftPane.VerticalOffset!=0);tick++)
            w.UpdateLayout();
        Check(leftPane.HorizontalOffset==0&&viewer.HorizontalOffset==160&&viewer.VerticalOffset==0&&
            leftPane.VerticalOffset==0,$"Middle drag on table clamps at top left {leftPane.HorizontalOffset} {viewer.HorizontalOffset} {viewer.VerticalOffset} {leftPane.VerticalOffset}");
        w.Table.ReleaseMouseCapture();
        w.PanBy(new Vector(80,90));w.UpdateLayout();w.UpdateLayout();
        Check(w.Table.ReadLocalValue(FrameworkElement.CursorProperty)==DependencyProperty.UnsetValue&&leftPane.VerticalOffset==0&&beforePan==w.Plan.Current,"Lost capture ends pan without edits");
        viewer.ScrollToHorizontalOffset(100);
        leftPane.ScrollToHorizontalOffset(0);
        bool HasMenu(ContextMenu menu,string label)=>menu.Items.OfType<MenuItem>().Any(item=>Equals(item.Header,L.Tr(label)));
        var targetRow=w.Plan.Rows.First(r=>!r.Summary);
        var nameCol=w.Table.Columns.First(c=>c.SortMemberPath=="Name");
        var cellMenu=w.BuildMenu(false,false,nameCol,targetRow,false,0);
        Check(HasMenu(cellMenu,"Edit cell")&&ReferenceEquals(w.Table.SelectedItem,targetRow),"Cell menu selects task");
        var idMenu=w.BuildMenu(false,false,w.Table.Columns[0],targetRow,false,0);
        Check(!HasMenu(idMenu,"Edit cell")&&HasMenu(idMenu,"Delete"),"Row number menu");
        var barMenu=w.BuildMenu(true,false,w.Timeline,targetRow,true,90);
        Check(HasMenu(barMenu,"Format bar…")&&HasMenu(barMenu,"Bar styles"),"Bar menu");
        var fieldMenu=w.BuildMenu(true,false,w.Timeline,targetRow,false,90);
        Check(HasMenu(fieldMenu,"Grid lines")&&!HasMenu(fieldMenu,"Delete"),"Chart background menu");
        Check(HasMenu(w.BuildMenu(true,true,w.Timeline,null,false,90),"Timescale"),"Timescale menu");
        Check(HasMenu(w.BuildMenu(false,true,nameCol,null,false,0),"Insert column"),"Column menu");
        Check(!HasMenu(w.BuildMenu(false,false,null,null,false,0),"Delete"),"Blank menu cannot delete");
        w.Table.SelectedItems.Add(w.Plan.Rows.First(r=>!r.Summary&&r!=targetRow));
        Check(HasMenu(w.BuildMenu(false,false,nameCol,targetRow,false,0),"Bulk edit")&&w.Table.SelectedItems.Count==2,"Menu preserves multi-selection");
        w.Table.UnselectAll();
        w.Chart.SelectedIndex=4;Check(w.Table.SelectedIndex==4,"Selecting a bar selects the task");
        w.LeftPane.Width=new GridLength(310);
        w.Reset(jobs,null,true,new Prefs{RowSize=54,Zoom=28});
        w.UpdateLayout();viewer.ScrollToVerticalOffset(85);w.UpdateLayout();w.UpdateLayout();
        var leftRow=(DataGridRow)w.Table.ItemContainerGenerator.ContainerFromIndex(2);
        var rightRow=(DataGridRow)w.Chart.ItemContainerGenerator.ContainerFromIndex(2);
        Check(leftRow.ActualHeight==rightRow.ActualHeight&&leftRow.ActualHeight>=54&&Math.Abs(leftRow.TranslatePoint(new(),w.Sheet).Y-rightRow.TranslatePoint(new(),w.Sheet).Y)<.1,"Row alignment after splitter resize and pixel scroll");
        Capture("panes");
        viewer.ScrollToVerticalOffset(0);w.UpdateLayout();w.UpdateLayout();
        w.LeftPane.Width=new GridLength(46,GridUnitType.Star);
        w.Reset([J("First",3),J("Second",2),J("Third",2).Link("1,2")],null,true);
        var linkMenu=w.LinkMenu([(1,3)]);
        {
            w.ApplyView(new(Desc:true));
            var duplicateLinks=w.LinkMenu([(1,3),(1,3),(2,3)]);
            var options=duplicateLinks.Items.OfType<MenuItem>().ToArray();
            Check(options.Length==8&&duplicateLinks.Items.OfType<Separator>().Count()==1,"Separate arrow groups without duplicates");
            options[6].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Check(w.Table.SelectedItem is Row{Id:2}&&w.Chart.SelectedItem is Row{Id:2},"Jump to second arrow source");
            options[7].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Check(w.Table.SelectedIndex==0&&w.Table.SelectedItem is Row{Id:3}&&!w.Plan.CanUndo,"Jump to arrow target in reverse order");
            w.ApplyView(new(Term:"Third"));
            Check(!((MenuItem)w.LinkMenu([(1,3)]).Items[2]).IsEnabled,"Hidden link source disabled");
            w.ApplyView(new());
        }
        {
            var arrowForm=w.ArrowEditor(1,3,out var applyArrow);
            applyArrow();
            Check(!w.Plan.CanUndo,"Unchanged arrow skips history");
            var arrowControls=Walk([arrowForm]).ToArray();
            var lagBox=arrowControls.OfType<TextBox>().Single();
            var picks=arrowControls.OfType<ComboBox>().ToArray();
            lagBox.Text="x";
            try{applyArrow();throw new Exception("Invalid lag accepted");}
            catch(FormatException){Check(!w.Plan.CanUndo,"Reject arrow lag before changing plan");}
            lagBox.Text="-20";picks[0].SelectedIndex=1;picks[1].SelectedValue="%";
            applyArrow();arrowForm.Close();
            Check(w.Plan.Jobs[2].Edges.SequenceEqual(new[]{new Edge(1,"SS",-20,true),new Edge(2)}),"Edit arrow percentage without changing sibling");
            w.Plan.Back(false);
            var cancelArrow=w.ArrowEditor(1,3,out _);cancelArrow.Close();
            Check(!w.Plan.CanUndo&&w.Plan.Jobs[2].Edges[0].Type=="FS","Cancel arrow and undo");
            w.Reset([J("First",3),J("Second",2),J("Third",2).Link("1,2")],null,true);
        }
        {
            var beforeJump=w.Plan.Current;
            MenuItem[] Targets(Row source,bool bar)=>w.BuildMenu(bar,false,bar?w.Timeline:nameCol,source,bar,0).Items.OfType<MenuItem>()
                .Single(m=>Equals(m.Header,L.T("Go to linked task","Към свързана задача"))).Items.OfType<MenuItem>().ToArray();
            var previous=Targets(w.Plan.Rows[2],true);
            Check(previous.Length==2&&previous[0].Header.ToString()!.Contains("FS"),"Multiple predecessors on bar");
            previous[0].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Check(ReferenceEquals(w.Table.SelectedItem,w.Plan.Rows[0]),"Jump to predecessor");
            Targets(w.Plan.Rows[0],false).Single().RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Check(ReferenceEquals(w.Table.SelectedItem,w.Plan.Rows[2])&&ReferenceEquals(beforeJump,w.Plan.Current),"Jump to successor without edits");
            w.ApplyView(new(Term:"Third"));
            Check(Targets(w.Plan.Rows[2],true).All(m=>!m.IsEnabled),"Hidden targets disabled");
            w.SelectChain(3,true,false);
            Check(w.Table.SelectedItems.Count==1&&w.Status.Text.EndsWith("2"),"Skip hidden chain members");
            w.ApplyView(new());
            w.SelectChain(3,true,false);
            Check(w.Table.SelectedItems.Count==3&&w.Chart.SelectedItems.Count==3&&ReferenceEquals(w.Plan.Current,beforeJump),"Chain selection mirrored without edits");
            w.Table.SelectedItems.Clear();w.Table.SelectedIndex=2;
        }
        {
            var linkEditor=w.LinkEditor(2,out var saveLinks);
            linkEditor.WindowStartupLocation=WindowStartupLocation.Manual;linkEditor.Left=-10000;linkEditor.Top=-10000;linkEditor.ShowInTaskbar=false;
            linkEditor.Show();linkEditor.UpdateLayout();
            var tableLinks=OrclGANTT.MainWindow.Find<DataGrid>(linkEditor)!;
            Check(tableLinks.Items.Count==2&&tableLinks.Columns[0].ActualWidth>=200,"Dependency table shows both links");
            Check(OrclGANTT.MainWindow.Relation(w.Plan.Rows[2],w.Plan.Rows[0])==-1&&OrclGANTT.MainWindow.Relation(w.Plan.Rows[0],w.Plan.Rows[2])==1,"Highlight incoming and outgoing dependencies");
            var linksBitmap=new RenderTargetBitmap((int)linkEditor.ActualWidth,(int)linkEditor.ActualHeight,96,96,PixelFormats.Pbgra32);
            linksBitmap.Render(linkEditor);var linkEncoder=new PngBitmapEncoder();linkEncoder.Frames.Add(BitmapFrame.Create(linksBitmap));
            using(var linkImage=File.Create("link-table.png"))linkEncoder.Save(linkImage);
            saveLinks();linkEditor.Close();
            Check(!w.Plan.CanUndo,"Link table no-op preserves history");
        }
        ((MenuItem)linkMenu.Items[1]).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Check(w.Plan.Jobs[2].After.SequenceEqual(new[]{2}),"Arrow menu removes only one dependency");
        {
            void PickParallel(){
                w.Table.SelectedItems.Clear();
                foreach(int i in new[]{3,1,0})w.Table.SelectedItems.Add(w.Plan.Rows[i]);
            }
            w.Reset([J("Start",1),J("Task",2,"1SS+1"),J("Skipped",1),J("End",0)],null,true);
            PickParallel();w.LinkGroup(1);
            Check(w.Plan.Jobs[1].Edges[0].Type=="SS"&&w.Plan.Jobs[1].Edges[0].Lag==1&&w.Plan.Jobs[3].After.SequenceEqual([1])&&w.Plan.Jobs[2].After.Length==0,"Common start preserves existing lag and skips unselected");
            var linkedOnce=w.Plan.Current;PickParallel();w.LinkGroup(1);
            Check(ReferenceEquals(linkedOnce,w.Plan.Current),"Repeated group link skips history");
            w.LinkGroup(-1);
            Check(w.Plan.Jobs[3].After.SequenceEqual([1,2]),"Common finish adds missing links once");
            w.Plan.Back(false);
            Check(ReferenceEquals(linkedOnce,w.Plan.Current),"Undo parallel links in one step");
            w.Reset([J("Start",1,"4"),J("Task",2),J("Skipped",1),J("End",0)],null,true);
            PickParallel();
            try{w.LinkGroup(1);throw new Exception("Cycle accepted");}
            catch(InvalidDataException){Check(!w.Plan.CanUndo&&w.Plan.Jobs[1].After.Length==0,"Group cycle rejected atomically");}
            w.Reset([J("Start",1),J("Task",2,"1"),J("Other",1,"2"),J("End",0,"1,2,3FS+2")],null,true);
            PickParallel();
            Check(w.InternalLinks(false)==3&&!w.Plan.CanUndo,"Count internal dependencies without edits");
            Check(w.InternalLinks(true)==3&&w.Plan.Jobs[1].Edges.Length==0,"Remove selected internal links");
            Check(w.Plan.Jobs[2].Edges.Single()==new Edge(2)&&w.Plan.Jobs[3].Edges.Single()==new Edge(3,"FS",2),"Preserve external successor and predecessor lag");
            PickParallel();
            var unlinkedPlan=w.Plan.Current;
            Check(w.InternalLinks(true)==0&&ReferenceEquals(unlinkedPlan,w.Plan.Current),"Repeated unlink skips history");
            w.Plan.Back(false);
            Check(!w.Plan.CanUndo&&w.Plan.Jobs[3].Edges.Length==3&&w.Plan.Jobs[1].After.Length==1,"Undo all internal links in one step");
            w.Reset([J("First",2),J("Skip",2),J("Last",2)],null,true);
            w.Table.SelectedItems.Clear();w.Table.SelectedItems.Add(w.Plan.Rows[0]);w.Table.SelectedItems.Add(w.Plan.Rows[2]);
            MenuItem[] PercentOptions()=>w.BuildMenu(true,false,w.Timeline,w.Plan.Rows[0],true,0).Items.OfType<MenuItem>()
                .Single(m=>Equals(m.Header,L.T("Set progress","Задай напредък"))).Items.OfType<MenuItem>().ToArray();
            var quickPercent=PercentOptions();
            Check(quickPercent.Length==5&&quickPercent[0].IsChecked,"Five quick progress options");
            quickPercent[3].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Check(w.Plan.Jobs.Select(j=>j.Progress).SequenceEqual(new[]{75,0,75})&&PercentOptions()[3].IsChecked,"Set percentage on nonadjacent tasks");
            w.QuickProgress(75);w.Plan.Back(false);
            Check(!w.Plan.CanUndo&&w.Plan.Jobs.All(j=>j.Progress==0),"Quick percentage no-op and undo");
            w.Reset([J("Done",1) with{ActualStart=friday,ActualFinish=friday,Progress=100}],null,true);
            w.Table.SelectedIndex=0;
            Check(PercentOptions().Take(4).All(m=>!m.IsEnabled)&&PercentOptions()[4].IsChecked,"Protect actual finish");
            w.Reset([J("First",2),J("Skip",2),J("Last",2) with{Deadline=friday.AddDays(10)}],null,true);
            w.Table.SelectedItems.Clear();w.Table.SelectedItems.Add(w.Plan.Rows[0]);w.Table.SelectedItems.Add(w.Plan.Rows[2]);
            var dueForm=w.DeadlineForm(out var saveDue);
            try{saveDue();throw new Exception("Mixed deadlines erased");}
            catch(FormatException){Check(!w.Plan.CanUndo,"Blank deadline requires explicit removal");}
            var datesBefore=w.Plan.Rows.Select(r=>(r.Start,r.Finish)).ToArray();
            Walk([dueForm]).OfType<DatePicker>().Single().SelectedDate=friday;
            saveDue();dueForm.Close();
            Check(w.Plan.Jobs[0].Deadline==friday&&w.Plan.Jobs[1].Deadline==null&&w.Plan.Jobs[2].Deadline==friday,"Common deadline on selection");
            Check(w.Plan.Rows[0].Missed&&datesBefore.SequenceEqual(w.Plan.Rows.Select(r=>(r.Start,r.Finish))),"Deadline flags delay without moving work");
            var removeDue=w.DeadlineForm(out var clearDue);
            Walk([removeDue]).OfType<CheckBox>().Single().IsChecked=true;clearDue();removeDue.Close();
            Check(w.Plan.Jobs.All(j=>j.Deadline==null),"Explicitly remove deadlines");
            w.Plan.Back(false);
            Check(w.Plan.Jobs[0].Deadline==friday&&w.Plan.Jobs[2].Deadline==friday,"Undo common deadline removal");
            w.Reset([J("Short",1),J("Long",5)],null,true);
            w.Table.SelectAll();
            var relativeDue=w.DeadlineForm(out var setRelativeDue);
            var basisDue=Walk([relativeDue]).OfType<ComboBox>().Single();
            var offsetDue=Walk([relativeDue]).OfType<TextBox>().Single();
            basisDue.SelectedIndex=2;offsetDue.Text="1.5";
            try{setRelativeDue();throw new Exception("Invalid offset");}catch(FormatException){Check(!w.Plan.CanUndo,"Reject fractional offset");}
            offsetDue.Text="2";setRelativeDue();
            Check(w.Plan.Rows.All(r=>r.Job.Deadline==r.Finish.AddDays(2)),"Calendar offset for each finish");
            basisDue.SelectedIndex=1;offsetDue.Text="-1";setRelativeDue();relativeDue.Close();
            Check(w.Plan.Rows.All(r=>r.Job.Deadline==r.Start.AddDays(-1)),"Negative start offset");
            w.Plan.Back(false);Check(w.Plan.Rows.All(r=>r.Job.Deadline==r.Finish.AddDays(2)),"Undo deadline offsets");
            var variancePrefs=new Prefs{Columns="Name:130,Deadline:100,Deadline variance:164,Finish:95",Right="Deadline variance"};
            w.Reset([J("Late",1) with{Deadline=friday.AddDays(-12)},J("On time",1) with{Deadline=friday},J("Early",1) with{Deadline=friday.AddDays(2)},J("Open",1)],null,true,variancePrefs);
            Check(w.Plan.Rows.Select(r=>r.Text("Deadline variance")).SequenceEqual(new[]{"+12","0","-2",""}),"Signed deadline differences");
            Check(variancePrefs.ShowDeadline(w.Plan.Rows[1])&&!variancePrefs.ShowDeadline(w.Plan.Rows[3]),"All deadline markers require dates");
            var lateOnly=variancePrefs with{DeadlineMarkers="Missed",MissedColour="#CB2070"};
            Check(w.Plan.Rows.Count(lateOnly.ShowDeadline)==1,"Only late deadline markers");
            Check(!w.Plan.Rows.Any((lateOnly with{DeadlineMarkers="Hidden"}).ShowDeadline),"Hide all markers");
            Check(!(w.Plan.Rows[1] with{Job=w.Plan.Jobs[1] with{ActualFinish=friday.AddHours(17)}}).Missed,"Finish on deadline day is on time");
            try{(lateOnly with{DeadlineMarkers="bad"}).Validate();throw new Exception("Bad marker");}catch(FormatException){Log("PASS Invalid deadline mode rejected");}
            var markerForm=w.MarkerForm(out var saveMarker);
            Walk([markerForm]).OfType<ComboBox>().Single().SelectedIndex=1;saveMarker();markerForm.Close();
            Check(w.Legend.Text.Contains(L.Tr("Missed deadline"))&&w.Legend.Text.Count(c=>c=='▼')==1,"Missed only legend");
            Store.Write(db,w.Plan.Jobs,w.Plan.Settings);
            Check(Store.Load(db).Settings.DeadlineMarkers=="Missed","Marker setting persists");
            w.Plan.Back(false);w.Refresh(0);
            Check(w.Plan.Settings.DeadlineMarkers=="All"&&w.Legend.Text.Count(c=>c=='▼')==2,"Undo and show both deadline keys");
            var completed=w.Plan.Rows[0] with{Job=w.Plan.Jobs[0] with{ActualFinish=friday.AddDays(-10)}};
            Check(completed.DeadlineVariance==2,"Deadline variance uses actual finish");
            Check(new Query(Sort:"Deadline variance").Show([w.Plan.Rows[0],completed with{Id=2}])[0].Id==2,"Numeric deadline sort");
            Store.Write(db,w.Plan.Jobs,variancePrefs);
            Check(Store.Load(db).Settings.Columns==variancePrefs.Columns,"Deadline column persistence");
            using(var testStore=new Store(db,false))Check(testStore.Schedule.Single().Id==16,"Deadline field version guard");
            Check(!Store.UsesField(w.Plan.Jobs,new Prefs(),"Deadline variance")&&Store.UsesField(w.Plan.Jobs,new Prefs{ReportKeys=["Deadline variance"]},"Deadline variance"),"Only guard projects using deadline field");
            Capture("deadline-column");
            w.Pages(new(Across:1)).WritePdf("schedule-deadlines.pdf");
            Check(new FileInfo("schedule-deadlines.pdf").Length>5000,"Deadline column PDF");
            w.ApplyView(new(Status:"Missed deadline"));
            var beforeTable=w.Plan.Current;
            var tablesMenu=w.BuildMenu(false,true,w.Table.Columns[1],null,false,0).Items.OfType<MenuItem>().Single(m=>Equals(m.Header,L.T("Tables","Таблици")));
            var deadlinePreset=tablesMenu.Items.OfType<MenuItem>().Single(m=>Equals(m.Header,L.Tr("Deadline table")));
            deadlinePreset.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Check(w.Table.Columns.Skip(1).Select(c=>c.SortMemberPath).SequenceEqual(new[]{"Name","Deadline","Deadline variance","Finish","Actual finish","Progress"}),"Deadline table field order");
            Check(w.Table.Items.Count==1&&ReferenceEquals(w.Plan.Jobs,beforeTable.Jobs),"Deadline table preserves filter and task data");
            var visibleText=w.TableText(false,true,out var filteredCount);
            Check(filteredCount==1&&visibleText.Split("\r\n").Length==2&&visibleText.Split("\r\n")[1].StartsWith(((Row)w.Table.Items[0]).Id+"\t"),"Copy visible rows with original IDs");
            deadlinePreset.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            w.Plan.Back(false);
            Check(ReferenceEquals(beforeTable,w.Plan.Current),"Undo deadline table and skip duplicate preset");
            var entryItem=tablesMenu.Items.OfType<MenuItem>().Single(m=>Equals(m.Header,L.T("Entry table","Въвеждане")));
            var varianceItem=tablesMenu.Items.OfType<MenuItem>().Single(m=>Equals(m.Header,L.T("Variance table","Отклонения")));
            varianceItem.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Check(w.Table.Columns[3].SortMemberPath=="Baseline start"&&w.Table.Columns[7].SortMemberPath=="Variance","Variance table contains both date comparisons");
            entryItem.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Check(w.Plan.Settings.Columns==new Prefs().Columns&&w.Plan.Settings.Right=="Deadline variance"&&w.Plan.Settings.Zoom==variancePrefs.Zoom,"Entry table preserves style and zoom");
            var checkedMenu=w.BuildMenu(false,true,w.Table.Columns[1],null,false,0).Items.OfType<MenuItem>().Single(m=>Equals(m.Header,L.T("Tables","Таблици")));
            Check(checkedMenu.Items.OfType<MenuItem>().Single(m=>m.IsChecked).Header.Equals(entryItem.Header),"Mark only active table");
            var namedColumns=w.Plan.Settings.Columns;
            w.SaveNamedTable("  Моя_таблица  ");
            foreach(string rejected in new[]{"","моя_таблица",new string('x',61)}){
                try{w.SaveNamedTable(rejected);throw new Exception("Invalid table name");}
                catch(FormatException){Log("PASS Invalid or duplicate table name rejected");}
            }
            varianceItem.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            w.LoadNamedTable("Моя_таблица");
            Check(w.Plan.Settings.Columns==namedColumns&&w.Table.Items.Count==1,"Named columns restored with filter");
            Store.Write(db,w.Plan.Jobs,w.Plan.Settings);
            Check(Store.Load(db).Settings.NamedTables["Моя_таблица"]==namedColumns,"Named table persists");
            using(var namedStore=new Store(db,false))Check(namedStore.Schedule.Single().Id==17,"Named table version guard");
            w.Plan.Back(false);
            Check(w.Plan.Settings.Columns!=namedColumns&&w.Plan.Settings.NamedTables.Count==1,"Undo named table switch");
            w.SaveNamedTable("Second");
            var beforeManage=w.Plan.Current;
            var manageForm=w.ManageTables(out var noRename);noRename();manageForm.Close();
            Check(ReferenceEquals(beforeManage,w.Plan.Current),"Unchanged table management");
            try{w.ChangeTable("Second",0,"Моя_таблица");throw new Exception("Overwrote table");}
            catch(FormatException){Check(ReferenceEquals(beforeManage,w.Plan.Current),"Rename conflict preserves saved layouts");}
            w.ChangeTable("Моя_таблица",0,"First");
            Check(w.Plan.Settings.NamedTables["First"]==namedColumns,"Rename table preserves saved columns");
            w.ChangeTable("First",1,"");
            Check(w.Plan.Settings.NamedTables["First"]==beforeManage.Settings.Columns,"Update saved columns");
            w.ChangeTable("First",2,"");
            Check(!w.Plan.Settings.NamedTables.ContainsKey("First")&&w.Plan.Settings.Columns==beforeManage.Settings.Columns,"Remove layout without changing active columns");
            w.Plan.Back(false);
            Check(w.Plan.Settings.NamedTables.Count==2,"Undo table removal");
            var localTables=w.Plan.Settings;
            var oldTemplate=OrclGANTT.MainWindow.SaveView(meta);
            Check(OrclGANTT.MainWindow.LoadView(oldTemplate,localTables).NamedTables==localTables.NamedTables,"Older view keeps local tables");
            var sharedTemplate=OrclGANTT.MainWindow.SaveView(meta with{NamedTables=new(){["Shared"]="Name:140,Days:60"}});
            Check(OrclGANTT.MainWindow.LoadView(sharedTemplate,localTables).NamedTables==localTables.NamedTables,"Foreign view does not replace tables");
            var importForm=w.ImportTableForm(sharedTemplate,out var takeTable);
            var picker=((StackPanel)((ScrollViewer)importForm.Content).Content).Children.OfType<DockPanel>().SelectMany(p=>p.Children.OfType<ComboBox>()).Single();
            picker.SelectedIndex=1;takeTable();
            Check(w.Plan.Settings.NamedTables["Shared"]=="Name:140,Days:60"&&w.Plan.Settings.Columns==localTables.Columns,"Copy named table alone");
            try{takeTable();throw new Exception("Overwrote import");}catch(FormatException){Check(w.Plan.Settings.NamedTables.Count==3,"Block duplicate table import");}
            importForm.Close();w.Plan.Back(false);
            Check(w.Plan.Settings==localTables,"Undo table import");
            var simpleForm=w.ImportTableForm(oldTemplate,out var importActive);
            ((StackPanel)((ScrollViewer)simpleForm.Content).Content).Children.OfType<DockPanel>().SelectMany(p=>p.Children.OfType<TextBox>()).Single().Text="Active";
            importActive();simpleForm.Close();
            Check(w.Plan.Settings.NamedTables["Active"]==meta.Columns,"Import active layout from unnamed template");
            var savedQuery=new Query("Incomplete","Name","test","Start",true,friday){Then="Days",Exclude=true};
            w.ApplyView(savedQuery);w.SaveFilter("  Review_1 ");
            var filterPrefs=w.Plan.Settings;
            Check(filterPrefs.NamedFilters["Review_1"]==savedQuery,"Save query and sort");
            try{w.SaveFilter("review_1");throw new Exception("Duplicate filter");}catch(FormatException){Check(filterPrefs==w.Plan.Settings,"Reject duplicate filter");}
            try{(savedQuery with{Sort="unknown"}).ValidateSaved();throw new Exception("Bad field");}catch(FormatException){Check(true,"Unknown sort key rejected");}
            Store.Write(db,w.Plan.Jobs,filterPrefs);
            Check(Store.Load(db).Settings.NamedFilters["Review_1"]==savedQuery,"Named filter roundtrip");
            using(var queryStore=new Store(db,false))Check(queryStore.Schedule.Single().Id==18,"Named filter version guard");
            Check(!OrclGANTT.MainWindow.SaveView(filterPrefs).Contains("Review_1")&&OrclGANTT.MainWindow.LoadView(oldTemplate,filterPrefs).NamedFilters==filterPrefs.NamedFilters,"Filter stays in project");
            w.ApplyView(new());
            var savedMenu=w.BuildMenu(false,true,w.Table.Columns[1],null,false,0).Items.OfType<MenuItem>().Single(m=>Equals(m.Header,L.T("Saved filters","Запазени филтри")));
            ((MenuItem)savedMenu.Items[3]).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Check(w.ChartTitle.ToolTip is TextBlock restoredFilter&&restoredFilter.Text.Contains("test"),"Apply saved filter by menu");
            w.RemoveFilter("Review_1");
            Check(w.Plan.Settings.NamedFilters.Count==0&&w.ClearFilter.Visibility==Visibility.Visible,"Removal leaves current query");
            w.Plan.Back(false);Check(w.Plan.Settings.NamedFilters.Count==1,"Undo saved filter removal");
            w.SaveFilter("Weekly","Next week");
            var weeklyQuery=w.Plan.Settings.NamedFilters["Weekly"];
            Check(weeklyQuery.From==null&&weeklyQuery.Through==null,"Relative query omits old dates");
            var nextYear=weeklyQuery.ResolvePeriod(new DateTime(2023,12,31));
            Check(nextYear.From==new DateTime(2024,1,1)&&nextYear.Through==new DateTime(2024,1,7)&&nextYear.Then=="Days","Next Monday across year with sort");
            Check((weeklyQuery with{RelativePeriod="This month"}).ResolvePeriod(new DateTime(2024,2,12)).Through==new DateTime(2024,2,29),"Relative leap month");
            Check(savedQuery.ResolvePeriod(DateTime.Today)==savedQuery,"Keep fixed period");
            Store.Write(db,w.Plan.Jobs,w.Plan.Settings);
            using(var relativeStore=new Store(db,false))Check(relativeStore.Schedule.Single().Id==19&&Store.Load(db).Settings.NamedFilters["Weekly"]==weeklyQuery,"Relative filter version and reload");
            w.ApplyView(weeklyQuery);
            Check(w.ChartTitle.ToolTip is TextBlock weeklyTip&&weeklyTip.Text.Contains(weeklyQuery.ResolvePeriod(w.Plan.Settings.CurrentDate??DateTime.Today).PeriodLabel()),"Resolve saved period on apply");
        }
        w.Reset(Enumerable.Range(1,80).Select(i=>J(i==80?new string('Ж',120):"Test",1)).ToArray(),null,true);
        {
            var customLabel=BarLabels.Default with{Right="Days"};
            w.Reset([J("A",1) with{Color="#112233",Labels=customLabel},J("B",1),J("C",0)],null,true);
            w.Table.SelectedItems.Clear();w.Table.SelectedItems.Add(w.Plan.Rows[0]);w.Table.SelectedItems.Add(w.Plan.Rows[2]);
            var colourForm=w.BulkColour(out var applyMixed);applyMixed();colourForm.Close();
            Check(!w.Plan.CanUndo&&w.Plan.Jobs[0].Color=="#112233","Unchanged mixed colours preserved");
            var labelsForm=w.BulkLabels(out var keepLabels);keepLabels();labelsForm.Close();
            Check(!w.Plan.CanUndo,"Keep mixed labels unchanged");
            w.SetBarLabels([1,3],[null,"Progress",null,"Start","None"]);
            Check(w.Plan.Jobs[0].Labels==customLabel with{Center="Progress",Above="Start",Below="None"}&&w.Plan.Jobs[0].Color=="#112233","Bulk labels preserve individual field and colour");
            Check(w.Plan.Jobs[1].Labels==null&&w.Plan.Jobs[2].Labels?.Right=="Default","Bulk labels skip unselected task");
            w.SetBarLabels([1,3],["Default","Default","Default","Default","Default"]);
            Check(w.Plan.Jobs[0].Labels==null&&w.Plan.Jobs[2].Labels==null,"Reset bulk labels to project style");
            w.Plan.Back(false);
            Check(w.Plan.Jobs[2].Labels?.Center=="Progress","Undo all label resets together");
            w.Plan.Back(false);
            try{w.SetBarColours([1,3],"Orange");throw new Exception("Bad colour accepted");}
            catch(FormatException){Check(!w.Plan.CanUndo,"Bad bulk colour rejected");}
            w.SetBarColours([1,3],"#CE6415");
            Check(w.Plan.Jobs[0].Labels==customLabel&&w.Plan.Jobs[0].Color=="#CE6415"&&w.Plan.Jobs[2].Color=="#CE6415"&&w.Plan.Jobs[1].Color=="","Bulk colour preserves labels and skipped row");
            Check(w.Table.SelectedItems.Count==2&&w.Chart.SelectedItems.Count==2,"Bulk colour keeps selection");
            w.Plan.Back(false);
            Check(!w.Plan.CanUndo&&w.Plan.Jobs[0].Color=="#112233"&&w.Plan.Jobs[2].Color=="","Single undo for bulk colour");
            w.SetBarColours([1,3],"");
            Check(w.Plan.Jobs[0].Color==""&&w.Plan.Jobs[0].Labels==customLabel,"Reset colours preserves labels");
            w.CopyBar(w.Plan.Jobs[0]);
            w.SetBarColours([1],"#123456");
            w.Table.SelectedItems.Clear();w.Table.SelectedItems.Add(w.Plan.Rows[1]);w.Table.SelectedItems.Add(w.Plan.Rows[2]);
            var oldTargets=w.Plan.Jobs;
            w.PasteBar();
            Check(w.Plan.Jobs[1]==(oldTargets[1] with{Labels=customLabel})&&w.Plan.Jobs[2]==(oldTargets[2] with{Labels=customLabel}),"Paste only copied snapshot of labels and colour");
            Check(w.Plan.Jobs[0].Color=="#123456","Do not edit source bar");
            var afterFormat=w.Plan.Current;w.PasteBar();
            Check(ReferenceEquals(afterFormat,w.Plan.Current),"Pasting same format skips undo");
            w.Plan.Back(false);
            Check(w.Plan.Jobs[1].Labels==null&&w.Plan.Jobs[2].Labels==null,"Undo pasted formats together");
            w.Reset(Enumerable.Range(1,80).Select(i=>J(i==80?new string('Ж',120):"Test",1)).ToArray(),null,true);
            w.PasteBar();
            Check(!w.Plan.CanUndo&&w.Plan.Jobs[0].Labels==null,"New project clears copied format");
        }
        var originalColumns=w.Plan.Settings.Columns;
        {
            var menuFreeze=w.BuildMenu(false,true,w.Table.Columns[2],null,false,0).Items.OfType<MenuItem>().Single(m=>Equals(m.Header,L.T("Freeze columns","Фиксиране на колони")));
            var commandsFreeze=menuFreeze.Items.OfType<MenuItem>().ToArray();
            Check(commandsFreeze.Length==3&&commandsFreeze[2].IsChecked,"Automatic freeze menu");
            commandsFreeze[0].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Check(w.FrozenCount(1200)==3&&w.FrozenCount(180)==1&&w.FrozenCount(1200)==3,"Freeze through Days adapts to narrow panes");
            Check(w.Table.FrozenColumnCount==w.FrozenCount(w.Table.ActualWidth),"Applied frozen count");
            commandsFreeze[1].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Check(w.FrozenCount(1200)==1,"Freeze numbers only");
            w.FreezeThrough("Missing");
            Check(w.FrozenCount(1200)==1&&!w.Plan.CanUndo,"Hidden freeze target and clean history");
            w.Reset(w.Plan.Jobs,null,true);
            Check(w.FrozenCount(1200)==2,"New project resets frozen columns");
            var properties=w.ColumnProperties("Days",out _);properties.Close();
            Check(!w.Plan.CanUndo,"Cancel column properties");
            foreach(var badWidth in new[]{"35","601","abc"}){
                try{w.SetColumn("Days","Test",badWidth);throw new Exception("Accepted width");}
                catch(FormatException){Check(!w.Plan.CanUndo,"Invalid column width "+badWidth);}
            }
            try{w.SetColumn("Days",new string('A',81),"123");throw new Exception("Accepted title");}
            catch(FormatException){Check(!w.Plan.CanUndo,"Invalid column title");}
            w.SetColumn("Days","  Срок  ","36");
            Check(Equals(w.Table.Columns[2].Header,"Срок")&&w.Table.Columns[2].Width.Value==36&&w.Table.Columns[2].SortMemberPath=="Days","Column title and width preserve field identity");
            var tableText=w.TableText(false,true,out var realCount);
            Check(tableText.Split("\r\n")[0].Split('\t')[2]=="Срок"&&realCount==w.Plan.Rows.Length,"Copy aliases and omit input rows");
            w.Table.SelectedItems.Clear();
            Check(w.TableText(true,true,out _)=="","No header-only clipboard on empty selection");
            w.Table.SelectedItems.Add(w.Table.Items[0]);
            Check(w.TableText(true,false,out var singleCount).StartsWith("1\t")&&singleCount==1,"Selected row without header");
            Store.Write(db,w.Plan.Jobs,w.Plan.Settings);
            Check(Store.Load(db).Settings.ColumnTitles["Days"]=="Срок","Column title persists");
            w.Plan.Back(false);
            Check(w.Plan.Settings.ColumnTitles.Count==0&&w.Plan.Settings.Columns==originalColumns,"Undo title and width together");
            w.SetColumn("Days","Duration","600");
            w.SetColumn("Days","","600");
            Check(Equals(w.Table.Columns[2].Header,w.Header("Days"))&&w.Table.Columns[2].Width.Value==600,"Clear column title");
            w.SetColumn("Days","","115","Right");
            w.SetColumn("Start","","110","Center");
            Check(w.Plan.Settings.Alignment("Name")=="Left"&&w.Plan.Settings.Alignment("Days")=="Right","Independent column alignment");
            w.Table.UpdateLayout();
            Check(w.Table.Columns[2].GetCellContent(w.Table.Items[0]) is TextBlock{TextAlignment:TextAlignment.Right},"Right aligned cell");
            Check(w.Table.Columns[3].GetCellContent(w.Table.Items[0]) is TextBlock{TextAlignment:TextAlignment.Center},"Centered cell");
            Store.Write(db,w.Plan.Jobs,w.Plan.Settings);
            Check(Store.Load(db).Settings.Alignment("Start")=="Center","Alignment persists");
            w.Plan.Back(false);
            Check(w.Plan.Settings.Alignment("Start")=="Left"&&w.Plan.Settings.Alignment("Days")=="Right","Undo alignment independently");
            try{w.SetColumn("Days","","115","Invalid");throw new Exception("Invalid alignment accepted");}
            catch(FormatException){Log("PASS Invalid alignment rejected");}
            w.SetColumn("Days","","115","Left");
            Check(w.Plan.Settings.Alignments.Count==0,"Reset alignment");
            w.Reset(w.Plan.Jobs,null,true);
        }
        w.MoveColumn("Name",-1);
        Check(!w.Plan.CanUndo,"Cannot move before row numbers");
        w.MoveColumn("Name",1);
        Check(w.Table.Columns[2].SortMemberPath=="Name"&&w.Table.Columns[0].Header.ToString()=="#","Move column and keep row numbers");
        w.FitColumns("Name");
        Check(w.Table.Columns[2].Width.Value==600&&w.Table.Columns[1].Width.Value==50,"AutoFit includes offscreen rows and only changes one column");
        w.Plan.Back(false);w.Plan.Back(false);
        Check(w.Plan.Settings.Columns==originalColumns,"Undo column move and fit");
        w.MoveColumn("Days",-1);w.FitColumns(null);
        Store.Write(db,w.Plan.Jobs,w.Plan.Settings);
        Check(Store.Load(db).Settings.Columns==w.Plan.Settings.Columns&&w.Table.Columns[1].SortMemberPath=="Days","Persist order and fitted widths");
        w.Reset([J("First",3),J("Second",2),J("Third",2)],null,true);
        {
            var a=(Row)w.Table.Items[0];
            var beforeBlock=w.Plan.Current;
            void RejectBlock(string field,string raw,string expected){
                try{w.PrepareBlock(a,field,raw);throw new Exception("Accepted invalid paste");}
                catch(FormatException ex){Check(ex.Message.Contains(expected,StringComparison.OrdinalIgnoreCase),"Reject paste "+expected);}
            }
            RejectBlock("Name","Changed\t2\nB\t-4","Row 2");
            RejectBlock("Progress","101%","%");
            RejectBlock("Links","1","Links");
            RejectBlock("Name","A\t3\nB","Column count");
            RejectBlock("Days","1\n2\n3\n4","existing");
            Check(w.Plan.Current==beforeBlock&&!w.Plan.CanUndo,"Rejected paste leaves history intact");
            var parsed=OrclGANTT.MainWindow.ReadBlock("\"A\tB\"\t\"one\r\ntwo\"\"!\"\r\n\t\r\n");
            Check(parsed.Count==2&&parsed[0][1]=="one\r\ntwo\"!"&&parsed[1][1]=="","Excel quotes, line breaks and trailing blank fields");
            var dialog=w.BlockPreview(a,"Name","Alpha\t5\r\nBeta\t\r\n",out var applyBlock);
            dialog.Left=-10000;dialog.Top=-10000;dialog.WindowStartupLocation=WindowStartupLocation.Manual;dialog.ShowInTaskbar=false;
            dialog.Show();dialog.UpdateLayout();
            Check(OrclGANTT.MainWindow.Find<DataGrid>(dialog)!.Items.Count==3&&w.Plan.Current==beforeBlock,"Paste preview is isolated");
            Check(OrclGANTT.MainWindow.Find<DataGrid>(dialog)!.Columns.Skip(1).All(c=>c.ActualWidth>=140),"Paste preview readable column widths");
            var picture=new RenderTargetBitmap((int)dialog.ActualWidth,(int)dialog.ActualHeight,96,96,PixelFormats.Pbgra32);
            picture.Render(dialog);var previewEncoder=new PngBitmapEncoder();previewEncoder.Frames.Add(BitmapFrame.Create(picture));
            using(var blockImageStream=File.Create("paste-preview.png"))previewEncoder.Save(blockImageStream);
            dialog.Close();
            Check(w.Plan.Current==beforeBlock,"Cancel paste preserves project");
            applyBlock();
            Check(w.Plan.Jobs[0].Name=="Alpha"&&w.Plan.Jobs[0].Days==5&&w.Plan.Jobs[1].Name=="Beta"&&w.Plan.Jobs[1].Days==2,"Paste block skips empty cells");
            w.Plan.Back(false);
            Check(w.Plan.Current==beforeBlock&&!w.Plan.CanUndo,"One undo for whole Excel block");
            w.Reset([J("First",3),J("Second",2),J("Third",2)],null,true);
        }
        w.UpdateLayout();w.UpdateLayout();
        Point BarPoint(){
            var strip=OrclGANTT.MainWindow.Find<Strip>((DataGridRow)w.Chart.ItemContainerGenerator.ContainerFromIndex(0))!;
            return strip.TranslatePoint(new Point((w.Plan.Rows[0].Start-Strip.Origin).Days*Strip.Zoom+12,strip.ActualHeight/2),w.Sheet);
        }
        double anchor=(viewer.HorizontalOffset+160)/Strip.Zoom;
        w.WheelZoom(1,160);w.UpdateLayout();
        Check(Strip.Zoom==32&&Math.Abs((viewer.HorizontalOffset+160)/Strip.Zoom-anchor)<.1,"Cursor date after wheel zoom");
        w.WheelZoom(-1,160);w.UpdateLayout();Check(Strip.Zoom==28&&!w.Plan.CanUndo,"Zoom keeps task history");
        Check(Strip.Tiers(new Prefs{Zoom=4})==(14,"Quarter")&&Strip.Tiers(new Prefs{Zoom=10})==(7,"Month")&&Strip.Tiers(new Prefs{Zoom=28})==(1,"Week"),"Year, quarter, month, week and day levels");
        Check(Strip.Weekend(friday.AddDays(1))&&Strip.Weekend(friday.AddDays(2))&&!Strip.Weekend(friday),"Weekend shading");
        Check(w.Chart.ColumnHeaderHeight==60&&w.Table.ColumnHeaderHeight==w.Chart.ColumnHeaderHeight&&w.Scale.Height==w.Chart.ColumnHeaderHeight,"Three compact header tiers aligned");
        {
            var specialLabels=new BarLabels("ID","Progress","Name","Start","Finish");
            var labelled=J("Custom labels",1) with{Labels=specialLabels,Progress=45,Color="#17678A"};
            w.Reset([J("Phase",1) with{Labels=BarLabels.Default with{Above="Name"}},labelled with{Level=1},J("Review",0) with{Labels=specialLabels}],null,true);
            w.UpdateLayout();w.UpdateLayout();
            Check(w.Table.RowHeight==w.Chart.RowHeight&&w.Chart.RowHeight>=w.Plan.Settings.Height+62,"Task labels keep rows aligned");
            Check(w.Plan.Jobs[0].LabelsFor(w.Plan.Settings).Right==w.Plan.Settings.Right&&w.Plan.Jobs[1].LabelsFor(w.Plan.Settings).Right=="Name","Per-task style fallback");
            Store.Write(db,w.Plan.Jobs,w.Plan.Settings);
            Check(Store.Load(db).Jobs[1].Labels==specialLabels,"Five label positions survive save and reopen");
            Capture("bar-labels");
            w.Reset([J("First",3),J("Second",2),J("Third",2)],null,true);w.UpdateLayout();w.UpdateLayout();
            Check(w.Table.RowHeight==w.Plan.Settings.RowSize,"Reset label spacing");
            const System.Windows.Input.ModifierKeys outlineMods=System.Windows.Input.ModifierKeys.Alt|System.Windows.Input.ModifierKeys.Shift;
            w.Table.SelectedItem=w.Table.Items[1];
            Check(!w.OutlineShortcut(System.Windows.Input.Key.Right,System.Windows.Input.ModifierKeys.Shift)&&!w.Plan.CanUndo,"Plain selection arrows preserved");
            Check(w.OutlineShortcut(System.Windows.Input.Key.Right,outlineMods)&&w.Plan.Jobs[1].Level==1,"Shortcut indent");
            Check(w.OutlineShortcut(System.Windows.Input.Key.Left,outlineMods)&&w.Plan.Jobs[1].Level==0,"Shortcut outdent");
            Check(w.OutlineShortcut(System.Windows.Input.Key.Down,outlineMods)&&w.Plan.Jobs[2].Name=="Second","Shortcut move down");
            Check(w.OutlineShortcut(System.Windows.Input.Key.Up,outlineMods)&&w.Plan.Jobs[1].Name=="Second","Shortcut move up");
            w.ApplyView(new Query(Sort:"Name"));
            var sortedPlan=w.Plan.Current;
            w.OutlineShortcut(System.Windows.Input.Key.Down,outlineMods);
            Check(ReferenceEquals(sortedPlan,w.Plan.Current),"Sorted view blocks outline shortcut");
            w.Reset([J("Z",1) with{Text1="Zed"},J("M",2),J("A",1) with{Text1="Alpha"}],null,true);
            w.ApplyView(new Query(Sort:"Name"));w.Table.SelectAll();w.Table.SelectedItems.Remove(w.Plan.Rows[1]);
            w.FillSelection("Text 1",false);
            Check(w.Plan.Jobs.Select(j=>j.Text1).SequenceEqual(["Alpha","","Alpha"]),"Fill down in sorted order skips gaps");
            var afterFill=w.Plan.Current;
            w.FillSelection("Text 1",false);w.FillSelection("Links",true);
            Check(w.Table.SelectedItems.Count==2&&ReferenceEquals(afterFill,w.Plan.Current),"Fill keeps selection and ignores repeats and links");
            w.FillSelection("Name",true);
            Check(w.Plan.Jobs[2].Name=="Z"&&w.Plan.Jobs[1].Name=="M","Fill up from last visible selected row");
            w.Plan.Back(false);Check(w.Plan.Current==afterFill,"Undo fill as one edit");
            w.Reset([J("Parent",1),J("Child",1) with{Level=1,Progress=30},J("Other",1)],null,true);
            w.Table.SelectAll();w.FillSelection("Progress",false);
            Check(w.Plan.Jobs[0].Progress==0&&w.Plan.Jobs[2].Progress==30,"Fill ignores summaries and blank rows");
            w.Reset([J("Root",1),J("Sub",1) with{Level=1},J("Leaf",1) with{Level=2},J("Other",1)],null,true);
            w.Table.SelectedItem=w.Plan.Rows[2];w.ShowLevel(1);
            Check(ReferenceEquals(w.Table.SelectedItem,w.Plan.Rows[0])&&w.Plan.Jobs[0].Fold&&w.Plan.Jobs[1].Fold,"Collapse to top ancestor");
            w.ApplyView(new Query(Sort:"Name"));
            var levelForm=w.LevelForm(out var setLevel);setLevel();levelForm.Close();
            Check(w.Table.Items.Count==3&&!w.Plan.Jobs[0].Fold&&w.Plan.Jobs[1].Fold&&ReferenceEquals(w.Table.Items[0],w.Plan.Rows[3]),"Outline through two levels keeps sorting");
            var limited=w.Plan.Current;
            w.ShowLevel(2);Check(ReferenceEquals(limited,w.Plan.Current),"Repeated level skips undo");
            w.ApplyView(new Query(Term:"Leaf"));w.ShowLevel(1);
            Check(ReferenceEquals(limited,w.Plan.Current)&&w.Table.Items.Count==3,"Filter keeps matching descendants");
            w.ApplyView(new());w.ShowLevel(31);
            Check(w.Plan.Jobs.All(j=>!j.Fold),"Expand entire outline");
            w.Plan.Back(false);Check(ReferenceEquals(limited,w.Plan.Current),"Undo level change");
            w.Reset([J("Root",1),J("Child",1) with{Level=1}],null,true);
            var oneRoot=w.LevelForm(out _);
            var levelOptions=Walk([oneRoot]).OfType<ComboBox>().Single();
            levelOptions.SelectedIndex=0;
            Check(((string)levelOptions.SelectedValue).EndsWith("1 row"),"Singular outline row label");
            oneRoot.Close();
            w.Reset([J("Root",1) with{Fold=true},J("Sub",1) with{Level=1,Fold=true},J("Leaf",1) with{Level=2},
                J("Another",1) with{Fold=true},J("Sibling",1) with{Level=1}],null,true);
            w.ApplyView(new Query(Term:"Sibling",Sort:"Name"));
            var beforeReveal=w.Plan.Current;
            try{w.RevealMatch(0);throw new Exception("Invalid target");}catch(FormatException){Check(w.Plan.Current==beforeReveal&&w.Table.Items.Count==2,"Bad target preserves filter");}
            w.RevealMatch(w.SearchId("Leaf",true,false));
            Check(w.Table.SelectedItem is Row{Id:3}&&w.Table.Items.Count==4,"Reveal deep search target");
            Check(!w.Plan.Jobs[0].Fold&&!w.Plan.Jobs[1].Fold&&w.Plan.Jobs[3].Fold,"Expand only ancestors");
            Check(w.Table.Items[0] is Row{Id:4},"Reveal keeps sort");
            var revealed=w.Plan.Current;w.RevealMatch(3);
            Check(ReferenceEquals(revealed,w.Plan.Current),"Repeated report target preserves history");
            w.Plan.Back(false);Check(ReferenceEquals(beforeReveal,w.Plan.Current),"Undo all ancestor expansions together");
            w.Reset([J("Start",1) with{Notes="Код 1"},J("Next",1) with{Notes="код",Text1="XYZ"},J("End",1) with{Notes="Код"},J("Final",1) with{Notes="Код"}],null,true);
            Check(w.SearchId("XYZ",false,false,"Text 1",true)==2,"Find in custom field");
            Check(w.SearchId("код",false,false,"Notes",true)==2,"Case insensitive note lookup");
            var findNote=w.SearchForm(out var doFind,out var foundId);
            Walk([findNote]).OfType<TextBox>().Single().Text="Код";
            Walk([findNote]).OfType<ComboBox>().Single().SelectedValue="Notes";
            foreach(var toggle in Walk([findNote]).OfType<CheckBox>().Take(2))toggle.IsChecked=true;
            doFind();findNote.Close();
            Check(foundId()==3,"Case-sensitive whole note");
            w.RevealMatch(foundId());w.RepeatSearch(false);
            Check(w.Table.SelectedItem is Row{Id:4},"F3 repeats note search");
            w.RepeatSearch(true);w.RepeatSearch(true);
            Check(w.Table.SelectedItem is Row{Id:4}&&!w.Plan.CanUndo,"Reverse wrap keeps case and exact settings");
            w.Reset(demo,null,true);
            var resetFind=w.SearchForm(out _,out _);
            Check(Equals(Walk([resetFind]).OfType<ComboBox>().Single().SelectedValue,"Name")&&Walk([resetFind]).OfType<CheckBox>().All(c=>c.IsChecked==false),"New project clears search options");
            resetFind.Close();
            Check(OrclGANTT.MainWindow.ReplaceValue("АБ аб","аб","XY",false,false)=="XY XY","Replace Cyrillic repeated matches");
            Check(OrclGANTT.MainWindow.ReplaceValue("Aab","a","B",true,false)=="Aab","Replace whole field only");
            Check(OrclGANTT.MainWindow.ReplaceValue("Aa","a","B",false,true)=="AB","Case sensitive replacement");
            w.Reset([J("A",1),J("AB",1),J("AC",1) with{Notes="A"}],null,true);
            w.Table.SelectedItems.Add(w.Table.Items[2]);
            var replaceForm=w.ReplaceForm(out var replaceApply);
            var edits=Walk([replaceForm]).OfType<TextBox>().ToArray();
            void PreviewReplace()=>Walk([replaceForm]).OfType<Button>().Single().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            edits[0].Text="A";PreviewReplace();
            try{replaceApply();throw new Exception("Allowed empty task name");}catch(FormatException){Check(!w.Plan.CanUndo,"Reject blank task name before replacement");}
            edits[1].Text="ZZ";PreviewReplace();
            Check(!w.Plan.CanUndo&&Walk([replaceForm]).OfType<ListBox>().Single().Items.Count==2,"Preview only selected rows without changes");
            edits[1].Text="X";
            try{replaceApply();throw new Exception("Outdated replacement");}catch(FormatException){Check(!w.Plan.CanUndo,"Replacement edits invalidate preview");}
            PreviewReplace();
            var proposed=Walk([replaceForm]).OfType<ListBox>().Single().Items.Cast<OrclGANTT.MainWindow.Replacement>().ToArray();
            var includeAll=Walk([replaceForm]).OfType<CheckBox>().Last();
            Check(proposed.All(x=>x.Include)&&includeAll.IsChecked==true,"Preview initially includes all changes");
            proposed[1].Include=false;
            Check(includeAll.IsChecked==null,"Mixed preview check state");
            proposed[0].Include=false;
            try{replaceApply();throw new Exception("Empty replacement selection");}catch(FormatException){Check(!w.Plan.CanUndo&&includeAll.IsChecked==false,"Reject empty replacement selection");}
            includeAll.IsChecked=true;includeAll.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
            Check(proposed.All(x=>x.Include),"Reselect all changes");
            replaceApply();replaceForm.Close();
            Check(w.Plan.Jobs.Select(j=>j.Name).SequenceEqual(["X","AB","XC"])&&w.Plan.Jobs[2].Notes=="A","Replace selection preserves other fields");
            w.Plan.Back(false);Check(w.Plan.Jobs[0].Name=="A"&&w.Plan.Jobs[2].Name=="AC","Undo replacements in one step");
            w.Refresh(0);
            var subsetForm=w.ReplaceForm(out var applySubset);
            var inputsSubset=Walk([subsetForm]).OfType<TextBox>().ToArray();
            inputsSubset[0].Text="A";inputsSubset[1].Text="B";
            Walk([subsetForm]).OfType<Button>().Single().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            ((OrclGANTT.MainWindow.Replacement)Walk([subsetForm]).OfType<ListBox>().Single().Items[1]).Include=false;
            applySubset();subsetForm.Close();
            Check(w.Plan.Jobs.Select(j=>j.Name).SequenceEqual(["B","AB","BC"]),"Skip unchecked preview row");
            w.Reset([J("Due",1),J("Partial",5) with{Progress=10},J("Ahead",5) with{Progress=90},J("Milestone",0)],null,true);
            var beforeProgressUpdate=w.Plan.Current;
            void ProgressUpdate(int scopeIndex,int modeIndex){
                var update=w.ProgressForm(false,out var updateJobs);
                var options=Walk([update]).OfType<ComboBox>().ToArray();
                Walk([update]).OfType<DatePicker>().Single().SelectedDate=friday;
                options[0].SelectedIndex=scopeIndex;options[1].SelectedIndex=modeIndex;updateJobs();update.Close();
            }
            ProgressUpdate(2,1);
            Check(w.Plan.Jobs.Select(j=>j.Progress).SequenceEqual([100,10,90,100]),"Finish-only update includes deadline day and milestones");
            Check(w.Plan.Settings.StatusDate==friday&&w.Plan.Jobs.All(j=>j.ActualFinish==null),"Update sets status date without inventing actuals");
            var completeOnly=w.Plan.Current;ProgressUpdate(2,1);
            Check(ReferenceEquals(completeOnly,w.Plan.Current),"Skip repeated finish-only update");
            w.Plan.Back(false);w.Refresh(0);
            Check(ReferenceEquals(beforeProgressUpdate,w.Plan.Current),"Undo progress and status date together");
            w.ApplyView(new Query(Term:"Partial"));ProgressUpdate(1,0);
            Check(w.Plan.Jobs[1].Progress==20&&w.Plan.Jobs[0].Progress==0,"Only visible progress updated");
            w.ApplyView(new());ProgressUpdate(2,0);
            Check(w.Plan.Jobs[2].Progress==90,"Keep higher actual progress");
            w.Reset([J("Start",1),J("Next",1,"1"),J("Other",2)],null,true);
            var moveForm=w.ProgressForm(true,out var applyMovePreview);
            var moveDate=Walk([moveForm]).OfType<DatePicker>().Single();
            moveDate.SelectedDate=friday;
            var previewMove=Walk([moveForm]).OfType<Button>().Single();
            var moves=Walk([moveForm]).OfType<ListBox>().Single();
            previewMove.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(!w.Plan.CanUndo&&moves.Items.Count==2&&moves.Items[1].ToString()!.Contains("Next"),"Preview rescheduling includes successor outside selection");
            moveDate.SelectedDate=friday.AddDays(3);
            Check(moves.Items.Count==0&&moves.Visibility==Visibility.Collapsed,"Clear preview on date change");
            previewMove.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var moveText=(string)moves.Items[1];
            applyMovePreview();moveForm.Close();
            Check(moveText.Contains(w.Plan.Rows[1].Start.ToString("dd.MM.yyyy"))&&w.Plan.Rows[1].Start>friday.AddDays(3),"Reschedule matches preview");
            var previewOnly=w.ProgressForm(false,out _);
            Walk([previewOnly]).OfType<DatePicker>().Single().SelectedDate=friday.AddDays(10);
            var originalPreview=w.Plan.Current;
            Walk([previewOnly]).OfType<Button>().Single().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(Walk([previewOnly]).OfType<ListBox>().Single().Items[0].ToString()!.Contains("0% → 100%"),"Progress preview percentages");
            previewOnly.Close();
            Check(ReferenceEquals(originalPreview,w.Plan.Current),"Cancel preview preserves dates and progress");
            w.Reset([J("Top",1),J("Sub",1) with{Level=1},J("Other",2)],null,true);
            w.Table.SelectedItem=w.Plan.Rows[1];
            var setSome=w.BaselineForm(false,out var saveSome);
            Walk([setSome]).OfType<ComboBox>().Single().SelectedIndex=2;saveSome();setSome.Close();
            Check(w.Plan.Jobs.Count(w.Plan.HasSnapshot)==1&&w.Plan.Jobs[1].BaseStart==friday,"Only selected baseline, no parent changes");
            var firstSnapshot=w.Plan.Jobs[1].Plans[0];
            w.Commit(1,"Days","4");
            var addMissing=w.BaselineForm(false,out var fillMissing);fillMissing();addMissing.Close();
            Check(w.Plan.Jobs.All(w.Plan.HasSnapshot)&&w.Plan.Jobs[1].Plans[0]==firstSnapshot,"Fill missing baselines without overwrite");
            var allStored=w.Plan.Current;
            w.ApplyView(new Query(Term:"Other"));
            var removeSome=w.BaselineForm(true,out var clearSome);
            Walk([removeSome]).OfType<ComboBox>().Single().SelectedIndex=1;
            try{clearSome();throw new Exception("Unconfirmed removal");}catch(FormatException){Check(ReferenceEquals(allStored,w.Plan.Current),"Require baseline confirmation");}
            Walk([removeSome]).OfType<CheckBox>().Single().IsChecked=true;clearSome();removeSome.Close();
            Check(w.Plan.Jobs[2].BaseFinish==null&&w.Plan.Jobs.Count(w.Plan.HasSnapshot)==2,"Clear visible baseline only");
            w.Plan.Back(false);Check(ReferenceEquals(allStored,w.Plan.Current),"Undo partial baseline removal");
            w.Reset(allStored.Jobs,null,true);
            var copyPlan=w.CopyBaselineForm(out var copyStored);copyStored();copyPlan.Close();
            Check(w.Plan.Settings.Slot==0&&w.Plan.Jobs[1].Plans[1]==firstSnapshot,"Copy stored baseline instead of live dates");
            w.Plan.Baseline(true,[3]);w.Plan.Baseline(false,[2]);
            var beforeCopy=w.Plan.Current;
            try{w.Plan.CopyBaseline(1,false);throw new Exception("Unconfirmed copy");}catch(FormatException){Check(ReferenceEquals(beforeCopy,w.Plan.Current),"Atomic copy protection");}
            w.Plan.CopyBaseline(1,true);
            Check(w.Plan.Jobs[2].Plans[1]!=null&&w.Plan.Jobs[1].Plans[1]==w.Plan.Jobs[1].Plans[0],"Copy skips absent source rows");
            w.Plan.Back(false);Check(ReferenceEquals(beforeCopy,w.Plan.Current),"Undo baseline copy");
            w.ApplyView(new Query(Term:"Sub"));
            var pair=w.ComparePlansForm(out var jumpPair);
            var linesPair=Walk([pair]).OfType<ListBox>().Single();
            Check(linesPair.Items.Count==2&&linesPair.Items[1].ToString()!.Contains("-"),"Compare filtered baseline rows with parent");
            var picksPair=Walk([pair]).OfType<ComboBox>().ToArray();
            picksPair[0].SelectedIndex=1;linesPair.SelectedIndex=0;jumpPair();
            Check(ReferenceEquals(beforeCopy,w.Plan.Current),"Identical slots ignore navigation");
            picksPair[1].SelectedIndex=0;
            Check(linesPair.Items[1].ToString()!.Contains("+"),"Reverse baseline changes");
            picksPair[1].SelectedIndex=10;
            Check(linesPair.Items[0].ToString()!.Contains(L.T("Missing","Липсва"))&&w.Plan.Settings.Slot==0,"Missing baseline without switching");
            pair.Close();
        }
        {
            w.Reset([J("Group",1),J("Child",1) with{Level=1},J("B",2),J("C",1,"2SS+1")],null,true);
            w.Table.SelectedItems.Add(w.Table.Items[2]);
            w.StepSelection(1);
            Check(w.Plan.Jobs[0].Name=="C"&&w.Plan.Rows[0].Links=="3SS+1"&&w.Plan.Jobs[2].Level==1,"Move group plus sibling with link remap");
            Check(w.Table.SelectedItems.Count==2,"Keep group selection after move");
            w.StepSelection(-1);
            Check(w.Plan.Jobs[0].Name=="Group"&&w.Plan.Rows[3].Links=="2SS+1","Move selection back up");
            w.Reset([J("A",1),J("B",1),J("C",1),J("D",1)],null,true);
            w.Table.SelectedItems.Add(w.Table.Items[2]);w.StepSelection(1);
            Check(!w.Plan.CanUndo,"Reject disjoint move");
            w.Table.UnselectAll();w.Table.SelectedItems.Add(w.Table.Items[0]);w.Table.SelectedItems.Add(w.Table.Items[1]);
            w.UpdateLayout();w.UpdateLayout();
            var multiPoint=BarPoint();
            var groupDrop=multiPoint+new Vector(0,w.Chart.RowHeight*2.25);
            Check(w.PickTask(multiPoint,false)&&w.MovePointer(groupDrop,false),"Drag selected bars");
            w.ReleasePointer(groupDrop);
            Check(w.Plan.Jobs[0].Name=="C"&&w.Plan.Jobs[1].Name=="A"&&w.Plan.Jobs[2].Name=="B","Drop adjacent bars as one block");
            w.Plan.Back(false);
            Check(!w.Plan.CanUndo&&w.Plan.Jobs[0].Name=="A","Single undo for selected bars");
            w.Reset([J("First",3),J("Second",2),J("Third",2)],null,true);w.UpdateLayout();w.UpdateLayout();
        }
        var startPoint=BarPoint();
        var singleDrop=startPoint+new Vector(0,w.Chart.RowHeight*2.25);
        Check(w.PickTask(startPoint,false)&&w.MovePointer(singleDrop,false),"Hit chart and preview vertical drag");
        Capture("drop");w.ReleasePointer(singleDrop);
        Check(w.Plan.Jobs[2].Name=="First","Bar drag reorders tasks");
        w.UpdateLayout();w.UpdateLayout();
        startPoint=BarPoint();
        Check(w.PickTask(startPoint,false)&&w.MovePointer(startPoint+new Vector(84,0),false),"Hit bar for date drag");
        w.ReleasePointer(startPoint+new Vector(84,0));
        Check(w.Plan.Rows[0].Start==friday.AddDays(3),"Bar drop updates dates");
        w.UpdateLayout();w.UpdateLayout();
        var cellPoint=((DataGridRow)w.Table.ItemContainerGenerator.ContainerFromIndex(1)).TranslatePoint(new Point(80,16),w.Sheet);
        Check(w.PickTask(cellPoint,false)&&w.MovePointer(cellPoint+new Vector(36,0),false),"Hit task name for indent");
        w.ReleasePointer(cellPoint+new Vector(36,0));Check(w.Plan.Jobs[1].Level==1,"Name drag changes outline");
        w.Reset(demo,null,true);w.Commit(1,"Days","4");w.Drag(w.Plan.Rows[1],1,true);Check(w.Plan.Jobs[1].Days>=5,"Cell edit and resize");
        w.LinkRows(2,3);Check(w.Plan.Jobs[3].After.Contains(3),"Link gesture handler");
        w.Reset(demo,null,true);
        w.Table.SelectedItems.Clear();w.Table.SelectedItems.Add(w.Plan.Rows[1]);w.Table.SelectedItems.Add(w.Plan.Rows[2]);
        w.ApplySelection(j=>j with{Progress=42});
        Check(w.Plan.Jobs.Count(j=>j.Progress==42)==2,"Multi-row progress");
        w.Plan.Back(false);w.Refresh(1);Check(w.Plan.Jobs.Count(j=>j.Progress==42)==0,"Atomic undo");
        w.Table.SelectedItems.Add(w.Plan.Rows[3]);w.DeleteSelection();
        Check(w.Plan.Rows.Length==7&&w.Plan.Rows[2].Links=="2","Multi-row delete and link repair");
        w.Reset(demo,null,true,new Prefs{Zoom=10,Critical=true});w.Width=1320;w.Height=790;Capture("overview");
        {
            Check(w.Plan.Settings.MilestoneShape=="Diamond","Default milestone diamond");
            {
                var gridPrefs=new Prefs{CalendarLines=false,GridColour="#93A7BD"};
                w.Reset(demo,null,true,gridPrefs);
                var gridForm=w.GridForm(out var applyGrid);applyGrid();gridForm.Close();
                Check(!w.Plan.CanUndo&&w.Chart.GridLinesVisibility==DataGridGridLinesVisibility.Horizontal&&w.Table.GridLinesVisibility==DataGridGridLinesVisibility.All,"Separate calendar and grid lines");
                Check(w.Table.RowHeight==w.Chart.RowHeight&&Equals(w.Chart.HorizontalGridLinesBrush,w.Table.VerticalGridLinesBrush),"Synchronized rows and grid colour");
                Store.Write(db,w.Plan.Jobs,w.Plan.Settings);
                Check(Store.Load(db).Settings is {CalendarLines:false,GridColour:"#93A7BD"},"Grid settings persist");
                Capture("grid-horizontal");
                var markerPrefs=new Prefs{Columns="Task indicators:135,Name:165,Days:60,Deadline:100"};
                w.Reset([J("Review",4) with{Notes="Review the plan",Rule="Start no earlier than",Limit=friday,Pauses=[new(2,1)],Deadline=friday},
                    J("Approval",1) with{Deadline=friday},J("Normal",1)],null,true,markerPrefs);
                Check(w.Plan.Rows[0].Text("Task indicators")=="✎ ◆ Ⅱ !"&&w.Plan.Rows[0].MarkDetails!.Contains("Review the plan"),"Combined indicators and notes");
                Check(w.Plan.Rows[1].Text("Task indicators")=="▼"&&w.Plan.Rows[2].MarkDetails==null,"Normal deadline and no marks");
                Check(((Row)w.Table.Items[3]).MarkDetails==null,"No indicators on input rows");
                Capture("task-marks");
                var markCell=w.Table.Columns[1].GetCellContent(w.Table.Items[0]);
                Check(markCell?.ToolTip is string noteDetails&&noteDetails.Contains(L.Tr("Missed deadline")),"Indicator tooltip binding");
                Store.Write(db,w.Plan.Jobs,w.Plan.Settings);
                using(var marksStore=new Store(db,false))Check(marksStore.Schedule.Single().Id==20,"Task indicators version guard");
                Check(Store.UsesField([],new Prefs{NamedTables=new(){["Review"]=markerPrefs.Columns}},"Task indicators"),"Indicator in saved layout");
                Check(Store.UsesField([],new Prefs{NamedFilters=new(){["Review"]=new Query(Sort:"Task indicators")}},"Task indicators"),"Indicator in saved filter");
                foreach(string mode in Query.ReviewStates.Take(3))Check(new Query(mode).Show(w.Plan.Rows).Single().Id==1,"Review filter "+mode);
                Check(new Query("With deadlines").Show(w.Plan.Rows).Length==2,"All deadlines including on time");
                Check(new Query("With notes",Through:friday.AddDays(-1)).Show(w.Plan.Rows).Length==0,"Notes intersect date period");
                Check(new Query("Has issues").Show(w.Plan.Rows).SequenceEqual(w.Plan.Rows.Where(r=>Batch.Issues(r).Any())),"Issues filter matches project check");
                w.ApplyView(new Query("Split tasks"));
                var reviewFilter=w.FilterForm(out var applyReview);applyReview();reviewFilter.Close();
                Check(w.Table.Items.Count==1&&w.ChartTitle.ToolTip is TextBlock reviewTip&&reviewTip.Text.Contains("Split tasks"),"Review filter dialog");
                w.SaveFilter("Review");
                Store.Write(db,w.Plan.Jobs,w.Plan.Settings);
                using(var reviewStore=new Store(db,false))Check(reviewStore.Schedule.Single().Id==21&&Store.Load(db).Settings.NamedFilters["Review"].Status=="Split tasks","Review filter file guard and restore");
                var textPrefs=gridPrefs with{SummaryText=new("#135C42",true),MilestoneText=new("#9D3262",true)};
                w.Reset(demo,null,true,textPrefs);
                var textForm=w.TaskTextForm(out var applyTextStyle);applyTextStyle();textForm.Close();
                Check(!w.Plan.CanUndo&&textPrefs.RowStyle(w.Plan.Rows[0])==textPrefs.SummaryText,"Summary text style and no-op dialog");
                Check(textPrefs.RowStyle(w.Plan.Rows[4])==textPrefs.MilestoneText&&textPrefs.RowStyle(w.Plan.Rows[1])==null,"Milestone and normal styles");
                Check(textPrefs.RowStyle((Row)w.Table.Items[demo.Length])==null,"Blank input rows have no task style");
                Check(textPrefs.RowStyle(w.Plan.Rows[4] with{Summary=true})==textPrefs.SummaryText,"Summary takes precedence");
                Store.Write(db,w.Plan.Jobs,w.Plan.Settings);
                Check(Store.Load(db).Settings.MilestoneText==textPrefs.MilestoneText,"Task text style persists");
                Capture("grid-styles");
                w.Pages(new(Across:1)).WritePdf("schedule-grid-styles.pdf");
                Check(new FileInfo("schedule-grid-styles.pdf").Length>5000,"Styled table PDF");
                var conditional=w.TaskTextForm(out var applyRule);
                Walk([conditional]).OfType<ComboBox>().Single().SelectedIndex=5;applyRule();conditional.Close();
                var highlighted=w.Plan.Settings;
                Check(highlighted.Emphasis=="Complete"&&highlighted.RowStyle(w.Plan.Rows[1])==highlighted.HighlightText,"Completed task emphasis");
                Check(highlighted.RowStyle(w.Plan.Rows[0])==highlighted.SummaryText&&highlighted.RowStyle(w.Plan.Rows[4])==highlighted.MilestoneText,"Preserve other task styles");
                var lateMarker=w.Plan.Rows[4] with{Job=w.Plan.Jobs[4] with{Deadline=w.Plan.Rows[4].Finish.AddDays(-1)}};
                Check((highlighted with{Emphasis="Missed deadline"}).StyleKey(lateMarker)=="Highlight","Missed milestone takes priority");
                Check(highlighted.StyleKey((Row)w.Table.Items[demo.Length])=="","Skip blank input when highlighting");
                Capture("grid-emphasis");
                Store.Write(db,w.Plan.Jobs,w.Plan.Settings);
                Check(Store.Load(db).Settings.Emphasis=="Complete","Conditional formatting persists");
                w.Commit(1,"Progress","25");
                Check(highlighted.StyleKey(w.Plan.Rows[1])=="","Emphasis follows progress edit");
                w.Reset(demo,null,true,new Prefs{RowLines=false,ColumnLines=false});
                Check(w.Table.GridLinesVisibility==DataGridGridLinesVisibility.None&&w.Chart.GridLinesVisibility==DataGridGridLinesVisibility.Vertical,"Calendar intervals alone");
                try{(gridPrefs with{RowLines=false,ColumnLines=false}).Validate();throw new Exception("Empty grid");}catch(FormatException){Log("PASS Empty grid selection rejected");}
                w.Pages(new(Across:1)).WritePdf("schedule-grid-lines.pdf");
                Check(new FileInfo("schedule-grid-lines.pdf").Length>5000,"Calendar-only lines PDF");
                var isoPrefs=new Prefs{WeekLabels="Both",Zoom=28};
                var yearEnd=new DateTime(2020,12,28);
                string WeekText(Prefs s,DateTime date,int room)=>Strip.WeekLabel(s,date,room,CultureInfo.InvariantCulture);
                Check(WeekText(isoPrefs,yearEnd,195)=="W53 · 28 Dec – 03 Jan","ISO week 53 over New Year");
                Check(WeekText(isoPrefs,yearEnd.AddDays(7),65)=="W01","Narrow ISO week 1");
                Check(WeekText(isoPrefs with{WeekLabels="Number"},yearEnd,195)=="W53","ISO number alone");
                Check(WeekText(isoPrefs with{FirstDay=6},yearEnd.AddDays(-1),195)=="27 Dec – 02 Jan","Sunday weeks fall back to dates");
                w.Reset(demo,null,true,isoPrefs);
                var scaleForm=w.ScaleForm(out var applyScale);applyScale();scaleForm.Close();
                Check(!w.Plan.CanUndo&&w.Plan.Settings.WeekLabels=="Both","Week label dialog no-op");
                Store.Write(db,w.Plan.Jobs,w.Plan.Settings);
                Check(Store.Load(db).Settings.WeekLabels=="Both","Week label file round trip");
                Capture("iso-weeks");
                var dayPrefs=isoPrefs with{Zoom=36,DayLabels="Both"};
                var bulgarian=CultureInfo.GetCultureInfo("bg-BG");
                Check(Strip.DayLabel(dayPrefs,yearEnd,36,bulgarian)=="Пн 28","Bulgarian day and date");
                Check(Strip.DayLabel(dayPrefs,yearEnd,35,bulgarian)=="28","Narrow day label");
                Check(Strip.DayLabel(dayPrefs,yearEnd.AddDays(5),36,bulgarian)=="Сб 02","Bulgarian Saturday");
                Check(Strip.DayLabel(dayPrefs with{DayLabels="Day"},yearEnd.AddDays(6),22,CultureInfo.InvariantCulture)=="Su","Sunday abbreviation");
                w.Reset(demo,null,true,dayPrefs);
                var dailyForm=w.ScaleForm(out var applyDays);applyDays();dailyForm.Close();
                Capture("weekday-dates");
                w.Zoom(10);w.Zoom(42);
                Store.Write(db,w.Plan.Jobs,w.Plan.Settings);
                Check(Store.Load(db).Settings.DayLabels=="Both","Keep weekday preference across zoom and save");
            }
            Check(Strip.ProgressBounds("Full",4,15,30,20)==new Rect(4,5,30,20),"Full progress height");
            Check(Strip.ProgressBounds("Middle",4,15,30,20)==new Rect(4,12.5,30,5),"Middle progress stripe");
            Check(Strip.ProgressBounds("Bottom",4,15,30,20)==new Rect(4,19,30,5),"Bottom progress stripe");
            try{(new Prefs{ProgressStyle="Unknown"}).Validate();throw new Exception("Invalid progress");}
            catch(FormatException){Log("PASS Invalid progress style rejected");}
            w.Reset(demo,null,true,new Prefs{ProgressStyle="Hidden"});
            Check(!w.Legend.Text.Contains(L.Tr("Progress"))&&Strip.ProgressBounds("Hidden",4,15,30,20).IsEmpty,"Hide progress fill and key");
            w.Reset(demo,null,true,new Prefs{Zoom=28,ProgressStyle="Bottom"});
            var stripeForm=w.StylesForm(out var applyStripe);applyStripe();stripeForm.Close();
            Store.Write(db,w.Plan.Jobs,w.Plan.Settings);
            Check(Store.Load(db).Settings.ProgressStyle=="Bottom"&&w.Legend.Text.Contains("━"),"Progress style dialog and file round trip");
            Capture("progress-stripe");
            w.Pages(new(Across:1)).WritePdf("schedule-progress-stripe.pdf");
            Check(new FileInfo("schedule-progress-stripe.pdf").Length>5000,"Progress stripe PDF");
            Check(Strip.CentreText("Auto",Brushes.Yellow)==Brushes.Black&&Strip.CentreText("Auto",Brushes.Navy)==Brushes.White,"Automatic contrast for light and dark fills");
            Check(Strip.CentreText("White",Brushes.Yellow)==Brushes.White&&Strip.CentreText("Black",Brushes.Navy)==Brushes.Black,"Forced centre label colours");
            try{(new Prefs{CenterInk="bad"}).Validate();throw new Exception("Invalid ink");}catch(FormatException){Log("PASS Invalid centre ink rejected");}
            w.Reset([J("Light bar",4) with{Color="#FFFFBE",Progress=50},J("Dark bar",4) with{Color="#172B45"},J("Light bar only",4) with{Color="#FAEF82"}],null,true,new Prefs{Zoom=28,Done="#124077"});
            Capture("label-contrast");
            w.Pages(new(Across:1)).WritePdf("schedule-centre-contrast.pdf");
            Check(new FileInfo("schedule-centre-contrast.pdf").Length>5000,"Contrast PDF");
            var inkForm=w.StylesForm(out var applyInk);
            Walk([inkForm]).OfType<ComboBox>().Single(c=>Equals(c.SelectedValue,"Auto")).SelectedIndex=2;
            applyInk();inkForm.Close();
            Store.Write(db,w.Plan.Jobs,w.Plan.Settings);
            Check(Store.Load(db).Settings.CenterInk=="Black","Centre colour persists");
            try{(new Prefs{MilestoneShape="Unknown"}).Validate();throw new Exception("Bad symbol accepted");}
            catch(FormatException){Log("PASS Invalid milestone symbol rejected");}
            foreach(var symbol in new[]{"Diamond","Circle","Square"}){
                var testSymbol=new DrawingVisual();
                using(var drawSymbol=testSymbol.RenderOpen())Strip.DrawMilestone(drawSymbol,Brushes.Black,symbol,10,10);
                Check(testSymbol.ContentBounds.Width is >=12 and <15&&testSymbol.ContentBounds.Height is >=12 and <15,"Milestone bounds "+symbol);
            }
            foreach(var (kind,depth) in new[]{("Bracket",12),("Line",2),("Rounded",8)}){
                var sampleBar=new DrawingVisual();
                using(var drawBar=sampleBar.RenderOpen())Strip.DrawSummary(drawBar,Brushes.Black,kind,0,10,3);
                Check(sampleBar.ContentBounds.Width==3&&sampleBar.ContentBounds.Height==depth,"Short summary "+kind);
            }
            w.Reset([J("Top",1),J("Child",1) with{Level=1}],null,true,new Prefs{SummaryShape="Line"});
            Check(w.Legend.Text.Contains("─"),"Summary legend line");
            w.Reset(demo,null,true,new Prefs{Zoom=10,MilestoneShape="Circle",SummaryShape="Rounded"});
            Store.Write(db,w.Plan.Jobs,w.Plan.Settings);
            Check(Store.Load(db).Settings.MilestoneShape=="Circle","Milestone symbol persists");
            var styleForm=w.StylesForm(out var applyStyle);applyStyle();styleForm.Close();
            Check(w.Plan.Settings.MilestoneShape=="Circle","Symbol style dialog");
            Check(w.Plan.Settings.SummaryShape=="Rounded"&&Store.Load(db).Settings.SummaryShape=="Rounded","Summary shape persists");
            var stateBeforeHelp=w.Plan.Current;
            var guide=w.ShortcutsForm();
            var guideSearch=Walk([guide]).OfType<TextBox>().Single();
            var guideEntries=Walk([guide]).OfType<ListBox>().Single();
            int totalEntries=guideEntries.Items.Count;
            guideSearch.Text=" ctrl+shift+v ";
            Check(guideEntries.Items.Count==1&&guideEntries.Items[0].ToString()!.Contains("Ctrl+Shift+V"),"Shortcut lookup ignores case and spaces");
            guideSearch.Text="xyz098";
            Check(guideEntries.Items[0].ToString()==L.T("No matches","Няма съвпадения"),"Shortcut empty result");
            guideSearch.Text="";
            Check(totalEntries>20&&guideEntries.Items.Count==totalEntries,"Restore full shortcut guide");
            guide.Close();Check(ReferenceEquals(stateBeforeHelp,w.Plan.Current),"Help leaves project untouched");
            Capture("circle-milestones");
            Check(w.Legend.Text.Contains("●")&&!w.Legend.Text.Contains("◆"),"Screen legend matches milestone symbol");
            w.Pages(new(Across:1)).WritePdf("schedule-circle-milestones.pdf");
            Check(new FileInfo("schedule-circle-milestones.pdf").Length>5000,"PDF with milestone symbols");
            var shadeSettings=new Prefs{Zoom=28,WeekendColour="#327D60",ShadeAlpha=80,PublicDays=[new(friday,"Test","Тест")]};
            var shadeWeek=new WorkWeek(shadeSettings);
            Check(Enumerable.Range(0,3).All(i=>Strip.DayShade(shadeSettings,shadeWeek,friday.AddDays(i),1)=="#50327D60"),"Holiday and weekend use project shade");
            Check(Strip.DayShade(shadeSettings,shadeWeek,friday,7)==null&&Strip.DayShade(shadeSettings with{Shade=false},shadeWeek,friday,1)==null,"Grouped and disabled shading");
            Check(Strip.DayShade(new Prefs(),shadeWeek,friday.AddDays(1),1)=="#305D8FB7","Legacy shade colour");
            try{(shadeSettings with{ShadeAlpha=129}).Validate();throw new Exception("Invalid intensity accepted");}
            catch(FormatException){Log("PASS Invalid shade intensity rejected");}
            Store.Write(db,w.Plan.Jobs,shadeSettings);
            Check(Store.Load(db).Settings.WeekendColour=="#327D60"&&Store.Load(db).Settings.ShadeAlpha==80,"Project shade persists");
            w.Reset(demo,null,true,shadeSettings);Capture("weekend-shade");
            var lineForm=w.DateLines(out var sameLines);sameLines();lineForm.Close();
            Check(!w.Plan.CanUndo&&w.Plan.Settings.StatusDate==null,"Date lines keep unset status date");
            var lineSettings=new Prefs{TodayColour="#114488",ProgressColour="#C64016",CurrentDate=w.Plan.Rows[1].Start,StatusDate=w.Plan.Rows[1].Start.AddDays(6)};
            w.Reset(demo,null,true,lineSettings);
            var lineDefaults=w.DateLines(out var resetLines);
            var resetButton=Walk(new[]{(StackPanel)((ScrollViewer)lineDefaults.Content).Content}).OfType<Button>().Single();
            resetButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));resetLines();lineDefaults.Close();
            Check(w.Plan.Settings.TodayColour=="#FF7F50"&&w.Plan.Settings.ProgressColour=="#800080","Default date line colours");
            w.Plan.Back(false);
            Check(w.Plan.Settings.ProgressColour=="#C64016"&&w.Plan.Settings.TodayColour=="#114488","Undo line style");
            try{(lineSettings with{TodayColour="bad"}).Validate();throw new Exception("Invalid date line colour");}
            catch(FormatException){Log("PASS Invalid date line colour rejected");}
            Store.Write(db,w.Plan.Jobs,lineSettings);
            Check(Store.Load(db).Settings.ProgressColour=="#C64016","Progress colour persists");
            w.Reset(demo,null,true,lineSettings);Capture("date-line-styles");
            Check(Strip.LinkPen(lineSettings).Thickness==1.35&&Strip.LinkPen(lineSettings).DashStyle==DashStyles.Solid,"Legacy arrow style");
            var dashedSettings=lineSettings with{LinkPattern="Dashed",LinkWeight=2};
            Check(Strip.LinkPen(dashedSettings).DashStyle==DashStyles.Dash&&Strip.LinkPen(dashedSettings,true).DashStyle==DashStyles.Solid,"Dashed arrows with solid heads");
            Check(Strip.LinkPen(dashedSettings with{LinkPattern="Dotted"}).DashStyle==DashStyles.Dot,"Dotted arrows");
            try{(dashedSettings with{LinkWeight=4}).Validate();throw new Exception("Invalid weight");}
            catch(FormatException){Log("PASS Invalid link weight rejected");}
            w.Reset(demo,null,true,dashedSettings);Capture("dashed-links");
            var linkStyle=w.LinkStyles(out var applyLinks);applyLinks();linkStyle.Close();
            Check(!w.Plan.CanUndo&&w.Plan.Settings.LinkPattern=="Dashed","Link style dialog roundtrip");
            Store.Write(db,w.Plan.Jobs,dashedSettings);
            Check(Store.Load(db).Settings.LinkWeight==2,"Arrow weight persists");
            var criticalArrows=dashedSettings with{Critical=true,HighlightLinks=true};
            var arrowRows=new[]{new Row(1,J("A",1),friday,friday),new Row(2,J("B",1),friday,friday,5),new Row(3,J("C",1,"1,2"),friday,friday)};
            Strip.Layout(criticalArrows,arrowRows);
            Check(Strip.Highlight(1,3)&&!Strip.Highlight(2,3),"Both arrow endpoints required");
            var overlapping=Strip.LinkTip([(1,3),(1,3),(2,3)],"Holiday")!;
            Check(overlapping.Count(c=>c=='→')==2&&overlapping.Contains("Holiday")&&overlapping.Contains("#3 C"),"Overlapping dependency tooltip removes duplicates");
            var tipRows=Enumerable.Range(1,7).Select(i=>new Row(i,J("T"+i,1,i==7?"1SS-2,2,3,4,5,6":""),friday,friday)).ToArray();
            Strip.Layout(criticalArrows,tipRows);
            var manyTips=Strip.LinkTip(Enumerable.Range(1,6).Select(i=>(i,7)),null)!;
            Check(manyTips.Contains("SS -2")&&manyTips.Count(c=>c=='→')==5&&manyTips.Contains("· 1"),"Limit dependency tips and preserve lag sign");
            var filteredArrows=criticalArrows with{ArrowType="SS"};
            Strip.Layout(filteredArrows,tipRows);
            Check(Strip.LinkTip([(1,7)],null)!=null&&Strip.LinkTip([(2,7)],null)==null&&tipRows[6].Job.Edges.Count()==6,"Only SS arrows without deleting links");
            Strip.Layout(criticalArrows with{OnlyCriticalEnds=true,Critical=false},arrowRows);
            Check(Strip.LinkTip([(1,3)],null)!=null&&Strip.LinkTip([(2,3)],null)==null,"Critical endpoints independent of colour");
            Store.Write(db,w.Plan.Jobs,filteredArrows with{OnlyCriticalEnds=true});
            Check(Store.Load(db).Settings is {ArrowType:"SS",OnlyCriticalEnds:true},"Arrow filters persist");
            try{(filteredArrows with{ArrowType="?"}).Validate();throw new Exception("Invalid arrow filter");}catch(FormatException){Log("PASS Invalid arrow filter rejected");}
            Strip.Layout(criticalArrows,tipRows[1..]);
            Check(Strip.LinkTip([(1,7)],null)==null,"Hidden predecessor removed from tooltip");
            Strip.Layout(criticalArrows,arrowRows);
            Check(Strip.LinkPen(criticalArrows,true,true).Brush.ToString()==Strip.LinkPen(criticalArrows,false,true).Brush.ToString(),"Arrow tip matches highlighted stem");
            Strip.Layout(criticalArrows with{Critical=false},arrowRows);
            Check(!Strip.Highlight(1,3),"Critical switch disables link highlights");
            Strip.Layout(criticalArrows with{HighlightLinks=false},arrowRows);
            Check(!Strip.Highlight(1,3),"Default arrows stay neutral");
            w.Reset(demo,null,true,criticalArrows);Capture("critical-links");
            Store.Write(db,w.Plan.Jobs,criticalArrows);
            Check(Store.Load(db).Settings.HighlightLinks,"Critical arrow preference persists");
            var taskTip=Strip.BarTip(w.Plan.Rows[1],"Holiday");
            Check(taskTip.Text.Contains(w.Plan.Rows[1].Job.Name)&&taskTip.Text.Contains("100%")&&taskTip.Text.Contains("Holiday"),"Task tooltip retains holiday and progress");
            Check(Strip.BarTip(w.Plan.Rows[0],null).Text.Contains(L.Tr("Summary")),"Summary tooltip");
            Check(Strip.BarTip(w.Plan.Rows[4],null).Text.Contains(L.Tr("Milestone")),"Milestone tooltip");
            var timedTip=Strip.BarTip(arrowRows[0] with{ClockStart=friday.AddHours(8),ClockFinish=friday.AddHours(16)},null);
            Check(timedTip.Text.Contains("08:00")&&timedTip.Text.Contains("16:00")&&timedTip.Text.Contains(L.Tr("Hours")),"Hourly bar tooltip");
            var hitStrip=new Strip{Item=w.Plan.Rows[1]};
            hitStrip.Measure(new Size(4000,38));hitStrip.Arrange(new Rect(0,0,4000,38));
            double barX=(w.Plan.Rows[1].Start-Strip.Origin).Days*Strip.Zoom;
            Check(hitStrip.HitBar(new Point(barX+4,19),out _)&&!hitStrip.HitBar(new Point(barX-5,19),out _),"Bar tooltip hit bounds");
            w.Reset(demo,null,true,new Prefs{Zoom=10,Critical=true});
        }
        w.Tools.SelectedIndex=4;w.Table.SelectedItems.Clear();w.Table.SelectedItems.Add(w.Plan.Rows[1]);w.Table.SelectedItems.Add(w.Plan.Rows[2]);
        w.Pages().WritePdf("schedule-test.pdf");
        Check(File.ReadAllBytes("schedule-test.pdf").Length>5000,"PDF export");
        {
            var pdfStart=w.Plan.Rows.Min(r=>r.Start);
            var originalPlan=w.Plan.Current;
            w.Table.SelectedItems.Clear();
            try{w.Pages(new(SelectionOnly:true));throw new Exception("Printed empty selection");}
            catch(FormatException){Log("PASS Empty print selection rejected");}
            foreach(int i in new[]{5,2,1})w.Table.SelectedItems.Add(w.Plan.Rows[i]);
            var selectedPrint=w.Pages(new(Across:1,SelectionOnly:true));
            Check(selectedPrint.TaskIds.SequenceEqual(new[]{2,3,6}),"Print sparse selection in view order");
            Check(w.Pages().TaskIds.Count()==demo.Length,"Default prints all visible rows");
            double screenHeight=Strip.Size;
            using(var previewSelection=selectedPrint.GetPage(0)){
                var bitmapSelection=new RenderTargetBitmap(1200,848,96,96,PixelFormats.Pbgra32);
                bitmapSelection.Render(previewSelection.Visual);
                var encoderSelection=new PngBitmapEncoder();encoderSelection.Frames.Add(BitmapFrame.Create(bitmapSelection));
                using var outputSelection=File.Create("selection-preview.png");encoderSelection.Save(outputSelection);
            }
            selectedPrint.WritePdf("schedule-selection.pdf");
            Check(selectedPrint.PageCount==1&&new FileInfo("schedule-selection.pdf").Length>5000,"Selection PDF");
            Check(Strip.Size==screenHeight&&w.Table.SelectedItems.Count==3&&ReferenceEquals(originalPlan,w.Plan.Current),"Selection print preserves grid and plan");
            var printPeriod=new Query(From:pdfStart,Through:pdfStart.AddDays(6));
            w.ApplyView(printPeriod);
            var setupWindow=w.PageSetup(out var createPrint,out var copyPeriod,out var clearPeriod);
            Check(createPrint().Settings.From==null&&createPrint().Settings.To==null,"Page setup does not apply filters implicitly");
            copyPeriod();var weeklyPages=createPrint();
            Check(weeklyPages.Settings.From==pdfStart&&weeklyPages.Settings.To==printPeriod.Through,"Copy filter dates to print");
            weeklyPages.WritePdf("schedule-period.pdf");
            Check(File.ReadAllBytes("schedule-period.pdf").Length>5000,"PDF with filter dates");
            clearPeriod();
            Check(createPrint().Settings.From==null&&createPrint().Settings.To==null&&w.ChartTitle.Text.Contains(printPeriod.PeriodLabel()),"Clear print range preserves filter");
            setupWindow.Close();
            w.ApplyView(printPeriod with{Through=null});
            var openSetup=w.PageSetup(out var openPrint,out var copyOpen,out _);copyOpen();
            Check(openPrint().Settings.From==pdfStart&&openPrint().Settings.To==null,"Open print period");
            openSetup.Close();
            w.ApplyView(new());
            Check(ReferenceEquals(originalPlan,w.Plan.Current),"Printing does not change plan");
            var a3Pages=w.Pages(new PrintSettings(true,pdfStart,pdfStart.AddDays(28),2));
            Check(a3Pages.PageCount>=2&&a3Pages.PageCount%2==0,"A3 two pages wide");
            {
                var blocks=Enumerable.Range(1,43).Select(i=>new Job("Task "+i,pdfStart,4,0,[])).ToArray();
                w.Reset(blocks,null,true,new Prefs{Zoom=10,RowSize=40});
                var horizontal=w.Pages(new(Across:3));
                var vertical=w.Pages(new(Across:3,DownFirst:true));
                Check(horizontal.PageCount==vertical.PageCount&&vertical.PageCount>=9,"Print order preserves page count");
                Check(horizontal.Tile(1)==(1,0)&&vertical.Tile(1)==(0,1),"Page order direction");
                int bands=vertical.PageCount/3;
                Check(vertical.Tile(bands)==(1,0)&&vertical.Tile(vertical.PageCount-1)==(2,bands-1),"Print order wraps and reaches last band");
                var tiles=Enumerable.Range(0,vertical.PageCount).Select(vertical.Tile).ToHashSet();
                Check(tiles.Count==vertical.PageCount&&tiles.SetEquals(Enumerable.Range(0,horizontal.PageCount).Select(horizontal.Tile)),"Every tile printed once");
                var oneColumn=w.Pages(new(Across:1,DownFirst:true));
                Check(oneColumn.PageCount==bands&&oneColumn.Tile(bands-1)==(0,bands-1),"Single-column page order");
                vertical.WritePdf("schedule-down.pdf");
                Check(new FileInfo("schedule-down.pdf").Length>5000,"Down first multi-page PDF");
                var interval=w.Pages(vertical.Settings with{Range=" 2 – 4 "});
                Check(interval.PageCount==3&&interval.FirstPage==2&&interval.TotalPages==vertical.PageCount,"Inclusive print range with spaces");
                Check(Enumerable.Range(0,3).All(i=>interval.Tile(i)==vertical.Tile(i+1)),"Page interval follows print direction");
                Check(interval.GetPage(3)==System.Windows.Documents.DocumentPage.Missing,"Stop at end of page interval");
                var singleSheet=w.Pages(horizontal.Settings with{Range=horizontal.PageCount.ToString()});
                Check(singleSheet.PageCount==1&&singleSheet.Tile(0)==horizontal.Tile(horizontal.PageCount-1),"Print last page alone");
                Check(w.Pages(horizontal.Settings with{Range=" "}).PageCount==horizontal.PageCount,"Blank page range prints all");
                foreach(string invalid in new[]{"0","-1","1-","3-2","a","1-2-3","1-501","99999999999999"}){
                    try{w.Pages(vertical.Settings with{Range=invalid});throw new Exception("Invalid page range accepted");}
                    catch(FormatException){Log("PASS Invalid page range "+invalid);}
                }
                interval.WritePdf("schedule-range.pdf");
                Check(System.Text.Encoding.ASCII.GetString(File.ReadAllBytes("schedule-range.pdf")).Contains("/Pages /Count 3 "),"PDF contains requested pages only");
                w.Reset(demo,null,true,new Prefs{Zoom=10,Critical=true});
            }
            a3Pages.WritePdf("schedule-a3.pdf");
            Check(System.Text.Encoding.ASCII.GetString(File.ReadAllBytes("schedule-a3.pdf")).Contains("/MediaBox [0 0 1191 842]"),"Landscape A3 media box");
            using var pagePreview=a3Pages.GetPage(0);
            var pageImage=new RenderTargetBitmap(1200,848,96,96,PixelFormats.Pbgra32);
            pageImage.Render(pagePreview.Visual);
            var pageEncoder=new PngBitmapEncoder();pageEncoder.Frames.Add(BitmapFrame.Create(pageImage));
            using(var pageFile=File.Create("a3-preview.png"))pageEncoder.Save(pageFile);
            try{w.Pages(new PrintSettings(false,pdfStart,pdfStart.AddDays(-1)));throw new Exception("Reversed range accepted");}
            catch(FormatException){Log("PASS Invalid print period rejected");}
        }
        w.Zoom(4);Capture("quarters");w.Zoom(10);Capture("months");w.Zoom(28);Capture("days");
        w.Reset(demo,null,true,Prefs.Fresh() with{Zoom=28,Critical=true});
        w.Tools.SelectedIndex=2;Capture("project-grid");
        w.Tools.SelectedIndex=4;Capture("data-tab");
        var tracked=(Job[])demo.Clone();
        tracked[2]=tracked[2] with{Pauses=[new(3,2)],Deadline=demo[2].Earliest.AddDays(12),Cost=12400};
        tracked[5]=tracked[5] with{Cost=3800,Deadline=demo[5].Earliest.AddDays(20)};
        var comparison=new Plan();comparison.Set(demo,true);comparison.Baseline(false);
        tracked=tracked.Select((j,i)=>j with{BaseStart=comparison.Jobs[i].BaseStart,BaseFinish=comparison.Jobs[i].BaseFinish,Plans=comparison.Jobs[i].Plans}).ToArray();
        {
            var customBaseline=new Prefs{BaselineHeight=5,BaselineColour="#A33585",Zoom=22};
            foreach(var bad in new[]{customBaseline with{BaselineHeight=0},customBaseline with{BaselineHeight=6},customBaseline with{BaselineColour="a"}})
                try{bad.Validate();throw new Exception("Invalid baseline accepted");}catch(FormatException){Log("PASS Invalid baseline style rejected");}
            Check(!customBaseline.HasBaseline(Calendar.Calculate(demo)),"No baseline key without dates");
            w.Reset(tracked,null,true,customBaseline);
            var barsForm=w.BaselineBars(out var applyBars);applyBars();barsForm.Close();
            Check(!w.Plan.CanUndo&&w.Legend.Text.Contains(L.Tr("Baseline")),"Baseline dialog no-op and legend");
            Check(!(customBaseline with{Baseline=false}).HasBaseline(w.Plan.Rows),"No legend for hidden baseline");
            Store.Write(db,w.Plan.Jobs,w.Plan.Settings);
            Check(Store.Load(db).Settings is {BaselineHeight:5,BaselineColour:"#A33585"},"Baseline style persists");
            Capture("baseline-bars");
            w.Pages(new(Across:1)).WritePdf("schedule-baseline-bars.pdf");
            Check(new FileInfo("schedule-baseline-bars.pdf").Length>5000,"Custom baseline PDF");
        }
        w.Reset([Shifts.Assign(new Job("Survey",friday,1,100,[]),2,480,8,false),Shifts.Assign(new Job("Design",friday,1,60,[1]),3,480,8,false),Shifts.Assign(new Job("Review",friday,1,0,[]).Link("2FS+1h"),2,480,8,false)],null,true,new Prefs{Hourly=true,ScaleMode="Hourly",Zoom=576,Columns="Name:145,Hours:65,Start time:94,Finish time:94,Links:88"});
        w.Tools.SelectedIndex=5;Capture("hourly");
        Check(w.Plan.Rows[2].ClockStart==friday.AddHours(14),"Hourly Gantt positions");
        w.Zoom(28);Check(w.Plan.Settings.Hourly&&w.Plan.Rows[1].ClockStart==friday.AddHours(10),"Scale preserves schedule");
        w.Reset(tracked,null,true,new Prefs{Zoom=12,Critical=true,StatusDate=demo[1].Earliest.AddDays(10)});
        w.Tools.SelectedIndex=6;w.Table.SelectedIndex=2;Capture("tracking");
        foreach(var label in new[]{"Network","Calendar view","Statistics","Compare","Earned value","My report","Check project"})
        {
            bool opened=false;
            var button=Walk(w.Tools.Items.Cast<TabItem>().Select(t=>t.Content).OfType<ScrollViewer>().Select(s=>s.Content).OfType<StackPanel>()).OfType<Button>().First(b=>System.Windows.Automation.AutomationProperties.GetName(b)==label);
            w.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle,new Action(()=>{
                var report=Windows.Cast<Window>().FirstOrDefault(v=>v.Owner==w);if(report==null)return;
                report.UpdateLayout();opened=true;
                var capture=new RenderTargetBitmap((int)report.ActualWidth,(int)report.ActualHeight,96,96,PixelFormats.Pbgra32);
                capture.Render(report);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(capture));
                using(var fs=File.Create("report-"+label+".png"))png.Save(fs);
                report.Close();
            }));
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Check(opened,"Report "+label);
        }
        L.Bg=true;var bg=new MainWindow{Width=960,Height=680,ShowInTaskbar=false,Left=-10000,Top=-10000,WindowStartupLocation=WindowStartupLocation.Manual};
        bg.Show();bg.Reset(OrclGANTT.MainWindow.Example().Select((j,i)=>tracked[i] with{Name=j.Name}).ToArray(),null,true,new Prefs{Zoom=10,Left="ID",Above="Name",Right="None",Critical=true,StatusDate=demo[1].Earliest.AddDays(10)});
        Check(((TabItem)bg.Tools.Items[bg.Tools.Items.Count-1]).Header.ToString()==L.Tr("Help"),"BG Help is last");
        Check(bg.ThemeMenu().Items.OfType<MenuItem>().Select(m=>m.Header.ToString()).SequenceEqual(["Светла","Тъмна","Система"]),"BG appearance menu");
        bg.ChangeTheme(Appearance.Dark,false);DpiAudit(bg,"night-bg");
        bg.ChangeTheme(Appearance.Light,false);DpiAudit(bg,"day-bg");
        bg.Tools.SelectedIndex=6;bg.Table.SelectedIndex=2;bg.UpdateLayout();var bmp=new RenderTargetBitmap(960,680,96,96,PixelFormats.Pbgra32);bmp.Render(bg);
        var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));using(var stream=File.Create("bg.png"))enc.Save(stream);
        DpiAudit(bg,"bg-grid");
        bg.ApplyView(new Query(From:demo[1].Earliest,Through:demo[1].Earliest.AddDays(7)));
        DpiAudit(bg,"filter-bg");bg.ApplyView(new Query());bg.Table.SelectedIndex=2;
        bg.Tools.SelectedIndex=5;bg.FitSchedule();DpiAudit(bg,"fit-bg");
        Check(!bg.Title.Contains("Незапазен"),"Fit keeps clean project clean");
        bg.Table.UnselectAll();bg.Table.SelectedItems.Add(bg.Plan.Rows[0]);bg.Table.SelectedItems.Add(bg.Plan.Rows[2]);
        Check(bg.Tip.Text.Contains("Избрани редове   2")&&bg.Tip.Text.Contains(bg.Plan.Rows[0].Start.ToString("dd.MM.yyyy")),"BG selection with summary");
        DpiAudit(bg,"selection-status-bg");bg.Table.SelectedItem=bg.Plan.Rows[1];
        bg.Tools.SelectedIndex=0;DpiAudit(bg,"bg-file");bg.Tools.SelectedIndex=6;
        bg.Tools.SelectedIndex=5;DpiAudit(bg,"navigate-bg");bg.Tools.SelectedIndex=6;
        bg.Reset(OrclGANTT.MainWindow.Example(),null,true,new Prefs{Zoom=10,Critical=true});
        bg.Reset(Enumerable.Range(1,34).Select(i=>new Job("Дейност "+i,friday.AddDays(i*3),3,50,[])).ToArray(),null,true,new Prefs{ScaleMode="Monthly",Zoom=5});
        var pages=bg.Pages();pages.WritePdf("schedule-bg.pdf");Check(pages.PageCount>1,"Multi-page BG print");
        bg.Reset(OrclGANTT.MainWindow.Example(),null,true,Prefs.Fresh() with{Zoom=10,Critical=true,ProjectTitle="Примерен проект"});
        bg.Table.SelectedIndex=1;
        foreach(string label in new[]{"Edit","Bar styles","Columns","Calendar","Bulk edit","Filter & sort","Custom fields","Timescale","Project options","Details","Baseline slot","Formula","Design report","Working time","BG holidays"})
        {
            bool opened=false,applied=false;
            var button=Walk(bg.Tools.Items.Cast<TabItem>().Select(t=>t.Content).OfType<ScrollViewer>().Select(s=>s.Content).OfType<StackPanel>()).OfType<Button>().First(b=>System.Windows.Automation.AutomationProperties.GetName(b)==label);
            bg.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle,new Action(()=>{
                if(Windows.OfType<Form>().FirstOrDefault() is not Form form)return;
                opened=true;form.UpdateLayout();
                var capture=new RenderTargetBitmap((int)form.ActualWidth,(int)form.ActualHeight,96,96,PixelFormats.Pbgra32);
                capture.Render(form);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(capture));
                using(var fs=File.Create("dialog-"+label+".png"))png.Save(fs);
                var ok=Walk([form]).OfType<Button>().First(b=>b.IsDefault);
                ok.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                applied=form.DialogResult==true;if(form.IsVisible)form.Close();
            }));
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(opened&&applied,"BG dialog "+label);
        }
        bg.Reset([],null,true);bg.Close();L.Bg=false;
        var payload=Directory.CreateDirectory(Path.Combine(dir,"payload")).FullName;
        foreach(string file in new[]{"OrclGANTT.exe","OrclGANTT.dll"})File.WriteAllText(Path.Combine(payload,file),"test");
        string archive=Path.Combine(dir,"release.zip"),output=Path.Combine(dir,"extracted");
        {
            string staged=Directory.CreateDirectory(Path.Combine(dir,"retry-stage")).FullName;
            string destination=Path.Combine(dir,"retry-target");
            int calls=0,waited=0;
            OrclGANTT.MainWindow.FinishInstall(staged,destination,(from,to)=>{
                if(++calls==1)throw new UnauthorizedAccessException();
                if(calls==2)throw new IOException("Sharing violation",unchecked((int)0x80070020));
                Directory.Move(from,to);
            },ms=>waited+=ms);
            Check(calls==3&&waited==500&&Directory.Exists(destination),"Temporary install lock recovered");
            try{
                OrclGANTT.MainWindow.FinishInstall(destination,destination,(_,_)=>calls++,_=>waited++);
                throw new Exception("Occupied folder accepted");
            }catch(IOException){Check(calls==3&&waited==500,"Existing installation left intact");}
            calls=0;waited=0;
            try{
                OrclGANTT.MainWindow.FinishInstall(destination,staged,(_,_)=>{calls++;throw new UnauthorizedAccessException();},ms=>waited+=ms);
                throw new Exception("Permanent lock ignored");
            }catch(IOException){Check(calls==5&&waited==2750&&Directory.Exists(destination)&&!Directory.Exists(staged),"Bounded install retries");}
            calls=0;
            try{
                OrclGANTT.MainWindow.FinishInstall(destination,staged,(_,_)=>{calls++;throw new IOException("Unrelated failure");},_=>throw new Exception("Unexpected wait"));
                throw new Exception("Unrelated failure ignored");
            }catch(IOException){Check(calls==1,"Unrelated errors fail immediately");}
        }
        System.IO.Compression.ZipFile.CreateFromDirectory(payload,archive);
        try{OrclGANTT.MainWindow.Unpack(archive,"sha256:0000",output);throw new Exception("Hash not checked");}
        catch(InvalidDataException){Check(!Directory.Exists(output),"Reject incorrect digest");}
        OrclGANTT.MainWindow.Unpack(archive,"sha256:"+Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(archive))),output);
        Check(File.Exists(Path.Combine(output,"OrclGANTT.dll")),"Update staging");
        foreach(int count in new[]{1000,10000}){
            var large=Enumerable.Range(1,count).Select(i=>new Job("Task "+i,friday,1,0,(i-1)%200==0?[]:[i-1])).ToArray();
            w.Reset(large,null,true);w.UpdateLayout();w.JumpBoundary(true);w.UpdateLayout();
            Check(w.Table.SelectedItem is Row bottom&&bottom.Id==count&&w.Plan.Rows[^1].Depth==199,"Scroll to last task "+count);
            w.WheelZoom(1,100);w.UpdateLayout();
            Check(w.Plan.Settings.Zoom>28&&w.Plan.Rows.Length==count,"Zoom large project "+count);
        }
        w.Reset([],null,true);w.Close();Log("PASS Render");
        Exchange.Export(xml,Calendar.Calculate(jobs));
        var read=Exchange.Import(xml);
        foreach(var j in read)Log(j.Name+" "+j.Days+" "+j.Progress+" "+string.Join(",",j.After));
        Check(read.Length==jobs.Length&&read.Zip(jobs).All(pair=>pair.First.Name==pair.Second.Name&&pair.First.Days==pair.Second.Days&&pair.First.Progress==pair.Second.Progress&&pair.First.After.SequenceEqual(pair.Second.After)),"Project XML");
        Exchange.Export(xml,Calendar.Calculate(net));
        var again=Exchange.Import(xml);
        Check(Calendar.Calculate(again).Select(x=>x.Links).SequenceEqual(Calendar.Calculate(net).Select(x=>x.Links)),"XML link types and lag");
        var xmlReview=Exchange.Review(xml);
        Check(xmlReview.Report.Length>100&&Calendar.Calculate(xmlReview.Project.Jobs).Select(r=>(r.Start,r.Finish)).SequenceEqual(Calendar.Calculate(net).Select(r=>(r.Start,r.Finish))),"XML report and dates");
        Check(Exchange.ExportReport(Calendar.Calculate([task with{Text1="Cost"}]),new()).Contains(" · 1"),"XML custom field review");
        var protectedFile=Path.Combine(dir,"protected.MPP");
        File.WriteAllText(protectedFile,"original");
        try{Exchange.Export(protectedFile,Calendar.Calculate(net));throw new Exception("MPP overwrite");}
        catch(IOException){Check(File.ReadAllText(protectedFile)=="original","Prevent MPP overwrite");}
        Exchange.Export(xml,Calendar.Calculate(demo));Check(Calendar.Calculate(Exchange.Import(xml))[0].Summary,"XML outline");
        var xmlJob=task with{Cost=1800.75m,Deadline=friday.AddDays(10),BaseStart=friday,BaseFinish=friday.AddDays(4),Notes="Проверка"};
        Exchange.Export(xml,Calendar.Calculate([xmlJob]));var imported=Exchange.Import(xml).Single();
        Log($"Exchange {imported.Deadline} {imported.Cost} {imported.BaseStart} {imported.Notes}");
        Check(imported.Deadline==xmlJob.Deadline&&imported.Cost==xmlJob.Cost&&imported.BaseStart==xmlJob.BaseStart,"XML deadlines, fixed costs and baseline");
        Exchange.Export(xml,Calendar.Calculate([J("First",4),J("Second",1,"1FS-25%")]));
        Check(Exchange.Import(xml)[1].Edges.Single()==new Edge(1,"FS",-25,true),"XML percentage lead");
        Exchange.Export(xml,Calendar.Calculate([task with{Rule="Must finish on",Limit=friday.AddDays(7)}]));
        var fixedDate=Exchange.Import(xml).Single();
        var shortJob=Shifts.Assign(J("Prep",1),2.5m,480,8,false);
        Exchange.Export(xml,Calendar.Calculate([shortJob,J("Build",1,"1FS+2h")],new Prefs{Hourly=true}));
        var clockProject=Exchange.ImportProject(xml);
        Check(clockProject.Settings.Hourly,"Enable clock for imported fractional jobs");
        var fromHours=clockProject.Jobs;
        Check(Shifts.Hours(fromHours[0])==2.5m,"XML partial duration");
        Check(fromHours[1].Edges.Single().ToString()=="1FS+2h","XML hour lag "+fromHours[1].Edges.Single().ToString());
        Store.Write(db,fromHours,new Prefs{Hourly=true,ScaleMode="Hourly",Zoom=576});
        var reopened=Store.Load(db);
        Check(reopened.Settings.Hourly&&Calendar.Calculate(reopened.Jobs,reopened.Settings)[1].ClockStart==friday.AddHours(12.5),"Hourly file round trip");
        Check(fixedDate.Rule=="Must finish on"&&fixedDate.Limit==friday.AddDays(7),"XML finish constraint");
        string? sample=Environment.GetEnvironmentVariable("ORCL_TEST_MPP");
        if(sample!=null){
            var originalMpp=File.ReadAllBytes(sample);
            var m=Exchange.Review(sample);
            Check(originalMpp.SequenceEqual(File.ReadAllBytes(sample))&&m.Report.Length>100,"Source unchanged and import report");
            Check(m.Project.Jobs.Length>0,"MPP "+m.Project.Jobs.Length+" tasks");
        }
    }
}
