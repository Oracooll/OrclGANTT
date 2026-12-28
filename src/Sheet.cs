using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace OrclGANTT;
public partial class MainWindow
{
    Row? editing;
    string editField="",originalValue="";
    IEnumerable<Row> VisibleJobs()=>Table.Items.Cast<Row>().Where(r=>r.Id>0);
    static bool Writable(Row row,string key)=>row.Id==0?key=="Name":
        key is "Name" or "Notes"||Rules.Extra.Contains(key)||!row.Summary&&
        key is "Days" or "Start" or "Finish" or "Progress" or "Links" or "Hours" or "Deadline" or "Fixed cost" or "Actual cost";
    DataGridColumn NameColumn=>Table.Columns.First(c=>c.SortMemberPath=="Name");
    static bool FillField(string key)=>key is "Name" or "Progress" or "Deadline" or "Fixed cost" or "Actual cost" or "Notes"||Rules.Extra.Contains(key);
    internal void FillSelection(string key,bool up)
    {
        if(!FillField(key))return;
        var ids=Selection().Where(r=>!r.Summary).Select(r=>r.Id).ToHashSet();
        if(ids.Count<2)return;
        var source=(up?VisibleJobs().Last(r=>ids.Contains(r.Id)):VisibleJobs().First(r=>ids.Contains(r.Id))).Job;
        var jobs=(Job[])Plan.Jobs.Clone();
        foreach(int id in ids){
            var j=jobs[id-1];
            jobs[id-1]=key switch{
                "Name"=>j with{Name=source.Name},"Notes"=>j with{Notes=source.Notes},
                "Text 1"=>j with{Text1=source.Text1},"Text 2"=>j with{Text2=source.Text2},"Text 3"=>j with{Text3=source.Text3},
                "Number"=>j with{Number=source.Number},"Deadline"=>j with{Deadline=source.Deadline},
                "Progress"=>j with{Progress=source.Progress},"Actual cost"=>j with{Spent=source.Spent},
                "Fixed cost"=>j with{Cost=source.Cost},_=>j};
        }
        if(jobs.SequenceEqual(Plan.Jobs))return;
        int index=Index;
        Plan.Set(jobs);Refresh(index);
        selectingChain=true;
        try{
            Table.SelectedItems.Clear();
            foreach(var r in VisibleJobs())if(ids.Contains(r.Id))Table.SelectedItems.Add(r);
        }finally{selectingChain=false;Enable();SelectionTip();}
    }
    void SheetEvents()
    {
        Table.PreviewTextInput+=(_,e)=>{
            if(e.Handled||editing!=null||busy||string.IsNullOrEmpty(e.Text)||char.IsControl(e.Text[0]))return;
            if(Keyboard.Modifiers.HasFlag(ModifierKeys.Control)&&!Keyboard.Modifiers.HasFlag(ModifierKeys.Alt))return;
            e.Handled=BeginCell(e.Text);
        };
        Table.PreviewKeyDown+=(_,e)=>{
            if(e.Key==Key.D&&Keyboard.Modifiers==ModifierKeys.Control&&editing==null&&!busy&&Table.CurrentColumn?.SortMemberPath is string key&&FillField(key)){
                e.Handled=true;Run(()=>FillSelection(key,false));return;
            }
            if(e.Key==Key.V&&Keyboard.Modifiers==ModifierKeys.Control&&Table.CurrentItem is Row{Id:0}){
                e.Handled=true;
                Run(()=>{
                    var raw=Clipboard.GetText();
                    if(raw.Contains('\t')||raw.TrimStart().StartsWith('"')){PasteRows();return;}
                    var names=raw.Split(['\r','\n'],StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);
                    if(names.Length==0)return;
                    var start=DefaultStart;
                    Plan.Set([..Plan.Jobs,..names.Select(n=>new Job(n,start,1,0,[]))]);
                    Refresh(Plan.Jobs.Length-1);SelectCell(VisibleJobs().Count(),"Name");
                });
                return;
            }
            if(e.Key is Key.Enter or Key.F2&&Keyboard.Modifiers==ModifierKeys.None)
            {
                e.Handled=true;
                if(!BeginCell(null)&&Index>=0)Run(()=>EditJob(-1));
            }
        };
        Editor.PreviewKeyDown+=(_,e)=>{
            if(e.Key is Key.Enter or Key.Tab or Key.Escape){
                e.Handled=true;EndCell(e.Key,Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
            }else if(e.Key==Key.S&&Keyboard.Modifiers.HasFlag(ModifierKeys.Control)){
                e.Handled=true;if(EndCell(Key.None))Run(()=>Save(false));
            }
        };
        PreviewMouseDown+=(_,e)=>{
            if(editing!=null&&!Editor.IsMouseOver&&!EndCell(Key.None))e.Handled=true;
        };
        PreviewMouseWheel+=(_,e)=>{if(editing!=null&&!EndCell(Key.None))e.Handled=true;};
        Closing+=(_,e)=>{if(!EndCell(Key.None))e.Cancel=true;};
        Loaded+=(_,_)=>{if(Plan.Rows.Length==0)SelectCell(0,"Name");};
        InstallDrag();
    }
    internal void SelectCell(int position,string key)
    {
        if(Table.Items.Count==0)return;
        var item=(Row)Table.Items[Math.Clamp(position,0,Table.Items.Count-1)];
        var column=item.Id==0?NameColumn:Table.Columns.FirstOrDefault(c=>c.SortMemberPath==key)??NameColumn;
        Table.SelectedItem=item;Table.CurrentCell=new(item,column);Table.ScrollIntoView(item,column);Table.UpdateLayout();
        var cell=Ancestor<DataGridCell>(column.GetCellContent(item));cell?.Focus();
    }
    internal bool BeginCell(string? text)
    {
        if(editing!=null||busy||Table.CurrentItem is not Row row)return false;
        var column=row.Id==0?NameColumn:Table.CurrentColumn;
        if(column==null||!Writable(row,column.SortMemberPath))return false;
        Table.ScrollIntoView(row,column);Table.UpdateLayout();
        var cell=Ancestor<DataGridCell>(column.GetCellContent(row));if(cell==null)return false;
        var corner=cell.TranslatePoint(new Point(),Sheet);
        editField=column.SortMemberPath;
        originalValue=row.Id==0?"":editField switch{
            "Start"=>row.Start.ToString("dd.MM.yyyy"),"Finish"=>row.Finish.ToString("dd.MM.yyyy"),
            "Deadline"=>row.Job.Deadline?.ToString("dd.MM.yyyy")??"","Fixed cost"=>row.Job.Cost.ToString(),
            "Actual cost"=>row.Job.Spent?.ToString()??"",_=>row.Text(editField)};
        editing=row;Editor.Text=text??originalValue;
        Editor.Width=Math.Min(Math.Max(cell.ActualWidth,92),Math.Max(92,Sheet.ActualWidth));
        Editor.Height=cell.ActualHeight;Editor.Margin=new Thickness(Math.Max(0,Math.Min(corner.X,Sheet.ActualWidth-Editor.Width)),corner.Y,0,0);
        Editor.Visibility=Visibility.Visible;Editor.Focus();
        if(text==null)Editor.SelectAll();else Editor.CaretIndex=Editor.Text.Length;
        return true;
    }
    internal bool EndCell(Key key,bool reverse=false)
    {
        if(editing is not Row row)return true;
        int pos=Table.Items.IndexOf(row);var value=Editor.Text;
        int id=row.Id;
        if(key!=Key.Escape&&value!=originalValue)
        {
            try
            {
                if(row.Id==0)
                {
                    if(!string.IsNullOrWhiteSpace(value)){
                        id=Plan.Jobs.Length+1;
                        Plan.Set([..Plan.Jobs,new Job(value.Trim(),DefaultStart,1,0,[])]);
                        Refresh(id-1);
                    }
                }
                else if(row.Id<=Plan.Rows.Length&&ReferenceEquals(row,Plan.Rows[row.Id-1]))Commit(row.Id-1,editField,value);
            }
            catch(Exception ex){Error(ex);Editor.Focus();Editor.SelectAll();return false;}
        }
        Editor.Visibility=Visibility.Collapsed;editing=null;
        if(id>0&&id<=Plan.Rows.Length)pos=Table.Items.IndexOf(Plan.Rows[id-1]);
        var field=editField;
        if(key==Key.Enter)pos+=reverse?-1:1;
        if(key==Key.Tab&&id>0&&pos>=0){
            var cols=Table.Columns.Where(c=>Writable(Plan.Rows[id-1],c.SortMemberPath)).ToArray();
            int next=Array.FindIndex(cols,c=>c.SortMemberPath==field)+(reverse?-1:1);
            if(next>=0&&next<cols.Length)field=cols[next].SortMemberPath;
            else{pos+=reverse?-1:1;field=reverse?cols[^1].SortMemberPath:"Name";}
        }
        if(key!=Key.None)SelectCell(pos,field);
        return true;
    }
    internal void OpenDetails(Row row)
    {
        if(row.Id==0){SelectCell(Table.Items.IndexOf(row),"Name");BeginCell(null);return;}
        Table.SelectedItem=row;Run(()=>EditJob(-1));
    }
    void DoubleClick(object sender,MouseButtonEventArgs e)
    {
        var cell=Ancestor<DataGridCell>(e.OriginalSource as DependencyObject);
        if(cell?.DataContext is not Row row||e.ChangedButton!=MouseButton.Left)return;
        e.Handled=true;OpenDetails(row);
    }
}
