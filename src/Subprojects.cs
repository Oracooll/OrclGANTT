using System.IO;
using System.Windows;
using Microsoft.Win32;
namespace OrclGANTT;
internal static class Subprojects
{
    internal static Job[] Merge(Job[] jobs,int index,Job[] source)
    {
        if(source.Length==0)throw new InvalidDataException(L.T("Empty project.","Празен проект."));
        int end=Calendar.End(jobs,index),delta=source.Length-(end-index-1);
        bool Inside(int id)=>id>index+1&&id<=end;
        for(int i=0;i<jobs.Length;i++)
            if(jobs[i].Edges.Any(e=>Inside(i+1)!=Inside(e.Id)))
                throw new InvalidDataException(L.T("Remove links across the subproject boundary before refreshing.","Преди опресняване премахнете връзките между подпроекта и останалите задачи."));
        Job Outer(Job j)=>j.Link(j.Edges.Select(e=>e.Id>end?e with{Id=e.Id+delta}:e).ToArray());
        Job Inner(Job j)=>j.Link(j.Edges.Select(e=>e with{Id=e.Id+index+1}).ToArray()) with{Level=j.Level+jobs[index].Level+1,Source=""};
        return [..jobs[..(index+1)].Select(Outer),..source.Select(Inner),..jobs[end..].Select(Outer)];
    }
}
public partial class MainWindow
{
    int SourceIndex()
    {
        for(int i=Index;i>=0;i--)
            if(Plan.Jobs[i].Source.Length>0&&Calendar.End(Plan.Jobs,i)>Index)return i;
        throw new InvalidOperationException(L.T("Select a linked subproject.","Изберете свързан подпроект."));
    }
    void DetachSource()
    {
        int i=SourceIndex();Plan.Change(i,Plan.Jobs[i] with{Source=""});Refresh(i);
    }
    void SourceProject(bool refresh)
    {
        int i=refresh?SourceIndex():Plan.Jobs.Length;
        string file=refresh?Plan.Jobs[i].Source:"";
        if(!refresh||!Path.IsPathFullyQualified(file)||file.StartsWith(@"\\")||!file.EndsWith(".ogantt",StringComparison.OrdinalIgnoreCase)){
            var pick=new OpenFileDialog{Filter="OrclGANTT |*.ogantt"};
            if(pick.ShowDialog(this)!=true)return;
            file=pick.FileName;
        }
        if(string.Equals(path,file,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException(L.T("Choose a different project.","Изберете друг проект."));
        var prompt=refresh?L.T("Replace all child rows and local changes from this file?","Да се заменят ли всички подзадачи и местните промени от този файл?"):
            L.T("Store the source path and import under the current calendar?","Да се запази ли пътят и да се импортира ли с текущия календар?");
        if(MessageBox.Show(this,prompt+"\n\n"+file,L.Tr("Subprojects"),MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        var source=Store.Load(file);var sub=new Plan();sub.Set(source.Jobs,true,source.Settings);sub.SelectSlot(Plan.Settings.Slot);
        Job[] jobs=refresh?(Job[])Plan.Jobs.Clone():[..Plan.Jobs,new Job(Path.GetFileNameWithoutExtension(file),DateTime.Today,1,0,[])];
        jobs[i]=jobs[i] with{Source=file};
        Plan.Set(Subprojects.Merge(jobs,i,sub.Jobs));query=new();Refresh(i);
    }
}
