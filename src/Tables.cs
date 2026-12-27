using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
namespace OrclGANTT;
internal static class Csv
{
    internal static string Cell(string value)
    {
        if(value.TrimStart() is [char first,..]&&"=+-@＝＋－＠".Contains(first))value="'"+value;
        return "\""+value.Replace("\"","\"\"")+"\"";
    }
    internal static void Save(string file,IEnumerable<string[]> data)
    {
        using var output=new StreamWriter(file,false,new UTF8Encoding(true));
        foreach(var line in data)output.WriteLine(string.Join(";",line.Select(Cell)));
    }
}
public partial class MainWindow
{
    void DesignTable()
    {
        var p=Plan.Settings;var f=new Form(this,"Design report");
        var title=f.Text("Report title",p.ReportTitle);
        var visible=f.Check("Visible rows",p.ReportVisible);
        var hide=f.Check("Hide summaries",p.HideGroups);
        f.Hint(L.T("Choose up to ten different columns, then open My report.","Изберете до десет различни колони и отворете Моят отчет."));
        var fields=Enumerable.Range(0,10).Select(i=>f.Pick((i+1).ToString(),p.ReportKeys.ElementAtOrDefault(i)??"None",["None","ID",..Fields.All])).ToArray();
        f.ShowForm(()=>Configure(p with{ReportTitle=title.Text.Trim(),ReportVisible=visible.IsChecked==true,HideGroups=hide.IsChecked==true,
            ReportKeys=fields.Select(x=>(string)x.SelectedValue).Where(k=>k!="None").ToArray()}));
    }
    void ShowTable()
    {
        var p=Plan.Settings;var rows=(p.ReportVisible?query.Show(Plan.Rows):Plan.Rows).Where(r=>!p.HideGroups||!r.Summary).ToArray();
        var panel=new StackPanel();
        string[] titles=p.ReportKeys.Select(Header).ToArray();
        string[] Values(Row r)=>p.ReportKeys.Select(r.Text).ToArray();
        var export=new Button{Content=L.Tr("Export CSV"),HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(10),Padding=new Thickness(16,6,16,6)};
        var report=Report("My report",panel,export);
        panel.Children.Add(LabelOf((p.ReportTitle.Length>0?p.ReportTitle:L.Tr("My report"))+"   ·   "+rows.Length,18,true,Sea));
        void AddLine(string[] cells,Row? task)
        {
            var line=new StackPanel{Orientation=Orientation.Horizontal,Background=task==null?Navy:panel.Children.Count%2==0?Ice:Brushes.White};
            for(int i=0;i<cells.Length;i++){
                var cell=LabelOf(cells[i],13,task==null||task.Summary,task==null?Brushes.White:Navy);
                cell.Width=p.ReportKeys[i] switch{"Name" or "Notes"=>225,"ID" or "WBS"=>62,_=>122};
                line.Children.Add(cell);
            }
            if(task!=null){line.Cursor=System.Windows.Input.Cursors.Hand;line.MouseLeftButtonUp+=(_,_)=>Jump(task,line);}
            panel.Children.Add(line);
        }
        AddLine(titles,null);
        foreach(var row in rows)AddLine(Values(row),row);
        export.Click+=(_,_)=>{
            var dlg=new SaveFileDialog{Filter="CSV|*.csv",DefaultExt=".csv",FileName="Report.csv"};
            if(dlg.ShowDialog(report)==true)try{Csv.Save(dlg.FileName,rows.Select(Values).Prepend(titles));}catch(Exception e){MessageBox.Show(report,e.Message);}
        };
        report.ShowDialog();
    }
}
