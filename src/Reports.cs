using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Polyline=System.Windows.Shapes.Polyline;
using Polygon=System.Windows.Shapes.Polygon;
using System.Globalization;
namespace OrclGANTT;
public partial class MainWindow
{
    static Brush Paper=>(Brush)Application.Current.FindResource("Surface");
    static Brush Navy=>(Brush)Application.Current.FindResource("Ink");
    static readonly Brush BannerBrush=new SolidColorBrush(Color.FromRgb(22,51,78));
    static Brush Sea=>Palette.Dark?Brushes.Turquoise:Palette.BrushOf("#057768");
    static Brush Ice=>(Brush)Application.Current.FindResource("Head");
    static TextBlock LabelOf(string text,int size=14,bool bold=false,Brush? color=null)=>new()
    {
        Text=text,FontSize=size,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,
        Foreground=color??Navy,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(7,4,7,4)
    };
    Window Report(string title,UIElement body,UIElement? toolbar=null)
    {
        var w=new Window{Owner=this,Title="OrclGANTT   /   "+L.Tr(title),Width=Math.Min(1100,SystemParameters.WorkArea.Width*.93),Height=Math.Min(740,SystemParameters.WorkArea.Height*.88),WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Paper};
        var dock=new DockPanel();w.Content=dock;
        var banner=new DockPanel{Background=BannerBrush,LastChildFill=true};
        banner.Children.Add(LabelOf(L.Tr(title),20,true,Brushes.White));
        banner.Children.Add(new TextBlock{Text=L.Tr("As of")+"  "+(Plan.Settings.StatusDate??Plan.Settings.CurrentDate??DateTime.Today).ToString("dd.MM.yyyy"),TextAlignment=TextAlignment.Right,Margin=new Thickness(12),Foreground=Brushes.White});
        DockPanel.SetDock(banner,Dock.Top);dock.Children.Add(banner);
        if(toolbar!=null){DockPanel.SetDock(toolbar,Dock.Top);dock.Children.Add(toolbar);}
        dock.Children.Add(new ScrollViewer{Content=body,Padding=new Thickness(12),HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        return w;
    }
    void Jump(Row r,DependencyObject from)
    {
        Window.GetWindow(from)?.Close();
        Run(()=>RevealMatch(r.Id));
    }
    Border TaskCard(Row r,bool compact=false)
    {
        var box=new StackPanel();
        box.Children.Add(LabelOf(r.Id+"   "+r.Job.Name,13,true));
        if(!compact)box.Children.Add(LabelOf($"{r.Start:dd.MM.yy} – {r.Finish:dd.MM.yy}   ·   {r.Percent}",12));
        var b=new Border{Child=box,BorderThickness=new Thickness(4,0,0,0),BorderBrush=r.Missed?(Palette.Dark?Brushes.LightSalmon:Brushes.Firebrick):r.Critical?Brushes.IndianRed:Sea,Background=Ice,Cursor=System.Windows.Input.Cursors.Hand,
            ToolTip=r.Job.Name+"  ·  "+L.Tr("Links")+"  "+r.Links,ClipToBounds=true};
        b.MouseLeftButtonUp+=(_,_)=>Jump(r,b);return b;
    }
    void Network()
    {
        var rows=Plan.Rows.Where(r=>!r.Summary).ToArray();
        var board=new Canvas{VerticalAlignment=VerticalAlignment.Top,HorizontalAlignment=HorizontalAlignment.Left};var positions=new Dictionary<int,Point>();
        foreach(var group in rows.GroupBy(r=>r.Depth))
        {
            int k=0;
            foreach(var r in group)positions[r.Id]=new Point(12+group.Key*262,14+104*k++);
        }
        board.Width=positions.Values.Select(p=>p.X).DefaultIfEmpty().Max()+225;
        board.Height=positions.Values.Select(p=>p.Y).DefaultIfEmpty().Max()+100;
        foreach(var r in rows)foreach(var e in r.Job.Edges)
        {
            var a=positions[e.Id];var b=positions[r.Id];double x=a.X+205,y=a.Y+38,end=b.X-18,ty=b.Y+38;
            var pen=r.Critical&&Plan.Rows[e.Id-1].Critical?Brushes.IndianRed:Brushes.SlateGray;
            board.Children.Add(new Polyline{Points=new PointCollection{new(x,y),new(x+20,y),new(x+20,y+48),new(end,y+48),new(end,ty),new(b.X,ty)},Stroke=pen,StrokeThickness=1.5,ToolTip=e.ToString()});
            board.Children.Add(new Polygon{Points=new PointCollection{new(b.X,ty),new(b.X-7,ty-4),new(b.X-7,ty+4)},Fill=pen});
        }
        foreach(var r in rows)
        {
            var b=TaskCard(r);b.Width=205;b.Height=76;
            Canvas.SetLeft(b,positions[r.Id].X);Canvas.SetTop(b,positions[r.Id].Y);board.Children.Add(b);
        }
        var scale=new Slider{Minimum=.25,Maximum=1.5,Value=Math.Clamp(Math.Min(1020d,SystemParameters.WorkArea.Width*.85)/board.Width,.25,1),Width=210,Margin=new Thickness(10),HorizontalAlignment=HorizontalAlignment.Left};
        board.LayoutTransform=new ScaleTransform(scale.Value,scale.Value);
        scale.ValueChanged+=(_,_)=>board.LayoutTransform=new ScaleTransform(scale.Value,scale.Value);
        Report("Network",board,scale).ShowDialog();
    }
    void MonthView()
    {
        var monthWeek=new WorkWeek(Plan.Settings);
        var ci=CultureInfo.GetCultureInfo(L.Bg?"bg-BG":"en-GB");
        var d=Plan.Settings.StatusDate??(Plan.Rows.Length>0?Plan.Rows.Min(r=>r.Start):DateTime.Today);
        DateTime month=new(d.Year,d.Month,1);
        var tools=new StackPanel{Orientation=Orientation.Horizontal};var caption=LabelOf("",18,true);
        var grid=new UniformGrid{Columns=7,Width=1008};var layout=new StackPanel();var weekdays=new UniformGrid{Columns=7,Width=1008};layout.Children.Add(weekdays);layout.Children.Add(grid);
        void Draw()
        {
            caption.Text=month.ToString("MMMM yyyy",ci);grid.Children.Clear();weekdays.Children.Clear();
            int first=Plan.Settings.FirstDay;
            var from=month.AddDays(-((int)month.DayOfWeek+6-first)%7);
            for(int i=0;i<7;i++)weekdays.Children.Add(LabelOf(from.AddDays(i).ToString("ddd",ci),14,true));
            int count=7*(int)Math.Ceiling(((month-from).Days+DateTime.DaysInMonth(month.Year,month.Month))/7d);
            for(int i=0;i<count;i++)
            {
                var day=from.AddDays(i);var box=new StackPanel();
                var special=monthWeek.Public(day);
                var header=LabelOf(day.Day.ToString()+(special==null?"":" •"),13,true,day.Month==month.Month?Navy:Brushes.Gray);
                box.Children.Add(header);
                var list=new StackPanel();
                foreach(var r in Plan.Rows.Where(r=>!r.Summary&&r.Start<=day&&r.Finish>=day&&!r.Breaks.Any(b=>b.From<=day&&day<=b.To)))
                {
                    if(!Schedule.Week(r.Job,Plan.Settings).Working(day))continue;
                    var item=TaskCard(r,true);item.Margin=new Thickness(1);list.Children.Add(item);
                }
                box.Children.Add(new ScrollViewer{Height=count>35?64:82,Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
                grid.Children.Add(new Border{Child=box,BorderThickness=new Thickness(.5),BorderBrush=Brushes.LightSteelBlue,ToolTip=special?.Label,Background=special!=null||Strip.Weekend(day)?Ice:day==(Plan.Settings.CurrentDate??DateTime.Today)?(Palette.Dark?Brushes.DarkSlateGray:Brushes.LightCyan):day.Month==month.Month?Paper:Ice});
            }
        }
        foreach(var n in new[]{-1,0,1})
        {
            var b=new Button{Content=n==0?L.Tr("Today"):n<0?"◀":"▶"};
            b.Click+=(_,_)=>{month=n==0?new DateTime(DateTime.Today.Year,DateTime.Today.Month,1):month.AddMonths(n);Draw();};
            tools.Children.Add(b);
        }
        tools.Children.Add(caption);Draw();Report("Calendar view",layout,tools).ShowDialog();
    }
    void Stats()=>SummaryReport("Statistics","Status");
    void Compare()=>SummaryReport("Compare","Variance");
    internal Form ComparePlansForm(out Action apply)
    {
        var f=new Form(this,"Compare baselines"){Width=Math.Min(700,SystemParameters.WorkArea.Width*.94)};
        var rows=VisibleJobs().ToArray();
        var names=Enumerable.Range(0,11).Select(i=>L.Tr("Baseline")+" "+i).ToArray();
        int active=Plan.Settings.Slot;
        var a=f.Pick(L.T("Reference","Референтен план"),names[active],names);
        var b=f.Pick(L.T("Compare with","Сравни с"),names[active==0?1:0],names);
        f.Hint(L.T("Visible tasks · Changes in calendar days. Select a row and apply to go to the task.",
            "Видими задачи · Разлики в календарни дни. Изберете ред и натиснете Приложи за преход към задачата."));
        var list=new ListBox{Height=290};f.Add(list);
        Snapshot? Get(Job j,int i)=>i==active?Plan.Stored(j):j.Plans[i];
        string Dates(Snapshot? s)=>s==null?L.T("Missing","Липсва"):$"{s.Start:dd.MM.yyyy} – {s.Finish:dd.MM.yyyy}";
        void Fill(){
            list.Items.Clear();
            if(a.SelectedIndex==b.SelectedIndex){list.Items.Add(L.T("Choose different baselines.","Изберете различни планове."));return;}
            foreach(var r in rows){
                var x=Get(r.Job,a.SelectedIndex);var y=Get(r.Job,b.SelectedIndex);
                string delta=x==null||y==null?"":$"    {L.Tr("Start")} {(y.Start.Date-x.Start.Date).Days:+0;-0;0}    {L.Tr("Finish")} {(y.Finish.Date-x.Finish.Date).Days:+0;-0;0}";
                list.Items.Add($"{r.Id}   {r.Job.Name}\n{Dates(x)}   →   {Dates(y)}{delta}");
            }
        }
        a.SelectionChanged+=(_,_)=>Fill();b.SelectionChanged+=(_,_)=>Fill();Fill();
        apply=()=>{if(a.SelectedIndex!=b.SelectedIndex&&list.SelectedIndex>=0)RevealMatch(rows[list.SelectedIndex].Id);};
        return f;
    }
    void Grouped()
    {
        var f=new Form(this,"Group by");var field=f.Pick("Field","Status",["Status","Progress","Start","Finish","Constraint","Deadline",..Rules.Extra]);
        string? key=null;f.ShowForm(()=>key=(string)field.SelectedValue);if(key!=null)SummaryReport("Group by",key);
    }
    void SummaryReport(string title,string field)
    {
        var rows=Plan.Rows.Where(r=>!r.Summary).ToArray();
        var panel=new StackPanel{Width=990};
        var cards=new UniformGrid{Columns=4,Margin=new Thickness(0,0,0,14)};
        void Tile(string key,string value)
        {
            var box=new StackPanel();box.Children.Add(LabelOf(key,13));box.Children.Add(LabelOf(value,21,true,Sea));
            cards.Children.Add(new Border{Child=box,Background=Ice,Margin=new Thickness(4),Padding=new Thickness(6)});
        }
        Tile(L.Tr("Complete"),rows.Count(r=>r.Job.Progress==100)+" / "+rows.Length);
        Tile(L.Tr("Critical"),rows.Count(r=>r.Critical).ToString());
        Tile(L.Tr("Missed deadline"),rows.Count(r=>r.Missed).ToString());Tile(L.Tr("Fixed cost"),rows.Sum(r=>r.Job.Cost).ToString("N2"));
        panel.Children.Add(cards);
        if(rows.Length>0)panel.Children.Add(LabelOf($"{rows.Min(r=>r.Start):dd.MM.yyyy} – {rows.Max(r=>r.Finish):dd.MM.yyyy}   •   "+L.Tr("Baseline")+" "+Plan.Settings.Slot,17,true));
        string[] fields=title=="Compare"?["Baseline start","Start","Baseline finish","Finish","Variance","Cost variance"]:["Start","Finish","Progress","Expected","Deadline","Fixed cost"];
        StackPanel Line(Row? row)
        {
            var line=new StackPanel{Orientation=Orientation.Horizontal,Background=row==null?BannerBrush:Paper};
            foreach(string k in new[]{"Name"}.Concat(fields))
            {
                var label=LabelOf(row==null?Header(k):k=="Name"?row.Id+"   "+row.Job.Name:row.Text(k),13,row==null||k=="Name",row==null?Brushes.White:row.Missed&&k=="Deadline"?(Palette.Dark?Brushes.LightSalmon:Brushes.Firebrick):Navy);
                label.Width=k=="Name"?242:106;line.Children.Add(label);
            }
            if(row!=null){line.Cursor=System.Windows.Input.Cursors.Hand;line.MouseLeftButtonUp+=(_,_)=>Jump(row,line);}
            return line;
        }
        if(title=="Compare"&&!rows.Any(r=>r.Job.BaseStart!=null))panel.Children.Add(LabelOf(L.T("Set a baseline under Tracking to compare dates.","Запишете базов план в Отчитане за сравнение на датите."),14,true,(Palette.Dark?Brushes.LightSalmon:Brushes.Firebrick)));
        panel.Children.Add(Line(null));
        foreach(var g in rows.GroupBy(r=>r.Text(field)))
        {
            string key=string.IsNullOrEmpty(g.Key)?"—":g.Key;
            panel.Children.Add(LabelOf(Header(field)+"   "+key+"  ·  "+g.Count()+"  /  "+g.Sum(x=>x.Job.Cost).ToString("N2"),14,true,Sea));
            foreach(var r in g)panel.Children.Add(Line(r));
        }
        Report(title,panel).ShowDialog();
    }
}
