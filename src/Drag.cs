using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
namespace OrclGANTT;
public partial class MainWindow
{
    enum Motion { None,Order,Level,Time,Resize,Link,Split }
    sealed record Gesture(Row Task,Point Start,bool Bar,bool Resize,bool Link,int[] Selected,double? SplitX);
    Job? splitPreview;
    Gesture? gesture;
    Motion motion;
    int amount,dropIndex;
    bool below;
    internal bool PickTask(Point at,bool link,bool split=false)
    {
        var cell=Ancestor<DataGridCell>(Sheet.InputHitTest(at) as DependencyObject);
        if(cell?.DataContext is not Row row||row.Id<=0)return false;
        bool bar=cell.Column==Timeline,resize=false;
        double? splitX=null;
        if(bar){
            var strip=Find<Strip>(cell);
            if(strip==null||!strip.HitBar(Sheet.TranslatePoint(at,strip),out resize)||row.Summary&&link)return false;
            if(split)splitX=Sheet.TranslatePoint(at,strip).X;
        }else if(link||cell.Column!=Table.Columns[0]&&cell.Column.SortMemberPath!="Name")return false;
        var selected=!link&&Table.SelectedItems.Contains(row)?SelectedIndices():[row.Id-1];
        if(split&&(!bar||selected.Length>1))return false;
        gesture=new(row,at,bar,resize,link,selected,splitX);return true;
    }
    internal bool MovePointer(Point pt,bool capture)
    {
        if(gesture is not Gesture g)return false;
        double dx=pt.X-g.Start.X,dy=pt.Y-g.Start.Y;
        if(motion==Motion.None)
        {
            if(Math.Abs(dx)<6&&Math.Abs(dy)<6)return false;
            motion=g.SplitX!=null?Motion.Split:g.Link?Motion.Link:Math.Abs(dy)>Math.Abs(dx)?Motion.Order:
                !g.Bar?Motion.Level:g.Resize?Motion.Resize:Motion.Time;
            if(capture&&!Sheet.CaptureMouse()){StopDrag();return false;}
            gesture=g;
        }
        ShowDragTarget(g,pt);
        return true;
    }
    internal void ReleasePointer(Point pt)
    {
        if(gesture is not Gesture g||motion==Motion.None){StopDrag();return;}
        var action=motion;ShowDragTarget(g,pt);
        int n=amount,to=dropIndex;bool after=below;var candidate=splitPreview;
        StopDrag();
        if(pt.X<0||pt.Y<Table.ColumnHeaderHeight||pt.X>Sheet.ActualWidth||pt.Y>Sheet.ActualHeight-16)return;
        if(action==Motion.Split){
            int k=g.Task.Id-1;
            if(candidate!=null&&ReferenceEquals(Plan.Rows.ElementAtOrDefault(k),g.Task)){Plan.Change(k,candidate);Refresh(k);}
            return;
        }
        if(g.Selected.Length>1){
            if(action==Motion.Order&&query==new Query()&&ReferenceEquals(Plan.Rows.ElementAtOrDefault(g.Task.Id-1),g.Task))
                MoveBlock(g.Selected,to,after);
            return;
        }
        ApplyDrop(g.Task,action,n,to,after);
    }
    void InstallDrag()
    {
        Sheet.PreviewMouseLeftButtonDown+=(_,e)=>{
            if(panning!=null){e.Handled=true;return;}
            StopDrag();
            if(e.ClickCount!=1||busy||editing!=null||Keyboard.Modifiers.HasFlag(ModifierKeys.Control))return;
            bool link=Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
            if(Keyboard.Modifiers==ModifierKeys.Alt){
                if(PickTask(e.GetPosition(Sheet),false,true)){Table.SelectedItem=gesture!.Task;e.Handled=true;}
                return;
            }
            if(link&&e.GetPosition(Sheet).X<Table.ActualWidth)return;
            if(PickTask(e.GetPosition(Sheet),link)&&link){Table.SelectedItem=gesture!.Task;e.Handled=true;}
        };
        Sheet.AddHandler(Mouse.PreviewMouseMoveEvent,new MouseEventHandler((_,e)=>{
            if(gesture==null)return;
            if(e.LeftButton!=MouseButtonState.Pressed){StopDrag();return;}
            if(MovePointer(e.GetPosition(Sheet),true))e.Handled=true;
        }),true);
        Sheet.AddHandler(Mouse.PreviewMouseUpEvent,new MouseButtonEventHandler((_,e)=>{
            if(e.ChangedButton!=MouseButton.Left||gesture==null)return;
            if(motion==Motion.None){gesture=null;return;}
            e.Handled=true;
            var pt=e.GetPosition(Sheet);Run(()=>ReleasePointer(pt));
        }),true);
        var pan=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(95)};
        pan.Tick+=(_,_)=>{
            if(gesture is not Gesture g||motion is not (Motion.Order or Motion.Link)||!Sheet.IsMouseCaptured)return;
            var pt=Mouse.GetPosition(Sheet);
            int direction=pt.Y<Table.ColumnHeaderHeight+16?-1:pt.Y>Sheet.ActualHeight-34?1:0;
            if(direction==0)return;
            var scroll=Find<ScrollViewer>(Table)!;
            scroll.ScrollToVerticalOffset(scroll.VerticalOffset+direction*Table.RowHeight);
            Table.UpdateLayout();ShowDragTarget(g,pt);
        };
        Sheet.GotMouseCapture+=(_,e)=>{if(ReferenceEquals(e.OriginalSource,Sheet))pan.Start();};
        Sheet.LostMouseCapture+=(_,e)=>{if(ReferenceEquals(e.OriginalSource,Sheet))pan.Stop();};
        Sheet.LostMouseCapture+=(_,e)=>{if(ReferenceEquals(e.OriginalSource,Sheet)&&!Sheet.IsMouseCaptured)StopDrag();};
        Sheet.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape&&gesture!=null){StopDrag();e.Handled=true;}};
        Deactivated+=(_,_)=>StopDrag();
    }
    void StopDrag()
    {
        gesture=null;splitPreview=null;motion=Motion.None;Guide.Visibility=DragBadge.Visibility=Visibility.Collapsed;
        Sheet.ClearValue(CursorProperty);
        if(Sheet.IsMouseCaptured)Sheet.ReleaseMouseCapture();
    }
    void ShowDragTarget(Gesture g,Point pt)
    {
        double dx=pt.X-g.Start.X;dropIndex=-1;amount=0;below=false;
        Guide.Visibility=Visibility.Collapsed;
        string label="";
        if(motion==Motion.Split&&g.SplitX is double startX){
            splitPreview=null;
            if(pt.X>Table.ActualWidth&&Math.Abs(pt.Y-g.Start.Y)<Table.RowHeight){
                DateTime Day(double x)=>Strip.Origin.AddDays(Math.Floor(x/Strip.Zoom));
                splitPreview=BarSplit.Preview(g.Task,Plan.Settings,Day(startX),Day(startX+dx),out label);
            }
        }
        else if(motion is Motion.Order or Motion.Link)
        {
            var hit=Table.InputHitTest(new Point(18,pt.Y)) as DependencyObject;
            var dest=Ancestor<DataGridRow>(hit);
            if(dest?.Item is Row target){
                double y=dest.TranslatePoint(new Point(),Sheet).Y;
                below=pt.Y>y+dest.ActualHeight/2;
                dropIndex=target.Id==0?Plan.Rows.Length:target.Id-1;
                if(target.Id==0){below=false;y-=Math.Max(0,target.Blank-1)*Table.RowHeight;}
                if(motion==Motion.Order){
                    if(query!=new Query()){dropIndex=-1;label=L.T("Clear filters and sorting first","Първо изчистете филтрите и сортирането");}
                    else if(g.Selected.Length>1&&!CanDrop(g.Selected,dropIndex)){
                        dropIndex=-1;
                        label=L.T("Select adjacent tasks at the same level","Изберете съседни задачи на едно ниво");
                    }
                    else if(dropIndex<g.Task.Id-1||dropIndex>=Calendar.End(Plan.Jobs,g.Task.Id-1)){
                        Guide.Margin=new Thickness(0,Math.Max(0,y+(below?dest.ActualHeight:0)-1),0,0);
                        Guide.Visibility=Visibility.Visible;
                        label=target.Id==0?L.T("Move to end","Премести в края"):(below?L.T("After ","След "):L.T("Before ","Преди "))+target.Job.Name;
                    }
                }else if(target.Id!=0&&!target.Summary&&target.Id!=g.Task.Id)label=L.Tr("Link")+" → "+target.Job.Name;
                else dropIndex=-1;
            }
        }
        else if(motion==Motion.Level){
            amount=Math.Abs(dx)<15||query!=new Query()?0:Math.Sign(dx);
            if(amount!=0)label=L.Tr(amount>0?"Indent":"Outdent");
        }
        else{
            amount=(int)Math.Round(dx/Strip.Zoom*(Plan.Settings.ScaleMode=="Hourly"&&motion==Motion.Time&&!g.Task.Summary?24:1));
            bool hours=Plan.Settings.ScaleMode=="Hourly"&&motion==Motion.Time&&!g.Task.Summary;
            label=(motion==Motion.Resize?L.Tr("Days"):g.Task.Job.Name)+"  "+amount.ToString("+0;-0;0")+(hours?L.T(" h"," ч"):L.T(" d"," д"));
        }
        if(g.Selected.Length>1&&motion!=Motion.Order){label=L.T("Drag vertically to reorder","Влачете вертикално за преместване");}
        Sheet.Cursor=label==""?Cursors.No:Cursors.SizeAll;
        DragText.Text=label;DragBadge.Visibility=label==""?Visibility.Collapsed:Visibility.Visible;
        DragBadge.Margin=new Thickness(Math.Clamp(pt.X+12,0,Math.Max(0,Sheet.ActualWidth-230)),Math.Max(0,pt.Y-42),0,0);
    }
    void ApplyDrop(Row row,Motion action,int n,int to,bool after)
    {
        int i=row.Id-1;
        if(i<0||i>=Plan.Rows.Length||!ReferenceEquals(Plan.Rows[i],row))return;
        if(action==Motion.Link){if(to>=0)LinkRows(i,to);return;}
        if(action==Motion.Order){if(to>=0&&query==new Query())Reorder(i,to,after);return;}
        if(n==0)return;
        if(action==Motion.Level){DropLevel(i,n);return;}
        if(row.Summary){
            var jobs=(Job[])Plan.Jobs.Clone();int end=Calendar.End(jobs,i);
            var moved=Schedule.MoveStart(jobs[i..end],n);moved.CopyTo(jobs,i);
            Plan.Set(jobs);Refresh(i);return;
        }
        if(action==Motion.Time&&Plan.Settings.ScaleMode=="Hourly"){MoveHours(row,n);return;}
        Drag(row,n,action==Motion.Resize);
    }
    internal void DropLevel(int i,int n){Plan.Indent(i,n);Refresh(i);}
    int[] SelectedIndices()=>Selection().Select(r=>r.Id-1).ToArray();
    int BlockEnd(int[] selected)
    {
        if(selected.Length==0||selected[0]<0||selected[^1]>=Plan.Jobs.Length)return -1;
        int level=Plan.Jobs[selected[0]].Level,end=selected[0];
        foreach(int i in selected){
            if(i<end)continue;
            if(i!=end||Plan.Jobs[i].Level!=level)return -1;
            end=Calendar.End(Plan.Jobs,i);
        }
        return end;
    }
    bool CanDrop(int[] selected,int to)
    {
        int end=BlockEnd(selected);
        if(end<0||to<0||to>Plan.Jobs.Length||to>=selected[0]&&to<end)return false;
        return selected.Length==1||(to==Plan.Jobs.Length?0:Plan.Jobs[to].Level)==Plan.Jobs[selected[0]].Level;
    }
    internal void StepSelection(int direction)
    {
        if(query!=new Query())return;
        var selected=SelectedIndices();
        int end=BlockEnd(selected);
        if(end<0)return;
        int i=selected[0],other=direction>0?end:i-1;
        if(direction<0)while(other>=0&&Plan.Jobs[other].Level>Plan.Jobs[i].Level)other--;
        if(other>=0&&other<Plan.Jobs.Length&&Plan.Jobs[other].Level==Plan.Jobs[i].Level)
            MoveBlock(selected,other,direction>0);
    }
    internal void Reorder(int i,int to,bool after)=>MoveBlock([i],to,after);
    void MoveBlock(int[] selected,int to,bool after)
    {
        if(query!=new Query()||!CanDrop(selected,to))return;
        var jobs=Plan.Jobs;
        int i=selected[0],end=BlockEnd(selected);
        int dest=to==jobs.Length?to:after?Calendar.End(jobs,to):to;
        int level=to==jobs.Length?0:jobs[to].Level;
        int shift=level-jobs[i].Level;
        var order=Enumerable.Range(0,jobs.Length).ToList();
        var group=order.GetRange(i,end-i);order.RemoveRange(i,group.Count);
        if(dest>=end)dest-=group.Count;
        if(dest==i&&shift==0)return;
        order.InsertRange(dest,group);
        var ids=new int[jobs.Length];
        for(int k=0;k<order.Count;k++)ids[order[k]]=k+1;
        Plan.Set(order.Select(k=>jobs[k].Link(jobs[k].Edges.Select(e=>e with{Id=ids[e.Id-1]}).ToArray())
            with{Level=jobs[k].Level+(k>=i&&k<end?shift:0)}).ToArray());
        Refresh(dest);
        if(selected.Length>1){
            var wanted=selected.Select(k=>ids[k]).ToHashSet();
            foreach(var r in VisibleJobs().Where(r=>wanted.Contains(r.Id)&&r.Id!=dest+1))Table.SelectedItems.Add(r);
        }
    }
    internal void MoveHours(Row row,int hours)
    {
        var j=row.Job;
        var requested=(row.ClockStart??row.Start.AddMinutes(j.ShiftStart)).AddHours(hours);
        var week=Schedule.Week(j,Plan.Settings);
        if(j.Intervals!=""){
            var origin=requested.Date.AddDays(-14);
            var slots=new Intervals(j,new Axis(origin,Schedule.DaysFor(j,Plan.Settings)));
            int position=slots.Position(requested,false);
            var target=slots.At(position,false);
            if(hours<0&&target>requested)target=slots.At(Math.Max(0,position-60),false);
            int offset=slots.Position(target,false)-slots.Start(target);
            if(offset>=j.ShiftMinutes)throw new FormatException(L.T("The target is beyond the nominal shift hours.","Избраната позиция е след номиналните часове на смяната."));
            Plan.Change(row.Id-1,j with{Earliest=target.Date,StartOffset=offset});Refresh(row.Id-1);return;
        }
        int start=j.ShiftStart,end=start+j.ShiftMinutes;
        var day=requested.Date;int minute=(int)requested.TimeOfDay.TotalMinutes;
        if(hours<0&&(!week.Working(day)||minute<start)){
            do{day=day.AddDays(-1);}while(!week.Working(day));
            minute=Math.Max(start,end-60);
        }else if(hours>0&&(!week.Working(day)||minute>=end)){
            day=week.Work(minute>=end?day.AddDays(1):day);minute=start;
        }
        if(hours<0&&minute>=end)minute=Math.Max(start,end-60);
        minute=Math.Clamp(minute,start,Math.Max(start,end-1));
        var jobs=(Job[])Plan.Jobs.Clone();jobs[row.Id-1]=j with{Earliest=day,StartOffset=minute-start};
        Plan.Set(jobs,false,Plan.Settings with{Hourly=true});Refresh(row.Id-1);
    }
}
