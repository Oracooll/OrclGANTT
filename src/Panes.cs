using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
namespace OrclGANTT;
public partial class MainWindow
{
    bool changingSelection;
    double initialPosition;
    sealed record Pan(DataGrid Pane,ScrollViewer View,Point Start,double X,double Y);
    Pan? panning;

    internal void PanBy(Vector delta)
    {
        if(panning is not Pan p)return;

        p.View.ScrollToHorizontalOffset(Math.Clamp(p.X-delta.X,0,p.View.ScrollableWidth));
        p.View.ScrollToVerticalOffset(Math.Clamp(p.Y-delta.Y,0,p.View.ScrollableHeight));
    }

    void EndPan()
    {
        if(panning is not Pan p)return;
        panning=null;
        p.Pane.ClearValue(CursorProperty);
        if(p.Pane.IsMouseCaptured)p.Pane.ReleaseMouseCapture();
    }

    void AttachPan(DataGrid pane)
    {
        pane.PreviewMouseDown+=(_,e)=>{
            if(panning!=null){e.Handled=true;return;}
            if(e.ChangedButton!=MouseButton.Middle||busy||editing!=null||gesture!=null||
               e.LeftButton==MouseButtonState.Pressed||e.RightButton==MouseButtonState.Pressed)return;
            var view=Find<ScrollViewer>(pane);if(view==null)return;
            var start=e.GetPosition(Sheet);
            if(!pane.CaptureMouse())return;
            panning=new(pane,view,start,view.HorizontalOffset,view.VerticalOffset);
            pane.Cursor=Cursors.SizeAll;
            e.Handled=true;
        };
        pane.PreviewMouseMove+=(_,e)=>{
            if(panning?.Pane!=pane)return;
            if(e.MiddleButton==MouseButtonState.Pressed)PanBy(e.GetPosition(Sheet)-panning.Start);
            else EndPan();
            e.Handled=true;
        };
        pane.PreviewMouseUp+=(_,e)=>{
            if(panning?.Pane!=pane||e.ChangedButton!=MouseButton.Middle)return;
            EndPan();e.Handled=true;
        };
        pane.LostMouseCapture+=(_,_)=>{if(panning?.Pane==pane&&!pane.IsMouseCaptured)EndPan();};
    }
    void AttachPanes()
    {
        InstallMenus();
        void MirrorSelection(DataGrid from,DataGrid to,SelectionChangedEventArgs args)
        {
            if(changingSelection||!ReferenceEquals(from.ItemsSource,to.ItemsSource))return;
            changingSelection=true;
            try{
                foreach(var item in args.RemovedItems)to.SelectedItems.Remove(item);
                foreach(var item in args.AddedItems)if(!to.SelectedItems.Contains(item))to.SelectedItems.Add(item);
            }finally{changingSelection=false;}
        }
        Table.SelectionChanged+=(_,e)=>MirrorSelection(Table,Chart,e);
        Chart.SelectionChanged+=(_,e)=>MirrorSelection(Chart,Table,e);
        Chart.MouseDoubleClick+=DoubleClick;
        Deactivated+=(_,_)=>EndPan();
        PreviewKeyDown+=(_,e)=>{if(panning!=null&&e.Key==Key.Escape){EndPan();e.Handled=true;}};
        Scale.MouseLeftButtonDown+=(_,e)=>{if(e.ClickCount==2){e.Handled=true;Run(ScaleDialog);}};
        AttachPan(Table);AttachPan(Chart);
        Sheet.PreviewMouseWheel+=(_,e)=>{
            if(panning!=null){e.Handled=true;return;}
            if(!Keyboard.Modifiers.HasFlag(ModifierKeys.Control)||e.Delta==0)return;
            e.Handled=true;
            var right=Find<ScrollViewer>(Chart)!;
            double x=e.GetPosition(Chart).X;
            if(x<0||x>right.ViewportWidth)x=right.ViewportWidth/2;
            Run(()=>WheelZoom(Math.Sign(e.Delta),x));
        };
        // Fluent themes can replace both template scroll viewers while the window stays open.
        void Tie(DataGrid source,DataGrid other)
        {
            source.AddHandler(ScrollViewer.ScrollChangedEvent,new ScrollChangedEventHandler((_,e)=>{
                if(e.OriginalSource is not ScrollViewer scroll||scroll!=Find<ScrollViewer>(source))return;
                if(source==Chart&&(e.HorizontalChange!=0||e.ViewportWidthChange!=0||e.ExtentWidthChange!=0))HeaderViewport(scroll);
                if(e.VerticalChange!=0&&Find<ScrollViewer>(other) is ScrollViewer target&&Math.Abs(scroll.VerticalOffset-target.VerticalOffset)>=.1)
                    target.ScrollToVerticalOffset(scroll.VerticalOffset);
            }),true);
            source.PreviewMouseWheel+=(_,e)=>{
                if(!Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)||Find<ScrollViewer>(source) is not ScrollViewer scroll)return;
                scroll.ScrollToHorizontalOffset(Math.Max(0,scroll.HorizontalOffset-e.Delta));
                e.Handled=true;
            };
        }
        void HeaderViewport(ScrollViewer right){
            Scale.ViewLeft=right.HorizontalOffset;
            Scale.ViewWidth=right.ViewportWidth;
            Scale.InvalidateVisual();
        }
        Tie(Table,Chart);Tie(Chart,Table);
        Loaded+=(_,_)=>{
            var right=Find<ScrollViewer>(Chart)!;
            HeaderViewport(right);right.ScrollToHorizontalOffset(initialPosition);
        };
        Divider.MouseDoubleClick+=(_,e)=>{
            LeftPane.Width=new GridLength(46,GridUnitType.Star);
            RightPane.Width=new GridLength(54,GridUnitType.Star);e.Handled=true;
        };
    }
    static readonly int[] Levels=[2,3,4,6,8,10,12,14,17,20,22,24,28,32,40,48,360,432,528,576,648,720];
    internal void WheelZoom(int direction,double x)
    {
        var scroll=Find<ScrollViewer>(Chart)!;
        int previous=Plan.Settings.Zoom;
        int zoom=direction>0?Levels.FirstOrDefault(z=>z>previous,previous):Levels.LastOrDefault(z=>z<previous,previous);
        if(zoom==previous)return;
        double anchor=(scroll.HorizontalOffset+x)/previous;
        ApplyZoom(zoom,anchor*zoom-x);
    }
    internal static (int Zoom,bool Fits) FitScale(int days,double viewport)
    {
        double usable=Math.Max(0,viewport-48);
        int zoom=Levels.LastOrDefault(z=>(double)z*days<=usable);
        return (zoom==0?Levels[0]:zoom,zoom>0);
    }
    internal void FitSchedule()=>FitRows(VisibleJobs().ToArray());
    internal void FitSelection()=>FitRows(Selection());
    void FitRows(Row[] rows)
    {
        if(rows.Length==0)return;
        var first=rows.Min(Schedule.First);
        int days=(rows.Max(Schedule.Last)-first).Days+1;
        var view=Find<ScrollViewer>(Chart)!;
        var (zoom,fits)=FitScale(days,view.ViewportWidth);
        double pad=fits?(view.ViewportWidth-days*zoom)/2:0;
        bool clipped=fits;
        if(fits){
            double dpi=System.Windows.Media.VisualTreeHelper.GetDpi(Chart).PixelsPerDip;
            foreach(var candidate in Levels.Reverse()){
                if(candidate>zoom)continue;
                var (left,right)=Strip.LabelMargins(rows,Plan.Settings,first,days,candidate,dpi);
                double spare=view.ViewportWidth-days*candidate-left-right;
                if(spare<0)continue;
                zoom=candidate;pad=left+spare/2;clipped=false;
                double missing=left-(first-Strip.Origin).Days*zoom;
                if(missing>0)Strip.Origin=Strip.Origin.AddDays(-7*Math.Ceiling(missing/(7*zoom)));
                break;
            }
        }
        ApplyZoom(zoom,Math.Max(0,(first-Strip.Origin).Days*zoom-pad));
        UpdateCaption();
        if(clipped)Status.Text=L.T("Dates fit. Widen the chart to see long labels.","Датите се побират. Разширете графика за дългите надписи.");
        if(!fits)Status.Text=L.T("Minimum zoom reached. Scroll or filter to see the rest.",
            "Достигнат е минималният мащаб. Превъртете или филтрирайте, за да видите останалото.");
    }
    void ApplyZoom(int zoom,double offset)
    {
        var scroll=Find<ScrollViewer>(Chart)!;
        bool clean=!Dirty;
        Plan.ViewScale(zoom);
        if(clean)saved=Plan.Current;
        Strip.Layout(Plan.Settings,VisibleJobs().ToArray());
        int days=Plan.Rows.Length==0?0:(Plan.Rows.Max(Schedule.Last)-Strip.Origin).Days;
        double width=Math.Max(2000,(days+40)*zoom+250);
        Timeline.Width=width;Scale.Width=width;
        Chart.UpdateLayout();
        Scroll(offset);
        Chart.UpdateLayout();
        Scale.ViewLeft=scroll.HorizontalOffset;Scale.ViewWidth=scroll.ViewportWidth;Scale.InvalidateVisual();
        void Paint(DependencyObject node){
            if(node is Strip strip){strip.InvalidateVisual();return;}
            for(int i=0;i<System.Windows.Media.VisualTreeHelper.GetChildrenCount(node);i++)Paint(System.Windows.Media.VisualTreeHelper.GetChild(node,i));
        }
        Paint(Chart);ShowZoom(zoom);Enable();
    }
    DateTime LastChartDate=>Strip.Origin.AddDays(Math.Max(0,Math.Floor(Timeline.Width.Value/Strip.Zoom)-1));
    internal void CenterDate(DateTime? date)
    {
        if(date==null||date.Value.Date<Strip.Origin||date.Value.Date>LastChartDate)
            throw new FormatException(L.T("Choose a date in the timeline.","Изберете дата в обхвата на графика."));
        var view=Find<ScrollViewer>(Chart)!;
        double center=((date.Value.Date-Strip.Origin).Days+.5)*Strip.Zoom;
        Scroll(Math.Clamp(center-view.ViewportWidth/2,0,view.ScrollableWidth));
    }
    internal Form DateForm(out Action apply)
    {
        var f=new Form(this,"Go to date");
        var view=Find<ScrollViewer>(Chart)!;
        var current=Strip.Origin.AddDays(Math.Floor((view.HorizontalOffset+view.ViewportWidth/2)/Strip.Zoom));
        var day=f.Field(L.T("Date","Дата"),new DatePicker{DisplayDateStart=Strip.Origin,DisplayDateEnd=LastChartDate,
            SelectedDate=current>LastChartDate?LastChartDate:current});
        f.Hint(L.T("Timeline","График")+$"   {Strip.Origin:dd.MM.yyyy} – {LastChartDate:dd.MM.yyyy}");
        f.Loaded+=(_,_)=>day.Focus();
        apply=()=>CenterDate(day.SelectedDate);
        return f;
    }
    void GoToDate(){var f=DateForm(out var apply);f.ShowForm(apply);}
    void Scroll(double x)
    {
        initialPosition=Math.Max(0,x);
        Find<ScrollViewer>(Chart)?.ScrollToHorizontalOffset(initialPosition);
    }
}
