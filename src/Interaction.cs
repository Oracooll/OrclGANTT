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
        VersionTag.Text=VersionText;
        string[] labels=["File","Task","Project","Format","Data","Help","View","Tracking","Reports"];
        for(int i=0;i<labels.Length;i++)((TabItem)Tools.Items[i]).Header=L.Tr(labels[i]);
        ChartTitle.Text=L.Tr("Gantt Chart");
        Tip.Text=L.T("Double-click a cell to edit   •   F2 details   •   Ctrl+S save","Двоен клик за промяна   •   F2 детайли   •   Ctrl+S запис");
        ((TextBlock)Empty.Children[0]).Text=L.Tr("Start your schedule");
        ((TextBlock)Empty.Children[1]).Text=L.Tr("Add your first task or open an existing project.");
        var line=(StackPanel)Empty.Children[2];
        string[] names=["＋ Add task","Open project","Try sample"];
        for(int i=0;i<3;i++)((Button)line.Children[i]).Content=L.Tr(names[i]);
        Language=System.Windows.Markup.XmlLanguage.GetLanguage(L.Bg?"bg-BG":"en-GB");
    }
    void LanguageSwitch(bool bg)
    {
        L.Set(bg);int i=Index;
        foreach(var panel in new[]{Files,Tasks,Views,Formats,Projects,DataPanel,HelpBar,Tracking,Reports})panel.Children.Clear();
        buttons.Clear();BuildRibbon();columnKey="";Refresh(i);
    }
    void Configure(Prefs settings){int i=Index;Plan.Set(Plan.Jobs,false,settings);Refresh(i);}
    void ResetFormat()=>Configure(new Prefs{Titles=Plan.Settings.Titles}.KeepProject(Plan.Settings));
    void Baseline(bool clear)
    {
        if(Plan.Jobs.Any(j=>j.BaseStart!=null)&&MessageBox.Show(this,L.T("Replace or remove the current baseline?","Да се замени или изтрие базовият план?"),L.Tr("Baseline")+" "+Plan.Settings.Slot,MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
        int i=Index;Plan.Baseline(clear);Refresh(i);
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
    void FoldAll(bool fold)
    {
        int i=Index;Plan.Set(Plan.Jobs.Select((j,k)=>j with{Fold=fold&&Plan.Rows[k].Summary}).ToArray());Refresh(i);
    }
    void SetLinks(bool add)
    {
        int i=Index;if(i<0)return;
        if(!add){Plan.Change(i,Plan.Jobs[i].Link(""));Refresh(i);return;}
        var f=new Form(this,"Link");var links=f.Text("Links",Plan.Rows[i].Links);
        f.Hint(L.T("Predecessors, e.g. 1, 3FS+2, 4SS, 6FF-1, 7SF.","Предшественици, напр. 1, 3FS+2, 4SS, 6FF-1, 7SF."));
        f.ShowForm(()=>Commit(i,"Links",links.Text));
    }
    void FindTask()
    {
        ClearView();
        var f=new Form(this,"Find");var term=f.Text("Name","");f.Loaded+=(_,_)=>term.Focus();
        f.ShowForm(()=>{
            var row=Plan.Rows.Skip(Index+1).Concat(Plan.Rows.Take(Index+1)).FirstOrDefault(r=>r.Job.Name.Contains(term.Text,StringComparison.CurrentCultureIgnoreCase));
            if(row==null)throw new FormatException(L.T("No matching task.","Няма такава задача."));
            if(!Table.Items.Contains(row))FoldAll(false);
            Refresh(row.Id-1);GoToTask();
        });
    }
    string columnKey="";
    void SetupColumns()
    {
        var key=Plan.Settings.Columns+string.Join("|",Plan.Settings.Titles);
        if(columnKey==key)return;
        columnKey=key;
        Table.FrozenColumnCount=0;
        while(Table.Columns.Count>1)Table.Columns.RemoveAt(0);
        Table.Columns.Insert(0,new DataGridTextColumn{Header="#",Width=42,Binding=new Binding("Id")});
        foreach(var field in Fields.Parse(Plan.Settings.Columns))
        {
            var c=new DataGridTextColumn{Header=Header(field.Key),SortMemberPath=field.Key,Binding=new Binding("["+field.Key+"]"){Mode=BindingMode.OneWay},Width=field.Width,MinWidth=36,MaxWidth=600};
            Table.Columns.Insert(Table.Columns.Count-1,c);
        }
        Pin();
    }
    void Pin()
    {
        if(Table.Columns.Count<2)return;
        int n=0;double sum=0;
        foreach(var col in Table.Columns)
        {
            if(col==Timeline||sum+col.Width.Value>Math.Max(260,ActualWidth-295))break;
            sum+=col.Width.Value;n++;
        }
        Table.FrozenColumnCount=n;
    }
    internal void Commit(int i,string field,string text)
    {
        var j=Plan.Jobs[i];var r=Plan.Rows[i];
        if(r.Summary&&field!="Name"&&field!="Notes"&&!Rules.Extra.Contains(field))return;
        var cal=Schedule.Week(j,Plan.Settings);
        DateTime Date()=>DateTime.Parse(text,CultureInfo.GetCultureInfo("en-GB")).Date;
        int Duration(){var finish=Date();if(finish<r.Start||!cal.Working(finish))throw new FormatException(L.T("Choose a working day on or after start.","Изберете работен ден на или след началото."));return cal.Count(r.Start,finish)-j.Pauses.Sum(p=>p.Gap);}
        j=field switch{
            "Text 1"=>j with{Text1=text},"Text 2"=>j with{Text2=text},"Text 3"=>j with{Text3=text},"Number"=>j with{Number=Rules.Numeric(text)},
            "Name"=>j with{Name=text.Trim()},"Days"=>j with{Days=int.Parse(text)},"Progress"=>j with{Progress=int.Parse(text.TrimEnd('%'))},
            "Start"=>j with{Earliest=Date()},"Finish"=>j with{Days=Duration()},"Links"=>j.Link(text),"Notes"=>j with{Notes=text},_=>j};
        Plan.Change(i,j);Refresh(i);
    }
    void DoubleClick(object sender,MouseButtonEventArgs e)
    {
        var cell=Ancestor<DataGridCell>(e.OriginalSource as DependencyObject);
        if(cell?.DataContext is not Row row)return;
        int i=row.Id-1;string key=cell.Column.SortMemberPath;
        if(row.Summary&&cell.Column==Table.Columns[0]){Fold();return;}
        if(!Rules.Extra.Contains(key)&&(key is not ("Name" or "Days" or "Start" or "Finish" or "Progress" or "Links" or "Notes")||row.Summary&&key!="Name"&&key!="Notes"))
        {Run(()=>EditJob(-1));return;}
        var box=new TextBox{Text=key=="Start"?row.Start.ToString("dd.MM.yyyy"):key=="Finish"?row.Finish.ToString("dd.MM.yyyy"):row.Text(key),
            Width=Math.Max(cell.ActualWidth,100),Height=cell.ActualHeight,Padding=new Thickness(4),VerticalContentAlignment=VerticalAlignment.Center};
        string initial=box.Text;
        var popup=new Popup{PlacementTarget=cell,Placement=PlacementMode.Relative,Child=box,StaysOpen=false};
        bool cancel=false;
        box.PreviewKeyDown+=(_,a)=>{if(a.Key is Key.Escape or Key.Enter or Key.Tab){cancel=a.Key==Key.Escape;popup.IsOpen=false;a.Handled=true;}};
        popup.Closed+=(_,_)=>{if(!cancel&&i<Plan.Rows.Length&&ReferenceEquals(row,Plan.Rows[i])&&box.Text!=initial)
            Run(()=>Commit(i,key,box.Text));};
        popup.Opened+=(_,_)=>{box.Focus();box.SelectAll();};popup.IsOpen=true;e.Handled=true;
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
