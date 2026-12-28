using System.IO;
using System.Windows;
using System.Windows.Threading;

namespace OrclGANTT;

internal sealed class Recovery:IDisposable
{
    readonly FileStream lease;
    internal readonly string FileName;
    internal Recovery(string folder)
    {
        Directory.CreateDirectory(folder);
        FileName=Path.Combine(folder,Guid.NewGuid().ToString("N")+".ogantt");
        lease=Lock(FileName);
    }
    internal static FileStream Lock(string name)=>new(name+".lock",FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None,1,FileOptions.DeleteOnClose);
    internal static string? Stamp(string name)
    {
        if(!File.Exists(name))return null;
        using var stream=File.OpenRead(name);
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(stream));
    }
    internal void Capture(Project p)=>Store.Write(FileName,p.Jobs,p.Settings);
    public void Dispose()=>lease.Dispose();
}

public partial class MainWindow
{
    string? diskStamp;
    void RestoreBackup()
    {
        var picker=new Microsoft.Win32.OpenFileDialog{
            Title=L.Tr("Restore backup"),
            Filter=L.T("Project backups|*.bak;*.recovered","Резервни копия на проекти|*.bak;*.recovered")};
        if(picker.ShowDialog(this)!=true)return;
        OpenBackup(picker.FileName,p=>MessageBox.Show(this,
            L.T("Open as an unsaved project?","Отваряне като незаписан проект?")+"\n"+
            Path.GetFileName(picker.FileName)+"\n"+p.Settings.ProjectTitle+"\n"+
            L.T("Tasks","Задачи")+" · "+p.Jobs.Length+"\n"+p.Jobs.FirstOrDefault()?.Name,
            L.Tr("Restore backup"),MessageBoxButton.OKCancel,MessageBoxImage.Question)==MessageBoxResult.OK);
    }
    internal void OpenBackup(string file,Func<Project,bool> accept)
    {
        if(Path.GetExtension(file).ToLowerInvariant() is not (".bak" or ".recovered"))
            throw new InvalidDataException(L.T("Select a .bak or .recovered file.","Изберете файл .bak или .recovered."));
        var p=Store.Load(file);
        if(!accept(p)||!Discard())return;
        Reset(p.Jobs,null,false,p.Settings);
    }
    Recovery? recovery;
    Project? captured;
    readonly DispatcherTimer autosave=new(){Interval=TimeSpan.FromSeconds(30)};
    internal void EnableRecovery()
    {
        var folder=Path.Combine(L.Home,"Recovery");
        try{
            recovery=new Recovery(folder);
            Closed+=(_,_)=>{autosave.Stop();ClearRecovery();recovery.Dispose();};
            autosave.Tick+=(_,_)=>{
                if(busy||!IsEnabled)return;
                if(!Dirty){ClearRecovery();return;}
                if(ReferenceEquals(Plan.Current,captured))return;
                try{recovery.Capture(Plan.Current);captured=Plan.Current;}
                catch(Exception e){Status.Text=L.T("Recovery copy failed · ","Неуспешно копие за възстановяване · ")+e.Message;}
            };
            foreach(var file in Directory.GetFiles(folder,"*.ogantt").OrderByDescending(File.GetLastWriteTimeUtc)){
                FileStream claim;
                try{claim=Recovery.Lock(file);}catch(IOException){continue;}
                using(claim){
                    try{
                        var p=Store.Load(file);
                        var choice=MessageBox.Show(this,L.T("Open an unsaved copy? No keeps it for later. Cancel stops this search.",
                            "Да отворя ли незаписано копие? „Не“ го запазва за по-късно. „Отказ“ спира търсенето.")+
                            $"\n{File.GetLastWriteTime(file):g} · {p.Jobs.Length} · {p.Jobs.FirstOrDefault()?.Name}",L.T("Recovery","Възстановяване"),
                            MessageBoxButton.YesNoCancel,MessageBoxImage.Question);
                        if(choice==MessageBoxResult.Cancel)break;
                        if(choice!=MessageBoxResult.Yes)continue;
                        Reset(p.Jobs,null,false,p.Settings);
                        recovery.Capture(Plan.Current);captured=Plan.Current;
                        File.Move(file,file+".recovered");
                        break;
                    }catch(Exception e){
                        MessageBox.Show(this,L.T("Recovery file retained","Копието е запазено")+"\n"+file+"\n"+e.Message);
                        if(Dirty)break;
                    }
                }
            }
            autosave.Start();
        }catch(Exception e){Error(e);}
    }
    void ClearRecovery()
    {
        if(recovery==null||captured==null)return;
        try{File.Delete(recovery.FileName);captured=null;}
        catch(Exception e){Status.Text=e.Message;}
    }
}
