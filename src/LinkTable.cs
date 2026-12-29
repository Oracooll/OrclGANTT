using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
namespace OrclGANTT;

public partial class MainWindow
{
    internal sealed class LinkEntry
    {
        public int Id {get;set;}
        public string Type {get;set;}="FS";
        public string Offset {get;set;}="0";
        public string Unit {get;set;}=L.Tr("Days");
        public Edge Value()
        {
            if(Id<=0||!int.TryParse(Offset,out int lag)||lag is <-10000 or >10000)
                throw new FormatException(L.T("Select a task and enter a whole lag from -10000 to 10000.","Изберете задача и въведете цяло отместване от -10000 до 10000."));
            return new(Id,Type,lag,Unit=="%",Unit==L.Tr("Hours"));
        }
    }

    internal Form LinkEditor(int index,out Action apply)
    {
        var job=Plan.Jobs[index];
        var choices=Plan.Rows.Where(r=>!r.Summary&&r.Id!=index+1).Select(r=>new{r.Id,Label=$"{r.Id}   {r.Job.Name}"}).ToArray();
        var rows=new ObservableCollection<LinkEntry>(job.Edges.Select(e=>new LinkEntry{
            Id=e.Id,Type=e.Type,Offset=e.Lag.ToString(),Unit=e.Percentage?"%":L.Tr(e.HourLag?"Hours":"Days")}));
        var f=new Form(this,"Link"){Width=Math.Min(800,SystemParameters.WorkArea.Width*.92)};
        f.Hint($"{index+1}   {job.Name}");
        f.Hint(L.T("Double-click to edit. Negative lag starts earlier. Percent refers to the predecessor duration.",
            "Двоен клик за промяна. Отрицателното отместване е изпреварване. Процентът е от продължителността на предшественика."));
        var grid=new DataGrid{Height=254,RowHeight=32,ColumnHeaderHeight=32,CanUserAddRows=false,CanUserDeleteRows=false,
            SelectionMode=DataGridSelectionMode.Single,AutoGenerateColumns=false,HeadersVisibility=DataGridHeadersVisibility.Column,
            AlternatingRowBackground=(Brush)FindResource("Stripe"),HorizontalGridLinesBrush=(Brush)FindResource("Rule"),VerticalGridLinesBrush=(Brush)FindResource("Rule")};
        Binding Edit(string path)=>new(path){Mode=BindingMode.TwoWay,UpdateSourceTrigger=UpdateSourceTrigger.PropertyChanged};
        grid.Columns.Add(new DataGridComboBoxColumn{Header=L.T("Predecessor","Предшественик"),Width=318,
            ItemsSource=choices,DisplayMemberPath="Label",SelectedValuePath="Id",SelectedValueBinding=Edit("Id")});
        grid.Columns.Add(new DataGridComboBoxColumn{Header=L.T("Type","Тип"),Width=85,ItemsSource=new[]{"FS","SS","FF","SF"},SelectedItemBinding=Edit("Type")});
        grid.Columns.Add(new DataGridTextColumn{Header=L.T("Lag","Отместване"),Width=120,Binding=Edit("Offset")});
        grid.Columns.Add(new DataGridComboBoxColumn{Header=L.T("Unit","Единица"),Width=118,ItemsSource=new[]{L.Tr("Days"),"%",L.Tr("Hours")},SelectedItemBinding=Edit("Unit")});
        grid.ItemsSource=rows;f.Add(grid);
        f.Buttons((L.T("Add link","Добави връзка"),()=>{
            var available=choices.FirstOrDefault(c=>rows.All(r=>r.Id!=c.Id));
            if(available==null){MessageBox.Show(f,L.T("No other tasks available.","Няма други достъпни задачи."));return;}
            var item=new LinkEntry{Id=available.Id};rows.Add(item);grid.SelectedItem=item;grid.ScrollIntoView(item);
        }),(L.T("Remove link","Премахни връзка"),()=>{if(grid.SelectedItem is LinkEntry entry)rows.Remove(entry);}));
        apply=()=>{
            if(!grid.CommitEdit(DataGridEditingUnit.Cell,true)||!grid.CommitEdit(DataGridEditingUnit.Row,true))
                throw new FormatException(L.T("Finish editing first.","Завършете редактирането."));
            var edges=rows.Select(r=>r.Value()).ToArray();
            if(edges.Select(e=>e.Id).Distinct().Count()!=edges.Length)
                throw new FormatException(L.T("Duplicate predecessor.","Повторен предшественик."));
            if(!edges.SequenceEqual(job.Edges)){Plan.Change(index,job.Link(edges));Refresh(index);}
        };
        return f;
    }

    internal static int Relation(Row? focus,Row row)
    {
        if(focus==null||focus.Id==0||row.Id==0)return 0;
        if(focus.Job.After.Contains(row.Id))return -1;
        return row.Job.After.Contains(focus.Id)?1:0;
    }

    void AttachLinkHighlight()
    {
        var visible=new HashSet<DataGridRow>();
        void Paint(DataGridRow line)
        {
            int kind=Table.SelectedItems.Count==1&&line.Item is Row row?Relation(Table.SelectedItem as Row,row):0;
            if(kind==0)line.ClearValue(Control.BackgroundProperty);
            else line.Background=Palette.Dark?Palette.BrushOf(kind<0?"#463B2B":"#143D42"):kind<0?Brushes.PapayaWhip:Brushes.LightCyan;
        }
        foreach(var pane in new[]{Table,Chart}){
            pane.LoadingRow+=(_,e)=>{visible.Add(e.Row);Paint(e.Row);};
            pane.UnloadingRow+=(_,e)=>visible.Remove(e.Row);
        }
        Table.SelectionChanged+=(_,_)=>{foreach(var line in visible.ToArray())Paint(line);};
    }
}
