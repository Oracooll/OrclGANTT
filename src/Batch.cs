using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace OrclGANTT;
internal static class Batch
{
    internal static IEnumerable<string> Issues(Row r)
    {
        if(r.Summary)yield break;
        if(r.Missed)yield return L.Tr("Missed deadline");
        if(r.State is "Overdue" or "Behind")yield return L.Tr(r.State);
        if(r.Job.Progress==100&&r.Job.ActualFinish==null)yield return L.T("Missing actual finish","Липсва реален край");
        if(r.Job.Progress>0&&r.Job.ActualStart==null)yield return L.T("Missing actual start","Липсва реално начало");
        if(r.Job.BaseFinish is DateTime d&&r.Finish>d)yield return L.T("Later than baseline","След базовия край");
        if(r.Job.Cost>0&&r.Job.Progress>0&&r.Job.Spent==null)yield return L.T("Missing actual cost","Липсва реален разход");
        if(r.Job.Edges.Length==0&&r.Successors.Length==0)yield return L.T("No dependencies","Няма зависимости");
    }
    internal static void Run(string[] args)
    {
        if(args.Length<2||args.Length!=(args[0]=="validate"?2:3))throw new ArgumentException("OrclGANTT --batch validate|csv|xml|convert|issues input [output]");
        string ext=Path.GetExtension(args[1]).ToLowerInvariant();
        var project=ext switch{
            ".ogantt"=>Store.Load(args[1]),
            ".mpp" or ".xml"=>new Project(Exchange.Import(args[1]),new()),
            _=>throw new ArgumentException("Use .ogantt, .mpp or .xml")};
        var rows=Calendar.Calculate(project.Jobs,project.Settings);
        if(args[0]=="validate")return;
        var suffix=args[0] switch{"csv" or "issues"=>".csv","xml"=>".xml","convert"=>".ogantt",_=>throw new ArgumentException("Unknown command")};
        string file=Path.GetFullPath(args[2]);
        if(!file.EndsWith(suffix,StringComparison.OrdinalIgnoreCase))throw new ArgumentException(suffix);
        if(File.Exists(file))throw new IOException("Output exists");
        string temp=file+"."+Guid.NewGuid().ToString("N")+suffix;
        try{
            if(args[0]=="convert")Store.Write(temp,project.Jobs,project.Settings);
            else if(args[0]=="xml")Exchange.Export(temp,rows,Path.GetFileNameWithoutExtension(file));
            else if(args[0]=="issues")Csv.Save(temp,rows.SelectMany(r=>Issues(r).Select(issue=>new[]{r.Id.ToString(),r.Job.Name,issue})).Prepend(["ID",L.Tr("Name"),L.Tr("Issues")]));
            else{
                var keys=project.Settings.ReportKeys;
                Csv.Save(temp,rows.Where(r=>!project.Settings.HideGroups||!r.Summary).Select(r=>keys.Select(r.Text).ToArray()).Prepend(keys));
            }
            File.Move(temp,file);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
}
public partial class MainWindow
{
    void InspectPlan()
    {
        var panel=new StackPanel{Width=880};
        var warnings=Plan.Rows.Select(r=>(Task:r,Notes:string.Join("  •  ",Batch.Issues(r)))).Where(x=>x.Notes!="").ToArray();
        panel.Children.Add(LabelOf(L.Tr("Issues")+"   ·   "+warnings.Length,18,true,Sea));
        panel.Children.Add(LabelOf(L.T("Review these tasks. Select a row to locate it on the chart.","Прегледайте задачите. Изберете ред за показване на диаграмата.")));
        foreach(var x in warnings)
        {
            var line=new StackPanel{Background=panel.Children.Count%2==0?Ice:Brushes.White,Cursor=System.Windows.Input.Cursors.Hand};
            line.Children.Add(LabelOf(x.Task.Wbs+"    "+x.Task.Job.Name,14,true));
            line.Children.Add(LabelOf(x.Notes,13,false,Sea));
            line.MouseLeftButtonUp+=(_,_)=>Jump(x.Task,line);
            panel.Children.Add(line);
        }
        Report("Check project",panel).ShowDialog();
    }
}
