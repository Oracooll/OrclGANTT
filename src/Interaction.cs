using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Data;
using System.Windows.Media;
using System.Globalization;
namespace OrclGANTT;
public partial class MainWindow
{
    void Localize()
    {
        UpdateChrome();VersionTag.Text="v"+VersionText;
        if(IsLoaded)AdaptCommands();
        Divider.ToolTip=L.T("Drag to resize panes. Double-click to reset.","Влачете за промяна на ширината. Двоен клик за възстановяване.");
        string[] labels=["File","Task","Project","Format","Data","View","Tracking","Reports","Help"];
        for(int i=0;i<labels.Length;i++)((TabItem)Tools.Items[i]).Header=L.Tr(labels[i]);
        ChartTitle.Text=L.Tr("Gantt Chart");
        SelectionTip();
        Language=System.Windows.Markup.XmlLanguage.GetLanguage(L.Bg?"bg-BG":"en-GB");
    }
    void SelectionTip()
    {
        int count=0;
        DateTime first=DateTime.MaxValue,last=DateTime.MinValue;
        foreach(var item in Table.SelectedItems){
            if(item is not Row row||row.Id==0)continue;
            count++;
            if(row.Start<first)first=row.Start;
            if(row.Finish>last)last=row.Finish;
        }
        Tip.Text=count<2?L.T("Type or F2 to edit   •   Double-click for details   •   Enter ↓","Писане или F2 за промяна   •   Двоен клик за детайли   •   Enter ↓"):
            L.T("Selected rows","Избрани редове")+$"   {count}   •   {first:dd.MM.yyyy} – {last:dd.MM.yyyy}";
    }
    void LanguageSwitch(bool bg)
    {
        L.Set(bg);int i=Index;
        foreach(var panel in new[]{Files,Tasks,Views,Formats,Projects,DataPanel,HelpBar,Tracking,Reports})panel.Children.Clear();
        buttons.Clear();BuildRibbon();columnKey="";Refresh(i);
    }
    void Configure(Prefs settings){int i=Index;Plan.Set(Plan.Jobs,false,settings);Refresh(i);}
    void ResetFormat()=>Configure(new Prefs{Titles=Plan.Settings.Titles,NamedTables=Plan.Settings.NamedTables}.KeepProject(Plan.Settings));
    void Baseline(bool clear){var f=BaselineForm(clear,out var save);f.ShowForm(save);}
    internal Form CopyBaselineForm(out Action apply)
    {
        var f=new Form(this,L.Tr("Copy baseline")+" · "+Plan.Settings.Slot);
        var slots=Enumerable.Range(0,11).Where(i=>i!=Plan.Settings.Slot).ToArray();
        var names=slots.Select(i=>L.Tr("Baseline")+" "+i).ToArray();
        var pick=f.Pick(L.T("Copy to","Копирай в"),names[0],names);
        var count=new TextBlock{Margin=new Thickness(0,8,0,8),TextWrapping=TextWrapping.Wrap};
        f.Add(count);
        var confirm=f.Check(L.T("Confirm overwrite","Потвърди замяната"),false);
        f.Hint(L.T("Copies stored values for the entire project. Rows without a source baseline stay unchanged.",
            "Копира запазените стойности за целия проект. Редовете без данни в изходния план остават непроменени."));
        void Describe(){
            int slot=slots[pick.SelectedIndex];
            var changes=Plan.Jobs.Where(j=>Plan.Stored(j)!=null&&Plan.Stored(j)!=j.Plans[slot]).ToArray();
            int existing=changes.Count(j=>j.Plans[slot]!=null);
            confirm.IsChecked=false;confirm.IsEnabled=existing>0;
            count.Text=L.T("Changed rows: ","Променени редове: ")+changes.Length+L.T("   Overwrites: ","   Замени: ")+existing;
        }
        pick.SelectionChanged+=(_,_)=>Describe();Describe();
        apply=()=>{int i=Index;Plan.CopyBaseline(slots[pick.SelectedIndex],confirm.IsChecked==true);Refresh(i);};
        return f;
    }
    internal Form BaselineForm(bool clear,out Action apply)
    {
        var f=new Form(this,L.Tr(clear?"Clear baseline":"Set baseline")+" · "+Plan.Settings.Slot);
        string[] labels=[L.T("Entire project","Целият проект"),L.T("Visible rows","Видими редове"),L.T("Selected rows","Избрани редове")];
        var scope=f.Pick(L.T("Scope","Обхват"),labels[0],labels);
        var missing=clear?null:f.Check(L.T("Only missing dates","Само липсващи дати"),Plan.Jobs.Any(Plan.HasSnapshot));
        var count=new TextBlock{Margin=new Thickness(0,8,0,8),TextWrapping=TextWrapping.Wrap};
        f.Add(count);
        var confirm=f.Check(clear?L.T("Confirm removal","Потвърди изчистването"):L.T("Confirm overwrite","Потвърди замяната"),false);
        f.Hint(L.T("Only the chosen rows in the active baseline change. Summary rows are independent of their children.",
            "Променят се само избраните редове в активния базов план. Обобщенията са независими от подзадачите."));
        HashSet<int> Targets(){
            IEnumerable<Row> rows=scope.SelectedIndex switch{1=>VisibleJobs(),2=>Selection(),_=>Plan.Rows};
            return rows.Where(r=>clear?Plan.HasSnapshot(r.Job):missing?.IsChecked!=true||!Plan.HasSnapshot(r.Job)).Select(r=>r.Id).ToHashSet();
        }
        void Describe(){
            var ids=Targets();
            int existing=ids.Count(id=>Plan.HasSnapshot(Plan.Jobs[id-1]));
            confirm.IsChecked=false;confirm.IsEnabled=existing>0;
            count.Text=L.Tr("Baseline")+" "+Plan.Settings.Slot+"  ·  "+L.T("Rows in scope: ","Редове в обхвата: ")+ids.Count+
                L.T("   Existing: ","   Запазени: ")+existing;
        }
        scope.SelectionChanged+=(_,_)=>Describe();
        if(missing!=null){missing.Checked+=(_,_)=>Describe();missing.Unchecked+=(_,_)=>Describe();}
        Describe();
        apply=()=>{
            var ids=Targets();
            if(ids.Count==0)throw new FormatException(L.T("No applicable rows.","Няма подходящи редове."));
            if(ids.Any(id=>Plan.HasSnapshot(Plan.Jobs[id-1]))&&confirm.IsChecked!=true)
                throw new FormatException(L.T("Confirm changes to stored dates.","Потвърдете промените на запазените дати."));
            int i=Index;Plan.Baseline(clear,ids);Refresh(i);
        };
        return f;
    }
    void Indent(int delta)
    {
        int i=Index;if(i<0)return;
        Plan.Indent(i,delta);Refresh(i);
    }
    void Fold()
    {
        int i=Index;if(i<0||!Plan.Rows[i].Summary)return;
        Plan.Change(i,Plan.Jobs[i] with{Fold=!Plan.Jobs[i].Fold});Refresh(i);
    }
    bool CanLimitOutline=>query.Status=="All"&&!query.Exact&&query.Term==""&&query.From==null&&query.Through==null;
    internal void ShowLevel(int depth)
    {
        if(depth is <1 or >31)throw new ArgumentOutOfRangeException(nameof(depth));
        if(!CanLimitOutline)return;
        int i=Index;
        while(i>0&&Plan.Jobs[i].Level>=depth)i--;
        var jobs=Plan.Jobs.Select((j,k)=>j with{Fold=Plan.Rows[k].Summary&&j.Level>=depth-1}).ToArray();
        if(jobs.SequenceEqual(Plan.Jobs))return;
        Plan.Set(jobs);Refresh(i);
    }
    void FoldAll(bool fold)=>ShowLevel(fold?1:31);
    internal Form LevelForm(out Action apply)
    {
        var f=new Form(this,L.T("Show outline level","Покажи до ниво"));
        int max=Plan.Jobs.Select(j=>j.Level+1).DefaultIfEmpty(1).Max();
        var options=Enumerable.Range(1,max).Select(n=>{
            int count=Plan.Jobs.Count(j=>j.Level<n);
            return L.T("Level ","Ниво ")+n+"  ·  "+count+(count==1?L.T(" row"," ред"):L.T(" rows"," реда"));
        }).ToArray();
        var level=f.Pick(L.T("Show through","Покажи до"),options[Math.Min(1,max-1)],options);
        f.Hint(L.T("Level 1 shows top-level tasks. The last level expands all tasks. Sorting stays in effect.",
            "Ниво 1 показва задачите от най-горното ниво. Последното разгъва всички задачи. Сортирането се запазва."));
        apply=()=>ShowLevel(level.SelectedIndex+1);
        return f;
    }
    void SetLinks(bool add)
    {
        int i=Index;if(i<0)return;
        if(!add){Plan.Change(i,Plan.Jobs[i].Link(""));Refresh(i);return;}
        var f=LinkEditor(i,out var apply);f.ShowForm(apply);
    }
    string lastSearch="";
    bool searchAll,searchExact,searchCase;
    string searchField="Name";
    internal static int MatchId(Row[] rows,int current,string term,bool reverse,string field="Name",bool exact=false,bool matchCase=false)
    {
        term=term.Trim();
        if(term.Length==0)throw new FormatException(L.T("Enter text to find.","Въведете текст за търсене."));
        var comparison=matchCase?StringComparison.CurrentCulture:StringComparison.CurrentCultureIgnoreCase;
        int pos=Array.FindIndex(rows,r=>r.Id==current);
        if(pos<0&&reverse)pos=0;
        for(int i=0;i<rows.Length;i++){
            pos=(pos+(reverse?-1:1)+rows.Length)%rows.Length;
            if(rows[pos].Id<=0)continue;
            var value=rows[pos].Text(field);
            if(exact?value.Equals(term,comparison):value.Contains(term,comparison))return rows[pos].Id;
        }
        throw new FormatException(L.T("No matching task in this scope.","Няма такава задача в избрания обхват."));
    }
    internal int SearchId(string term,bool all,bool reverse,string field="Name",bool exact=false,bool matchCase=false)=>
        MatchId(all?Plan.Rows:VisibleJobs().ToArray(),Index+1,term,reverse,field,exact,matchCase);
    internal void RevealMatch(int id)
    {
        if(id<=0||id>Plan.Rows.Length)throw new FormatException(L.T("Task not found.","Задачата не е намерена."));
        if(!Table.Items.Contains(Plan.Rows[id-1])){
            int level=Plan.Jobs[id-1].Level;
            Job[]? jobs=null;
            for(int i=id-2;i>=0&&level>0;i--){
                var job=Plan.Jobs[i];
                if(job.Level>=level)continue;
                level=job.Level;
                if(!job.Fold)continue;
                jobs??=(Job[])Plan.Jobs.Clone();
                jobs[i]=job with{Fold=false};
            }
            if(jobs!=null)Plan.Set(jobs);
            query=query.WithoutFilters();
            Refresh(id-1);
        }
        JumpToPosition(PositionById(id.ToString(),Table.Items.Cast<Row>()));
    }
    internal void RepeatSearch(bool reverse)
    {
        if(lastSearch==""){FindTask();return;}
        RevealMatch(SearchId(lastSearch,searchAll,reverse,searchField,searchExact,searchCase));
    }
    internal Form SearchForm(out Action apply,out Func<int> result)
    {
        var f=new Form(this,"Find");var term=f.Text(L.T("Find text","Търсен текст"),lastSearch);
        var field=f.Pick("Field",searchField,["Name","ID",..Fields.All.Where(k=>k!="Name")]);
        var exact=f.Check(L.T("Exact match","Точно съвпадение"),searchExact);
        var casing=f.Check(L.T("Match case","Различавай малки и главни букви"),searchCase);
        var all=f.Check(L.T("Entire project","Целият проект"),searchAll);
        f.Hint(L.T("F3 finds the next match. Shift+F3 goes back. Finding a hidden task clears filters and expands only its parents. Sorting stays in effect.",
            "F3 търси напред, Shift+F3 връща назад. При намиране на скрита задача се изчистват филтрите и се разгъват само родителските групи. Сортирането се запазва."));
        f.Loaded+=(_,_)=>{term.Focus();term.SelectAll();};
        int id=0;
        apply=()=>{
            id=SearchId(term.Text,all.IsChecked==true,false,(string)field.SelectedValue,exact.IsChecked==true,casing.IsChecked==true);
            searchField=(string)field.SelectedValue;searchExact=exact.IsChecked==true;searchCase=casing.IsChecked==true;
            lastSearch=term.Text.Trim();searchAll=all.IsChecked==true;
        };
        result=()=>id;
        return f;
    }
    void FindTask()
    {
        var f=SearchForm(out var apply,out var result);
        f.ShowForm(apply);
        if(f.DialogResult==true)RevealMatch(result());
    }
    string columnKey="";
    sealed class StyleRule(Prefs settings):IValueConverter
    {
        public object Convert(object value,Type type,object parameter,CultureInfo culture)=>value is Row r?settings.StyleKey(r):"";
        public object ConvertBack(object value,Type type,object parameter,CultureInfo culture)=>Binding.DoNothing;
    }
    void SetupColumns()
    {
        var key=System.Text.Json.JsonSerializer.Serialize(new{Plan.Settings.Columns,Plan.Settings.Titles,Plan.Settings.ColumnTitles,Plan.Settings.Alignments,Plan.Settings.SummaryText,Plan.Settings.MilestoneText,Plan.Settings.Emphasis,Plan.Settings.HighlightText});
        if(columnKey==key)return;
        columnKey=key;
        Table.FrozenColumnCount=0;
        Table.Columns.Clear();
        Table.Columns.Insert(0,new DataGridTextColumn{Header="#",Width=42,Binding=new Binding("NumberLabel")});
        foreach(var field in Fields.Parse(Plan.Settings.Columns))
        {
            var c=new DataGridTextColumn{Header=ColumnTitle(field.Key),SortMemberPath=field.Key,Binding=new Binding("["+field.Key+"]"){Mode=BindingMode.OneWay},Width=field.Width,MinWidth=36,MaxWidth=600};
            var style=new Style(typeof(TextBlock),Table.TryFindResource(typeof(TextBlock)) as Style);
            if(field.Key=="Task indicators"){
                style.Setters.Add(new Setter(FrameworkElement.ToolTipProperty,new Binding(nameof(Row.MarkDetails))));
                style.Setters.Add(new Setter(ToolTipService.ShowDurationProperty,20000));
            }
            style.Setters.Add(new Setter(TextBlock.TextAlignmentProperty,Enum.Parse<TextAlignment>(Plan.Settings.Alignment(field.Key))));
            var rule=new Binding{Converter=new StyleRule(Plan.Settings)};
            foreach(var (kind,format) in new[]{("Summary",Plan.Settings.SummaryText),("Milestone",Plan.Settings.MilestoneText),("Highlight",Plan.Settings.HighlightText)}){
                var trigger=new DataTrigger{Binding=rule,Value=kind};
                trigger.Setters.Add(new Setter(TextBlock.ForegroundProperty,Palette.Readable(format.Colour)));
                if(format.Bold)trigger.Setters.Add(new Setter(TextBlock.FontWeightProperty,FontWeights.SemiBold));
                style.Triggers.Add(trigger);
            }
            c.ElementStyle=style;
            Table.Columns.Add(c);
        }
        Pin();
    }
    string? freezeThrough;
    internal void FreezeThrough(string? key)
    {
        freezeThrough=key;
        Pin();
    }
    internal int FrozenCount(double available)
    {
        if(Table.Columns.Count<2)return 0;
        int count=1;
        double used=Table.Columns[0].Width.Value;
        var target=freezeThrough??(Table.Columns[1].SortMemberPath=="Name"?"Name":"");
        if(target==""||!Table.Columns.Skip(1).Any(c=>c.SortMemberPath==target))return count;
        foreach(var col in Table.Columns.Skip(1)){
            used+=col.Width.Value;
            if(used+148>=available)break;
            count++;
            if(col.SortMemberPath==target)break;
        }
        return count;
    }
    void Pin()
    {
        if(Table.Columns.Count<2)return;
        Table.FrozenColumnCount=FrozenCount(Table.ActualWidth);
    }
    internal void Commit(int i,string field,string text)
    {
        if(!Writable(Plan.Rows[i],field))return;
        Plan.Change(i,CellValue(Plan.Jobs[i],Plan.Rows[i],field,text));Refresh(i);
    }
    Job CellValue(Job j,Row r,string field,string text)
    {
        var cal=Schedule.Week(j,Plan.Settings);
        DateTime Date()=>DateTime.Parse(text,CultureInfo.GetCultureInfo("en-GB")).Date;
        int Duration(){var finish=Date();if(finish<r.Start||!cal.Working(finish))throw new FormatException(L.T("Choose a working day on or after start.","Изберете работен ден на или след началото."));return cal.Count(r.Start,finish)-j.Pauses.Sum(p=>p.Gap);}
        j=field switch{
            "Text 1"=>j with{Text1=text},"Text 2"=>j with{Text2=text},"Text 3"=>j with{Text3=text},"Number"=>j with{Number=Rules.Numeric(text)},
            "Name"=>j with{Name=text.Trim()},"Days"=>j with{Days=int.Parse(text)},"Progress"=>j with{Progress=int.Parse(text.TrimEnd('%'))},
            "Hours"=>Shifts.Assign(j,Rules.Numeric(text),j.ShiftStart,j.ShiftMinutes/60m,j.Elapsed),
            "Fixed cost"=>j with{Cost=Rules.Numeric(text)},"Actual cost"=>j with{Spent=string.IsNullOrWhiteSpace(text)?null:Rules.Numeric(text)},
            "Deadline"=>j with{Deadline=string.IsNullOrWhiteSpace(text)?null:Date()},"Start"=>j with{Earliest=Date()},"Finish"=>j with{Days=Duration()},"Links"=>j.Link(text),"Notes"=>j with{Notes=text},_=>j};
        return j;
    }
    internal void LinkRows(int from,int to)=>Run(()=>{
        if(from==to||to<0||to>=Plan.Rows.Length||Plan.Rows[to].Summary)return;
        var job=Plan.Jobs[to];if(job.After.Contains(from+1))return;
        Plan.Change(to,job.Link([..job.Edges,new Edge(from+1)]));Refresh(to);
    });
    internal void Drag(Row row,int days,bool resize)=>Run(()=>{
        int i=row.Id-1;var job=Plan.Jobs[i];var cal=Schedule.Week(job,Plan.Settings);
        if(resize)
        {
            var target=row.Finish.AddDays(days);
            if(days>0)target=cal.Work(target);
            int count=Math.Max(1,cal.Count(row.Start,target)-job.Pauses.Sum(p=>p.Gap));
            Plan.Change(i,job with{Days=count});
        }
        else
        {
            DateTime date=row.Start.AddDays(days);
            if(days<0)while(!cal.Working(date))date=date.AddDays(-1);
            Plan.Change(i,job with{Earliest=cal.Work(date)});
        }
        Refresh(i);
    });
}
