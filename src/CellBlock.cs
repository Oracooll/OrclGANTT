using System.Windows;
using System.Windows.Controls;
using System.Text;
namespace OrclGANTT;
public partial class MainWindow
{
    internal static List<string[]> ReadBlock(string raw)
    {
        var rows=new List<string[]>();
        var fields=new List<string>();
        var value=new StringBuilder();
        bool quoted=false,closed=false;
        void Field()
        {
            fields.Add(value.ToString());value.Clear();closed=false;
            if(fields.Count>Fields.All.Length)throw new FormatException(L.T("Too many columns.","Твърде много колони."));
        }
        void Line()
        {
            Field();
            if(rows.Count>=10000)throw new FormatException(L.T("Maximum 10,000 rows.","Максимум 10 000 реда."));
            if(rows.Count>0&&rows[0].Length!=fields.Count)
                throw new FormatException(L.T("Column count differs on row ","Различен брой колони на ред ")+(rows.Count+1));
            rows.Add(fields.ToArray());fields.Clear();
        }
        for(int i=0;i<raw.Length;i++)
        {
            char c=raw[i];
            if(quoted)
            {
                if(c!='"')value.Append(c);
                else if(i+1<raw.Length&&raw[i+1]=='"'){value.Append('"');i++;}
                else {quoted=false;closed=true;}
            }
            else if(c=='\t')Field();
            else if(c is '\r' or '\n')
            {
                if(c=='\r'&&i+1<raw.Length&&raw[i+1]=='\n')i++;
                Line();
            }
            else if(closed)throw new FormatException(L.T("Invalid quote on row ","Невалидни кавички на ред ")+(rows.Count+1));
            else if(c=='"'&&value.Length==0)quoted=true;
            else value.Append(c);
        }
        if(quoted)throw new FormatException(L.T("Unclosed quote on row ","Незатворени кавички на ред ")+(rows.Count+1));
        if(fields.Count>0||value.Length>0||closed)Line();
        if(rows.Count==0)throw new FormatException(L.T("Copy cells in Excel first.","Първо копирайте клетки от Excel."));
        return rows;
    }

    internal record CellChange(int Id,string Field,string Before,string After);
    internal (Job[] Jobs,List<CellChange> Changes) PrepareBlock(Row anchor,string first,string raw)
    {
        var block=ReadBlock(raw);
        var visible=VisibleJobs().ToArray();
        int top=Array.FindIndex(visible,r=>r.Id==anchor.Id);
        var columns=Table.Columns.Skip(1).OrderBy(c=>c.DisplayIndex).Select(c=>c.SortMemberPath).ToArray();
        int left=Array.IndexOf(columns,first);
        if(top<0||left<0||top+block.Count>visible.Length||left+block[0].Length>columns.Length)
            throw new FormatException(L.T("Select the top-left data cell. The block must fit existing visible tasks and columns.","Изберете горната лява клетка. Блокът трябва да се побере в съществуващите видими задачи и колони."));
        var jobs=(Job[])Plan.Jobs.Clone();
        var edits=new List<(int Id,string Key,string Text,int Line)>();
        for(int i=0;i<block.Count;i++)
            for(int j=0;j<block[i].Length;j++)
                if(block[i][j].Length>0)edits.Add((visible[top+i].Id,columns[left+j],block[i][j],i+1));
        if(edits.Count==0)throw new FormatException(L.T("No values to paste.","Няма стойности за поставяне."));
        string At(int line,int id,string field)=>L.T($"Row {line}, task {id}, ",$"Ред {line}, задача {id}, ")+Header(field)+" — ";
        Row[] calculated=Plan.Rows;
        foreach(bool finish in new[]{false,true})
        {
            foreach(var (id,key,text,line) in edits.Where(e=>(e.Key=="Finish")==finish))
            {
                int k=id-1;
                try
                {
                    if(!Writable(calculated[k],key))throw new FormatException(L.T("Read-only cell.","Клетка само за четене."));
                    var next=CellValue(jobs[k],calculated[k],key,text);
                    if(next.Name.Length==0||next.Progress is <0 or >100||next.Days is <0 or >10000||
                        next.Cost is <0 or >1000000000000m||next.Spent is <0 or >1000000000000m||
                        next.ActualFinish!=null&&next.Progress!=100||next.Earliest.Year is <1900 or >9800||
                        next.Deadline?.Year is <1900 or >9800||next.After.Any(n=>n<1||n>jobs.Length||n==id||Plan.Rows[n-1].Summary)||
                        next.After.Distinct().Count()!=next.After.Length)
                        throw new FormatException(L.T("Invalid value.","Невалидна стойност."));
                    jobs[k]=next;
                }
                catch(Exception ex){throw new FormatException(At(line,id,key)+ex.Message);}
            }
            if(finish&&!edits.Any(e=>e.Key=="Finish"))break;
            try{calculated=Calendar.Calculate(jobs,Plan.Settings);}
            catch(Exception ex)
            {
                var fields=string.Join(Environment.NewLine,edits.GroupBy(e=>e.Id).Take(12).Select(g=>L.T($"Row {g.First().Line}, task {g.Key}, ",$"Ред {g.First().Line}, задача {g.Key}, ")+string.Join(", ",g.Select(e=>Header(e.Key)))));
                throw new FormatException(ex.Message+Environment.NewLine+fields);
            }
        }
        var changes=new List<CellChange>();
        foreach(var (id,key,text,line) in edits)
        {
            var row=calculated[id-1];
            if(key=="Days"&&int.Parse(text)!=row.Job.Days||key=="Finish"&&row.Finish!=DateTime.Parse(text,System.Globalization.CultureInfo.GetCultureInfo("en-GB")).Date)
                throw new FormatException(At(line,id,key)+L.T("Duration and scheduled dates disagree.","Продължителността и изчислените дати се разминават."));
            changes.Add(new(id,Header(key),Plan.Rows[id-1].Text(key),row.Text(key)));
        }
        return (jobs,changes);
    }

    internal Form BlockPreview(Row anchor,string key,string text,out Action apply)
    {
        var (jobs,changes)=PrepareBlock(anchor,key,text);
        var form=new Form(this,"Paste cells"){Width=Math.Min(780,SystemParameters.WorkArea.Width*.92)};
        form.Hint(L.T($"Preview of {changes.Count} cells in visible order. Empty cells are skipped. Dependent dates may change.",
            $"Преглед на {changes.Count} клетки в показания ред. Празните клетки се пропускат. Датите на зависимите задачи може да се променят."));
        var table=new DataGrid{Height=320,RowHeight=30,ColumnHeaderHeight=32,CanUserResizeRows=false,GridLinesVisibility=DataGridGridLinesVisibility.Horizontal,HorizontalGridLinesBrush=(System.Windows.Media.Brush)FindResource("Rule"),AlternatingRowBackground=(System.Windows.Media.Brush)FindResource("Stripe"),IsReadOnly=true,AutoGenerateColumns=false,CanUserAddRows=false,HeadersVisibility=DataGridHeadersVisibility.Column};
        void Column(string name,string path,double width)=>table.Columns.Add(new DataGridTextColumn{Header=name,Binding=new System.Windows.Data.Binding(path),Width=width,MinWidth=50});
        double part=Math.Max(160,(form.Width-290)/2);
        Column("#","Id",56);Column(L.T("Field","Поле"),"Field",156);
        Column(L.T("Before","Преди"),"Before",part);Column(L.T("After","След"),"After",part);
        table.ItemsSource=changes;form.Add(table);
        apply=()=>{Plan.Set(jobs);Refresh(anchor.Id-1);};
        return form;
    }
    void PasteCells(Row? row,string? key)
    {
        if(row==null||row.Id==0||string.IsNullOrEmpty(key))
            throw new FormatException(L.T("Select a data cell first.","Първо изберете клетка с данни."));
        var form=BlockPreview(row,key,Clipboard.GetText(),out var apply);
        form.ShowForm(apply);
    }
}
