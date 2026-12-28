using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace OrclGANTT;
public partial class MainWindow
{
    bool selectingChain;
    (string Colour,BarLabels? Labels)? copiedBar;
    internal void CopyBar(Job source)
    {
        copiedBar=(source.Color,source.Labels);
        Status.Text=L.T("Bar formatting copied","Копиран формат на лента")+" · "+source.Name;
    }
    internal void PasteBar()
    {
        if(copiedBar is not {} style)return;
        UpdateSelectedJobs(Selection().Select(r=>r.Id).ToHashSet(),j=>j with{Color=style.Colour,Labels=style.Labels});
    }
    internal static HashSet<int> ChainIds(Row[] rows,int id,bool before,bool after)
    {
        var result=new HashSet<int>{id};
        void Visit(bool backwards){
            var pending=new Stack<int>();
            pending.Push(id);
            while(pending.TryPop(out int current)){
                var r=rows[current-1];
                foreach(int next in backwards?r.Job.Edges.Select(e=>e.Id):r.Successors)
                    if(result.Add(next))pending.Push(next);
            }
        }
        if(before)Visit(true);
        if(after)Visit(false);
        return result;
    }
    internal void SelectChain(int id,bool before,bool after)
    {
        var ids=ChainIds(Plan.Rows,id,before,after);
        selectingChain=true;
        try{
            Table.SelectedItems.Clear();
            foreach(var r in VisibleJobs())if(ids.Contains(r.Id))Table.SelectedItems.Add(r);
        }finally{selectingChain=false;Enable();SelectionTip();}
        int hidden=ids.Count-Table.SelectedItems.Count;
        if(hidden>0)Status.Text=L.T("Hidden linked tasks skipped","Пропуснати скрити свързани задачи")+" · "+hidden;
    }
    void InstallMenus()
    {
        foreach(var pane in new[]{Table,Chart})
        {
            pane.PreviewMouseRightButtonDown+=(_,e)=>{
                if(Ancestor<ScrollBar>(e.OriginalSource as DependencyObject)==null)e.Handled=true;
            };
            pane.PreviewMouseRightButtonUp+=(_,e)=>{
                if(busy||editing!=null||panning!=null||gesture!=null)return;
                var source=e.OriginalSource as DependencyObject;
                if(Ancestor<ScrollBar>(source)!=null)return;
                e.Handled=true;
                Run(()=>{
                    var header=Ancestor<DataGridColumnHeader>(source);
                    var cell=Ancestor<DataGridCell>(source);
                    var row=Ancestor<DataGridRow>(source)?.Item as Row;
                    bool chart=pane==Chart;
                    var strip=chart&&cell!=null?Find<Strip>(cell):null;
                    bool bar=strip!=null&&strip.HitBar(e.GetPosition(strip),out bool _);
                    var links=strip!=null&&!bar?strip.HitLinks(e.GetPosition(strip)).Distinct().ToArray():[];
                    var menu=links.Length>0?LinkMenu(links):BuildMenu(chart,header!=null,header?.Column??cell?.Column,row,bar,e.GetPosition(Chart).X);
                    menu.PlacementTarget=pane;
                    menu.Placement=PlacementMode.MousePoint;
                    menu.IsOpen=true;
                });
            };
        }
    }

    internal ContextMenu BuildMenu(bool chart,bool heading,DataGridColumn? column,Row? row,bool bar,double x)
    {
        var menu=new ContextMenu{MinWidth=195};
        MenuItem Add(string label,Action action,ItemsControl? parent=null,bool enabled=true)
        {
            var item=new MenuItem{Header=label,IsEnabled=enabled};
            item.Click+=(_,_)=>Run(action);
            (parent??menu).Items.Add(item);
            return item;
        }
        MenuItem Sub(string label)
        {
            var item=new MenuItem{Header=label};
            menu.Items.Add(item);
            return item;
        }
        void Line()=>menu.Items.Add(new Separator());
        void Commands(ItemsControl parent,params string[] names)
        {
            foreach(var name in names)
            {
                var b=buttons[name];
                var item=Add(L.Tr(name),()=>{if(b.IsEnabled)b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));},parent,b.IsEnabled);
                foreach(var binding in OutlineKeys)if(binding.Command==name)item.InputGestureText="Alt+Shift+"+binding.Arrow;
                if(name is "Show links" or "Show baseline" or "Critical path")
                    item.IsChecked=name=="Show links"?Plan.Settings.Links:name=="Show baseline"?Plan.Settings.Baseline:Plan.Settings.Critical;
            }
        }
        void ZoomMenu(ItemsControl parent)
        {
            Add(L.T("Zoom in","Увеличаване"),()=>WheelZoom(1,x),parent);
            Add(L.T("Zoom out","Намаляване"),()=>WheelZoom(-1,x),parent);
            Commands(parent,"Hourly","Days","Weeks","4 weeks","Fit schedule","Fit selection","Timescale");
        }
        void CopyTableMenu()
        {
            var copy=Sub(L.T("Copy table for Excel","Копирай таблица за Excel"));
            bool selected=Table.SelectedItems.Cast<Row>().Any(r=>r.Id>0);
            Add(L.T("Selected rows with headers","Избрани редове със заглавия"),()=>CopyTable(true,true),copy,selected);
            Add(L.T("Selected rows only","Само избраните редове"),()=>CopyTable(true,false),copy,selected);
            copy.Items.Add(new Separator());
            Add(L.T("Visible rows with headers","Видими редове със заглавия"),()=>CopyTable(false,true),copy);
            Add(L.T("Visible rows only","Само видимите редове"),()=>CopyTable(false,false),copy);
            copy.IsEnabled=VisibleJobs().Any();
        }
        void GridMenu()
        {
            Commands(menu,"Columns","Custom fields","Filter & sort","Clear view");
            Add(L.T("Replace text…","Замяна на текст…"),ReplaceDialog,null,Plan.Rows.Length>0).InputGestureText="Ctrl+H";
            CopyTableMenu();
            var filters=Sub(L.T("Saved filters","Запазени филтри"));
            Add(L.T("Save current filter…","Запази текущия филтър…"),()=>{var f=SaveFilterForm(out var apply);f.ShowForm(apply);},filters,query!=new Query());
            if(Plan.Settings.NamedFilters.Count>0){
                var remove=new MenuItem{Header=L.T("Remove saved filter","Премахни запазен филтър")};
                filters.Items.Add(remove);filters.Items.Add(new Separator());
                foreach(var (name,filter) in Plan.Settings.NamedFilters.OrderBy(p=>p.Key)){
                    string title=name.Replace("_","__");
                    var resolved=filter.ResolvePeriod(Plan.Settings.CurrentDate??DateTime.Today);
                    var item=Add(title,()=>ApplyView(filter),filters);
                    item.IsChecked=query==resolved;
                    item.ToolTip=new TextBlock{Text=ViewDescription(resolved),TextWrapping=TextWrapping.Wrap,MaxWidth=390};
                    Add(title,()=>RemoveFilter(name),remove);
                }
            }
            var tables=Sub(L.T("Tables","Таблици"));
            foreach(var (id,title) in new[]{(4,L.T("Entry table","Въвеждане")),(1,L.Tr("Schedule table")),(0,L.Tr("Tracking table")),
                (5,L.T("Variance table","Отклонения")),(3,L.Tr("Deadline table")),(2,L.Tr("Cost table"))})
                Add(title,()=>Preset(id),tables).IsChecked=Plan.Settings.Columns==PresetColumns(id);
            tables.Items.Add(new Separator());
            Add(L.T("Save current table…","Запази текущата таблица…"),()=>{var form=SaveTableForm(out var save);form.ShowForm(save);},tables);
            Add(L.T("Import table from view…","Внеси таблица от изглед…"),()=>ViewTemplate(false,true),tables);
            Add(L.T("Manage tables…","Управление на таблици…"),()=>{var form=ManageTables(out var save);form.ShowForm(save);},tables,Plan.Settings.NamedTables.Count>0);
            foreach(var pair in Plan.Settings.NamedTables.OrderBy(p=>p.Key))
                Add(pair.Key.Replace("_","__"),()=>LoadNamedTable(pair.Key),tables).IsChecked=pair.Value==Plan.Settings.Columns;
        }
        var key=column?.SortMemberPath??"";
        if(heading&&!chart)
        {
            if(column!=null&&column!=Table.Columns[0])
            {
                var columns=Fields.Parse(Plan.Settings.Columns);
                int pos=columns.FindIndex(c=>c.Key==key);
                void Apply()=>Configure(Plan.Settings with{Columns=string.Join(",",columns.Select(c=>c.Key+":"+c.Width))});
                Add(L.T("Column properties…","Свойства на колоната…"),()=>{var form=ColumnProperties(key,out var save);form.ShowForm(save);});
                var insert=Sub(L.T("Insert column","Вмъкване на колона"));
                foreach(string field in Fields.All.Where(k=>columns.All(c=>c.Key!=k)).OrderBy(Header))
                    Add(Header(field),()=>{columns.Insert(pos,(field,110));Apply();},insert);
                insert.IsEnabled=insert.HasItems;
                Add(L.T("Hide column","Скриване на колона"),()=>{columns.RemoveAt(pos);Apply();},null,key!="Name");
                Add(L.T("Move column left","Премести колоната наляво"),()=>MoveColumn(key,-1),null,pos>0);
                Add(L.T("Move column right","Премести колоната надясно"),()=>MoveColumn(key,1),null,pos<columns.Count-1);
                Add(L.T("AutoFit column","Автоматична ширина на колоната"),()=>FitColumns(key));
                Line();
                void Sort(bool desc){query=query.Then==key?query with{Sort=key,Desc=desc,Then="None",ThenDesc=false}:query with{Sort=key,Desc=desc};Refresh(Index);}
                Add(L.T("Sort ascending","Възходящо сортиране"),()=>Sort(false));
                Add(L.T("Sort descending","Низходящо сортиране"),()=>Sort(true));
                Add(L.T("Filter by value…","Филтър по стойност…"),()=>{var f=ValueFilter(key,out var apply);f.ShowForm(apply);},null,Plan.Rows.Length>0);
                Line();
            }
            Add(L.T("AutoFit all columns","Автоматична ширина на всички колони"),()=>FitColumns(null));
            Add(L.T("Grid settings…","Настройки на мрежата…"),EditGrid);
            Add(L.T("Task text styles…","Стилове на текста на задачите…"),()=>{var f=TaskTextForm(out var apply);f.ShowForm(apply);});
            var clear=Sub(L.T("Clear filters or sorting","Изчистване на филтри или сортиране"));
            Add(L.T("Clear filters only","Само филтрите"),()=>ApplyView(query.WithoutFilters()),clear,query.WithoutFilters()!=query);
            Add(L.T("Clear sorting only","Само сортирането"),()=>ApplyView(query.WithoutSort()),clear,query.WithoutSort()!=query);
            clear.Items.Add(new Separator());
            Add(L.T("Clear value filter","Изчисти филтъра по стойност"),()=>ApplyView(query with{Field="Name",Term="",Exact=false,Exclude=false}),clear,query.Exact||query.Term!="");
            Add(L.T("Clear date filter","Изчисти филтъра по дата"),()=>ApplyView(query with{From=null,Through=null,DateField="Overlap"}),clear,query.From!=null||query.Through!=null);
            Add(L.T("Clear status filter","Изчисти филтъра по статус"),()=>ApplyView(query with{Status="All"}),clear,query.Status!="All");
            clear.IsEnabled=query!=new Query();
            var freeze=Sub(L.T("Freeze columns","Фиксиране на колони"));
            if(column!=null&&column!=Table.Columns[0])
                Add(L.T("Through this column","До тази колона включително"),()=>FreezeThrough(key),freeze).IsChecked=freezeThrough==key;
            Add(L.T("Row numbers only","Само номерата на редовете"),()=>FreezeThrough(""),freeze).IsChecked=freezeThrough=="";
            Add(L.T("Automatic","Автоматично"),()=>FreezeThrough(null),freeze).IsChecked=freezeThrough==null;
            freeze.ToolTip=L.T("For this project session. Narrow panes freeze fewer columns.","За текущата сесия на проекта. При тесен панел се фиксират по-малко колони.");
            GridMenu();
            return menu;
        }
        if(chart&&!bar)
        {
            if(heading){
                ZoomMenu(menu);Line();
                Commands(menu,"Go to date","Calendar","BG holidays","Project information");
            }else{
                Commands(menu,"Bar styles","Timescale");
                ZoomMenu(Sub(L.T("Zoom","Мащаб")));
                Line();
                Add(L.Tr("Grid lines"),()=>Configure(Plan.Settings with{Grid=!Plan.Settings.Grid})).IsChecked=Plan.Settings.Grid;
                Add(L.T("Grid settings…","Настройки на мрежата…"),EditGrid);
                Add(L.Tr("Weekends"),()=>Configure(Plan.Settings with{Shade=!Plan.Settings.Shade})).IsChecked=Plan.Settings.Shade;
                Add(L.Tr("Today line"),()=>Configure(Plan.Settings with{Today=!Plan.Settings.Today})).IsChecked=Plan.Settings.Today;
                Add(L.T("Date line styles…","Стил на линиите за дати…"),()=>{var form=DateLines(out var save);form.ShowForm(save);});
                Add(L.T("Baseline bars…","Ленти на базовия план…"),()=>{var form=BaselineBars(out var save);form.ShowForm(save);});
                Add(L.T("Deadline markers…","Маркери за срокове…"),()=>{var form=MarkerForm(out var save);form.ShowForm(save);});
                Add(L.T("Dependency arrows…","Стрелки на връзките…"),()=>{var form=LinkStyles(out var save);form.ShowForm(save);});
                Commands(menu,"Show links","Show baseline","Critical path");
                Line();Commands(menu,"Project start","Go to date","Go to task","Add task","Milestone");
            }
            return menu;
        }
        if(row==null||row.Id==0)
        {
            if(row!=null)Add(L.T("Type task name","Въвеждане на задача"),()=>{SelectCell(Table.Items.IndexOf(row),"Name");BeginCell(null);});
            Commands(menu,"Add task","Milestone","Recurring","Paste");
            Line();GridMenu();
            return menu;
        }
        if(!Table.SelectedItems.Contains(row))Table.SelectedItem=row;
        Enable();
        bool single=Table.SelectedItems.Count==1;
        if(!chart&&!single&&FillField(key)&&Selection().Count(r=>!r.Summary)>1){
            var fill=Sub(L.T("Fill selected tasks","Запълни избраните задачи"));
            Add(L.T("Down from first task","Надолу от първата задача"),()=>FillSelection(key,false),fill).InputGestureText="Ctrl+D";
            Add(L.T("Up from last task","Нагоре от последната задача"),()=>FillSelection(key,true),fill);
            fill.ToolTip=ColumnTitle(key)+" · "+L.T("In visible order, skipping summary rows.","По реда на екрана, без обобщаващите редове.");
        }
        if(!bar&&key!=""&&single)
        {
            if(Writable(row,key))Add(L.T("Edit cell","Редактиране на клетката"),()=>{SelectCell(Table.Items.IndexOf(row),key);BeginCell(null);});
            Add(L.T("Copy cell","Копиране на клетката"),()=>Clipboard.SetText(row.Text(key)));
            Add(L.Tr("Paste cells")+"    Ctrl+Shift+V",()=>PasteCells(row,key));
            if(Writable(row,key))Add(L.T("Paste into cell","Поставяне в клетката"),()=>{
                if(Clipboard.ContainsText())Commit(row.Id-1,key,Clipboard.GetText().TrimEnd('\r','\n'));
            });
            if(column!=Table.Columns[0]){
                Add(L.T("Filter by exact value","Филтър по точна стойност"),()=>ApplyView(query with{Field=key,Term=row.Text(key),Exact=true,Exclude=false}));
                Add(L.T("Exclude this value","Изключи тази стойност"),()=>ApplyView(query with{Field=key,Term=row.Text(key),Exact=true,Exclude=true}));
            }
            if(row.Text(key)!="")Add(L.T("Filter by text containing this value","Филтър по съдържание"),()=>{
                query=query with{Field=key,Term=row.Text(key),Exact=false,Exclude=false};Refresh(Index);
            });
            Line();
        }
        if(single)
        {
            Add(L.T("Task information…","Данни за задачата…"),()=>OpenDetails(row));
            Add(L.T("Task notes…","Бележки по задачата…"),()=>EditJob(-1,notesOnly:true));
            if(row.Job.Edges.Length+row.Successors.Length>0){
                var related=Sub(L.T("Go to linked task","Към свързана задача"));
                var visible=VisibleJobs().Select(r=>r.Id).ToHashSet();
                void Target(int id,Edge edge,bool before){
                    var task=Plan.Rows[id-1];
                    string name=task.Job.Name.Replace('\r',' ').Replace('\n',' ');
                    string type=edge.Lag==0?edge.Type:edge.ToString()[edge.Id.ToString().Length..];
                    string direction=before?L.T("Predecessor","Предшественик"):L.T("Successor","Следваща задача");
                    string hidden=visible.Contains(id)?"":L.T(" (hidden)"," (скрита)");
                    var item=Add($"{direction}  #{id}  ·  {type}{hidden}   "+(name.Length>38?name[..37]+"…":name).Replace("_","__"),
                        ()=>JumpToPosition(PositionById(id.ToString(),Table.Items.Cast<Row>())),related,visible.Contains(id));
                    item.ToolTip=visible.Contains(id)?name:L.T("Clear filters or expand groups first.","Първо изчистете филтрите или разгънете групите.");
                    ToolTipService.SetShowOnDisabled(item,true);
                }
                foreach(var edge in row.Job.Edges)Target(edge.Id,edge,true);
                if(row.Job.Edges.Length>0&&row.Successors.Length>0)related.Items.Add(new Separator());
                foreach(int id in row.Successors.Distinct())
                    foreach(var edge in Plan.Rows[id-1].Job.Edges.Where(e=>e.Id==row.Id))Target(id,edge,false);
                var chain=Sub(L.T("Select dependency chain","Избор на верига от задачи"));
                Add(L.T("All predecessors","Всички предшественици"),()=>SelectChain(row.Id,true,false),chain,row.Job.Edges.Length>0);
                Add(L.T("All successors","Всички следващи задачи"),()=>SelectChain(row.Id,false,true),chain,row.Successors.Length>0);
                Add(L.T("Both directions","В двете посоки"),()=>SelectChain(row.Id,true,true),chain);
                chain.ToolTip=L.T("Includes this task and visible linked tasks.","Включва тази задача и видимите свързани задачи.");
            }
            if(!row.Summary)
            {
                Commands(menu,"Details","Working time");
                Add(L.T("Split task…","Разделяне на задача…"),()=>SplitTask(row),null,row.Job.Days>1);
            }else Commands(menu,"Fold");
        }else{
            Commands(menu,"Bulk edit","Link chain");
            var group=Selection().Where(r=>!r.Summary).ToArray();
            if(group.Length>=2){
                var parallel=Sub(L.T("Link parallel tasks","Свързване на паралелни задачи"));
                Add($"#{group[0].Id} → "+L.T("all others","всички останали"),()=>LinkGroup(1),parallel);
                Add(L.T("All others","Всички останали")+$" → #{group[^1].Id}",()=>LinkGroup(-1),parallel);
                int count=InternalLinks(false);
                Add(L.T("Unlink selected tasks","Премахни връзките в избора")+$" ({count})",()=>InternalLinks(true),null,count>0)
                    .ToolTip=L.T("Only removes links with both tasks selected.","Премахва само връзки между две избрани задачи.");
                parallel.ToolTip=L.T("By task ID. Adds finish-to-start links and keeps existing links.","По номер на задача. Добавя връзки край към начало и запазва съществуващите.");
            }
        }
        if(single)Add(L.T("Format bar…","Формат на лентата…"),()=>BarColour(row));
        else if(Selection().Length>1){
            Add(L.T("Colour selected bars…","Цвят на избраните ленти…"),()=>{var form=BulkColour(out var save);form.ShowForm(save);});
            Add(L.T("Label selected bars…","Надписи на избраните ленти…"),()=>{var form=BulkLabels(out var save);form.ShowForm(save);});
        }
        var format=Sub(L.T("Copy or paste bar format","Копиране на формат на лента"));
        Add(L.T("Copy bar format","Копирай формат"),()=>CopyBar(row.Job),format,single);
        Add(L.T("Paste bar format","Постави формат"),PasteBar,format,copiedBar!=null&&Selection().Length>0);
        format.ToolTip=L.T("Copies only the individual colour and labels within this project.","Копира само индивидуалния цвят и надписите в този проект.");
        if(bar)Commands(menu,"Bar styles");
        else Commands(menu,"Go to task");
        Commands(menu,"Fit selection","Complete");
        var editableRows=Selection().Where(r=>!r.Summary).ToArray();
        if(editableRows.Length>0){
            Add(L.T("Set deadline…","Задай краен срок…"),()=>{var form=DeadlineForm(out var save);form.ShowForm(save);});
            var progress=Sub(L.T("Set progress","Задай напредък"));
            bool finished=editableRows.Any(r=>r.Job.ActualFinish!=null);
            foreach(int percent in new[]{0,25,50,75,100}){
                var choice=Add(percent+"%",()=>QuickProgress(percent),progress,!finished||percent==100);
                choice.IsChecked=editableRows.All(r=>r.Job.Progress==percent);
                if(!choice.IsEnabled){
                    choice.ToolTip=L.T("An actual finish date requires 100% progress.","При фактическа крайна дата напредъкът трябва да е 100%.");
                    ToolTipService.SetShowOnDisabled(choice,true);
                }
            }
        }
        Line();
        if(single&&!row.Summary)Commands(menu,"Link","Unlink");
        if(single)Commands(Sub(L.Tr("Outline")),"Indent","Outdent","Move up","Move down","Expand all","Collapse all","Show level");
        else Commands(menu,"Move up","Move down");
        if(single&&buttons["Detach"].IsEnabled)Commands(menu,"Refresh source","Detach");
        var insertion=Sub(L.Tr("Insert"));
        Commands(insertion,"Insert above");
        if(single)
        {
            bool editable=query==new Query()&&!buttons["Detach"].IsEnabled;
            Add(L.T("Insert below","Вмъкни отдолу"),()=>EditJob(1,true,true),insertion,editable);
            if(!row.Summary)Add(L.T("Duplicate task","Дублирай задачата"),()=>Refresh(Plan.DuplicateTask(row.Id-1)),insertion,editable);
        }
        Commands(insertion,"Add task","Milestone","Recurring");
        Line();
        Commands(menu,"Copy","Paste","Delete");
        if(!chart)CopyTableMenu();
        if(!bar)Commands(Sub(L.Tr("Grid")),"Columns","Filter & sort","Clear view");
        return menu;
    }

    internal Form ArrowEditor(int from,int to,out Action apply)
    {
        var job=Plan.Jobs[to-1];
        var edge=job.Edges.Single(e=>e.Id==from);
        var form=new Form(this,L.T("Edit link","Промяна на връзка"));
        form.Hint($"#{from}  {Plan.Jobs[from-1].Name}  →  #{to}  {job.Name}");
        string[] types=["FS","SS","FF","SF"];
        string[] names=[L.T("FS · Finish to start","FS · Край към начало"),L.T("SS · Start to start","SS · Начало към начало"),
            L.T("FF · Finish to finish","FF · Край към край"),L.T("SF · Start to finish","SF · Начало към край")];
        var type=form.Pick(L.T("Type","Тип"),names[Array.IndexOf(types,edge.Type)],names);
        var lag=form.Text(L.T("Lag","Отместване"),edge.Lag.ToString());
        var unit=form.Pick(L.T("Unit","Единица"),edge.Percentage?"%":edge.HourLag?"Hours":"Days",["Days","%","Hours"]);
        form.Hint(L.T("Use a negative value for lead time. Percentages refer to the predecessor duration.",
            "За изпреварване използвайте отрицателна стойност. Процентът е от продължителността на предшественика."));
        form.Loaded+=(_,_)=>{lag.Focus();lag.SelectAll();};
        apply=()=>{
            var value=new LinkEntry{Id=from,Type=types[type.SelectedIndex],Offset=lag.Text,Unit=L.Tr((string)unit.SelectedValue)}.Value();
            if(value==edge)return;
            Plan.Change(to-1,job.Link(job.Edges.Select(e=>e.Id==from?value:e).ToArray()));Refresh(to-1);
        };
        return form;
    }
    internal ContextMenu LinkMenu((int From,int To)[] links)
    {
        var menu=new ContextMenu();
        var visible=VisibleJobs().Select(r=>r.Id).ToHashSet();
        foreach(var (from,to) in links.Distinct())
        {
            var job=Plan.Jobs[to-1];
            var edge=job.Edges.First(e=>e.Id==from);
            string title=$"{from} → {to}   {edge.Type}";
            var edit=new MenuItem{Header=L.T("Edit link","Промяна на връзка")+"   "+title};
            edit.Click+=(_,_)=>Run(()=>{
                var form=ArrowEditor(from,to,out var save);form.ShowForm(save);
            });
            var remove=new MenuItem{Header=L.T("Remove link","Премахване на връзка")+"   "+title};
            remove.Click+=(_,_)=>Run(()=>{Plan.Change(to-1,job.Link(job.Edges.Where(e=>e.Id!=from).ToArray()));Refresh(to-1);});
            if(menu.HasItems)menu.Items.Add(new Separator());
            menu.Items.Add(edit);menu.Items.Add(remove);
            void Jump(int id,string direction)
            {
                string name=Plan.Jobs[id-1].Name.Replace('\r',' ').Replace('\n',' ');
                var target=new MenuItem{Header=direction+$"  #{id}  ·  "+(name.Length>36?name[..35]+"…":name).Replace("_","__"),
                    IsEnabled=visible.Contains(id),ToolTip=name};
                target.Click+=(_,_)=>Run(()=>JumpToPosition(PositionById(id.ToString(),Table.Items.Cast<Row>())));
                menu.Items.Add(target);
            }
            Jump(from,L.T("Go to predecessor","Към предшественик"));
            Jump(to,L.T("Go to successor","Към следваща задача"));
        }
        return menu;
    }

    void SplitTask(Row row)
    {
        var form=new Form(this,"Split");
        form.Hint(L.T("For whole-day tasks, Alt-drag from the first paused day to the resume date. Alt-drag a gap to move it or drag it to the start to join. Esc cancels.","При задачи в цели дни задръжте Alt и влачете от първия ден на паузата до подновяването. С Alt преместете паузата или я изтеглете до началото за съединяване. Esc отменя."));
        form.Hint(row.Job.Name);
        var breaks=form.Text("Split",string.Join(", ",row.Job.Pauses.Select(p=>$"{p.After}+{p.Gap}")));
        form.Hint(L.T("2+3 pauses work for three days after day two. Separate breaks with commas. Clear to remove breaks.","2+3 прекъсва работата за три дни след втория ден. Разделете прекъсванията със запетая. Изчистете полето за премахване."));
        form.ShowForm(()=>{Plan.Change(row.Id-1,row.Job with{Pauses=Schedule.ParseBreaks(breaks.Text)});Refresh(row.Id-1);});
    }

    internal Form DeadlineForm(out Action apply)
    {
        var rows=Selection().Where(r=>!r.Summary).ToArray();
        var ids=rows.Select(r=>r.Id).ToHashSet();
        var dates=rows.Select(r=>r.Job.Deadline).Distinct().ToArray();
        var f=new Form(this,L.T("Set deadline","Задай краен срок"));
        f.Hint(L.T("Tasks excluding summaries","Задачи без обобщения")+" · "+ids.Count);
        if(dates.Length>1)f.Hint(L.T("Selected tasks have different deadlines.","Избраните задачи са с различни крайни срокове."));
        string[] modes=[L.T("Fixed date","Фиксирана дата"),L.Tr("Start"),L.Tr("Finish")];
        var basis=f.Pick(L.T("Based on","Спрямо"),modes[0],modes);
        var date=f.Field("Deadline",new DatePicker{SelectedDate=dates.Length==1?dates[0]:null});
        var offset=f.Text(L.T("Calendar days (+/−)","Календарни дни (+/−)"),"0");
        var clear=f.Check(L.T("Remove deadline","Премахни крайния срок"),false);
        void Mode(){
            basis.IsEnabled=clear.IsChecked!=true;
            date.IsEnabled=basis.IsEnabled&&basis.SelectedIndex==0;
            offset.IsEnabled=basis.IsEnabled&&basis.SelectedIndex>0;
        }
        clear.Checked+=(_,_)=>Mode();clear.Unchecked+=(_,_)=>Mode();basis.SelectionChanged+=(_,_)=>Mode();Mode();
        f.Hint(L.T("Offsets are applied once to each task and become fixed dates.","Отместването се прилага еднократно за всяка задача и записва фиксирана дата."));
        f.Hint(L.T("A deadline flags late tasks without moving their scheduled dates.","Крайният срок отбелязва закъсненията, без да променя планираните дати."));
        apply=()=>{
            if(offset.IsEnabled){
                if(!int.TryParse(offset.Text,out int days)||days is < -36500 or > 36500)
                    throw new FormatException(L.T("Enter whole days from -36500 to 36500.","Въведете цели дни от -36500 до 36500."));
                UpdateSelectedJobs(ids,(j,id)=>j with{Deadline=(basis.SelectedIndex==1?Plan.Rows[id-1].Start:Plan.Rows[id-1].Finish).Date.AddDays(days)});
                return;
            }
            DateTime? value=clear.IsChecked==true?null:date.SelectedDate??throw new FormatException(L.T("Choose a deadline or select Remove deadline.","Изберете дата или отбележете премахване на крайния срок."));
            UpdateSelectedJobs(ids,j=>j with{Deadline=value});
        };
        return f;
    }
    void EditGrid(){var f=GridForm(out var apply);f.ShowForm(apply);}
    internal Form TaskTextForm(out Action apply)
    {
        var s=Plan.Settings;
        var f=new Form(this,L.T("Task text styles","Стилове на текста на задачите"));
        var summary=f.Text("Summary",s.SummaryText.Colour);
        var bold=f.Check(L.T("Bold summaries","Удебелени обобщения"),s.SummaryText.Bold);
        var milestone=f.Text("Milestone",s.MilestoneText.Colour);
        var strong=f.Check(L.T("Bold milestones","Удебелени етапи"),s.MilestoneText.Bold);
        string[] labels=[L.T("Off","Изключено"),L.T("Critical tasks","Критични задачи"),L.Tr("Missed deadline"),L.Tr("Overdue"),L.Tr("Delayed"),L.T("Completed tasks","Завършени задачи")];
        var condition=f.Pick(L.T("Highlight","Открояване"),labels[Array.IndexOf(Prefs.EmphasisRules,s.Emphasis)],labels);
        var accent=f.Text(L.T("Highlight colour","Цвят за открояване"),s.HighlightText.Colour);
        var thick=f.Check(L.T("Bold highlights","Удебелено открояване"),s.HighlightText.Bold);
        f.Hint(L.T("Highlighting overrides milestone text and skips summaries.","Открояването замества стила на етапите и пропуска обобщенията."));
        f.Hint(L.T("Use #RRGGBB text colours for the table and printout. Bar labels are separate.",
            "Цветове на текста в таблицата и при печат във формат #RRGGBB. Надписите по лентите се настройват отделно."));
        apply=()=>{
            var next=s with{SummaryText=new(summary.Text.Trim(),bold.IsChecked==true),MilestoneText=new(milestone.Text.Trim(),strong.IsChecked==true),
                Emphasis=Prefs.EmphasisRules[condition.SelectedIndex],HighlightText=new(accent.Text.Trim(),thick.IsChecked==true)};
            next.Validate();if(next!=s)Configure(next);
        };
        return f;
    }
    internal Form GridForm(out Action apply)
    {
        var s=Plan.Settings;
        var f=new Form(this,L.T("Grid settings","Настройки на мрежата"));
        var grid=f.Check("Grid lines",s.Grid);
        var rows=f.Check(L.T("Rows in both panes","Редове в двата панела"),s.RowLines);
        var table=f.Check(L.T("Table columns","Колони на таблицата"),s.ColumnLines);
        var calendar=f.Check(L.T("Calendar intervals","Интервали на календара"),s.CalendarLines);
        var colour=f.Text(L.T("Colour (#RRGGBB)","Цвят (#RRGGBB)"),s.GridColour);
        f.Hint(L.T("Turn off grid lines to hide all three types without losing your settings.",
            "Изключете мрежата, за да скриете трите вида линии и да запазите настройките им."));
        apply=()=>{
            var next=s with{Grid=grid.IsChecked==true,RowLines=rows.IsChecked==true,ColumnLines=table.IsChecked==true,CalendarLines=calendar.IsChecked==true,GridColour=colour.Text.Trim()};
            if(!next.Grid&&!next.RowLines&&!next.ColumnLines&&!next.CalendarLines)next=next with{RowLines=s.RowLines,ColumnLines=s.ColumnLines,CalendarLines=s.CalendarLines};
            next.Validate();if(next!=s)Configure(next);
        };
        return f;
    }
    internal Form MarkerForm(out Action apply)
    {
        var s=Plan.Settings;
        var f=new Form(this,L.T("Deadline markers","Маркери за срокове"));
        string[] names=[L.T("All deadlines","Всички срокове"),L.T("Missed only","Само пропуснатите"),L.T("Hide markers","Скрий маркерите")];
        string[] modes=["All","Missed","Hidden"];
        var mode=f.Pick(L.T("Show","Показване"),names[Array.IndexOf(modes,s.DeadlineMarkers)],names);
        var normal=f.Text("Deadline",s.DeadlineColour);
        var missed=f.Text("Missed deadline",s.MissedColour);
        f.Hint(L.T("Use #RRGGBB colours. Hiding markers keeps deadlines and filters unchanged.",
            "Цветове във формат #RRGGBB. Скриването на маркерите запазва сроковете и филтрите."));
        apply=()=>{
            var next=s with{DeadlineMarkers=modes[mode.SelectedIndex],DeadlineColour=normal.Text.Trim(),MissedColour=missed.Text.Trim()};
            next.Validate();if(next!=s)Configure(next);
        };
        return f;
    }
    internal Form BaselineBars(out Action apply)
    {
        var s=Plan.Settings;
        var f=new Form(this,L.T("Baseline bars","Ленти на базовия план"));
        var show=f.Check("Show baseline",s.Baseline);
        var colour=f.Text(L.T("Colour (#RRGGBB)","Цвят (#RRGGBB)"),s.BaselineColour);
        var thickness=f.Pick(L.T("Thickness","Дебелина"),s.BaselineHeight+" px",["1 px","2 px","3 px","4 px","5 px"]);
        f.Hint(L.T("Applies to the current baseline on screen and in print. Tasks without baseline dates have no comparison bar.",
            "Важи за активния базов план на екрана и при печат. Задачи без базови дати нямат сравнителна лента."));
        apply=()=>{
            var next=s with{Baseline=show.IsChecked==true,BaselineColour=colour.Text.Trim(),BaselineHeight=thickness.SelectedIndex+1};
            next.Validate();if(next!=s)Configure(next);
        };
        return f;
    }
    internal Form LinkStyles(out Action apply)
    {
        var s=Plan.Settings;
        var f=new Form(this,L.T("Dependency arrows","Стрелки на връзките"));
        var show=f.Check("Show links",s.Links);
        string[] types=["All","FS","SS","FF","SF"];
        var type=f.Pick(L.T("Link type","Тип връзка"),s.ArrowType,types);
        var critical=f.Check(L.T("Both tasks critical only","Само между критични задачи"),s.OnlyCriticalEnds);
        f.Hint(L.T("Filters hide arrows without changing dependencies.","Филтрите скриват стрелки, без да променят зависимостите."));
        var colour=f.Text(L.T("Colour (#RRGGBB)","Цвят (#RRGGBB)"),s.Arrow);
        string[] styles=[L.T("Solid","Плътна"),L.T("Dashed","Прекъсната"),L.T("Dotted","Точкова")];
        string[] keys=["Solid","Dashed","Dotted"];
        var style=f.Pick(L.T("Line style","Стил на линията"),styles[Array.IndexOf(keys,s.LinkPattern)],styles);
        string[] weights=["1 px",L.T("Standard","Стандартна"),"2 px","3 px"];
        var weight=f.Pick(L.T("Thickness","Дебелина"),weights[s.LinkWeight],weights);
        var highlight=f.Check(L.T("Use critical colour","Цвят на критичния път"),s.HighlightLinks);
        f.Hint(L.T("When Critical path is on, highlight links between two critical tasks.",
            "При включен критичен път се оцветяват връзките между две критични задачи."));
        f.Hint(L.T("Arrowheads remain solid. Changes apply to the chart and printout.","Върховете остават плътни. Промените важат за диаграмата и печата."));
        apply=()=>{
            var next=s with{Links=show.IsChecked==true,Arrow=colour.Text.Trim(),LinkWeight=weight.SelectedIndex,LinkPattern=keys[style.SelectedIndex],HighlightLinks=highlight.IsChecked==true,
                ArrowType=types[type.SelectedIndex],OnlyCriticalEnds=critical.IsChecked==true};
            next.Validate();if(next!=s)Configure(next);
        };
        return f;
    }
    internal Form DateLines(out Action apply)
    {
        var s=Plan.Settings;
        var f=new Form(this,L.T("Date line styles","Стил на линиите за дати"));
        f.Hint(L.T("Current date","Текуща дата")+" · "+(s.CurrentDate??DateTime.Today).ToString("dd.MM.yyyy"));
        var today=f.Check("Today line",s.Today);
        var first=f.Text(L.T("Colour (#RRGGBB)","Цвят (#RRGGBB)"),s.TodayColour);
        f.Hint(L.Tr("Status date")+" · "+(s.StatusDate?.ToString("dd.MM.yyyy")??L.T("Not set","Не е зададена")));
        var progress=f.Check("Progress line",s.ProgressLine);
        var second=f.Text(L.T("Colour (#RRGGBB)","Цвят (#RRGGBB)"),s.ProgressColour);
        if(s.StatusDate==null)f.Hint(L.T("Set a status date to display the progress line.","Задайте дата на отчета, за да се вижда отчетната линия."));
        f.Buttons((L.T("Default colours","Стандартни цветове"),()=>{var defaults=new Prefs();first.Text=defaults.TodayColour;second.Text=defaults.ProgressColour;}));
        apply=()=>{
            var next=s with{Today=today.IsChecked==true,ProgressLine=progress.IsChecked==true,TodayColour=first.Text.Trim(),ProgressColour=second.Text.Trim()};
            next.Validate();if(next!=s)Configure(next);
        };
        return f;
    }
    internal Form BulkColour(out Action apply)
    {
        var selected=Selection();
        var ids=selected.Select(r=>r.Id).ToHashSet();
        var f=new Form(this,L.T("Colour selected bars","Цвят на избраните ленти"));
        f.Hint(L.T("Selected tasks","Избрани задачи")+" · "+ids.Count);
        var colours=selected.Select(r=>r.Job.Color).Distinct().ToArray();
        var input=f.Text(L.T("Colour (#RRGGBB)","Цвят (#RRGGBB)"),colours.Length==1?colours[0]:"");
        bool changed=colours.Length==1;
        input.TextChanged+=(_,_)=>changed=true;
        if(!changed)f.Hint(L.T("Mixed colours. Choose a colour or reset explicitly.","Различни цветове. Изберете цвят или върнете общия стил."));
        f.Buttons((L.T("Blue","Син"),()=>input.Text="#2867BE"),(L.T("Green","Зелен"),()=>input.Text="#148253"),
            (L.T("Orange","Оранжев"),()=>input.Text="#CE6415"),(L.T("Reset bar","Върни общия стил"),()=>{changed=true;input.Clear();}));
        f.Hint(L.T("Blank restores project colours. Individual labels are preserved.","Празно поле връща цветовете на проекта. Индивидуалните надписи се запазват."));
        if(Plan.Settings.Critical&&selected.Any(r=>!r.Summary&&r.Critical))f.Hint(L.T("Critical path colour takes priority.","Цветът на критичния път е с предимство."));
        apply=()=>{if(changed)SetBarColours(ids,input.Text);};
        return f;
    }
    internal void SetBarColours(HashSet<int> ids,string colour)
    {
        colour=colour.Trim();
        if(colour!=""&&!System.Text.RegularExpressions.Regex.IsMatch(colour,"^#[a-fA-F0-9]{6}$"))
            throw new FormatException(L.T("Use #RRGGBB colours.","Използвайте цветове #RRGGBB."));
        UpdateSelectedJobs(ids,job=>job with{Color=colour});
    }
    internal Form BulkLabels(out Action apply)
    {
        var ids=Selection().Select(r=>r.Id).ToHashSet();
        var f=new Form(this,L.T("Label selected bars","Надписи на избраните ленти"));
        f.Hint(L.T("Selected tasks","Избрани задачи")+" · "+ids.Count);
        var keep=L.T("Keep existing","Без промяна");
        string[] fields=[keep,"Default","None","ID",..Fields.All];
        var boxes=new[]{"Left","Center","Right","Above","Below"}.Select(label=>f.Pick(label,keep,fields)).ToArray();
        f.Hint(L.T("Default uses the project style. None hides a label. Keep existing preserves each task’s setting.",
            "По подразбиране следва стила на проекта. Без текст скрива надписа. Без промяна запазва настройката на всяка задача."));
        f.Buttons((L.T("Project defaults","Стил на проекта"),()=>{foreach(var box in boxes)box.SelectedValue="Default";}),
            (L.T("Hide all labels","Скрий всички надписи"),()=>{foreach(var box in boxes)box.SelectedValue="None";}));
        apply=()=>SetBarLabels(ids,boxes.Select(b=>(string)b.SelectedValue==keep?null:(string)b.SelectedValue).ToArray());
        return f;
    }
    internal void SetBarLabels(HashSet<int> ids,string?[] values)
    {
        if(values.All(v=>v==null))return;
        UpdateSelectedJobs(ids,job=>{
            var old=job.Labels??BarLabels.Default;
            var labels=new BarLabels(values[0]??old.Left,values[1]??old.Center,values[2]??old.Right,values[3]??old.Above,values[4]??old.Below);
            return job with{Labels=labels==BarLabels.Default?null:labels};
        });
    }
    internal void QuickProgress(int value)=>UpdateSelectedJobs(Selection().Where(r=>!r.Summary).Select(r=>r.Id).ToHashSet(),j=>j with{Progress=value});
    void UpdateSelectedJobs(HashSet<int> ids,Func<Job,Job> update)
        =>UpdateSelectedJobs(ids,(j,_)=>update(j));
    void UpdateSelectedJobs(HashSet<int> ids,Func<Job,int,Job> update)
    {
        var jobs=(Job[])Plan.Jobs.Clone();
        bool changed=false;
        foreach(int id in ids){
            var next=update(jobs[id-1],id);
            if(next==jobs[id-1])continue;
            jobs[id-1]=next;changed=true;
        }
        if(!changed)return;
        int index=Index;
        Plan.Set(jobs);Refresh(index);
        selectingChain=true;
        try{
            Table.SelectedItems.Clear();
            foreach(var r in VisibleJobs())if(ids.Contains(r.Id))Table.SelectedItems.Add(r);
        }finally{selectingChain=false;Enable();SelectionTip();}
    }
    void BarColour(Row row)
    {
        var form=new Form(this,L.T("Format bar","Формат на лентата"));
        var labels=row.Job.Labels??BarLabels.Default;
        string[] fields=["Default","None","ID",..Fields.All];
        form.Hint(row.Job.Name);
        var left=form.Pick("Left",labels.Left,fields);
        var center=form.Pick("Center",labels.Center,fields);
        var right=form.Pick("Right",labels.Right,fields);
        var above=form.Pick("Above",labels.Above,fields);
        var below=form.Pick("Below",labels.Below,fields);
        form.Hint(L.T("Default follows the project style. None hides a label. Text that cannot fit inside moves to the right.","„По подразбиране“ следва стила на проекта. „Без текст“ скрива надписа. Ако текстът не се побира в лентата, се показва вдясно."));
        var colour=form.Text(L.T("Colour (#RRGGBB), blank for default","Цвят (#RRGGBB), празно за стандартния"),row.Job.Color);
        if(Plan.Settings.Critical&&row.Critical)form.Hint(L.T("Critical path colour takes priority.","Цветът на критичния път е с предимство."));
        form.Buttons((L.T("Reset bar","Върни общия стил"),()=>{
            foreach(var field in new[]{left,center,right,above,below})field.SelectedValue="Default";
            colour.Text="";
        }));
        form.ShowForm(()=>{
            var selected=new BarLabels((string)left.SelectedValue,(string)center.SelectedValue,(string)right.SelectedValue,
                (string)above.SelectedValue,(string)below.SelectedValue);
            var changed=row.Job with{Color=colour.Text.Trim(),Labels=selected==BarLabels.Default?null:selected};
            if(row.Job!=changed){Plan.Change(row.Id-1,changed);Refresh(row.Id-1);}
        });
    }
}
