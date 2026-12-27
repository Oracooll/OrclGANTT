using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.Sqlite;
using System.IO;
using System.Text.Json;

namespace OrclGANTT;


public record Prefs
{
    public string[] Titles {get;init;}=["Text 1","Text 2","Text 3","Number"];
    public int FirstDay {get;init;}
    public string ScaleMode {get;init;}="Auto";
    public string Week {get;init;}="1111100";
    public DateTime[] Holidays {get;init;}=[];
    public string Above {get;init;}="None";
    public string Below {get;init;}="None";
    public bool Today {get;init;}=true;
    public string Left {get;init;}="None";
    public string Center {get;init;}="Progress";
    public string Right {get;init;}="Name";
    public string Bar {get;init;}="#427BC3";
    public string Done {get;init;}="#057962";
    public string Arrow {get;init;}="#536B87";
    public string Summary {get;init;}="#203957";
    public string CriticalColor {get;init;}="#C93849";
    public string Diamond {get;init;}="#D57912";
    public bool Critical {get;init;}
    public bool Links {get;init;}=true;
    public bool Baseline {get;init;}=true;
    public bool Shade {get;init;}=true;
    public bool Grid {get;init;}=true;
    public int Height {get;init;}=18;
    public int RowSize {get;init;}=38;
    public int Zoom {get;init;}=28;
    public string Shape {get;init;}="Rounded";
    public string Columns {get;init;}="Name:176,Days:50,Start:86,Finish:86,Progress:58,Links:90";
    public void Validate()
    {
        if(Week.Length!=7||!Week.Contains('1')||Week.Any(x=>x!='1'&&x!='0')||Zoom is <2 or >48||FirstDay is <0 or >6||Titles.Length!=4||Titles.Any(string.IsNullOrWhiteSpace)||Titles.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=4||ScaleMode is not ("Auto" or "Monthly" or "Weekly" or "Daily")
           ||Height is <10 or >30||RowSize<Height+14||RowSize>80||Holidays.Length>10000)
            throw new InvalidDataException(L.T("Invalid calendar or dimensions.","Невалиден календар или размери."));
        foreach(string value in new[]{Bar,Done,Arrow,Summary,CriticalColor,Diamond})
            if(!System.Text.RegularExpressions.Regex.IsMatch(value,"^#[a-fA-F0-9]{6}$"))throw new FormatException(L.T("Use #RRGGBB colours.","Използвайте цветове #RRGGBB."));
        if(Shape is not ("Square" or "Rounded")||new[]{Left,Right,Above,Below,Center}.Any(k=>k!="None"&&k!="ID"&&!Fields.All.Contains(k)))
            throw new InvalidDataException(L.T("Invalid view template.","Невалиден шаблон."));
        Fields.Parse(Columns);
    }
}
public record Edge(int Id,string Type="FS",int Lag=0)
{
    public override string ToString()=>Id+(Type=="FS"&&Lag==0?"":Type)+(Lag==0?"":Lag.ToString("+0;-0"));
    public static Edge Parse(string text)
    {
        var m=System.Text.RegularExpressions.Regex.Match(text.Trim().ToUpperInvariant(),@"^(\d+)\s*(FS|SS|FF|SF)?\s*([+-]\d+)?D?$");
        if(!m.Success)throw new FormatException(L.T("Use links such as 2, 4SS+1, 7FF-2.","Пример за връзки 2, 4SS+1, 7FF-2."));
        return new(int.Parse(m.Groups[1].Value),m.Groups[2].Success?m.Groups[2].Value:"FS",m.Groups[3].Success?int.Parse(m.Groups[3].Value):0);
    }
}
public record Job(string Name,DateTime Earliest,int Days,int Progress,int[] After)
{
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
    public Edge[] Edges=>Relations??After.Select(i=>new Edge(i)).ToArray();
    public Job Link(Edge[] edges)=>this with {After=edges.Select(e=>e.Id).ToArray(),Relations=edges.All(e=>e.Type=="FS"&&e.Lag==0)?null:edges};
    public Job Link(string text)=>Link(string.IsNullOrWhiteSpace(text)?[]:text.Split(',', ';').Select(Edge.Parse).ToArray());
}
public record Row(int Id,Job Job,DateTime Start,DateTime Finish,int Slack=0,bool Summary=false)
{
    public string Links=>string.Join(", ",Job.Edges.Select(e=>e.ToString()));
    public string Percent=>Job.Progress+"%";
    public string Wbs {get;set;}="";
    public bool Critical=>!Summary&&Slack==0;
    public string DisplayName=>new string(' ',Job.Level*4)+(Summary?(Job.Fold?"▶ ":"▼ "):"")+Job.Name;
    public string Text(string key)=>key switch{
        "Name"=>Job.Name,"Days"=>Job.Days.ToString(),"Start"=>Start.ToString("dd.MM.yy"),"Finish"=>Finish.ToString("dd.MM.yy"),
        "Progress"=>Percent,"Links"=>Links,"Slack"=>Summary?"":Slack.ToString(),"WBS"=>Wbs,"Notes"=>Job.Notes,
        "Baseline start"=>Job.BaseStart?.ToString("dd.MM.yy")??"","Baseline finish"=>Job.BaseFinish?.ToString("dd.MM.yy")??"",
        "Variance"=>Job.BaseFinish is DateTime d?(Finish-d).Days.ToString("+0;-0;0"):"",
        "Text 1"=>Job.Text1,"Text 2"=>Job.Text2,"Text 3"=>Job.Text3,"Number"=>Job.Number.ToString(),
        "Constraint"=>L.Tr(Job.Rule),"Constraint date"=>Job.Limit?.ToString("dd.MM.yyyy")??"",
        "ID"=>Id.ToString(),_=>""};
    public string this[string field]=>field=="Name"?DisplayName:Text(field);
}
public class WorkWeek(Prefs settings)
{
    readonly HashSet<DateTime> holidays=settings.Holidays.Select(x=>x.Date).ToHashSet();
    public bool Working(DateTime d)=>settings.Week[((int)d.DayOfWeek+6)%7]=='1'&&!holidays.Contains(d.Date);
    public DateTime Work(DateTime d){while(!Working(d))d=d.AddDays(1);return d;}
    public int Count(DateTime from,DateTime to)
    {
        int n=0;for(var d=from;d<=to;d=d.AddDays(1))if(Working(d))n++;return n;
    }
}
public static class Calendar
{
    public static DateTime Work(DateTime d)=>new WorkWeek(new()).Work(d);
    public static DateTime Shift(DateTime d,int n){while(n-->0)d=Work(d.AddDays(1));return d;}
    public static bool Group(Job[] jobs,int i)=>i+1<jobs.Length&&jobs[i+1].Level>jobs[i].Level;
    public static int End(Job[] jobs,int i){int j=i+1;while(j<jobs.Length&&jobs[j].Level>jobs[i].Level)j++;return j;}
    public static Row[] Calculate(Job[] jobs,Prefs? prefs=null)
    {
        prefs??=new();prefs.Validate();
        int n=jobs.Length;if(n==0)return [];
        if(n>10000)throw new InvalidDataException(L.T("Maximum 10,000 tasks.","Максимум 10 000 задачи."));
        var cal=new WorkWeek(prefs);
        var rows=new Row[n];var degree=new int[n];var next=jobs.Select(_=>new List<(int Target,int Offset)>()).ToArray();
        var caps=Enumerable.Repeat(int.MaxValue,n).ToArray();
        var starts=new int[n];var latest=new int[n];var ready=new Queue<int>();var order=new Stack<int>();
        var origin=jobs.Min(j=>j.Earliest.Date);var dates=new List<DateTime>();
        void Extend(int day)
        {
            while(dates.Count<=day)
            {
                DateTime d=cal.Work(dates.Count==0?origin:dates[^1].AddDays(1));
                if((d-origin).Days>36525)throw new InvalidDataException(L.T("Schedule exceeds 100 years.","Графикът надхвърля 100 години."));
                dates.Add(d);
            }
        }
        for(int i=0;i<n;i++)
        {
            var j=jobs[i];
            if(string.IsNullOrWhiteSpace(j.Name)||j.Days is <0 or >10000||j.Progress is <0 or >100||j.Level is <0 or >30||
               j.Level>(i==0?0:jobs[i-1].Level+1)||j.Earliest.Year is <1900 or >9800||j.BaseStart?.Year is <1900 or >9800||j.BaseFinish?.Year is <1900 or >9800||j.BaseStart>j.BaseFinish||Math.Abs(((j.BaseStart??j.Earliest)-j.Earliest).Days)>36525||Math.Abs(((j.BaseFinish??j.Earliest)-j.Earliest).Days)>36525||j.After.Distinct().Count()!=j.After.Length||
               !j.Edges.Select(e=>e.Id).SequenceEqual(j.After)||j.Color!=""&&!System.Text.RegularExpressions.Regex.IsMatch(j.Color,"^#[0-9a-fA-F]{6}$"))
                throw new InvalidDataException(L.T("Invalid task ","Невалидна задача ")+(i+1));
            if(Group(jobs,i)&&j.After.Length!=0)throw new InvalidDataException(L.T("Remove summary links first.","Първо премахнете връзките на обобщаващата задача."));
            if(Group(jobs,i))continue;
            while(dates.Count==0||dates[^1]<j.Earliest.Date)Extend(dates.Count);
            int k=dates.BinarySearch(j.Earliest.Date);starts[i]=k<0?~k:k;
            if(j.Rule!="Flexible"&&j.Rule!="As late as possible")
            {
                if(j.Limit is not DateTime limit||limit.Year is <1900 or >9800||limit.Date<origin&&!j.Rule.Contains("no earlier")||!Rules.Types.Contains(j.Rule))
                    throw new InvalidDataException(L.T("Check constraint date on task ","Проверете датата на ограничението за задача ")+(i+1));
                bool exact=j.Rule.StartsWith("Must"),upper=j.Rule.Contains("no later");
                if(exact&&!cal.Working(limit))throw new InvalidDataException(L.T("An exact date must be a working day.","Точната дата трябва да е работен ден."));
                while(dates[^1]<limit.Date)Extend(dates.Count);
                int ix=dates.BinarySearch(limit.Date);
                if(ix<0)ix=~ix-(upper?1:0);
                if(j.Rule.Contains("finish",StringComparison.OrdinalIgnoreCase))ix-=Math.Max(0,j.Days-1);
                if(!upper)starts[i]=Math.Max(starts[i],ix);
                if(exact||upper)caps[i]=ix;
            }
            foreach(var e in j.Edges)
            {
                int a=e.Id-1;
                if(a<0||a>=n||a==i||Group(jobs,a)||e.Type is not ("FS" or "FF" or "SS" or "SF")||e.Lag is <-10000 or >10000)
                    throw new InvalidDataException(L.T("Invalid link or summary predecessor for task ","Невалидна връзка или обобщаващ предшественик за задача ")+(i+1));
                int offset=(e.Type[0]=='F'?jobs[a].Days:0)-(e.Type[1]=='F'?j.Days:0)+e.Lag;
                next[a].Add((i,offset));
            }
            if((degree[i]=j.After.Length)==0)ready.Enqueue(i);
        }
        int end=0;
        while(ready.TryDequeue(out int i))
        {
            order.Push(i);end=Math.Max(end,starts[i]+jobs[i].Days);Extend(end);
            foreach(var (target,offset) in next[i])
            {
                starts[target]=Math.Max(starts[target],starts[i]+offset);
                if(--degree[target]==0)ready.Enqueue(target);
            }
        }
        if(degree.Any(x=>x!=0))throw new InvalidDataException(L.T("Circular dependency.","Циклична зависимост."));
        foreach(int i in order)
        {
            var j=jobs[i];latest[i]=Math.Min(caps[i],end-j.Days);
            foreach(var (target,offset) in next[i])latest[i]=Math.Min(latest[i],latest[target]-offset);
            if(latest[i]<starts[i])throw new InvalidDataException(L.T("Date constraint conflicts with schedule at task ","Конфликт между графика и ограничението за задача ")+(i+1));
            if(j.Rule=="As late as possible")starts[i]=latest[i];
        }
        foreach(int i in order.Reverse())
        {
            var j=jobs[i];
            foreach(var (target,offset) in next[i])starts[target]=Math.Max(starts[target],starts[i]+offset);
            rows[i]=new(i+1,j,dates[starts[i]],dates[starts[i]+Math.Max(j.Days-1,0)],latest[i]-starts[i]);
        }
        for(int i=n-1;i>=0;i--)if(Group(jobs,i))
        {
            var leaves=rows[(i+1)..End(jobs,i)].Where(r=>!r.Summary).ToArray();
            var s=leaves.Min(r=>r.Start);var f=leaves.Max(r=>r.Finish);
            int weight=leaves.Sum(r=>r.Job.Days);
            int p=(int)Math.Round(weight==0?leaves.Average(r=>r.Job.Progress):leaves.Sum(r=>(double)r.Job.Days*r.Job.Progress)/weight);
            rows[i]=new(i+1,jobs[i] with{Progress=p,Days=cal.Count(s,f)},s,f,0,true);
        }
        int[] levels=new int[32];
        foreach(var r in rows){int l=r.Job.Level;levels[l]++;Array.Clear(levels,l+1,31-l);r.Wbs=string.Join(".",levels.Take(l+1));}
        return rows;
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
    public void Baseline(bool clear)=>Set(Jobs.Select((j,i)=>j with{BaseStart=clear?null:Rows[i].Start,BaseFinish=clear?null:Rows[i].Finish}).ToArray());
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
        Project? p=data.Id switch{1=>new(JsonSerializer.Deserialize<Job[]>(data.Payload)!,new()),2 or 3=>JsonSerializer.Deserialize<Project>(data.Payload),_=>null};
        if(p==null)throw new InvalidDataException(L.T("Unknown project version.","Непозната версия на проекта."));
        Calendar.Calculate(p.Jobs,p.Settings);return p;
    }
    public static void Write(string path,Job[] jobs,Prefs? settings=null)
    {
        settings??=new(); Calendar.Calculate(jobs,settings);
        var temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            using(var db=new Store(temp,true))
            {
                db.Database.EnsureCreated();
                db.Database.ExecuteSqlRaw("PRAGMA journal_mode=DELETE;");
                db.Schedule.Add(new Entry{Id=3,Payload=JsonSerializer.Serialize(new Project(jobs,settings))});
                db.SaveChanges();
            }
            Read(temp);
            File.Move(temp,path,true);
        }
        finally {if(File.Exists(temp))File.Delete(temp);}
    }
}
