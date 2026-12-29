using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Globalization;
namespace OrclGANTT;
public partial class Strip:FrameworkElement
{
    public static DateTime Origin;
    static readonly HashSet<int> criticalEnds=new();
    static readonly Dictionary<(int From,int To),(Row Source,Row Target,Edge Edge)> linkInfo=new();
    internal static bool Highlight(int from,int to)=>criticalEnds.Contains(from)&&criticalEnds.Contains(to);
    internal static Pen LinkPen(Prefs s,bool head=false,bool highlight=false)
    {
        double width=s.LinkWeight switch{0=>1,2=>2,3=>3,_=>1.35};
        return new Pen(ColorOf(highlight?s.CriticalColor:s.Arrow),width){DashStyle=head?DashStyles.Solid:s.LinkPattern switch{
            "Dashed"=>DashStyles.Dash,"Dotted"=>DashStyles.Dot,_=>DashStyles.Solid}};
    }
    internal static Brush CentreText(string mode,Brush background)
    {
        if(mode=="Black")return Brushes.Black;
        if(mode=="White"||background is not SolidColorBrush solid)return Brushes.White;
        var c=solid.Color;
        return .2126*c.ScR+.7152*c.ScG+.0722*c.ScB>.179?Brushes.Black:Brushes.White;
    }
    internal static Rect ProgressBounds(string style,double left,double mid,double filled,double height)
    {
        double line=Math.Clamp(height/4,2,5);
        return style switch{
            "Hidden"=>Rect.Empty,
            "Middle"=>new Rect(left,mid-line/2,filled,line),
            "Bottom"=>new Rect(left,mid+height/2-line-1,filled,line),
            _=>new Rect(left,mid-height/2,filled,height)};
    }
    internal static void DrawSummary(DrawingContext dc,Brush fill,string shape,double left,double mid,double width)
    {
        if(shape=="Rounded")dc.DrawRoundedRectangle(fill,null,new Rect(left,mid-4,width,8),4,4);
        else if(shape=="Line")dc.DrawRectangle(fill,null,new Rect(left,mid-1,width,2));
        else{
            dc.DrawRectangle(fill,null,new Rect(left,mid-3,width,6));
            foreach(double x in new[]{left,left+width-3})dc.DrawRectangle(fill,null,new Rect(x,mid,3,9));
        }
    }
    internal static void DrawMilestone(DrawingContext dc,Brush fill,string symbol,double x,double y)
    {
        if(symbol=="Circle")dc.DrawEllipse(fill,null,new Point(x,y),6,6);
        else if(symbol=="Square")dc.DrawRectangle(fill,null,new Rect(x-6,y-6,12,12));
        else{
            dc.PushTransform(new RotateTransform(45,x,y));
            dc.DrawRectangle(fill,null,new Rect(x-5,y-5,10,10));dc.Pop();
        }
    }
    public static int Zoom=>Settings.Zoom;
    static Prefs Settings=new();
    static WorkWeek week=new(Settings);
    static readonly Dictionary<string,Brush> brushes=new();
    static readonly Dictionary<int,List<(Point A,Point B,bool Head,int From,int To)>> routes=new();
    static readonly List<(int Start,int Finish,double X,int From,int To)> spans=[];
    static readonly Dictionary<int,int> indices=new();
    static Brush ColorOf(string value)
    {
        if(brushes.TryGetValue(value,out var b))return b;
        b=(Brush)new BrushConverter().ConvertFromString(value)!;b.Freeze();return brushes[value]=b;
    }
    public static readonly DependencyProperty ItemProperty=DependencyProperty.Register(nameof(Item),typeof(Row),typeof(Strip),new FrameworkPropertyMetadata(null,FrameworkPropertyMetadataOptions.AffectsRender));
    public Row? Item {get=>(Row?)GetValue(ItemProperty);set=>SetValue(ItemProperty,value);}
    static double X(DateTime d)=>(d-Origin).TotalDays*Zoom;
    static DateTime? DisplayStart(Row r)=>r.ClockStart??(Settings.ScaleMode=="Hourly"&&!r.Summary?r.Start.AddMinutes(r.Job.ShiftStart):null);
    static DateTime? DisplayEnd(Row r)=>r.ClockFinish??(Settings.ScaleMode=="Hourly"&&!r.Summary?r.Finish.AddMinutes(r.Job.ShiftStart+(r.Job.TailMinutes==0?r.Job.ShiftMinutes:r.Job.TailMinutes)):null);
    static double Begin(Row r)=>DisplayStart(r) is DateTime start?X(start)+(r.Job.Days==0?-7:0):X(r.Start)+(r.Job.Days==0?Zoom*.5-7:1);
    static double End(Row r)=>r.Job.Days==0?Begin(r)+14:DisplayEnd(r) is DateTime finish?Math.Max(Begin(r)+3,X(finish)):X(r.Finish)+Zoom-1;
    public static double Size {get;private set;}=38;
    internal static string RightText(Row r,BarLabels labels,bool outside)
    {
        string suffix=r.Text(labels.Right),middle=r.Text(labels.Center);
        if(outside&&middle!=""&&middle!=suffix&&(!r.Summary&&r.Job.Days>0||r.Job.Labels?.Center is not (null or "Default")))
            suffix=suffix==""?middle:middle+"  ·  "+suffix;
        return suffix;
    }
    internal static (double Left,double Right) LabelMargins(Row[] rows,Prefs settings,DateTime first,int days,int zoom,double dpi)
    {
        double left=24,right=24;
        var face=new Typeface("Segoe UI Semibold");
        var cache=new Dictionary<string,double>();
        double Measure(string text){
            if(string.IsNullOrWhiteSpace(text))return 0;
            if(cache.TryGetValue(text,out double width))return width;
            var ft=new FormattedText(text.Replace('\n',' ').Replace('\r',' '),CultureInfo.CurrentCulture,FlowDirection.LeftToRight,face,11,Brushes.Black,dpi);
            return cache[text]=Math.Min(230,ft.WidthIncludingTrailingWhitespace+2)+22;
        }
        foreach(var row in rows){
            double before=(row.Start-first).Days*zoom,after=(days-1-(row.Finish-first).Days)*zoom;
            if(before>=252&&after>=252)continue;
            var labels=row.Job.LabelsFor(settings);
            if(before<252)left=Math.Max(left,Measure(row.Text(labels.Left))-before);
            if(after<252){
                var middle=row.Text(labels.Center);
                bool outside=row.Summary||row.Job.Days==0||row.ClockStart!=null||row.Breaks.Length>0||zoom>=360||
                    ((row.Finish-row.Start).Days+1)*zoom-2<Math.Max(34,middle.Length*6+5);
                right=Math.Max(right,Measure(RightText(row,labels,outside))-after);
            }
        }
        return (Math.Ceiling(left),Math.Ceiling(right));
    }
    internal static double RowHeight(Prefs s,Row[] rows)
    {
        bool above=s.Above!="None"||rows.Any(r=>r.Job.LabelsFor(s).Above!="None");
        bool below=s.Below!="None"||rows.Any(r=>r.Job.LabelsFor(s).Below!="None");
        return Math.Max(s.RowSize,s.Height+14+(above?24:0)+(below?24:0));
    }
    public static void Layout(Prefs s,Row[] rows)
    {
        Settings=s;week=new(s);routes.Clear();spans.Clear();indices.Clear();brushes.Clear();
        Size=RowHeight(s,rows);
        criticalEnds.Clear();
        linkInfo.Clear();
        if(!s.Links)return;
        if(s.Critical&&s.HighlightLinks)foreach(var row in rows)if(row.Critical)criticalEnds.Add(row.Id);
        var index=rows.Select((r,i)=>(r.Id,i)).ToDictionary(t=>t.Id,t=>t.i);
        foreach(var pair in index)indices[pair.Key]=pair.Value;
        for(int i=0;i<rows.Length;i++)foreach(var edge in rows[i].Job.Edges)
        {
            if(!index.TryGetValue(edge.Id,out int p))continue;
            if(s.ArrowType!="All"&&edge.Type!=s.ArrowType)continue;
            if(s.OnlyCriticalEnds&&(!rows[p].Critical||!rows[i].Critical))continue;
            linkInfo[(edge.Id,rows[i].Id)]=(rows[p],rows[i],edge);
            int a=edge.Type[0]=='F'?1:-1,b=edge.Type[1]=='F'?1:-1;
            double x=a==1?End(rows[p]):Begin(rows[p]),y=b==1?End(rows[i]):Begin(rows[i]);
            int dir=i>p?1:-1;
            double lane=a==b?(a==1?Math.Max(x,y)+10:Math.Min(x,y)-10):x+9*a;
            bool detour=a!=b&&(y-x)*a<20;
            // Each row paints its part so virtualized rows and frozen columns stay aligned.
            void Segment(int k,double x1,double y1,double x2,double y2,bool head=false)
            {
                if(!routes.TryGetValue(rows[k].Id,out var lines))routes[rows[k].Id]=lines=[];
                lines.Add((new(x1,y1),new(x2,y2),head,edge.Id,rows[i].Id));
            }
            Segment(p,x,0,lane,0);
            Segment(p,lane,0,lane,dir*Size/2);
            if(detour){Segment(p,lane,dir*(Size/2-2),y+9*b,dir*(Size/2-2));Segment(p,y+9*b,dir*(Size/2-2),y+9*b,dir*Size/2);lane=y+9*b;}
            if(Math.Abs(i-p)>1)spans.Add((Math.Min(i,p),Math.Max(i,p),lane,edge.Id,rows[i].Id));
            Segment(i,lane,-dir*Size/2,lane,0);
            Segment(i,lane,0,y,0,true);
        }
        // Draw shared stems and arrowheads in the highlight colour last.
        if(criticalEnds.Count>0){
            foreach(var group in routes.Values)
                group.Sort((a,b)=>Highlight(a.From,a.To).CompareTo(Highlight(b.From,b.To)));
            spans.Sort((a,b)=>Highlight(a.From,a.To).CompareTo(Highlight(b.From,b.To)));
        }
    }
    internal IEnumerable<(int From,int To)> HitLinks(Point pt)
    {
        if(Item is not Row row||!indices.TryGetValue(row.Id,out int pos))yield break;
        foreach(var span in spans)
            if(pos>span.Start&&pos<span.Finish&&Math.Abs(pt.X-span.X)<=4)yield return (span.From,span.To);
        if(!routes.TryGetValue(row.Id,out var lines))yield break;
        double y=pt.Y-ActualHeight/2;
        foreach(var (a,b,_,from,to) in lines)
            if(pt.X>=Math.Min(a.X,b.X)-4&&pt.X<=Math.Max(a.X,b.X)+4&&y>=Math.Min(a.Y,b.Y)-4&&y<=Math.Max(a.Y,b.Y)+4)
                yield return (from,to);
    }
    internal bool HitBar(Point pt,out bool resize)
    {
        resize=false;
        if(Item is not Row r||r.Id==0||pt.X<Begin(r)-1||pt.X>End(r)+1||Math.Abs(pt.Y-ActualHeight/2)>Settings.Height/2+3)return false;
        resize=!r.Summary&&r.Job.Days>0&&End(r)-pt.X<Math.Min(6,(End(r)-Begin(r))*.32);
        return true;
    }
    internal static System.Windows.Controls.TextBlock BarTip(Row r,string? holiday)
    {
        string Stamp(DateTime date,DateTime? clock)=>clock?.ToString("dd.MM.yyyy HH:mm")??date.ToString("dd.MM.yyyy");
        var lines=new List<string>{
            $"#{r.Id}   {r.Job.Name}",
            L.Tr("Start")+"   "+Stamp(r.Start,r.ClockStart),
            L.Tr("Finish")+"   "+Stamp(r.Finish,r.ClockFinish)};
        var duration=r.Summary?L.Tr("Summary")+" · "+L.Tr("Days")+" "+r.Job.Days:
            r.Job.Days==0?L.Tr("Milestone"):r.ClockStart!=null?L.Tr("Hours")+" "+r.Text("Hours"):L.Tr("Days")+" "+r.Job.Days;
        lines.Add(duration+"    ·    "+L.Tr("Progress")+" "+r.Percent);
        if(r.Job.Deadline is DateTime limit)lines.Add(L.Tr("Deadline")+"   "+limit.ToString("dd.MM.yyyy"));
        if(holiday!=null)lines.Add(holiday);
        return new(){Text=string.Join(Environment.NewLine,lines),TextWrapping=TextWrapping.Wrap,MaxWidth=390,MaxHeight=420,TextTrimming=TextTrimming.CharacterEllipsis};
    }
    internal static string? LinkTip(IEnumerable<(int From,int To)> hits,string? holiday)
    {
        static string Name(Row r){
            var name=r.Job.Name.Replace('\r',' ').Replace('\n',' ');
            return $"#{r.Id} "+(name.Length>36?name[..35]+"…":name);
        }
        var lines=new List<string>();
        int count=0;
        foreach(var pair in hits.Distinct()){
            if(!linkInfo.TryGetValue(pair,out var info))continue;
            if(++count>5)continue;
            var e=info.Edge;
            var lag=e.Lag==0?"":" "+e.Lag.ToString("+0;-0")+(e.Percentage?"%":e.HourLag?L.T(" h"," ч"):L.T(" d"," д"));
            lines.Add($"{Name(info.Source)}  →  {Name(info.Target)}   ·   {e.Type}{lag}");
        }
        if(count==0)return null;
        if(count>5)lines.Add(L.T("More links","Още връзки")+" · "+(count-5));
        if(holiday!=null)lines.Add(holiday);
        lines.Add(L.T("Right-click to edit a link.","Десен бутон за редакция на връзка."));
        return string.Join(Environment.NewLine,lines);
    }
    Row? lastTipRow;
    string? lastHoliday;
    protected override void OnMouseMove(MouseEventArgs e)
    {
        var pt=e.GetPosition(this);
        var date=Origin.AddDays(Math.Floor(pt.X/Zoom));
        var holiday=week.Public(date)?.Label;
        bool hit=HitBar(pt,out bool resize);
        if(hit&&Item is Row row){
            if(!ReferenceEquals(lastTipRow,row)||lastHoliday!=holiday)ToolTip=BarTip(row,holiday);
            lastTipRow=row;lastHoliday=holiday;
        }else{
            lastTipRow=null;
            var hint=Item!=null&&Settings.Links?LinkTip(HitLinks(pt),holiday):null;
            if(hint!=null){
                if(ToolTip is not System.Windows.Controls.TextBlock previous||previous.Text!=hint)
                    ToolTip=new System.Windows.Controls.TextBlock{Text=hint,MaxWidth=470,TextWrapping=TextWrapping.Wrap};
            }else ToolTip=holiday??(Item==null?L.T("Double-click to set the timescale. Ctrl + wheel to zoom.","Двоен клик за настройка. Ctrl + колелце за мащаб."):null);
        }
        Cursor=hit?(resize?Cursors.SizeWE:Cursors.SizeAll):Cursors.Arrow;
    }
    internal double PrintOffset {get;init;}
    bool printing;
    bool Night=>!printing&&Palette.Dark;
    internal void Paint(DrawingContext dc)
    {
        printing=true;
        try{OnRender(dc);}finally{printing=false;}
    }
    protected override void OnRender(DrawingContext dc)
    {
        var s=Settings;
        if(Night)s=s with{Arrow=s.Arrow=="#536B87"?"#A4BFD4":s.Arrow,Summary=s.Summary=="#203957"?"#BCD7ED":s.Summary};
        var ink=ColorOf(Night?"#E2ECF6":"#213E5B");var culture=CultureInfo.GetCultureInfo(L.Bg?"bg-BG":"en-GB");
        var typeface=new Typeface("Segoe UI Semibold");
        var dpi=VisualTreeHelper.GetDpi(this).PixelsPerDip;
        void Label(string text,double x,double y,int align=0,Brush? color=null,double width=230,bool mask=false)
        {
            if(string.IsNullOrWhiteSpace(text)||width<12)return;
            var ft=new FormattedText(text.Replace('\n',' ').Replace('\r',' '),culture,FlowDirection.LeftToRight,typeface,11,color??ink,dpi);
            double w=Math.Min(width,ft.WidthIncludingTrailingWhitespace+2);
            ft.MaxTextWidth=w;ft.MaxLineCount=1;ft.Trimming=TextTrimming.CharacterEllipsis;
            if(mask)dc.DrawRoundedRectangle(ColorOf(Night?"#EF18222E":"#EFFFFFFF"),null,new Rect(x-w*align/2-1,y-8,w+2,16),2,2);
            dc.DrawText(ft,new Point(x-w*align/2,y-8));
        }
        PaintCalendar(dc,culture,dpi);
        if(Item==null)return;
        double today=X(s.CurrentDate??DateTime.Today);
        if(s.Today&&today>=0&&today<ActualWidth)dc.DrawRectangle(ColorOf(s.TodayColour),null,new Rect(today,0,2,ActualHeight));
        if(s.ProgressLine&&s.StatusDate is DateTime asOf&&X(asOf)>=0&&X(asOf)<ActualWidth)
        {
            double statusX=X(asOf)+Zoom;
            var pen=new Pen(ColorOf(s.ProgressColour),1.5);
            if(Item is Row {Id:>0,Summary:false} point&&point.Job.Progress<100&&point.Job.Progress!=point.Expected)
            {
                double actual=point.ProgressAt is DateTime clock?X(clock):Begin(point)+(End(point)-Begin(point))*point.Job.Progress/100;
                var vertex=new Point(actual,ActualHeight/2);
                dc.DrawLine(pen,new Point(statusX,0),vertex);
                dc.DrawLine(pen,vertex,new Point(statusX,ActualHeight));
            }
            else dc.DrawLine(pen,new(statusX,0),new(statusX,ActualHeight));
        }
        if(Item is not Row r||r.Id==0)return;
        double left=Begin(r),right=End(r),mid=ActualHeight/2,h=s.Height;
        if(indices.TryGetValue(r.Id,out int pos))
        {
            var wire=LinkPen(s);
            Pen? accent=null;
            foreach(var span in spans)if(pos>span.Start&&pos<span.Finish)
                dc.DrawLine(Highlight(span.From,span.To)?(accent??=LinkPen(s,false,true)):wire,new(span.X,0),new(span.X,ActualHeight));
        }
        if(routes.TryGetValue(r.Id,out var lines))
        {
            var pen=LinkPen(s);
            var tip=LinkPen(s,true);
            Pen? strong=null,strongTip=null;
            foreach(var (a,b,head,from,to) in lines)
            {
                Point first=new(a.X,a.Y+mid),last=new(b.X,b.Y+mid);
                bool highlight=Highlight(from,to);
                dc.DrawLine(highlight?(strong??=LinkPen(s,false,true)):pen,first,last);
                if(head)foreach(int t in new[]{-1,1})dc.DrawLine(highlight?(strongTip??=LinkPen(s,true,true)):tip,last,new(last.X+5*Math.Sign(first.X-last.X),mid+4*t));
            }
        }
        if(s.Baseline&&r.Job.BaseStart is DateTime bs&&r.Job.BaseFinish is DateTime bf)
        {
            double baselineStart=X(r.Reference?.ClockStart??bs);
            double baselineEnd=r.Reference?.ClockFinish is DateTime timestamp?X(timestamp):X(bf)+Zoom;
            dc.DrawRectangle(ColorOf(s.BaselineColour),null,new Rect(baselineStart,mid+h/2+2,Math.Max(3,baselineEnd-baselineStart),s.BaselineHeight));
        }

        double width=Math.Max(3,right-left),center=left+width/2;
        var labels=r.Job.LabelsFor(s);
        var fill=ColorOf(!r.Summary&&s.Critical&&r.Critical?s.CriticalColor:r.Job.Color!=""?r.Job.Color:r.Summary?s.Summary:r.Job.Days==0?s.Diamond:s.Bar);
        bool outside=r.Summary||r.Job.Days==0;
        if(r.Summary)
        {
            DrawSummary(dc,fill,s.SummaryShape,left,mid,width);
        }
        else if(r.Job.Days==0)
        {
            DrawMilestone(dc,fill,s.MilestoneShape,center,mid);
        }
        else
        {
            double radius=s.Shape=="Rounded"?4:0;
            Rect progressArea=Rect.Empty;
            dc.DrawRoundedRectangle(fill,null,new Rect(left,mid-h/2,width,h),radius,radius);
            if(r.Job.Progress>0&&s.ProgressStyle!="Hidden")
            {
                double filled=width*r.Job.Progress/100;
                if(r.ProgressAt is DateTime at)filled=r.Job.Progress==100?width:Math.Clamp(X(at)-left,0,width);
                else if(r.Breaks.Length>0&&r.Job.Progress<100)
                {
                    double fraction=r.Job.Days*r.Job.Progress/100d;
                    int extra=r.Job.Pauses.Where(p=>p.After<fraction).Sum(p=>p.Gap);
                    var clock=Schedule.Week(r.Job,s);
                    var date=r.Start;
                    for(int i=1;i<Math.Ceiling(fraction)+extra;i++)date=clock.Work(date.AddDays(1));
                    filled=Math.Clamp(X(date)-left+Zoom*(1+fraction-Math.Ceiling(fraction)),0,width);
                }
                var bounds=ProgressBounds(s.ProgressStyle,left,mid,filled,h);
                progressArea=bounds;
                if(s.ProgressStyle!="Full")dc.PushClip(new RectangleGeometry(new Rect(left,mid-h/2,width,h),radius,radius));
                dc.DrawRoundedRectangle(ColorOf(s.Done),null,bounds,radius,radius);
                if(s.ProgressStyle!="Full")dc.Pop();
            }
            if(s.Critical&&r.Critical)dc.DrawRoundedRectangle(null,new Pen(fill,2),new Rect(left,mid-h/2,width,h),radius,radius);
            foreach(var pause in r.Breaks)
            {
                double x=X(pause.From),to=X(pause.To)+(r.ClockStart==null?Zoom:0);
                dc.DrawRectangle(Night?ColorOf("#18222E"):Brushes.White,null,new Rect(x,mid-h/2-1,to-x,h+2));
                dc.DrawLine(new Pen(fill,2){DashStyle=DashStyles.Dot},new(x,mid),new(to,mid));
            }
            if(r.Breaks.Length>0){width=X(r.Breaks[0].From)-left;center=left+width/2;}
            var inside=r.Text(labels.Center);
            outside=width<Math.Max(34,inside.Length*6+5);
            if(!outside&&inside!=""){
                var baseInk=CentreText(s.CenterInk,fill);
                var doneInk=CentreText(s.CenterInk,ColorOf(s.Done));
                if(progressArea.IsEmpty||baseInk==doneInk)Label(inside,center,mid,1,baseInk,width-1);
                else{
                    var area=new RectangleGeometry(progressArea,radius,radius);
                    var baseArea=new RectangleGeometry(new Rect(left,mid-10,width,20));
                    dc.PushClip(new CombinedGeometry(GeometryCombineMode.Exclude,baseArea,area));
                    Label(inside,center,mid,1,baseInk,width-1);dc.Pop();
                    dc.PushClip(area);
                    Label(inside,center,mid,1,doneInk,width-1);dc.Pop();
                }
            }
        }
        if(r.Job.Deadline is DateTime due&&s.ShowDeadline(r))
        {
            double x=X(due.Date)+Zoom;var marker=ColorOf(r.Missed?s.MissedColour:s.DeadlineColour);
            dc.DrawLine(new Pen(marker,1.5),new(x,1),new(x,mid-h/2));
            dc.DrawLine(new Pen(marker,2),new(x-4,2),new(x,7));dc.DrawLine(new Pen(marker,2),new(x+4,2),new(x,7));
        }
        Label(r.Text(labels.Left),left-12,mid,2,mask:true);Label(RightText(r,labels,outside),right+12,mid,mask:true);
        Label(r.Text(labels.Above),center,mid-h/2-9,1,mask:true);Label(r.Text(labels.Below),center,mid+h/2+12,1,mask:true);
    }
}
