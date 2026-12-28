using System.Windows;
using System.Windows.Controls;
using System.IO;
using System.Globalization;
using System.Text.Json;
using Microsoft.Win32;
using TextFieldParser=Microsoft.VisualBasic.FileIO.TextFieldParser;
namespace OrclGANTT;
public static class Rules
{
    internal static readonly string[] Types=["Flexible","Must start on","Must finish on","Start no earlier than","Start no later than","Finish no earlier than","Finish no later than","As late as possible"];
    internal static readonly string[] Extra=["Text 1","Text 2","Text 3","Number"];
    public static decimal Numeric(string text)=>string.IsNullOrWhiteSpace(text)?0:decimal.Parse(text.Replace(',','.'),NumberStyles.AllowLeadingSign|NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture);
}
public record Query(string Status="All",string Field="Name",string Term="",string Sort="ID",bool Desc=false,DateTime? From=null,DateTime? Through=null)
{
    public bool Exact {get;init;}
    public string RelativePeriod {get;init;}="";
    internal static readonly string[] Periods=["","Today","This week","Next week","This month"];
    internal Query ResolvePeriod(DateTime date)
    {
        if(RelativePeriod=="")return this;
        var (start,end)=MainWindow.QuickPeriod(date,RelativePeriod);
        return this with{RelativePeriod="",From=start,Through=end};
    }
    internal static readonly string[] ReviewStates=["With notes","Constrained tasks","Split tasks","With deadlines","Has issues"];
    internal static readonly string[] States=["All","Incomplete","In progress","Complete","Milestone","Critical","Overdue","Behind","Delayed","Missed deadline","No predecessors","No successors","No dependencies",..ReviewStates];
    internal static string StateName(string status)=>status=="Complete"?L.T("Complete","Завършени"):L.Tr(status);
    internal void ValidateSaved()
    {
        bool Known(string key)=>key=="ID"||Fields.All.Contains(key);
        if(!Periods.Contains(RelativePeriod)||!States.Contains(Status)||Term==null||!Known(Field)||!Known(Sort)||Then!="None"&&!Known(Then)||DateField is not ("Overlap" or "Start" or "Finish" or "Deadline"))
            throw new FormatException(L.T("Invalid saved filter.","Невалиден запазен филтър."));
        ValidatePeriod();
    }
    public string Then {get;init;}="None";
    public bool ThenDesc {get;init;}
    internal Query WithoutFilters()=>new(Sort:Sort,Desc:Desc){Then=Then,ThenDesc=ThenDesc};
    internal Query WithoutSort()=>this with{Sort="ID",Desc=false,Then="None",ThenDesc=false};
    public bool Exclude {get;init;}
    public string DateField {get;init;}="Overlap";
    internal string DateLabel()=>DateField=="Overlap"?L.T("Overlapping tasks","Застъпващи се задачи"):L.Tr(DateField);
    bool Matches(string value)=>Exclude!=(Exact?value.Equals(Term,StringComparison.CurrentCultureIgnoreCase):value.Contains(Term,StringComparison.CurrentCultureIgnoreCase));
    public void ValidatePeriod()
    {
        if(Then==Sort&&Then!="None")throw new FormatException(L.T("Choose two different sort fields.","Изберете две различни полета за сортиране."));
        if(Exclude&&!Exact&&Term=="")throw new FormatException(L.T("Enter text to exclude or select exact match for empty cells.","Въведете текст за изключване или изберете точно съвпадение за празни клетки."));
        if(From?.Date>Through?.Date)throw new FormatException(L.T("The end must be on or after the start.","Крайната дата трябва да е на или след началната."));
    }
    internal string PeriodLabel()=>From==null&&Through==null?"":(From?.ToString("dd.MM.yyyy")??"…")+" – "+(Through?.ToString("dd.MM.yyyy")??"…");
    public Row[] Show(Row[] rows)
    {
        ValidatePeriod();
        bool dated=From!=null||Through!=null;
        bool InRange(DateTime? date)=>date.HasValue&&(From==null||date.Value.Date>=From.Value.Date)&&(Through==null||date.Value.Date<=Through.Value.Date);
        bool Period(Row r)=>!dated||!r.Summary&&(DateField switch{
            "Start"=>InRange(r.Start),"Finish"=>InRange(r.Finish),"Deadline"=>InRange(r.Job.Deadline),
            _=>(From==null||r.Finish.Date>=From.Value.Date)&&(Through==null||r.Start.Date<=Through.Value.Date)});
        bool match(Row r)=>Period(r)&&
            Matches(r.Text(Field))&&(Status switch{
            "No predecessors"=>!r.Summary&&r.Job.Edges.Length==0,
            "No successors"=>!r.Summary&&r.Successors.Length==0,
            "No dependencies"=>!r.Summary&&r.Job.Edges.Length==0&&r.Successors.Length==0,
            "With notes"=>!string.IsNullOrWhiteSpace(r.Job.Notes),
            "Constrained tasks"=>!r.Summary&&r.Job.Rule!="Flexible",
            "Split tasks"=>!r.Summary&&r.Job.Pauses.Length>0,
            "With deadlines"=>!r.Summary&&r.Job.Deadline!=null,
            "Has issues"=>Batch.Issues(r).Any(),
            "Milestone"=>r.Job.Days==0,"Critical"=>r.Critical,"Complete"=>r.Job.Progress==100,
            "Incomplete"=>r.Job.Progress!=100,"In progress"=>r.Job.Progress is >0 and <100,
            "Delayed"=>r.Delayed,"Missed deadline"=>r.Missed,"Behind"=>r.State=="Behind","Overdue"=>r.State=="Overdue",_=>true});
        object? key(Row r,string field)=>field switch{"ID" or "WBS"=>r.Id,"Days"=>r.Job.Days,"Start"=>r.Start,"Finish"=>r.Finish,
            "Deadline"=>r.Job.Deadline,"Fixed cost"=>r.Job.Cost,"Expected"=>r.Summary?null:r.Expected,"Free slack"=>r.Summary?null:r.FreeSlack,"Actual start"=>r.Job.ActualStart,"Actual finish"=>r.Job.ActualFinish,"Progress"=>r.Job.Progress,"Number"=>r.Job.Number,"Slack"=>r.Summary?null:r.Slack,"Baseline start"=>r.Job.BaseStart,
            "Late start"=>r.Summary?null:r.LateStart,"Late finish"=>r.Summary?null:r.LateFinish,
            "Remaining"=>r.Summary?null:Math.Ceiling(r.Job.Days*(100-r.Job.Progress)/100d),
            "Hours"=>r.Summary?null:Shifts.Hours(r.Job),
            "Free hours"=>r.Summary?null:r.FreeMinutes??r.FreeSlack*r.Job.ShiftMinutes,
            "Slack hours"=>r.Summary?null:r.SlackMinutes??r.Slack*r.Job.ShiftMinutes,
            "Baseline cost"=>r.ReferenceCost,"Cost variance"=>r.Job.Cost-r.ReferenceCost,
            "Start variance"=>(r.Start-r.Job.BaseStart)?.Days,
            "Deadline variance"=>r.DeadlineVariance,
            "Start variance (h)"=>r.StartDelta,"Finish variance (h)"=>r.FinishDelta,
            "Baseline finish"=>r.Job.BaseFinish,"Variance"=>(r.Finish-r.Job.BaseFinish)?.Days,"Constraint date"=>r.Job.Limit,_=>r.Text(field)};
        var parent=new int[32];var children=new Dictionary<int,List<Row>>();
        foreach(var r in rows)
        {
            int id=parent[r.Job.Level];parent[r.Job.Level+1]=r.Id;
            if(!children.TryGetValue(id,out var group))children[id]=group=[];
            group.Add(r);
        }
        var shown=new List<Row>();
        void Visit(int id)
        {
            if(!children.TryGetValue(id,out var group))return;
            var ordered=Desc?group.OrderByDescending(r=>key(r,Sort)):group.OrderBy(r=>key(r,Sort));
            if(Then!="None")ordered=ThenDesc?ordered.ThenByDescending(r=>key(r,Then)):ordered.ThenBy(r=>key(r,Then));
            foreach(var r in ordered)
            {
                int pos=shown.Count;shown.Add(r);
                if(!r.Job.Fold||Exact||Term!=""||Status!="All"||dated)Visit(r.Id);
                if(shown.Count==pos+1&&!match(r))shown.RemoveAt(pos);
            }
        }
        Visit(0);return shown.ToArray();
    }
}
public static class ExcelRows
{
    internal static string Safe(string value)
    {
        if(value.TrimStart().FirstOrDefault() is '=' or '+' or '-' or '@')value="'"+value;
        return value.IndexOfAny(['\t','\r','\n','"'])<0?value:"\""+value.Replace("\"","\"\"")+"\"";
    }
    public static string Copy(Row[] rows)
    {
        var ids=rows.Select((r,i)=>(r.Id,N:i+1)).ToDictionary(x=>x.Id,x=>x.N);
        return string.Join("\r\n",rows.Select(r=>string.Join("\t",Safe(r.Job.Name),r.Job.Days,r.Start.ToString("yyyy-MM-dd"),r.Job.Progress,
            string.Join(",",r.Job.Edges.Where(e=>ids.ContainsKey(e.Id)).Select(e=>(e with{Id=ids[e.Id]}).ToString())),
            Safe(r.Job.Notes),Safe(r.Job.Text1),Safe(r.Job.Text2),Safe(r.Job.Text3),r.Job.Number)));
    }
    public static Job[] Parse(string text,DateTime start,int offset,bool skipHeader=false)
    {
        using var parser=new TextFieldParser(new StringReader(text)){HasFieldsEnclosedInQuotes=true,TrimWhiteSpace=false};
        parser.SetDelimiters("\t");
        if(skipHeader&&!parser.EndOfData)parser.ReadFields();
        var jobs=new List<Job>();
        while(!parser.EndOfData)
        {
            var a=parser.ReadFields()!;
            string Get(int i)=>i<a.Length?a[i].Trim():"";
            if(a.Length>10||Get(0)==""||jobs.Count+offset>=10000)throw new FormatException(L.T("Invalid row or too many columns.","Невалиден ред или твърде много колони."));
            try
            {
                var j=new Job(Get(0),Get(2)==""?start:DateTime.Parse(Get(2),CultureInfo.GetCultureInfo("en-GB")).Date,
                    Get(1)==""?1:int.Parse(Get(1)),Get(3)==""?0:int.Parse(Get(3).TrimEnd('%')),[])
                    {Notes=Get(5),Text1=Get(6),Text2=Get(7),Text3=Get(8),Number=Rules.Numeric(Get(9))}.Link(Get(4));
                if(j.After.Any(n=>n<1))throw new FormatException();
                jobs.Add(j.Link(j.Edges.Select(e=>e with{Id=checked(e.Id+offset)}).ToArray()));
            }
            catch(Exception e){throw new FormatException(L.T("Check spreadsheet row ","Проверете ред ")+(jobs.Count+1)+" — "+e.Message);}
        }
        if(jobs.Count==0)throw new InvalidDataException(L.T("No tasks to paste.","Няма задачи за поставяне."));
        return jobs.ToArray();
    }
}
public partial class MainWindow
{
    Query query=new();
    internal string Header(string key)
    {
        int n=Array.IndexOf(Rules.Extra,key);
        return key=="Progress"?"%":L.Tr(n<0?key:Plan.Settings.Titles[n]);
    }
    Row[] Selection()=>Table.SelectedItems.Cast<Row>().Where(r=>r.Id>0).OrderBy(x=>x.Id).ToArray();
    internal void ApplySelection(Func<Job,Job> change)
    {
        int i=Index;var tasks=(Job[])Plan.Jobs.Clone();
        foreach(var row in Selection().Where(r=>!r.Summary))tasks[row.Id-1]=change(row.Job);
        Plan.Set(tasks);Refresh(i);
    }
    internal void DeleteSelection()
    {
        var deleted=new bool[Plan.Rows.Length];var map=new int[deleted.Length+1];
        foreach(var r in Selection())for(int k=r.Id-1,end=Calendar.End(Plan.Jobs,k);k<end;k++)deleted[k]=true;
        int n=0;for(int k=0;k<deleted.Length;k++)if(!deleted[k])map[k+1]=++n;
        Plan.Set(Plan.Jobs.Where((_,k)=>!deleted[k]).Select(j=>j.Link(j.Edges.Where(e=>map[e.Id]!=0).Select(e=>e with{Id=map[e.Id]}).ToArray())).ToArray());
    }
    void Chain()=>LinkGroup(0);
    internal int InternalLinks(bool remove)
    {
        var ids=Selection().Where(r=>!r.Summary).Select(r=>r.Id).ToHashSet();
        if(ids.Count<2)return 0;
        var jobs=remove?(Job[])Plan.Jobs.Clone():Plan.Jobs;
        int count=0;
        foreach(var id in ids){
            var job=jobs[id-1];
            int matches=job.Edges.Count(e=>ids.Contains(e.Id));
            count+=matches;
            if(remove&&matches>0)jobs[id-1]=job.Link(job.Edges.Where(e=>!ids.Contains(e.Id)).ToArray());
        }
        if(remove&&count>0){
            var index=Index;
            Plan.Set(jobs);Refresh(index);
        }
        return count;
    }
    internal void LinkGroup(int direction)
    {
        var rows=Selection().Where(x=>!x.Summary).ToArray();
        if(rows.Length<2)return;
        var jobs=(Job[])Plan.Jobs.Clone();
        bool changed=false;
        if(direction<0)
        {
            int last=rows[^1].Id-1;
            var existing=jobs[last].After.ToHashSet();
            var added=rows.SkipLast(1).Where(r=>!existing.Contains(r.Id)).Select(r=>new Edge(r.Id)).ToArray();
            if(added.Length>0){jobs[last]=jobs[last].Link([..jobs[last].Edges,..added]);changed=true;}
        }else for(int k=1;k<rows.Length;k++){
            int i=rows[k].Id-1,p=rows[direction>0?0:k-1].Id;
            if(!jobs[i].After.Contains(p)){jobs[i]=jobs[i].Link([..jobs[i].Edges,new Edge(p)]);changed=true;}
        }
        if(!changed)return;
        Plan.Set(jobs);Refresh(rows[0].Id-1);
    }
    void Bulk()
    {
        var f=new Form(this,"Bulk edit");
        f.Hint(L.T("Selected tasks, excluding summaries. Blank values stay unchanged. Linking follows task IDs.","Избрани задачи без обобщения. Празните полета не се променят. Свързването следва номерата.")+"  "+Selection().Count(r=>!r.Summary));
        var days=f.Text("Days","");var progress=f.Text("Progress","");var shift=f.Text(L.T("Shift start (calendar days)","Изместване в кал. дни"),"");
        var colour=f.Text(L.T("Colour #RRGGBB","Цвят #RRGGBB"),"");
        var custom=Rules.Extra.Select(k=>f.Text(Header(k),"")).ToArray();
        f.ShowForm(()=>ApplySelection(j=>j with{Days=days.Text==""?j.Days:int.Parse(days.Text),Progress=progress.Text==""?j.Progress:int.Parse(progress.Text.TrimEnd('%')),
            Earliest=shift.Text==""?j.Earliest:j.Earliest.AddDays(int.Parse(shift.Text)),Color=colour.Text==""?j.Color:colour.Text,
            Text1=custom[0].Text==""?j.Text1:custom[0].Text,Text2=custom[1].Text==""?j.Text2:custom[1].Text,Text3=custom[2].Text==""?j.Text3:custom[2].Text,
            Number=custom[3].Text==""?j.Number:Rules.Numeric(custom[3].Text)}));
    }
    internal string TableText(bool selectedOnly,bool headings,out int count)
    {
        var ids=selectedOnly?Table.SelectedItems.Cast<Row>().Select(r=>r.Id).ToHashSet():null;
        var rows=VisibleJobs().Where(r=>ids==null||ids.Contains(r.Id)).ToArray();
        count=rows.Length;
        if(count==0)return "";
        var columns=Table.Columns.Where(c=>c.Visibility==Visibility.Visible).OrderBy(c=>c.DisplayIndex).ToArray();
        string Line(IEnumerable<string> cells)=>string.Join("\t",cells.Select(ExcelRows.Safe));
        IEnumerable<string> lines=rows.Select(r=>Line(columns.Select(c=>c==Table.Columns[0]?r.NumberLabel:r[c.SortMemberPath])));
        if(headings)lines=lines.Prepend(Line(columns.Select(c=>c.Header?.ToString()??"")));
        return string.Join("\r\n",lines);
    }
    void CopyTable(bool selectedOnly,bool headings)
    {
        var text=TableText(selectedOnly,headings,out var count);
        if(count==0)return;
        Clipboard.SetText(text);
        Status.Text=L.T("Copied rows: ","Копирани редове: ")+count;
    }
    void CopyRows()
    {
        var selected=Table.SelectedItems.Cast<Row>().ToHashSet();
        var rows=VisibleJobs().Where(r=>selected.Contains(r)&&!r.Summary).ToArray();
        if(rows.Length>0){Clipboard.SetText(ExcelRows.Copy(rows));Status.Text=L.T("Copied tasks: ","Копирани задачи: ")+rows.Length;}
    }
    void PasteRows()
    {
        var raw=Clipboard.GetText();var f=new Form(this,"Paste");
        f.Hint(L.T("Append new tasks. Copy columns from Excel in order. Only the name is required. Links use row numbers within this block.","Добавяне на нови задачи. Копирайте колоните от Excel в този ред. Изисква се само име. Връзките се отнасят до редовете в поставения блок."));
        f.Hint(string.Join("  •  ",new[]{"Name","Days","Start","Progress","Links","Notes"}.Concat(Rules.Extra).Select(Header)));
        var skip=f.Check(L.T("Skip header","Пропусни заглавния ред"),false);
        var box=f.Text(L.T("Tab-separated rows","Редове с табулации"),raw);box.AcceptsReturn=box.AcceptsTab=true;box.Height=160;
        box.HorizontalScrollBarVisibility=box.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
        f.ShowForm(()=>{
            int i=Plan.Jobs.Length;var added=ExcelRows.Parse(box.Text,DefaultStart,i,skip.IsChecked==true);
            Plan.Set([..Plan.Jobs,..added]);query=new();Refresh(i);
        });
    }
    void FilterDialog(){var f=FilterForm(out var apply);f.ShowForm(apply);}
    internal Form SaveFilterForm(out Action apply)
    {
        var f=new Form(this,L.T("Save filter","Запази филтър"));
        var name=f.Text(L.T("Filter name","Име на филтър"),"");
        string[] labels=[L.T("Keep existing dates","Запази текущите дати"),L.Tr("Today"),L.T("This week","Тази седмица"),L.T("Next week","Следваща седмица"),L.T("This month","Този месец")];
        var period=f.Pick(L.T("Period when applied","Период при прилагане"),labels[0],labels);
        var preview=new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,4)};
        f.Add(preview);
        void Describe(){
            var value=(query with{RelativePeriod=Query.Periods[period.SelectedIndex]}).ResolvePeriod(Plan.Settings.CurrentDate??DateTime.Today);
            preview.Text=ViewDescription(value);
        }
        Describe();period.SelectionChanged+=(_,_)=>Describe();
        f.Hint(L.T("Relative periods replace the dates each time you apply this filter, using the current project date.",
            "Относителният период заменя датите при всяко прилагане на филтъра според текущата дата на проекта."));
        f.Loaded+=(_,_)=>name.Focus();
        apply=()=>SaveFilter(name.Text,Query.Periods[period.SelectedIndex]);
        return f;
    }
    internal void SaveFilter(string name,string period="")
    {
        name=name.Trim();
        var s=Plan.Settings;
        if(s.NamedFilters.Keys.Contains(name,StringComparer.OrdinalIgnoreCase))
            throw new FormatException(L.T("Filter name already exists.","Името на филтъра вече съществува."));
        var savedFilter=period==""?query:query with{RelativePeriod=period,From=null,Through=null};
        var next=s with{NamedFilters=new(s.NamedFilters){[name]=savedFilter}};
        next.Validate();Configure(next);
    }
    internal void RemoveFilter(string name)
    {
        var s=Plan.Settings;
        var filters=new Dictionary<string,Query>(s.NamedFilters);
        if(filters.Remove(name))Configure(s with{NamedFilters=filters});
    }
    internal static string[] ColumnValues(IEnumerable<Row> rows,string key)=>rows.Select(r=>r.Text(key))
        .Distinct(StringComparer.CurrentCultureIgnoreCase).Order(StringComparer.CurrentCultureIgnoreCase).ToArray();
    internal Form ValueFilter(string key,out Action apply)
    {
        var f=new Form(this,L.T("Filter by value","Филтър по стойност")+" — "+ColumnTitle(key));
        var search=f.Text(L.T("Search values","Търси стойности"),"");
        var values=ColumnValues(Plan.Rows,key);
        var list=new ListBox{Height=200,DisplayMemberPath="Label",SelectedValuePath="Value"};
        f.Add(list);
        var exclude=f.Check(L.T("Exclude selected value","Изключи избраната стойност"),query.Field==key&&query.Exclude);
        f.Hint(L.T("All project tasks. Replaces the text filter and keeps dates, status and sorting.",
            "Всички задачи в проекта. Заменя текстовия филтър и запазва периода, статуса и сортирането."));
        void Update(){
            list.ItemsSource=values.Where(v=>v.Contains(search.Text,StringComparison.CurrentCultureIgnoreCase))
                .Select(v=>new{Value=v,Label=v==""?L.T("(Blank)","(Празно)"):"“"+v+"”"}).ToArray();
            if(list.Items.Count==1)list.SelectedIndex=0;
        }
        Update();
        if(query.Field==key&&query.Exact)list.SelectedValue=values.FirstOrDefault(v=>v.Equals(query.Term,StringComparison.CurrentCultureIgnoreCase));
        search.TextChanged+=(_,_)=>Update();
        f.Loaded+=(_,_)=>{search.Focus();if(list.SelectedItem!=null)list.ScrollIntoView(list.SelectedItem);};
        apply=()=>{
            if(list.SelectedValue is not string value)throw new FormatException(L.T("Select a value.","Изберете стойност."));
            ApplyView(query with{Field=key,Term=value,Exact=true,Exclude=exclude.IsChecked==true});
        };
        return f;
    }
    internal static (DateTime Start,DateTime Finish) QuickPeriod(DateTime date,string period)
    {
        var day=date.Date;
        var monday=day.AddDays(-(((int)day.DayOfWeek+6)%7));
        var month=new DateTime(day.Year,day.Month,1);
        return period switch{
            "Today"=>(day,day),
            "This week"=>(monday,monday.AddDays(6)),
            "Next week"=>(monday.AddDays(7),monday.AddDays(13)),
            "This month"=>(month,month.AddMonths(1).AddDays(-1)),
            _=>throw new ArgumentOutOfRangeException(nameof(period))};
    }
    internal Form FilterForm(out Action apply)
    {
        var f=new Form(this,"Filter & sort");
        var state=f.Field("Status",new ComboBox{ItemsSource=Query.States.Select(key=>new{Key=key,Name=Query.StateName(key)}).ToArray(),
            DisplayMemberPath="Name",SelectedValuePath="Key",SelectedValue=query.Status});
        var field=f.Pick("Field",query.Field,["ID",..Fields.All]);var term=f.Text(L.T("Value","Стойност"),query.Term);
        var exact=f.Check(L.T("Exact match","Точно съвпадение"),query.Exact);
        var exclude=f.Check(L.T("Exclude matches","Изключи съвпаденията"),query.Exclude);
        f.Hint(L.T("By default, matches part of the text. For empty cells, select exact match and leave the value blank.",
            "По подразбиране се търси част от текста. За празни клетки изберете точно съвпадение и оставете стойността празна."));
        string overlap=L.T("Overlapping tasks","Застъпващи се задачи");
        var datesBy=f.Pick(L.T("Filter dates by","Период според"),query.DateField=="Overlap"?overlap:query.DateField,[overlap,"Start","Finish","Deadline"]);
        var from=f.Field(L.T("From","От"),new DatePicker{SelectedDate=query.From});
        var until=f.Field(L.T("Through","До включително"),new DatePicker{SelectedDate=query.Through});
        f.Hint(L.T("Dates are inclusive. Leave both blank to ignore the date filter.",
            "Двете дати се включват. Оставете ги празни за изглед без филтър по дата."));
        var reference=Plan.Settings.CurrentDate??DateTime.Today;
        f.Hint(L.T("Current date","Текуща дата")+"   "+reference.ToString("dd.MM.yyyy"));
        void SetPeriod(string period){
            var dates=QuickPeriod(reference,period);
            from.SelectedDate=dates.Start;until.SelectedDate=dates.Finish;
        }
        f.Buttons((L.T("Today","Днес"),()=>SetPeriod("Today")),
            (L.T("This week","Тази седмица"),()=>SetPeriod("This week")),
            (L.T("Next week","Следваща седмица"),()=>SetPeriod("Next week")),
            (L.T("This month","Този месец"),()=>SetPeriod("This month")),
            (L.T("Clear dates","Изчисти датите"),()=>{from.SelectedDate=null;until.SelectedDate=null;}));
        var sort=f.Pick("Sort by",query.Sort,["ID",..Fields.All]);var desc=f.Check("Descending",query.Desc);
        var noSort=L.T("No secondary sort","Без второ сортиране");
        var then=f.Pick(L.T("Then by","След това по"),query.Then=="None"?noSort:query.Then,[noSort,"ID",..Fields.All]);
        var thenDesc=f.Check("Descending",query.ThenDesc);
        thenDesc.IsEnabled=query.Then!="None";
        then.SelectionChanged+=(_,_)=>thenDesc.IsEnabled=(string)then.SelectedValue!=noSort;
        f.Hint(L.T("Sort within each summary. Task IDs remain unchanged.","Сортирането е в рамките на всяка група. Номерата се запазват."));
        apply=()=>{
            var next=new Query((string)state.SelectedValue,(string)field.SelectedValue,term.Text,(string)sort.SelectedValue,desc.IsChecked==true,from.SelectedDate,until.SelectedDate);
            string by=(string)datesBy.SelectedValue;
            ApplyView(next with{Exact=exact.IsChecked==true,Exclude=exclude.IsChecked==true,
                Then=(string)then.SelectedValue==noSort?"None":(string)then.SelectedValue,ThenDesc=thenDesc.IsEnabled&&thenDesc.IsChecked==true,
                DateField=by==overlap||next.From==null&&next.Through==null?"Overlap":by});
        };
        return f;
    }
    internal void ApplyView(Query next){next.ValidatePeriod();query=next.ResolvePeriod(Plan.Settings.CurrentDate??DateTime.Today);Refresh(Index);}
    void ClearFilterClick(object sender,RoutedEventArgs args)=>Run(ClearView);
    void ClearView()=>ApplyView(new());
    void ShowViewInfo(int count,int total)
    {
        var active=query!=new Query();
        ClearFilter.Visibility=active?Visibility.Visible:Visibility.Collapsed;
        ClearFilter.Content="×  "+L.Tr("Clear view");
        ClearFilter.ToolTip=L.T("Clear filters and sorting","Изчисти филтрите и сортирането");
        ChartTitle.ToolTip=null;
        if(!active)return;
        string period=query.PeriodLabel();
        ChartTitle.Text+=$"  ·  {count}/{total}   "+(period==""?L.Tr("Filter & sort"):period);
        ChartTitle.ToolTip=new TextBlock{MaxWidth=390,TextWrapping=TextWrapping.Wrap,Text=ViewDescription(query)};
    }
    string ViewDescription(Query query)
    {
        string period=query.PeriodLabel();
        var details=new List<string>{L.Tr("Status")+" · "+Query.StateName(query.Status)};
        if(query.Term!=""||query.Exact){
            var op=query.Exact?(query.Exclude?" ≠ ":" = "):query.Exclude?L.T(" does not contain "," не съдържа "):" · ";
            details.Add(ColumnTitle(query.Field)+op+(query.Term==""?L.T("(empty)","(празно)"):query.Term));
        }
        if(period!="")details.Add(query.DateLabel()+" · "+period);
        details.Add(L.Tr("Sort by")+" · "+Header(query.Sort)+(query.Desc?" ↓":" ↑"));
        if(query.Then!="None")details.Add(L.T("Then by","След това по")+" · "+Header(query.Then)+(query.ThenDesc?" ↓":" ↑"));
        return string.Join(Environment.NewLine,details);
    }
    void FieldsDialog()
    {
        var f=new Form(this,"Custom fields");
        var boxes=Rules.Extra.Select((k,i)=>f.Text(k,Plan.Settings.Titles[i])).ToArray();
        f.Hint(L.T("Use Format → Columns to show fields. Edit values in the grid or with F2.","Покажете полетата от Формат → Колони. Променяйте стойностите в таблицата или с F2."));
        f.ShowForm(()=>Configure(Plan.Settings with{Titles=boxes.Select(b=>b.Text.Trim()).ToArray()}));
    }
    internal static Prefs LoadView(string text,Prefs s)
    {
        var loaded=JsonSerializer.Deserialize<Prefs>(text)??throw new InvalidDataException();
        var result=loaded.KeepProject(s) with{NamedTables=s.NamedTables};
        result.Validate();return result;
    }
    internal static string SaveView(Prefs s)=>JsonSerializer.Serialize(s.KeepProject(new()));
    void ViewTemplate(bool save,bool tablesOnly=false)
    {
        FileDialog dialog=save?new SaveFileDialog():new OpenFileDialog();
        dialog.Filter=L.T("OrclGANTT view","Изглед на OrclGANTT")+"|*.ogview";dialog.DefaultExt=".ogview";
        if(tablesOnly)dialog.Title=L.T("Import table from view","Внасяне на таблица от изглед");
        if(dialog.ShowDialog(this)!=true)return;
        if(!dialog.FileName.EndsWith(".ogview",StringComparison.OrdinalIgnoreCase))throw new FormatException(".ogview");
        var s=Plan.Settings;
        if(save)File.WriteAllText(dialog.FileName,SaveView(s));
        else if(tablesOnly){
            var f=ImportTableForm(File.ReadAllText(dialog.FileName),out var import);
            f.ShowForm(import);
        }
        else
        {
            Configure(LoadView(File.ReadAllText(dialog.FileName),s));
        }
    }
    void ScaleDialog(){var f=ScaleForm(out var apply);f.ShowForm(apply);}
    internal Form ScaleForm(out Action apply)
    {
        var f=new Form(this,"Timescale");var s=Plan.Settings;
        var mode=f.Pick("Timescale",s.ScaleMode,["Auto","Daily","Weekly","Monthly","Hourly"]);
        var pix=f.Text("Pixels per day",s.Zoom.ToString());
        var middle=f.Pick("Middle tier",s.MiddleTier,["Auto","Quarter","Month","Week"]);
        var interval=f.Text("Days per column",s.GroupDays.ToString());
        var weekends=f.Check("Weekends",s.Shade);
        f.Hint(L.T("0 = automatic. Ctrl + wheel restores automatic tiers. Shift + wheel scrolls horizontally.","0 = автоматично. Ctrl + колелце връща автоматичните редове. Shift + колелце превърта хоризонтално."));
        string[] days=["Monday","Tuesday","Wednesday","Thursday","Friday","Saturday","Sunday"];
        var first=f.Pick("First day",days[s.FirstDay],days);
        string[] labels=[L.T("Dates","Дати"),L.T("ISO week number","Номер по ISO"),L.T("Number and dates","Номер и дати")];
        string[] keys=["Dates","Number","Both"];
        var week=f.Pick(L.T("Week labels","Надписи за седмици"),labels[Array.IndexOf(keys,s.WeekLabels)],labels);
        week.IsEnabled=first.SelectedIndex==0;
        first.SelectionChanged+=(_,_)=>week.IsEnabled=first.SelectedIndex==0;
        string[] dailyLabels=[L.T("Date only","Само дата"),L.T("Weekday","Ден от седмицата"),L.T("Weekday and date","Ден и дата")];
        string[] dailyKeys=["Date","Day","Both"];
        var day=f.Pick(L.T("Day labels","Надписи за дни"),dailyLabels[Array.IndexOf(dailyKeys,s.DayLabels)],dailyLabels);
        f.Hint(L.T("Weekday and date need at least 36 px per day. Narrower columns show the date.",
            "За ден и дата са нужни поне 36 px на ден. В по-тесни колони се вижда датата."));
        f.Hint(L.T("ISO numbers appear on the weekly middle tier when weeks start on Monday.",
            "Номерата по ISO се виждат в средния ред със седмици, когато те започват в понеделник."));
        f.Hint(L.T("Hourly 360–720, otherwise 2–48 pixels/day. Minimum 22 for daily labels, 9 for weekly and 3 for monthly.","По часове 360–720, иначе 2–48 пиксела/ден. Минимум 22 за дневни, 9 за седмични и 3 за месечни надписи."));
        apply=()=>{
            var key=(string)mode.SelectedValue;
            var next=s with{WeekLabels=keys[week.SelectedIndex],DayLabels=dailyKeys[day.SelectedIndex],ScaleMode=key,MiddleTier=(string)middle.SelectedValue,GroupDays=int.Parse(interval.Text),Shade=weekends.IsChecked==true,Zoom=key=="Hourly"?Math.Clamp(int.Parse(pix.Text),360,720):Math.Max(Math.Min(48,int.Parse(pix.Text)),key switch{"Daily"=>22,"Weekly"=>9,"Monthly"=>3,_=>2}),FirstDay=first.SelectedIndex};
            if(next!=s)Configure(next);
        };
        return f;
    }
}
