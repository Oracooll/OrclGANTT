using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Media;
using System.IO;
using Microsoft.Win32;

namespace OrclGANTT;
public partial class MainWindow:Window
{
    internal readonly Plan Plan=new();
    string? path;
    Project? saved;
    bool busy;
    readonly Dictionary<string,Button> buttons=[];
    bool Dirty=>saved!=Plan.Current;
    int Index=>Table.SelectedItem is Row r?r.Id-1:-1;
    public MainWindow()
    {
        InitializeComponent();DataContext=Plan;
        Width=Math.Min(Width,SystemParameters.WorkArea.Width);
        Height=Math.Min(Height,SystemParameters.WorkArea.Height);
        AttachChrome();BuildRibbon();
        Table.SelectionChanged+=(_,_)=>{if(!selectingChain){Enable();SelectionTip();}};
        Table.MouseDoubleClick+=DoubleClick;AttachPanes();SheetEvents();AttachLinkHighlight();
        Table.AddHandler(System.Windows.Controls.Primitives.Thumb.DragCompletedEvent,new System.Windows.Controls.Primitives.DragCompletedEventHandler((_,e)=>{
            if(Ancestor<System.Windows.Controls.Primitives.DataGridColumnHeader>(e.OriginalSource as DependencyObject)==null)return;
            var specs=Table.Columns.Skip(1).Select(c=>c.SortMemberPath+":"+Math.Clamp((int)Math.Round(c.ActualWidth),36,600));
            Run(()=>Configure(Plan.Settings with{Columns=string.Join(",",specs)}));
        }),true);
        Table.SizeChanged+=(_,_)=>Pin();
        PreviewKeyDown+=KeyDownHandler;
        Closing+=(_,e)=>{if(e.Cancel)return;try{e.Cancel=busy||!Discard();}catch(Exception ex){e.Cancel=true;Error(ex);}};
        Reset([],null,true,Prefs.Fresh());
    }
    void BuildRibbon()
    {
        Group(Files,"Project",("New",0xE710,New),("Open",0xE8DA,Open),("Save",0xE74E,()=>Save(false)),("Save as",0xE792,()=>Save(true)));
        Group(Files,"Exchange",("Restore backup",0xE777,RestoreBackup),("Export XML",0xEDE1,Export));
        Group(Files,"Explore",("Recent projects",0xE823,RecentProjects),("Sample",0xE8A5,Sample));
        Group(Tasks,"File",("QuickSave",0xE74E,()=>Save(false)),("Undo",0xE7A7,()=>History(false)),("Redo",0xE7A6,()=>History(true)));
        Group(Tasks,"Insert",("Add task",0xE710,()=>EditJob(1)),("Milestone",0xE734,()=>EditJob(0)));
        Group(Tasks,"Selection",("Edit",0xE70F,()=>EditJob(-1)),("Delete",0xE74D,Delete));
        Group(Tasks,"Progress",("Complete",0xE73E,Complete));
        Group(Views,"Timescale",("Hourly",0xE823,()=>{Configure(Plan.Settings with{ScaleMode="Hourly",Zoom=576,GroupDays=0,MiddleTier="Auto"});GoToTask();}),("Days",0xE787,()=>Zoom(28)),("Weeks",0xE8C0,()=>Zoom(10)),("4 weeks",0xE71F,()=>Zoom(4)),("Fit schedule",0xE9A6,FitSchedule));
        Group(Views,"Navigate",("Fit selection",0xE8A3,FitSelection),("Go to ID",0xE71B,GoToId),("Go to date",0xE787,GoToDate),("Go to task",0xE72A,GoToTask),("Project start",0xE892,()=>Scroll(0)));
        Group(Tasks,"Outline",("Indent",0xE72A,()=>Indent(1)),("Outdent",0xE72B,()=>Indent(-1)),("Fold",0xE70D,Fold));
        Group(Tasks,"Dependencies",("QuickLink",0xE71B,()=>SetLinks(true)),("QuickUnlink",0xE711,()=>SetLinks(false)));
        Group(Tasks,"Progress",new[]{0,25,50,75,100}.Select(p=>(p+"%",0,(Action)(()=>QuickProgress(p)))).ToArray());
        Group(Tasks,"Data",("QuickFilter",0xE71C,FilterDialog),("QuickFind",0xE721,FindTask));
        Group(Projects,"Schedule",("Project information",0xE946,OptionsDialog),("BG holidays",0xE787,HolidayDialog),("Calendar",0xE787,WorkCalendar),("Critical path",0xE945,()=>Configure(Plan.Settings with{Critical=!Plan.Settings.Critical})));
        Group(Projects,"Baseline",("Set baseline",0xE74E,()=>Baseline(false)),("Copy baseline",0xE8C8,()=>{var f=CopyBaselineForm(out var save);f.ShowForm(save);}),("Clear baseline",0xE75C,()=>Baseline(true)));
        Group(Projects,"Dependencies",("Link",0xE71B,()=>SetLinks(true)),("Unlink",0xE711,()=>SetLinks(false)));
        Group(Views,"Outline",("Move up",0xE74A,()=>StepSelection(-1)),("Move down",0xE74B,()=>StepSelection(1)));
        Group(Projects,"Insert",("Insert above",0xE710,()=>EditJob(1,true)));
        Group(Formats,"Chart",("Bar styles",0xE790,Styles),("Show links",0xE71B,()=>Configure(Plan.Settings with{Links=!Plan.Settings.Links})),("Show baseline",0xE9D2,()=>Configure(Plan.Settings with{Baseline=!Plan.Settings.Baseline})));
        Group(Formats,"Grid",("Columns",0xE8A1,Columns),("Default",0xE777,ResetFormat));
        Group(Views,"Outline",("Expand all",0xE70D,()=>FoldAll(false)),("Collapse all",0xE70E,()=>FoldAll(true)),("Show level",0xE8FD,()=>{var f=LevelForm(out var apply);f.ShowForm(apply);}),("Find",0xE721,FindTask));
        Group(HelpBar,"Language",("Български",0xE774,()=>LanguageSwitch(true)),("English",0xE774,()=>LanguageSwitch(false)));
        Group(HelpBar,"Help",("Shortcuts",0xE897,ShowShortcuts));
        Group(HelpBar,"Updates",("Check for updates",0xE895,UpdateCheck),("Previous versions",0xE7A7,Previous),("About",0xE946,About));
        Group(DataPanel,"Copy and paste",("Copy",0xE8C8,CopyRows),("Paste",0xE77F,PasteRows),
            ("Paste cells",0xE8B1,()=>PasteCells(Table.CurrentItem as Row,Table.CurrentColumn?.SortMemberPath)));
        Group(DataPanel,"Selection",("Bulk edit",0xE70F,Bulk),("Link chain",0xE71B,Chain));
        Group(DataPanel,"Rows",("Filter & sort",0xE71C,FilterDialog),("Clear view",0xE894,ClearView));
        Group(DataPanel,"Grid",("Custom fields",0xE8A1,FieldsDialog));
        Group(Formats,"Templates",("Save view",0xE74E,()=>ViewTemplate(true)),("Load view",0xE8DA,()=>ViewTemplate(false)),("Timescale",0xE787,ScaleDialog));
        Group(Files,"Output",("Print",0xE749,()=>Output(false)),("Export PDF",0xE8A5,()=>Output(true)));
        AddPlanningTools();
        Localize();
    }
    void Group(Panel host,string title,params (string Name,int Glyph,Action Action)[] items)
    {
        var line=new StackPanel{Orientation=Orientation.Horizontal};
        foreach(var item in items)
        {
            string key=item.Name switch{"QuickSave"=>"Save","QuickLink"=>"Link","QuickUnlink"=>"Unlink","QuickFilter"=>"Filter & sort","QuickFind"=>"Find",_=>item.Name};
            var content=new StackPanel{Orientation=Orientation.Horizontal};
            if(item.Glyph!=0){
                var icon=new TextBlock{Text=char.ConvertFromUtf32(item.Glyph),FontFamily=new FontFamily("Segoe MDL2 Assets"),FontSize=15,VerticalAlignment=VerticalAlignment.Center};
                if(key is "Delete" or "Milestone")icon.Foreground=key=="Delete"?Brushes.IndianRed:Brushes.DarkOrange;
                content.Children.Add(icon);
            }
            if(key is not ("Complete" or "Fold")){
                var label=new TextBlock{Text=L.Tr(key),VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(item.Glyph==0?0:5,0,0,0)};
                if(host==Tasks&&item.Glyph!=0){
                    label.Tag=key switch{"Save" or "Undo" or "Redo" or "Delete"=>1260,"Indent" or "Outdent" or "Link" or "Unlink"=>1550,"Filter & sort" or "Find"=>1060,_=>0};
                    label.Visibility=Width>=(int)label.Tag?Visibility.Visible:Visibility.Collapsed;
                }
                content.Children.Add(label);
            }
            var b=new Button{Content=content,Style=(Style)FindResource("CommandKey"),Height=33,ToolTip=L.Tr(key)};
            ToolTipService.SetShowOnDisabled(b,true);
            System.Windows.Automation.AutomationProperties.SetName(b,item.Name);
            b.Click+=(_,_)=>Run(item.Action);line.Children.Add(b);buttons[item.Name]=b;
        }
        var divider=new Border{Child=line,BorderThickness=new Thickness(0,0,1,0),Padding=new Thickness(3,0,3,0),VerticalAlignment=VerticalAlignment.Center};
        divider.SetResourceReference(Border.BorderBrushProperty,"Rule");
        host.Children.Add(divider);
    }
    void Enable()
    {
        foreach(string name in new[]{"Edit","Delete","Complete","Go to task"})buttons[name].IsEnabled=Index>=0;
        buttons["Working time"].IsEnabled=buttons["Details"].IsEnabled=Index>=0&&Index<Plan.Rows.Length&&!Plan.Rows[Index].Summary;
        bool linked=false;
        if(Index>=0&&Index<Plan.Jobs.Length)
        {
            int depth=Plan.Jobs[Index].Level+1;
            for(int k=Index;k>=0&&depth>0;k--)if(Plan.Jobs[k].Level<depth)
            {
                if(!string.IsNullOrEmpty(Plan.Jobs[k].Source)){linked=true;break;}
                depth=Plan.Jobs[k].Level;
            }
        }
        buttons["Refresh source"].IsEnabled=buttons["Detach"].IsEnabled=linked;
        buttons["Move up"].IsEnabled=buttons["Move down"].IsEnabled=Index>=0;
        buttons["Undo"].IsEnabled=Plan.CanUndo;buttons["Redo"].IsEnabled=Plan.CanRedo;
        foreach(var name in new[]{"Indent","Outdent","Fold","Link","Unlink","Insert above"})buttons[name].IsEnabled=Index>=0;
        if(Index>=0&&Index<Plan.Rows.Length)
        {
            buttons["Fold"].IsEnabled=Plan.Rows[Index].Summary;
            buttons["Complete"].IsEnabled=buttons["Link"].IsEnabled=buttons["Unlink"].IsEnabled=!Plan.Rows[Index].Summary;
            buttons["Indent"].IsEnabled=Index>0&&Plan.Jobs[Index-1].Level>=Plan.Jobs[Index].Level;
            buttons["Outdent"].IsEnabled=Plan.Jobs[Index].Level>0;
        }
        buttons["Copy"].IsEnabled=buttons["Bulk edit"].IsEnabled=buttons["Complete"].IsEnabled=Selection().Any(r=>!r.Summary);
        buttons["Link chain"].IsEnabled=Selection().Count(r=>!r.Summary)>1;
        buttons["Fit schedule"].IsEnabled=buttons["Print"].IsEnabled=buttons["Export PDF"].IsEnabled=VisibleJobs().Any();
        buttons["Fit selection"].IsEnabled=Table.SelectedItems.Cast<Row>().Any(r=>r.Id>0);
        buttons["Show level"].IsEnabled=buttons["Expand all"].IsEnabled=buttons["Collapse all"].IsEnabled=CanLimitOutline&&Plan.Rows.Any(r=>r.Summary);
        if(!CanLimitOutline)buttons["Fold"].IsEnabled=false;
        if(query!=new Query())
            foreach(string k in new[]{"Move up","Move down","Indent","Outdent"})buttons[k].IsEnabled=false;
        if(Table.SelectedItems.Count>1){
            foreach(string key in new[]{"Edit","Link","Unlink","Fold","Indent","Outdent","Insert above"})buttons[key].IsEnabled=false;
            if(BlockEnd(SelectedIndices())<0)buttons["Move up"].IsEnabled=buttons["Move down"].IsEnabled=false;
        }
        buttons["Details"].IsEnabled=Table.SelectedItems.Count==1&&Index>=0&&Index<Plan.Rows.Length&&!Plan.Rows[Index].Summary;
        buttons["QuickLink"].IsEnabled=buttons["Link"].IsEnabled;
        buttons["QuickUnlink"].IsEnabled=buttons["Unlink"].IsEnabled;
        bool finished=Selection().Any(r=>!r.Summary&&r.Job.ActualFinish!=null);
        foreach(int percent in new[]{0,25,50,75,100})
            buttons[percent+"%"].IsEnabled=buttons["Complete"].IsEnabled&&(!finished||percent==100);
        foreach(var (key,on) in new[]{("Critical path",Plan.Settings.Critical),("Show links",Plan.Settings.Links),("Show baseline",Plan.Settings.Baseline),("English",!L.Bg),("Български",L.Bg),("Hourly",Plan.Settings.ScaleMode=="Hourly"),("Days",Strip.Zoom==28),("Weeks",Strip.Zoom==10),("4 weeks",Strip.Zoom==4)})
            buttons[key].Background=on?(Brush)FindResource("Hover"):Brushes.Transparent;
    }
    internal void JumpBoundary(bool last)
    {
        int pos=last?Table.Items.Count-1:0;
        while(pos>0&&Table.Items[pos] is Row{Id:0})pos--;
        SelectCell(pos,Table.CurrentColumn?.SortMemberPath??"Name");
        GoToTask();
    }
    static readonly (Key Key,string Command,string Arrow)[] OutlineKeys=[
        (Key.Left,"Outdent","←"),(Key.Right,"Indent","→"),(Key.Up,"Move up","↑"),(Key.Down,"Move down","↓")];
    internal bool OutlineShortcut(Key key,ModifierKeys modifiers)
    {
        if(modifiers!=(ModifierKeys.Shift|ModifierKeys.Alt)||busy||editing!=null)return false;
        foreach(var binding in OutlineKeys)if(key==binding.Key){
            var button=buttons[binding.Command];
            if(button.IsEnabled)button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            return true;
        }
        return false;
    }
    void ShowShortcuts()=>ShortcutsForm().ShowDialog();
    internal Form ShortcutsForm()
    {
        var f=new Form(this,"Shortcuts"){Width=Math.Min(660,SystemParameters.WorkArea.Width*.94)};
        var search=f.Text(L.T("Key or action","Клавиш или действие"),"");
        var list=new ListBox{Height=Math.Min(440,SystemParameters.WorkArea.Height*.54)};
        f.Add(list);
        string[] lines=[
            "F1    "+L.Tr("Shortcuts"),"Ctrl+F1    "+L.T("Collapse or expand ribbon","Свий или разгъни лентата"),
            "F5    "+L.T("Show the selected task on the chart","Покажи избраната задача на диаграмата"),
            "Ctrl+G    "+L.Tr("Go to ID"),
            "Ctrl+Home / Ctrl+End    "+L.T("First / last visible task","Първа / последна видима задача"),
            "Ctrl+F    "+L.Tr("Find"),"Ctrl+H    "+L.T("Replace","Замяна"),
            "F3 / Shift+F3    "+L.T("Next / previous match","Следващо / предишно съвпадение"),
            "Insert / Delete    "+L.Tr("Add task")+" / "+L.Tr("Delete"),
            "F2 / Enter    "+L.T("Edit a cell in the table","Редактиране на клетка в таблицата"),
            "Alt+Shift+← / →    "+L.Tr("Outdent")+" / "+L.Tr("Indent"),
            "Alt+Shift+↑ / ↓    "+L.Tr("Move up")+" / "+L.Tr("Move down"),
            "Ctrl+D    "+L.T("Fill down in the selected column","Попълване надолу в избраната колона"),
            "Ctrl+C / Ctrl+V    "+L.Tr("Copy")+" / "+L.Tr("Paste"),
            "Ctrl+Shift+V    "+L.Tr("Paste cells"),
            "Ctrl+Z / Ctrl+Y    "+L.Tr("Undo")+" / "+L.Tr("Redo"),
            "Ctrl+N / Ctrl+O / Ctrl+S    "+L.Tr("New")+" / "+L.Tr("Open")+" / "+L.Tr("Save"),
            "Ctrl+P    "+L.Tr("Print"),
            "Ctrl +/−    "+L.T("Zoom the chart","Мащаб на диаграмата"),
            L.T("Ctrl + mouse wheel    Zoom over the chart","Ctrl + колелце    Мащабиране върху диаграмата"),
            L.T("Hold middle button and drag    Pan the view","Задръж средния бутон и влачи    Преместване на изгледа"),
            L.T("Right-click a column heading    Column settings","Десен клик върху заглавие на колона    Настройки на колоната"),
            L.T("Double-click the pane divider    Reset widths","Двоен клик върху разделителя    Възстановяване на ширините")];
        void Filter(){
            var matches=lines.Where(x=>x.Contains(search.Text.Trim(),StringComparison.CurrentCultureIgnoreCase)).ToArray();
            list.ItemsSource=matches.Length>0?matches:new[]{L.T("No matches","Няма съвпадения")};
            list.ScrollIntoView(list.Items[0]);
        }
        search.TextChanged+=(_,_)=>Filter();Filter();
        f.Hint(L.T("Finish editing a cell before using task shortcuts.","Завършете редактирането на клетката преди командите за задачи."));
        f.Add(new Button{Content=L.Tr("Close"),IsCancel=true,HorizontalAlignment=HorizontalAlignment.Right});
        f.Loaded+=(_,_)=>search.Focus();
        return f;
    }
    void KeyDownHandler(object sender,KeyEventArgs e)
    {
        if(e.Key==Key.F1&&Keyboard.Modifiers==ModifierKeys.Control){ToggleRibbon();e.Handled=true;return;}
        if(e.Key==Key.F1&&Keyboard.Modifiers==ModifierKeys.None&&!busy&&editing==null){
            e.Handled=true;Run(ShowShortcuts);return;
        }
        if(e.OriginalSource is TextBox)return;
        if((Table.IsKeyboardFocusWithin||Chart.IsKeyboardFocusWithin)&&OutlineShortcut(e.Key==Key.System?e.SystemKey:e.Key,Keyboard.Modifiers)){
            e.Handled=true;return;
        }
        if(e.Key==Key.F3&&Keyboard.Modifiers is ModifierKeys.None or ModifierKeys.Shift&&editing==null&&!busy){
            e.Handled=true;Run(()=>RepeatSearch(Keyboard.Modifiers==ModifierKeys.Shift));return;
        }
        if(Keyboard.Modifiers==ModifierKeys.Control&&editing==null&&!busy){
            if(e.Key==Key.H){e.Handled=true;Run(ReplaceDialog);return;}
            if(e.Key==Key.G){e.Handled=true;Run(GoToId);return;}
            if(e.Key is Key.Home or Key.End){e.Handled=true;Run(()=>JumpBoundary(e.Key==Key.End));return;}
            if(e.Key is Key.Add or Key.Subtract or Key.OemPlus or Key.OemMinus){
                e.Handled=true;Run(()=>WheelZoom(e.Key is Key.Add or Key.OemPlus?1:-1,Chart.ActualWidth/2));return;
            }
        }
        if(e.Key==Key.F5&&Keyboard.Modifiers==ModifierKeys.None){e.Handled=true;Run(GoToTask);return;}
        if(e.Key==Key.Enter && !Table.IsKeyboardFocusWithin)return;
        string? command=Keyboard.Modifiers switch{
            ModifierKeys.Control|ModifierKeys.Shift when e.Key==Key.V&&Table.IsKeyboardFocusWithin=>"Paste cells",
            ModifierKeys.Control=>e.Key switch {Key.C=>"Copy",Key.V=>Table.IsKeyboardFocusWithin&&Table.CurrentItem is Row{Id:0}?null:"Paste",Key.P=>"Print",Key.N=>"New",Key.O=>"Open",Key.S=>"Save",Key.Z=>"Undo",Key.Y=>"Redo",Key.F=>"Find",_=>null},
            ModifierKeys.None=>e.Key switch{Key.Insert=>"Add task",Key.Delete=>"Delete",_=>null},_=>null};
        if(command!=null&&buttons[command].IsEnabled){e.Handled=true;buttons[command].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
    }
    void Error(Exception e)=>MessageBox.Show(this,e.GetBaseException().Message,"OrclGANTT",MessageBoxButton.OK,MessageBoxImage.Warning);
    void Run(Action action){if(busy)return;try{action();}catch(Exception e){Error(e);}}
    bool Discard()
    {
        if(!Dirty)return true;
        return MessageBox.Show(this,L.T("Save your changes before continuing?","Да се запишат ли промените?"),"OrclGANTT",MessageBoxButton.YesNoCancel,MessageBoxImage.Question) switch
        { MessageBoxResult.Yes=>Save(false),MessageBoxResult.No=>true,_=>false };
    }
    void FirstTask(object sender,RoutedEventArgs e)=>Run(()=>EditJob(1));
    void OpenProject(object sender,RoutedEventArgs e)=>Run(Open);
    void TrySample(object sender,RoutedEventArgs e)=>Run(Sample);
    void New(){if(Discard())Reset([],null,true,Prefs.Fresh());}
    internal static Job[] Demo()
    {
        var date=Calendar.Work(DateTime.Today);
        Job J(string name,int d,int p,params int[] links)=>new(name,date,d,p,links);
        return [J("Site survey",3,100),J("Concept design",6,60,1),J("Cost estimate",4,50,1),J("Design approval",0,0,2,3),J("Procurement",8,0,4),J("Site preparation",5,0,4),J("Installation",7,0,5,6),J("Handover",0,0,7)];
    }
    void Sample(){if(Discard())Reset(Example(),null,false);}
    internal static Job[] Example()
    {
        var list=Demo().Select((j,i)=>j.Link(j.Edges.Select(e=>e with{Id=e.Id+1}).ToArray()) with{Level=i<4?1:0}).ToList();
        string[] names=["Заснемане","Идеен проект","Количествена сметка","Одобрение","Доставки","Подготовка на обекта","Монтаж","Предаване"];
        if(L.Bg)for(int i=0;i<list.Count;i++)list[i]=list[i] with{Name=names[i]};
        list.Insert(0,new Job(L.T("Design phase","Проектиране"),list[0].Earliest,1,0,[]));
        return list.ToArray();
    }
    internal void Reset(Job[] jobs,string? file,bool clean,Prefs? prefs=null)
    {
        Plan.Set(jobs,true,prefs);ClearRecovery();diskStamp=null;lastSearch="";searchAll=false;
        searchField="Name";searchExact=searchCase=false;
        copiedBar=null;FreezeThrough(null);
        query=new();path=file;saved=clean?Plan.Current:null;Tools.SelectedIndex=1;Refresh(0);if(jobs.Length==0)Scroll((DefaultStart-Strip.Origin).Days*Strip.Zoom-20);else Scroll((Plan.Rows.Min(r=>r.Start)-Strip.Origin).Days*Strip.Zoom-(Plan.Settings.Left switch{"None"=>Strip.Zoom==10?70:Strip.Zoom==28?28:40,"ID"=>70,_=>180}));
    }
    bool Save(bool copy)
    {
        while(true){
        string? dest=path;
        if(copy||dest==null)
        {
            var dialog=new SaveFileDialog{Filter=L.T("OrclGANTT project|*.ogantt","Проект OrclGANTT|*.ogantt"),DefaultExt=".ogantt",FileName=path==null?"Project.ogantt":Path.GetFileName(path)};
            if(dialog.ShowDialog(this)!=true)return false;
            dest=dialog.FileName;
        }
        if(!dest.EndsWith(".ogantt",StringComparison.OrdinalIgnoreCase))throw new IOException(L.T("Use the .ogantt extension.","Използвайте разширение .ogantt."));
        var stamp=Recovery.Stamp(dest);
        if(string.Equals(path,dest,StringComparison.OrdinalIgnoreCase)&&diskStamp!=stamp){
            var answer=MessageBox.Show(this,L.T("File changed outside this window. Yes saves a separate copy. No replaces the file with a backup. Cancel keeps editing.",
                "Файлът е променен извън този прозорец. „Да“ записва отделно копие. „Не“ заменя файла с резервно копие на предходния. „Отказ“ връща към редактиране."),
                L.T("Save conflict","Конфликт при запис"),MessageBoxButton.YesNoCancel,MessageBoxImage.Warning,MessageBoxResult.Cancel);
            if(answer==MessageBoxResult.Cancel)return false;
            if(answer==MessageBoxResult.Yes){copy=true;continue;}
        }
        Store.WriteChecked(dest,Plan.Jobs,Plan.Settings,true,stamp);path=dest;diskStamp=Recovery.Stamp(dest);
        saved=Plan.Current;ClearRecovery();UpdateCaption();Remember(dest);return true;
        }
    }
    void Open()
    {
            var dialog=new OpenFileDialog{Filter=L.T("Schedules|*.ogantt;*.mpp;*.xml|OrclGANTT|*.ogantt|Microsoft Project|*.mpp;*.xml","Графици|*.ogantt;*.mpp;*.xml|OrclGANTT|*.ogantt|Microsoft Project|*.mpp;*.xml")};
            if(dialog.ShowDialog(this)==true)OpenFile(dialog.FileName);
    }
    async void OpenFile(string file)
    {
        try{
            if(!Discard())return;
            bool native=file.EndsWith(".ogantt",StringComparison.OrdinalIgnoreCase);
            busy=true;IsEnabled=false;Cursor=Cursors.Wait;Status.Text=L.T("Opening schedule…","Зареждане…");
            var openedStamp=native?Recovery.Stamp(file):null;
            var (jobs,report)=await System.Threading.Tasks.Task.Run(()=>native?(Store.Load(file),""):Exchange.Review(file));
            IsEnabled=true;Cursor=null;
            if(!native&&!ConfirmExchange(L.T("Import a copy","Импортиране на копие"),report))return;
            Reset(jobs.Jobs,native?file:null,native,jobs.Settings);
            diskStamp=openedStamp;
            if(native)Remember(file);
        }catch(Exception e){Error(e);}
        finally{busy=false;IsEnabled=true;Cursor=null;UpdateCaption();}
    }
    bool ConfirmExchange(string title,string report)
    {
        var f=new Form(this,title){Width=Math.Min(740,SystemParameters.WorkArea.Width*.9)};
        f.Add(new System.Windows.Controls.TextBox{Text=report,IsReadOnly=true,TextWrapping=TextWrapping.Wrap,
            VerticalScrollBarVisibility=System.Windows.Controls.ScrollBarVisibility.Auto,Height=Math.Min(330,SystemParameters.WorkArea.Height*.55),Padding=new Thickness(10)});
        f.ShowForm(()=>{});
        return f.DialogResult==true;
    }
    void Export()
    {
        if(!ConfirmExchange(L.T("Before XML export","Преди износ в XML"),Exchange.ExportReport(Plan.Rows,Plan.Settings)))return;
        var dialog=new SaveFileDialog{Filter=L.T("Project XML|*.xml","Проект XML|*.xml"),DefaultExt=".xml",FileName="Schedule.xml"};
        if(dialog.ShowDialog(this)!=true)return;
        if(!dialog.FileName.EndsWith(".xml",StringComparison.OrdinalIgnoreCase))throw new IOException(L.T("Use the .xml extension.","Използвайте разширение .xml."));
        Exchange.Export(dialog.FileName,Plan.Rows);
        MessageBox.Show(this,L.T("Exported basic task data. Verify durations and progress in the receiving application. Keep the .ogantt file as your master copy.","Експортирани са основните данни. Проверете продължителността и напредъка в другото приложение. Пазете файла .ogantt."),"Project XML");
    }
    void Complete()
    {
        int i=Index;if(i<0)return;
        ApplySelection(j=>j with{Progress=100});
    }
    void Delete()
    {
        int i=Index;
        if(i>=0&&MessageBox.Show(this,L.T("Delete all selected tasks, their children and links?","Изтриване на избраните задачи, подзадачи и връзки?")+"\n"+Plan.Jobs[i].Name,L.Tr("Delete"),MessageBoxButton.YesNo)==MessageBoxResult.Yes)
        {DeleteSelection();Refresh(i);}
    }
    void History(bool forward){int i=Index;Plan.Back(forward);Refresh(i);}
    void UpdateCaption()
    {
        Caption.Text=(path==null?L.T("Untitled","Без име"):Path.GetFileName(path))+(Dirty?L.T("  •  Unsaved","  •  Незапазен"):"");
        if(Plan.Jobs.Any(j=>j.BaseStart!=null))Caption.Text+="   ·   "+L.Tr("Baseline")+" "+Plan.Settings.Slot;
        if(Plan.Settings.ProjectTitle.Length>0)Caption.Text=Plan.Settings.ProjectTitle+"   ·   "+Caption.Text;
        Title=Caption.Text+" — OrclGANTT "+VersionText;
        var rows=Plan.Rows.Where(r=>!r.Summary).ToArray();
        Status.Text=rows.Length==0?L.T("Ready","Готовност"):$"{rows.Length} {L.T("tasks","задачи")}   •   {rows.Count(r=>r.Job.Progress==100)} {L.T("complete","завършени")}   •   {rows.Min(r=>r.Start):dd.MM.yyyy} – {rows.Max(r=>r.Finish):dd.MM.yyyy}";
    }
    internal void Refresh(int i)
    {
        var rows=Plan.Rows;var s=Plan.Settings;
        var shown=query.Show(rows);
        ChartTitle.Text=L.Tr("Gantt Chart")+(s.Hourly||rows.Any(r=>r.ClockStart!=null)?"  ·  "+L.Tr("Hourly"):"");
        ShowViewInfo(shown.Length,rows.Length);

        var start=rows.Length==0?Plan.Settings.ProjectStart??DateTime.Today:rows.Min(Schedule.First);
        int pad=shown.Any(r=>r.Job.Labels is {Left:not ("Default" or "None")})?250:s.Left switch{"None"=>18,"ID"=>70,_=>180};
        Strip.Origin=start.AddDays(-((int)start.DayOfWeek+6-s.FirstDay)%7-7*Math.Ceiling(pad/(7d*s.Zoom)));
        Strip.Layout(s,shown);
        int days=rows.Length==0?0:(rows.Max(Schedule.Last)-Strip.Origin).Days;
        double width=Math.Max(2000,(days+40)*Strip.Zoom+250);
        Table.RowHeight=Strip.Size;Chart.RowHeight=Table.RowHeight;
        DataGridGridLinesVisibility Lines(bool vertical)=>!s.Grid?DataGridGridLinesVisibility.None:
            s.RowLines?(vertical?DataGridGridLinesVisibility.All:DataGridGridLinesVisibility.Horizontal):
            vertical?DataGridGridLinesVisibility.Vertical:DataGridGridLinesVisibility.None;
        Table.GridLinesVisibility=Lines(s.ColumnLines);Chart.GridLinesVisibility=Lines(s.CalendarLines);
        ShowZoom(s.Zoom);
        var lineBrush=Palette.Dark&&s.GridColour=="#CBD6E1"?(Brush)FindResource("Rule"):Palette.BrushOf(s.GridColour);
        Table.HorizontalGridLinesBrush=Table.VerticalGridLinesBrush=Chart.HorizontalGridLinesBrush=Chart.VerticalGridLinesBrush=lineBrush;
        Timeline.Width=width;Scale.Width=width;Scale.InvalidateVisual();
        SetupColumns();
        int blanks=query==new Query()?Math.Min(60,10000-rows.Length):0;
        var empty=new Job("",DateTime.Today,0,0,[]);
        Table.ItemsSource=shown.Concat(Enumerable.Range(1,blanks).Select(k=>new Row(0,empty,DateTime.Today,DateTime.Today){Blank=k})).ToArray();
        Chart.ItemsSource=Table.ItemsSource;
        if(shown.Length==0&&blanks>0){Table.SelectedIndex=0;Table.CurrentCell=new(Table.Items[0],NameColumn);}
        if(shown.Length>0){Table.SelectedItem=shown.FirstOrDefault(r=>r.Id==i+1)??shown.LastOrDefault(r=>r.Id<=i+1)??shown[0];Table.ScrollIntoView(Table.SelectedItem);}
        Legend.Inlines.Clear();
        void Mark(string symbol,string label,string colour)
        {
            Legend.Inlines.Add(new System.Windows.Documents.Run("     "+symbol+" "){Foreground=Palette.Readable(colour)});
            Legend.Inlines.Add(L.Tr(label));
        }
        Mark("▰","Bar",s.Bar);
        if(shown.Any(r=>r.Summary))Mark(s.SummaryShape switch{"Line"=>"─","Rounded"=>"▬",_=>"┏━┓"},"Summary",s.Summary);
        if(s.ProgressStyle!="Hidden")Mark(s.ProgressStyle=="Full"?"▰":"━","Progress",s.Done);
        Mark(s.MilestoneShape switch{"Circle"=>"●","Square"=>"■",_=>"◆"},"Milestone",s.Diamond);
        if(s.Critical)Mark("▰","Critical path",s.CriticalColor);
        if(s.HasBaseline(shown))Mark("━","Baseline",s.BaselineColour);
        if(shown.Any(r=>s.ShowDeadline(r)&&!r.Missed))Mark("▼","Deadline",s.DeadlineColour);
        if(shown.Any(r=>s.ShowDeadline(r)&&r.Missed))Mark("▼","Missed deadline",s.MissedColour);
        if(s.StatusDate!=null)CalendarTag.Text=L.Tr("As of")+"  "+s.StatusDate.Value.ToString("dd.MM.yyyy");
        else if(s.AllDays)CalendarTag.Text=L.Tr("Calendar days");
        else CalendarTag.Text=L.T("WORKDAYS  ","РАБОТНИ ДНИ  ")+string.Join(" ",s.Week.Select((c,n)=>c=='1'?(n+1).ToString():"·"));
        CalendarTag.ToolTip=CalendarTag.Text;VersionTag.ToolTip=CalendarTag.Text;
        UpdateCaption();Enable();
    }
    internal void Zoom(int n){Configure(Plan.Settings with{Zoom=n,ScaleMode="Auto",GroupDays=0,MiddleTier="Auto"});GoToTask();}
    static T? Ancestor<T>(DependencyObject? o) where T:DependencyObject
    {
        while(o!=null){if(o is T t)return t;o=o is Visual?VisualTreeHelper.GetParent(o):LogicalTreeHelper.GetParent(o);}return null;
    }
    internal static T? Find<T>(DependencyObject o) where T:DependencyObject
    {
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(o);i++)
        {var child=VisualTreeHelper.GetChild(o,i);if(child is T t)return t;if(Find<T>(child) is T nested)return nested;}
        return null;
    }

    void GoToTask(){if(Index>=0)Scroll((Plan.Rows[Index].Start-Strip.Origin).Days*Strip.Zoom-50);}
    void GoToId()
    {
        var f=new Form(this,"Go to ID");
        var number=f.Text(L.T("Task ID","Номер на задача"),Index<0?"":(Index+1).ToString());
        f.Hint(L.T("Ctrl+G selects a visible task and shows its bar. Filters and sorting stay unchanged.",
            "Ctrl+G избира видима задача и показва лентата ѝ. Филтрите и сортирането се запазват."));
        f.Loaded+=(_,_)=>{number.Focus();number.SelectAll();};
        int position=-1;
        f.ShowForm(()=>position=PositionById(number.Text,Table.Items.Cast<Row>()));
        if(f.DialogResult==true)JumpToPosition(position);
    }
    internal static int PositionById(string input,IEnumerable<Row> shown)
    {
        if(!int.TryParse(input.Trim(),System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out int id)||id<1)
            throw new FormatException(L.T("Enter a positive task number.","Въведете положителен номер на задача."));
        int pos=0;
        foreach(var row in shown){if(row.Id==id)return pos;pos++;}
        throw new FormatException(L.T("Task missing or hidden. Check filters and collapsed groups.",
            "Задачата липсва или е скрита. Проверете филтрите и свитите групи."));
    }
    internal void JumpToPosition(int position){SelectCell(position,"Name");GoToTask();}
}
