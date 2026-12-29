using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.Sqlite;
using System.IO;
using System.Text.Json;

namespace OrclGANTT;


public record Snapshot(DateTime Start,DateTime Finish,int Days,decimal Cost,DateTime? ClockStart=null,DateTime? ClockFinish=null);
public record Pause(int After,int Gap);
public record TaskTextStyle(string Colour="#183350",bool Bold=false);
public record Prefs
{
    public Dictionary<string,string> NamedTables {get;init;}=new();
    public Dictionary<string,Query> NamedFilters {get;init;}=new();
    public string[] ReportKeys {get;init;}=["WBS","Name","Start","Finish","Progress","Status"];
    public string ReportTitle {get;init;}="";
    public bool ReportVisible {get;init;}
    public bool HideGroups {get;init;}
    public string Expression {get;init;}="Progress - Expected";
    public decimal Low {get;init;}=-10;
    public decimal High {get;init;}=0;
    public string ProjectTitle {get;init;}="";
    public string Manager {get;init;}="";
    public int Priority {get;init;}=500;
    public DateTime? ProjectStart {get;init;}
    public DateTime? CurrentDate {get;init;}
    public bool AllDays {get;init;}
    public bool BulgarianCalendar {get;init;}
    public bool ExcludePublic {get;init;}=true;
    public int[] ImportYears {get;init;}=[];
    public Holiday[] PublicDays {get;init;}=[];
    internal static Prefs Fresh()=>new(){BulgarianCalendar=true};
    public bool Hourly {get;init;}
    public DateTime? StatusDate {get;init;}
    public DateTime? Target {get;init;}
    public int Slot {get;init;}
    public int Threshold {get;init;}
    public bool ProgressLine {get;init;}=true;
    public Prefs KeepProject(Prefs old)=>this with{NamedFilters=old.NamedFilters,ProjectTitle=old.ProjectTitle,Manager=old.Manager,Priority=old.Priority,ProjectStart=old.ProjectStart,CurrentDate=old.CurrentDate,AllDays=old.AllDays,BulgarianCalendar=old.BulgarianCalendar,ExcludePublic=old.ExcludePublic,ImportYears=old.ImportYears,PublicDays=old.PublicDays,Week=old.Week,Holidays=old.Holidays,StatusDate=old.StatusDate,Target=old.Target,Slot=old.Slot,Threshold=old.Threshold,Hourly=old.Hourly};
    public string[] Titles {get;init;}=["Text 1","Text 2","Text 3","Number"];
    public Dictionary<string,string> ColumnTitles {get;init;}=new();
    public Dictionary<string,string> Alignments {get;init;}=new();
    public string Alignment(string key)=>Alignments.GetValueOrDefault(key,"Left");
    public int FirstDay {get;init;}
    public string WeekLabels {get;init;}="Dates";
    public string DayLabels {get;init;}="Date";
    public int GroupDays {get;init;}
    public string MiddleTier {get;init;}="Auto";
    public string ScaleMode {get;init;}="Auto";
    public string Week {get;init;}="1111100";
    public DateTime[] Holidays {get;init;}=[];
    public string Above {get;init;}="None";
    public string Below {get;init;}="None";
    public bool Today {get;init;}=true;
    public string TodayColour {get;init;}="#FF7F50";
    public string ProgressColour {get;init;}="#800080";
    public string Left {get;init;}="None";
    public string Center {get;init;}="Progress";
    public string Right {get;init;}="Name";
    public string Bar {get;init;}="#427BC3";
    public string Done {get;init;}="#057962";
    public string Arrow {get;init;}="#536B87";
    public string LinkPattern {get;init;}="Solid";
    public bool HighlightLinks {get;init;}
    public string ArrowType {get;init;}="All";
    public bool OnlyCriticalEnds {get;init;}
    public int LinkWeight {get;init;}=1;
    public string Summary {get;init;}="#203957";
    public string CriticalColor {get;init;}="#C93849";
    public string Diamond {get;init;}="#D57912";
    public bool Critical {get;init;}
    public bool Links {get;init;}=true;
    public bool Baseline {get;init;}=true;
    public string BaselineColour {get;init;}="#708090";
    public int BaselineHeight {get;init;}=3;
    public string DeadlineMarkers {get;init;}="All";
    public string DeadlineColour {get;init;}="#2E8B57";
    public string MissedColour {get;init;}="#B22222";
    internal bool ShowDeadline(Row r)=>r.Job.Deadline!=null&&(DeadlineMarkers=="All"||DeadlineMarkers=="Missed"&&r.Missed);
    internal bool HasBaseline(IEnumerable<Row> rows)=>Baseline&&rows.Any(r=>r.Job.BaseStart!=null&&r.Job.BaseFinish!=null);
    public bool Shade {get;init;}=true;
    public string WeekendColour {get;init;}="#5D8FB7";
    public int ShadeAlpha {get;init;}=48;
    public bool Grid {get;init;}=true;
    public bool RowLines {get;init;}=true;
    public bool ColumnLines {get;init;}=true;
    public bool CalendarLines {get;init;}=true;
    public string GridColour {get;init;}="#CBD6E1";
    public TaskTextStyle SummaryText {get;init;}=new("#183350",true);
    public TaskTextStyle MilestoneText {get;init;}=new();
    public string Emphasis {get;init;}="Off";
    public TaskTextStyle HighlightText {get;init;}=new("#AA2844",true);
    internal static readonly string[] EmphasisRules=["Off","Critical","Missed deadline","Overdue","Delayed","Complete"];
    internal string StyleKey(Row row)
    {
        if(row.Id==0||row.Summary)return row.TextKind;
        var highlight=Emphasis switch{
            "Critical"=>row.Critical,"Missed deadline"=>row.Missed,"Overdue"=>row.State=="Overdue",
            "Delayed"=>row.Delayed,"Complete"=>row.Job.Progress==100,_=>false};
        return highlight?"Highlight":row.TextKind;
    }
    internal TaskTextStyle? RowStyle(Row row)=>StyleKey(row) switch{"Summary"=>SummaryText,"Milestone"=>MilestoneText,"Highlight"=>HighlightText,_=>null};
    public int Height {get;init;}=14;
    public int RowSize {get;init;}=28;
    public int Zoom {get;init;}=28;
    public string Shape {get;init;}="Rounded";
    public string MilestoneShape {get;init;}="Diamond";
    public string SummaryShape {get;init;}="Bracket";
    public string ProgressStyle {get;init;}="Full";
    public string CenterInk {get;init;}="Auto";
    public string Columns {get;init;}="Name:176,Days:50,Start:86,Finish:86,Progress:58,Links:90";
    public void Validate()
    {
        if(NamedTables==null||NamedTables.Keys.Any(k=>string.IsNullOrWhiteSpace(k)||k.Length>60||k.Any(char.IsControl))||
            NamedTables.Keys.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=NamedTables.Count)
            throw new FormatException(L.T("Use distinct table names of 1–60 characters.","Използвайте различни имена на таблици от 1 до 60 знака."));
        foreach(var table in NamedTables.Values)Fields.Parse(table);
        if(NamedFilters==null||NamedFilters.Any(p=>string.IsNullOrWhiteSpace(p.Key)||p.Key.Length>60||p.Key.Any(char.IsControl)||p.Value==null)||
            NamedFilters.Keys.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=NamedFilters.Count)
            throw new FormatException(L.T("Use distinct filter names of 1–60 characters.","Използвайте различни имена на филтри от 1 до 60 знака."));
        foreach(var filter in NamedFilters.Values)filter.ValidateSaved();
        if(LinkPattern is not ("Solid" or "Dashed" or "Dotted")||LinkWeight is <0 or >3||ArrowType is not ("All" or "FS" or "SS" or "SF" or "FF"))
            throw new FormatException(L.T("Invalid link style.","Невалиден стил на връзките."));
        if(ProgressStyle is not ("Full" or "Middle" or "Bottom" or "Hidden"))
            throw new FormatException(L.T("Invalid progress style.","Невалиден стил на напредъка."));
        if(CenterInk is not ("Auto" or "White" or "Black"))
            throw new FormatException(L.T("Invalid centre text colour.","Невалиден цвят на централния надпис."));
        if(WeekLabels is not ("Dates" or "Number" or "Both"))
            throw new FormatException(L.T("Invalid week label.","Невалиден надпис за седмица."));
        if(DayLabels is not ("Date" or "Day" or "Both"))
            throw new FormatException(L.T("Invalid day label.","Невалиден надпис за ден."));
        if(SummaryShape is not ("Bracket" or "Line" or "Rounded"))
            throw new FormatException(L.T("Invalid summary shape.","Невалидна форма на обобщението."));
        if(MilestoneShape is not ("Diamond" or "Circle" or "Square"))
            throw new FormatException(L.T("Invalid milestone symbol.","Невалиден символ за етап."));
        if(Alignments==null||Alignments.Any(p=>!Fields.All.Contains(p.Key)||p.Value is not ("Left" or "Center" or "Right")))
            throw new FormatException(L.T("Invalid column alignment.","Невалидно подравняване на колона."));
        if(ColumnTitles==null||ColumnTitles.Any(p=>!Fields.All.Contains(p.Key)||string.IsNullOrWhiteSpace(p.Value)||p.Value.Length>80||p.Value.Any(char.IsControl)))
            throw new FormatException(L.T("Use a single-line title up to 80 characters.","Използвайте заглавие на един ред до 80 знака."));
        if(ReportKeys.Length is <1 or >10||ReportKeys.Distinct().Count()!=ReportKeys.Length||ReportKeys.Any(k=>k!="ID"&&!Fields.All.Contains(k)))throw new FormatException(L.T("Choose distinct report columns.","Изберете различни колони за отчета."));
        if(Priority is <0 or >1000||ProjectStart?.Year is <1900 or >9800||CurrentDate?.Year is <1900 or >9800||PublicDays.Length>10000||ImportYears.Length>8000)
            throw new FormatException(L.T("Check project dates, calendar and priority (0–1000).","Проверете датите, календара и приоритета (0–1000)."));
        if(GroupDays is <0 or >31||MiddleTier is not ("Auto" or "Week" or "Month" or "Quarter")||Slot is <0 or >10||Threshold is <0 or >1000||StatusDate?.Year is <1900 or >9800||Target?.Year is <1900 or >9800||Week.Length!=7||!Week.Contains('1')||Week.Any(x=>x!='1'&&x!='0')||Zoom is <2 or >720||ScaleMode=="Hourly"&&Zoom<360||ScaleMode!="Hourly"&&Zoom>48||FirstDay is <0 or >6||Titles.Length!=4||Titles.Any(string.IsNullOrWhiteSpace)||Titles.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=4||ScaleMode is not ("Auto" or "Monthly" or "Weekly" or "Daily" or "Hourly")
           ||Height is <10 or >30||RowSize<Height+14||RowSize>80||Holidays.Length>10000)
            throw new InvalidDataException(L.T("Invalid calendar or dimensions.","Невалиден календар или размери."));
        if(ShadeAlpha is <0 or >128)throw new FormatException(L.T("Use shading intensity 0–128.","Задайте наситеност от 0 до 128."));
        if(BaselineHeight is <1 or >5)throw new FormatException(L.T("Baseline thickness must be 1–5 px.","Дебелината на базовия план трябва да е 1–5 px."));
        if(DeadlineMarkers is not ("All" or "Missed" or "Hidden"))throw new FormatException(L.T("Invalid deadline markers.","Невалидни маркери за срокове."));
        if(!RowLines&&!ColumnLines&&!CalendarLines)throw new FormatException(L.T("Select a line type or turn off grid lines.","Изберете вид линия или изключете мрежата."));
        if(SummaryText==null||MilestoneText==null||!EmphasisRules.Contains(Emphasis)||HighlightText?.Colour==null||
            !System.Text.RegularExpressions.Regex.IsMatch(HighlightText.Colour,"^#[a-fA-F0-9]{6}$"))
            throw new FormatException(L.T("Invalid text style.","Невалиден стил на текста."));
        foreach(string value in new[]{Bar,Done,Arrow,Summary,CriticalColor,Diamond,WeekendColour,TodayColour,ProgressColour,BaselineColour,DeadlineColour,MissedColour,GridColour,SummaryText.Colour,MilestoneText.Colour})
            if(!System.Text.RegularExpressions.Regex.IsMatch(value,"^#[a-fA-F0-9]{6}$"))throw new FormatException(L.T("Use #RRGGBB colours.","Използвайте цветове #RRGGBB."));
        if(Shape is not ("Square" or "Rounded")||new[]{Left,Right,Above,Below,Center}.Any(k=>k!="None"&&k!="ID"&&!Fields.All.Contains(k)))
            throw new InvalidDataException(L.T("Invalid view template.","Невалиден шаблон."));
        Fields.Parse(Columns);
    }
}
public record Edge(int Id,string Type="FS",int Lag=0,bool Percentage=false,bool HourLag=false)
{
    public override string ToString()=>Id+(Type=="FS"&&Lag==0?"":Type)+(Lag==0?"":Lag.ToString("+0;-0")+(Percentage?"%":HourLag?"h":""));
    public static Edge Parse(string text)
    {
        var m=System.Text.RegularExpressions.Regex.Match(text.Trim().ToUpperInvariant(),@"^(\d+)\s*(FS|SS|FF|SF)?\s*([+-]\d+)?(D|%|H)?$");
        if(!m.Success)throw new FormatException(L.T("Use links such as 2, 4SS+1, 7FF-2, 1FS+2h.","Пример за връзки 2, 4SS+1, 7FF-2, 1FS+2h."));
        return new(int.Parse(m.Groups[1].Value),m.Groups[2].Success?m.Groups[2].Value:"FS",m.Groups[3].Success?int.Parse(m.Groups[3].Value):0,m.Groups[4].Value=="%",m.Groups[4].Value=="H");
    }
}
public record BarLabels(string Left,string Center,string Right,string Above,string Below)
{
    public static bool Valid(string? key)=>key is "Default" or "None" or "ID"||Fields.All.Contains(key);
    public bool IsValid=>new[]{Left,Center,Right,Above,Below}.All(Valid);
    public static readonly BarLabels Default=new("Default","Default","Default","Default","Default");
    public BarLabels Resolve(Prefs s)=>new(Left=="Default"?s.Left:Left,Center=="Default"?s.Center:Center,
        Right=="Default"?s.Right:Right,Above=="Default"?s.Above:Above,Below=="Default"?s.Below:Below);
}
public record Job(string Name,DateTime Earliest,int Days,int Progress,int[] After)
{
    public BarLabels? Labels {get;init;}
    public BarLabels LabelsFor(Prefs settings)=>(Labels??BarLabels.Default).Resolve(settings);
    public DateTime? Deadline {get;init;}
    public DateTime? ActualStart {get;init;}
    public DateTime? ActualFinish {get;init;}
    public string DayRule {get;init;}="Project default";
    public int StartOffset {get;init;}
    public int ShiftStart {get;init;}=480;
    public string Intervals {get;init;}="";
    public int ShiftMinutes {get;init;}=480;
    public int TailMinutes {get;init;}
    public bool Elapsed {get;init;}
    public string Source {get;init;}="";
    public decimal? Spent {get;init;}
    public decimal Cost {get;init;}
    public string Pattern {get;init;}="";
    public Pause[] Pauses {get;init;}=[];
    public Snapshot?[] Plans {get;init;}=new Snapshot?[11];
    [System.Text.Json.Serialization.JsonIgnore]
    public int Span=>Pauses.Length==0?Days:Days+Pauses.Sum(p=>p.Gap);
    public int Level {get;init;}
    public bool Fold {get;init;}
    public Edge[]? Relations {get;init;}
    public DateTime? BaseStart {get;init;}
    public DateTime? BaseFinish {get;init;}
    public string Text1 {get;init;}="";
    public string Text2 {get;init;}="";
    public string Text3 {get;init;}="";
    public decimal Number {get;init;}
    public string Rule {get;init;}="Flexible";
    public DateTime? Limit {get;init;}
    public string Notes {get;init;}="";
    public string Color {get;init;}="";
    [System.Text.Json.Serialization.JsonIgnore]
    public Edge[] Edges=>Relations??(After.Length==0?[]:After.Length==1?[new Edge(After[0])]:After.Select(i=>new Edge(i)).ToArray());
    public Job Link(Edge[] edges)=>this with {After=edges.Select(e=>e.Id).ToArray(),Relations=edges.All(e=>e.Type=="FS"&&e.Lag==0)?null:edges};
    public Job Link(string text)=>Link(string.IsNullOrWhiteSpace(text)?[]:text.Split(',', ';').Select(Edge.Parse).ToArray());
}
public record Row(int Id,Job Job,DateTime Start,DateTime Finish,int Slack=0,bool Summary=false)
{
    public string Links=>string.Join(", ",Job.Edges.Select(e=>e.ToString()));
    public string Percent=>Job.Progress+"%";
    public string Formula {get;set;}="";
    public string Indicator {get;set;}="";
    IEnumerable<(string Mark,string Detail)> TaskMarks()
    {
        if(Id==0)yield break;
        if(!string.IsNullOrWhiteSpace(Job.Notes)){
            string note=Job.Notes.Replace('\r',' ').Replace('\n',' ');
            yield return ("✎",L.Tr("Notes")+" · "+(note.Length<=160?note:note[..159]+"…"));
        }
        if(Job.Rule!="Flexible")yield return ("◆",L.Tr(Job.Rule)+(Job.Limit?.ToString(" · dd.MM.yyyy")??""));
        if(Job.Pauses.Length>0)yield return ("Ⅱ",L.Tr("Split")+" · "+Job.Pauses.Length);
        if(Job.Deadline is DateTime limit)yield return (Missed?"!":"▼",L.Tr(Missed?"Missed deadline":"Deadline")+" · "+limit.ToString("dd.MM.yyyy"));
    }
    public string? MarkDetails{
        get{
            string info=string.Join(Environment.NewLine,TaskMarks().Select(x=>x.Mark+"  "+x.Detail));
            return info==""?null:info;
        }
    }
    public string Wbs {get;set;}="";
    public decimal? ReferenceCost {get;init;}
    public Snapshot? Reference {get;init;}
    public double? StartDelta=>(ClockStart-Reference?.ClockStart)?.TotalHours;
    public double? FinishDelta=>(ClockFinish-Reference?.ClockFinish)?.TotalHours;
    public bool Delayed=>!Summary&&Job.Progress<100&&(Job.Progress<Expected||FinishDelta>0||Finish>Job.BaseFinish);
    public DateTime AsOf {get;init;}=DateTime.Today;
    public int Threshold {get;init;}
    public DateTime LateStart {get;init;}
    public DateTime LateFinish {get;init;}
    public DateTime? ClockStart {get;init;}
    public DateTime? ClockFinish {get;init;}
    public DateTime? ProgressAt {get;init;}
    public int? SlackMinutes {get;init;}
    public int? FreeMinutes {get;init;}
    public int FreeSlack {get;init;}
    public int Expected {get;init;}
    public int Depth {get;init;}
    public int[] Successors {get;init;}=[];
    public (DateTime From,DateTime To)[] Breaks {get;init;}=[];
    public bool Missed=>DeadlineVariance>0;
    public int? DeadlineVariance=>Job.Deadline is DateTime due?((Job.ActualFinish??Finish).Date-due.Date).Days:null;
    public bool Critical=>!Summary&&(SlackMinutes is int minutes?minutes<=Threshold*Job.ShiftMinutes:Slack<=Threshold);
    public string State=>Job.Progress==100?"Complete":Finish<AsOf?"Overdue":Expected>Job.Progress?"Behind":Job.Progress==0?"Not started":"On track";
    public string DisplayName=>new string(' ',Job.Level*4)+(Summary?(Job.Fold?"▶ ":"▼ "):"")+Job.Name;
    public string Text(string key)=>key switch{
        "Name"=>Job.Name,"Days"=>Job.Days.ToString(),"Start"=>Start.ToString("dd.MM.yy"),"Finish"=>Finish.ToString("dd.MM.yy"),
        "Progress"=>Percent,"Links"=>Links,"Slack"=>Summary?"":Slack.ToString(),"WBS"=>Wbs,"Notes"=>Job.Notes,
        "Baseline start"=>Job.BaseStart?.ToString("dd.MM.yy")??"","Baseline finish"=>Job.BaseFinish?.ToString("dd.MM.yy")??"",
        "Variance"=>Job.BaseFinish is DateTime d?(Finish-d).Days.ToString("+0;-0;0"):"",
        "Formula"=>Formula,"Indicator"=>Indicator,"Text 1"=>Job.Text1,"Text 2"=>Job.Text2,"Text 3"=>Job.Text3,"Number"=>Job.Number.ToString(),
        "Task indicators"=>string.Join(" ",TaskMarks().Select(x=>x.Mark)),
        "Constraint"=>L.Tr(Job.Rule),"Constraint date"=>Job.Limit?.ToString("dd.MM.yyyy")??"",
        "Hours"=>Summary?"":Shifts.Hours(Job).ToString("0.####"),
        "Slack hours"=>Summary?"":((SlackMinutes??Slack*Job.ShiftMinutes)/60m).ToString("0.##"),
        "Start variance (h)"=>StartDelta?.ToString("+0.##;-0.##;0")??"",
        "Finish variance (h)"=>FinishDelta?.ToString("+0.##;-0.##;0")??"",
        "Free hours"=>Summary?"":((FreeMinutes??FreeSlack*Job.ShiftMinutes)/60m).ToString("0.##"),
        "Start time"=>ClockStart?.ToString("HH:mm")??(Summary?"":Shifts.Time(Job.ShiftStart)),
        "Finish time"=>ClockFinish is DateTime clock?(clock.Date>Finish?"24:00":clock.ToString("HH:mm")):Summary?"":Shifts.Time(Job.ShiftStart+(Job.Days==0?0:Job.TailMinutes==0?Job.ShiftMinutes:Job.TailMinutes)),
        "Elapsed"=>!Summary&&Job.Elapsed?"✓":"","Source"=>Job.Source,"Actual cost"=>Job.Spent?.ToString("0.00")??"","Baseline cost"=>ReferenceCost?.ToString("0.00")??"","Cost variance"=>(Job.Cost-ReferenceCost)?.ToString("0.00")??"",
        "Deadline"=>Job.Deadline?.ToString("dd.MM.yy")??"","Fixed cost"=>Job.Cost.ToString("0.00"),
        "Deadline variance"=>DeadlineVariance?.ToString("+0;-0;0")??"",
        "Actual start"=>Job.ActualStart?.ToString("dd.MM.yy")??"","Actual finish"=>Job.ActualFinish?.ToString("dd.MM.yy")??"",
        "Remaining"=>Summary?"":Math.Ceiling(Job.Days*(100-Job.Progress)/100d).ToString(),
        "Expected"=>Summary?"":Expected+"%","Status"=>Summary?"":L.Tr(State),"Successors"=>string.Join(", ",Successors),
        "Free slack"=>Summary?"":FreeSlack.ToString(),"Late start"=>Summary?"":LateStart.ToString("dd.MM.yy"),
        "Late finish"=>Summary?"":LateFinish.ToString("dd.MM.yy"),"Start variance"=>Job.BaseStart is DateTime b?(Start-b).Days.ToString("+0;-0;0"):"",
        "ID"=>Id.ToString(),_=>""};
    public int Blank {get;init;}
    public string NumberLabel=>Id>0?Id.ToString():Blank==1?"+":"";
    public string TextKind=>Id==0?"":Summary?"Summary":Job.Days==0?"Milestone":"";
    public string this[string field]=>Id==0?"":field=="Name"?DisplayName:Text(field);
}
public class WorkWeek(Prefs settings)
{
    readonly HashSet<DateTime> holidays=settings.Holidays.Select(x=>x.Date).ToHashSet();
    readonly Dictionary<int,Dictionary<DateTime,Holiday>> byYear=new();
    internal Holiday? Public(DateTime d)
    {
        if(!byYear.TryGetValue(d.Year,out var days))
            byYear[d.Year]=days=BulgarianDays.ForYear(settings,d.Year).DistinctBy(x=>x.Date).ToDictionary(x=>x.Date);
        return days.GetValueOrDefault(d.Date);
    }
    public bool Working(DateTime d)=>(!settings.ExcludePublic||Public(d)==null)&&settings.Week[((int)d.DayOfWeek+6)%7]=='1'&&!holidays.Contains(d.Date);
    public DateTime Work(DateTime d){while(!Working(d))d=d.AddDays(1);return d;}
    public int Count(DateTime from,DateTime to)
    {
        int n=0;for(var d=from;d<=to;d=d.AddDays(1))if(Working(d))n++;return n;
    }
}
public record Project(Job[] Jobs,Prefs Settings);
public class Plan:ObservableObject
{
    public Project Current {get;private set;}=new([],new());
    public Job[] Jobs=>Current.Jobs;
    public Prefs Settings=>Current.Settings;
    public Row[] Rows {get;private set;}=[];
    readonly Stack<Project> undo=new(),redo=new();
    public bool CanUndo=>undo.Count>0;
    public bool CanRedo=>redo.Count>0;
    public void Set(Job[] jobs,bool reset=false,Prefs? prefs=null)
    {
        var p=new Project(jobs,prefs??(reset?new():Settings));
        var rows=Calendar.Calculate(jobs,p.Settings);
        if(reset)undo.Clear();else undo.Push(Current);
        redo.Clear();Current=p;Rows=rows;
    }
    internal void ViewScale(int zoom)
    {
        var settings=Settings with{Zoom=zoom,ScaleMode=zoom>=360?"Hourly":"Auto",GroupDays=0,MiddleTier="Auto"};
        settings.Validate();
        Current=Current with{Settings=settings};
    }
    public void Back(bool forward)
    {
        if(!(forward?redo:undo).TryPop(out var p))return;
        (forward?undo:redo).Push(Current);Current=p;Rows=Calendar.Calculate(Jobs,Settings);
    }
    public void Change(int i,Job job){var jobs=(Job[])Jobs.Clone();jobs[i]=job;Set(jobs);}
    public void Indent(int i,int delta)
    {
        if(i<0||delta==1&&(i==0||Jobs[i].Level>Jobs[i-1].Level)||delta==-1&&Jobs[i].Level==0)return;
        var jobs=(Job[])Jobs.Clone();
        for(int k=i,last=Calendar.End(jobs,i);k<last;k++)jobs[k]=jobs[k] with{Level=jobs[k].Level+delta};
        Set(jobs);
    }
    public int Move(int i,int dir)
    {
        if(i<0)return i;
        int end=Calendar.End(Jobs,i),other=dir==1?end:i-1;
        if(dir<0)while(other>=0&&Jobs[other].Level>Jobs[i].Level)other--;
        if(other<0||other>=Jobs.Length||Jobs[other].Level!=Jobs[i].Level)return i;
        var order=Enumerable.Range(0,Jobs.Length).ToList();
        var group=order.GetRange(i,end-i);order.RemoveRange(i,end-i);
        int target=dir==1?Calendar.End(Jobs,other)-group.Count:other;
        order.InsertRange(target,group);var ids=new int[order.Count];
        for(int k=0;k<order.Count;k++)ids[order[k]]=k+1;
        Set(order.Select(old=>Jobs[old].Link(Jobs[old].Edges.Select(e=>e with{Id=ids[e.Id-1]}).ToArray())).ToArray());
        return target;
    }
    internal int DuplicateTask(int index)
    {
        var source=Jobs[index];
        if(Rows[index].Summary||source.Source!="")throw new InvalidOperationException(L.T("Select a single task.","Изберете единична задача."));
        var copy=source with{
            Name=source.Name+L.T(" (copy)"," (копие)"),Progress=0,ActualStart=null,ActualFinish=null,Spent=null,
            BaseStart=null,BaseFinish=null,Plans=new Snapshot?[11],Fold=false,Pauses=[..source.Pauses]
        };
        Insert(index+1,copy);
        return index+1;
    }

    public void Insert(int i,Job value)
    {
        Job ShiftIds(Job j)=>j.Link(j.Edges.Select(e=>e.Id>i?e with{Id=e.Id+1}:e).ToArray());
        var list=Jobs.Select(ShiftIds).ToList();list.Insert(i,ShiftIds(value));Set(list.ToArray());
    }
    public void Delete(int id)
    {
        int last=Calendar.End(Jobs,id-1);
        Set(Jobs.Where((_,i)=>i+1<id||i>=last).Select(j=>j.Link(j.Edges.Where(e=>e.Id<id||e.Id>last).Select(e=>e.Id>last?e with{Id=e.Id-last+id-1}:e).ToArray())).ToArray());
    }
    internal bool HasSnapshot(Job j)=>j.Plans[Settings.Slot]!=null||j.BaseStart!=null||j.BaseFinish!=null;
    public void Baseline(bool clear,HashSet<int>? ids=null,bool missingOnly=false)
    {
        var jobs=Jobs.Select((j,i)=>{
            if(ids!=null&&!ids.Contains(i+1)||missingOnly&&HasSnapshot(j))return j;
            var r=Rows[i];
            var next=clear?null:new Snapshot(r.Start,r.Finish,r.Job.Days,r.Job.Cost,r.ClockStart,r.ClockFinish);
            if(j.Plans[Settings.Slot]==next&&j.BaseStart==next?.Start&&j.BaseFinish==next?.Finish)return j;
            var slots=(Snapshot?[])j.Plans.Clone();
            slots[Settings.Slot]=next;
            return j with{Plans=slots,BaseStart=next?.Start,BaseFinish=next?.Finish};
        }).ToArray();
        if(!jobs.SequenceEqual(Jobs))Set(jobs);
    }
    internal Snapshot? Stored(Job j)=>j.Plans[Settings.Slot]??
        (j.BaseStart is DateTime s&&j.BaseFinish is DateTime f?new Snapshot(s,f,j.Days,j.Cost):null);
    internal void CopyBaseline(int target,bool replace)
    {
        if(target<0||target>10||target==Settings.Slot)throw new ArgumentOutOfRangeException(nameof(target));
        if(!Jobs.Any(j=>Stored(j)!=null))throw new FormatException(L.T("The active baseline is empty.","Активният базов план е празен."));
        var jobs=Jobs.Select(j=>{
            var source=Stored(j);
            if(source==null||j.Plans[target]==source)return j;
            if(j.Plans[target]!=null&&!replace)throw new FormatException(L.T("Confirm overwrite.","Потвърдете замяната."));
            var slots=(Snapshot?[])j.Plans.Clone();
            slots[target]=source;
            return j with{Plans=slots};
        }).ToArray();
        if(!jobs.SequenceEqual(Jobs))Set(jobs);
    }
    public void SelectSlot(int slot)
    {
        Set(Jobs.Select(j=>{
            var slots=(Snapshot?[])j.Plans.Clone();
            if(j.BaseStart is DateTime s&&j.BaseFinish is DateTime f)slots[Settings.Slot]??=new Snapshot(s,f,j.Days,j.Cost);
            return j with{Plans=slots,BaseStart=slots[slot]?.Start,BaseFinish=slots[slot]?.Finish};
        }).ToArray(),false,Settings with{Slot=slot});
    }
}
public class Entry
{
    public int Id {get;set;}
    public string Payload {get;set;}="";
}
sealed class Store(string path,bool create) : DbContext
{
    protected override void OnConfiguring(DbContextOptionsBuilder options)=>options.UseSqlite(
        new SqliteConnectionStringBuilder{DataSource=path,Pooling=false,
        Mode=create?SqliteOpenMode.ReadWriteCreate:SqliteOpenMode.ReadOnly}.ToString());
    public DbSet<Entry> Schedule => Set<Entry>();
    public static Job[] Read(string path)=>Load(path).Jobs;
    public static Project Load(string path)
    {
        using var db=new Store(path,false);
        var data=db.Schedule.AsNoTracking().Single();
        Project? p=data.Id switch{1=>new(JsonSerializer.Deserialize<Job[]>(data.Payload)!,new()),>=2 and <=21=>JsonSerializer.Deserialize<Project>(data.Payload),_=>null};
        if(p==null)throw new InvalidDataException(L.T("Unknown project version.","Непозната версия на проекта."));
        Calendar.Calculate(p.Jobs,p.Settings);return p;
    }
    public static void Write(string path,Job[] jobs,Prefs? settings=null)=>WriteChecked(path,jobs,settings,false,null);
    internal static bool UsesField(Job[] jobs,Prefs s,string key)=>
        s.NamedTables.Values.Any(columns=>Fields.Parse(columns).Any(c=>c.Key==key))||
        s.NamedFilters.Values.Any(q=>q.Field==key||q.Sort==key||q.Then==key)||
        Fields.Parse(s.Columns).Any(c=>c.Key==key)||s.ReportKeys.Contains(key)||s.ColumnTitles.ContainsKey(key)||s.Alignments.ContainsKey(key)||
        new[]{s.Left,s.Center,s.Right,s.Above,s.Below}.Contains(key)||
        jobs.Any(j=>j.Labels is {} l&&(l.Left==key||l.Center==key||l.Right==key||l.Above==key||l.Below==key));
    internal static void WriteChecked(string path,Job[] jobs,Prefs? settings,bool protect,string? expected)
    {
        settings??=new(); Calendar.Calculate(jobs,settings);
        var temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            using(var db=new Store(temp,true))
            {
                db.Database.EnsureCreated();
                db.Database.ExecuteSqlRaw("PRAGMA journal_mode=DELETE;");
                db.Schedule.Add(new Entry{Id=settings.NamedFilters.Values.Any(q=>Query.ReviewStates.Contains(q.Status))?21:UsesField(jobs,settings,"Task indicators")?20:settings.NamedFilters.Values.Any(q=>q.RelativePeriod!="")?19:settings.NamedFilters.Count>0?18:settings.NamedTables.Count>0?17:UsesField(jobs,settings,"Deadline variance")?16:jobs.Any(j=>j.Plans.Any(s=>s?.ClockStart!=null))||settings.Columns.Contains("variance (h)")?15:jobs.Any(j=>j.Intervals!="")?14:jobs.Any(j=>j.Labels!=null)?13:12,Payload=JsonSerializer.Serialize(new Project(jobs,settings))});
                db.SaveChanges();
            }
            Read(temp);
            if(!protect)File.Move(temp,path,true);
            else if(expected==null)File.Move(temp,path,false);
            else{
                if(Recovery.Stamp(path)!=expected)throw new IOException(L.T("File changed during save. Please retry.","Файлът се промени по време на записа. Опитайте отново."));
                var backup=path+"."+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"."+Guid.NewGuid().ToString("N")[..8]+".bak";
                File.Replace(temp,path,backup);
            }
        }
        finally {if(File.Exists(temp))File.Delete(temp);}
    }
}
