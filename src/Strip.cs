using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Globalization;
namespace OrclGANTT;
public class Strip:FrameworkElement
{
    public static DateTime Origin;
    public static int Zoom=>Settings.Zoom;
    static Prefs Settings=new();
    static WorkWeek week=new(Settings);
    static readonly Dictionary<string,Brush> brushes=new();
    static readonly Dictionary<int,List<(Point A,Point B,bool Head)>> routes=new();
    static readonly List<(int Start,int Finish,double X)> spans=[];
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
    public static double Size=>Math.Max(Settings.RowSize,Settings.Height+14+(Settings.Above!="None"?24:0)+(Settings.Below!="None"?24:0));
    public static void Layout(Prefs s,Row[] rows)
    {
        Settings=s;week=new(s);routes.Clear();spans.Clear();indices.Clear();brushes.Clear();
        if(!s.Links)return;
        var index=rows.Select((r,i)=>(r.Id,i)).ToDictionary(t=>t.Id,t=>t.i);
        foreach(var pair in index)indices[pair.Key]=pair.Value;
        for(int i=0;i<rows.Length;i++)foreach(var edge in rows[i].Job.Edges)
        {
            if(!index.TryGetValue(edge.Id,out int p))continue;
            int a=edge.Type[0]=='F'?1:-1,b=edge.Type[1]=='F'?1:-1;
            double x=a==1?End(rows[p]):Begin(rows[p]),y=b==1?End(rows[i]):Begin(rows[i]);
            int dir=i>p?1:-1;
            double lane=a==b?(a==1?Math.Max(x,y)+10:Math.Min(x,y)-10):x+9*a;
            bool detour=a!=b&&(y-x)*a<20;
            // Each row paints its part so virtualized rows and frozen columns stay aligned.
            void Segment(int k,double x1,double y1,double x2,double y2,bool head=false)
            {
                if(!routes.TryGetValue(rows[k].Id,out var lines))routes[rows[k].Id]=lines=[];
                lines.Add((new(x1,y1),new(x2,y2),head));
            }
            Segment(p,x,0,lane,0);
            Segment(p,lane,0,lane,dir*Size/2);
            if(detour){Segment(p,lane,dir*(Size/2-2),y+9*b,dir*(Size/2-2));Segment(p,y+9*b,dir*(Size/2-2),y+9*b,dir*Size/2);lane=y+9*b;}
            if(Math.Abs(i-p)>1)spans.Add((Math.Min(i,p),Math.Max(i,p),lane));
            Segment(i,lane,-dir*Size/2,lane,0);
            Segment(i,lane,0,y,0,true);
        }
    }
    double? pressed;bool resize,link;int delta;
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        if(Item is not Row r||r.Summary)return;
        var point=e.GetPosition(this);
        if(point.X<Begin(r)-1||point.X>End(r)+1||Math.Abs(point.Y-ActualHeight/2)>Settings.Height/2+3)return;
        link=Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);pressed=point.X;resize=r.Job.Days>0&&End(r)-point.X<Math.Min(6,(End(r)-Begin(r))*.4);delta=0;CaptureMouse();
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        if(Item is not Row r||r.Summary)return;
        double x=e.GetPosition(this).X;
        if(pressed.HasValue&&link){Cursor=Cursors.Cross;return;}
        if(pressed.HasValue){delta=(int)Math.Round((x-pressed.Value)/Zoom);InvalidateVisual();}
        Cursor=x>=Begin(r)&&x<=End(r)?(r.Job.Days>0&&End(r)-x<Math.Min(6,(End(r)-Begin(r))*.4)?Cursors.SizeWE:Cursors.SizeAll):Cursors.Arrow;
    }
    protected override void OnLostMouseCapture(MouseEventArgs e){pressed=null;delta=0;InvalidateVisual();}
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if(pressed==null)return;
        int n=delta;var r=Item;ReleaseMouseCapture();
        if(link&&r!=null&&Window.GetWindow(this) is MainWindow window)
        {
            var element=window.Table.InputHitTest(e.GetPosition(window.Table)) as DependencyObject;
            while(element is Visual v){if(v is System.Windows.Controls.DataGridRow row&&row.Item is Row target){window.LinkRows(r.Id-1,target.Id-1);break;}element=VisualTreeHelper.GetParent(v);}
            return;
        }
        if(n!=0&&r!=null&&Window.GetWindow(this) is MainWindow w)w.Drag(r,n,resize);
    }
    internal double PrintOffset {get;init;}
    internal void Paint(DrawingContext dc)=>OnRender(dc);
    protected override void OnRender(DrawingContext dc)
    {
        var s=Settings;var ink=ColorOf("#213E5B");var culture=CultureInfo.GetCultureInfo(L.Bg?"bg-BG":"en-GB");
        var typeface=new Typeface("Segoe UI Semibold");
        var dpi=VisualTreeHelper.GetDpi(this).PixelsPerDip;
        void Label(string text,double x,double y,int align=0,Brush? color=null,double width=230,bool mask=false)
        {
            if(string.IsNullOrWhiteSpace(text)||width<12)return;
            var ft=new FormattedText(text.Replace('\n',' ').Replace('\r',' '),culture,FlowDirection.LeftToRight,typeface,11,color??ink,dpi);
            double w=Math.Min(width,ft.WidthIncludingTrailingWhitespace+2);
            ft.MaxTextWidth=w;ft.MaxLineCount=1;ft.Trimming=TextTrimming.CharacterEllipsis;
            if(mask)dc.DrawRoundedRectangle(ColorOf("#EFFFFFFF"),null,new Rect(x-w*align/2-1,y-8,w+2,16),2,2);
            dc.DrawText(ft,new Point(x-w*align/2,y-8));
        }
        int step=s.ScaleMode switch{"Daily"=>1,"Weekly"=>7,"Monthly"=>30,_=>Zoom>=22?1:Zoom>=9?7:28};
        bool month=s.ScaleMode=="Monthly";
        for(int i=0;i<ActualWidth/Zoom;i+=step)
        {
            var d=Origin.AddDays(i);double x=i*Zoom;
            if(month)step=DateTime.DaysInMonth(d.Year,d.Month)-d.Day+1;
            if(s.Shade&&step==1&&!week.Working(d))dc.DrawRectangle(ColorOf("#168099B3"),null,new Rect(x,0,Zoom,ActualHeight));
            if(Item==null&&x>=PrintOffset)
            {
                if(s.ScaleMode=="Hourly"){
                    Label(d.ToString("ddd dd MMM yyyy",culture),x+6,11);
                    for(int hour=0;hour<24;hour+=Zoom<528?2:1)
                        Label(hour.ToString("00"),x+Zoom*hour/24d+3,34);
                }
                else if(month){if(step*Zoom>=55){Label(d.ToString("yyyy",culture),x+6,11);Label(d.ToString(step*Zoom<90?"MMM":"MMMM",culture),x+6,34,width:step*Zoom-10);}}
                else if(step==1){if(i%7==0)Label(d.ToString("MMM yyyy",culture),x+6,11);Label(d.ToString("dd"),x+6,34);}
                else{Label(d.ToString("MMM yy",culture),x+5,12);Label(d.ToString("dd MMM",culture),x+5,34);}
            }
            if(s.ScaleMode=="Hourly"&&(s.Grid||Item==null))
                for(int hour=1;hour<24;hour++)
                    dc.DrawRectangle(ColorOf(hour%6==0?"#CCDCE9":"#EAF0F5"),null,new Rect(x+Zoom*hour/24d,23*(Item==null?1:0),1,ActualHeight));
            if(s.Grid||Item==null)dc.DrawRectangle(ColorOf("#DBE4EE"),null,new Rect(x,Item==null&&step==1&&i%7!=0&&s.ScaleMode!="Hourly"?23:0,1,ActualHeight));
        }
        double today=X(DateTime.Today);
        if(s.Today&&today>=0&&today<ActualWidth)dc.DrawRectangle(Brushes.Coral,null,new Rect(today,0,2,ActualHeight));
        if(s.ProgressLine&&s.StatusDate is DateTime asOf&&X(asOf)>=0&&X(asOf)<ActualWidth)
            dc.DrawLine(new Pen(Brushes.Purple,1.5){DashStyle=DashStyles.Dash},new(X(asOf)+Zoom,0),new(X(asOf)+Zoom,ActualHeight));
        if(Item is not Row r)return;
        double left=Begin(r),right=End(r),mid=ActualHeight/2,h=s.Height;
        if(indices.TryGetValue(r.Id,out int pos))
        {
            var wire=new Pen(ColorOf(s.Arrow),1.35);
            foreach(var span in spans)if(pos>span.Start&&pos<span.Finish)dc.DrawLine(wire,new(span.X,0),new(span.X,ActualHeight));
        }
        if(routes.TryGetValue(r.Id,out var lines))
        {
            var pen=new Pen(ColorOf(s.Arrow),1.35);
            foreach(var (a,b,head) in lines)
            {
                Point first=new(a.X,a.Y+mid),last=new(b.X,b.Y+mid);
                dc.DrawLine(pen,first,last);
                if(head)foreach(int t in new[]{-1,1})dc.DrawLine(pen,last,new(last.X+5*Math.Sign(first.X-last.X),mid+4*t));
            }
        }
        if(s.Baseline&&r.Job.BaseStart is DateTime bs&&r.Job.BaseFinish is DateTime bf)
            dc.DrawRectangle(Brushes.SlateGray,null,new Rect(X(bs),mid+h/2+2,Math.Max(3,X(bf)+Zoom-X(bs)),3));
        if(pressed.HasValue){right+=delta*Zoom;if(!resize)left+=delta*Zoom;}
        double width=Math.Max(3,right-left),center=left+width/2;
        var fill=ColorOf(r.Summary?s.Summary:s.Critical&&r.Critical?s.CriticalColor:r.Job.Color!=""?r.Job.Color:r.Job.Days==0?s.Diamond:s.Bar);
        if(r.Summary)
        {
            dc.DrawRectangle(fill,null,new Rect(left,mid-3,width,6));
            foreach(double x in new[]{left,right-3})dc.DrawRectangle(fill,null,new Rect(x,mid,3,9));
        }
        else if(r.Job.Days==0)
        {
            dc.PushTransform(new RotateTransform(45,center,mid));
            dc.DrawRectangle(fill,null,new Rect(center-5,mid-5,10,10));dc.Pop();
        }
        else
        {
            double radius=s.Shape=="Rounded"?4:0;
            dc.DrawRoundedRectangle(fill,null,new Rect(left,mid-h/2,width,h),radius,radius);
            if(r.Job.Progress>0)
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
                dc.DrawRoundedRectangle(ColorOf(s.Done),null,new Rect(left,mid-h/2,filled,h),radius,radius);
            }
            if(s.Critical&&r.Critical)dc.DrawRoundedRectangle(null,new Pen(fill,2),new Rect(left,mid-h/2,width,h),radius,radius);
            foreach(var pause in r.Breaks)
            {
                double x=X(pause.From),to=X(pause.To)+(r.ClockStart==null?Zoom:0);
                dc.DrawRectangle(Brushes.White,null,new Rect(x,mid-h/2-1,to-x,h+2));
                dc.DrawLine(new Pen(fill,2){DashStyle=DashStyles.Dot},new(x,mid),new(to,mid));
            }
            if(r.Breaks.Length>0){width=X(r.Breaks[0].From)-left;center=left+width/2;}
            if(width>=26)Label(r.Text(s.Center),center,mid,1,Brushes.White,width-1);
        }
        if(r.Job.Deadline is DateTime due)
        {
            double x=X(due)+Zoom;var marker=r.Missed?Brushes.Firebrick:Brushes.SeaGreen;
            dc.DrawLine(new Pen(marker,1.5),new(x,1),new(x,mid-h/2));
            dc.DrawLine(new Pen(marker,2),new(x-4,2),new(x,7));dc.DrawLine(new Pen(marker,2),new(x+4,2),new(x,7));
        }
        Label(r.Text(s.Left),left-12,mid,2,mask:true);Label(r.Text(s.Right),right+12,mid,mask:true);
        Label(r.Text(s.Above),center,mid-h/2-9,1,mask:true);Label(r.Text(s.Below),center,mid+h/2+12,1,mask:true);
    }
}
