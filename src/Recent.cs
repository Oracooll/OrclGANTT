using System.IO;
using System.Windows;
using System.Windows.Controls;
namespace OrclGANTT;

internal sealed class Recent(string folder)
{
    readonly string file=Path.Combine(folder,"recent-projects.txt");
    static bool Valid(string s)=>Path.IsPathFullyQualified(s)&&s.EndsWith(".ogantt",StringComparison.OrdinalIgnoreCase);
    internal string[] Read()=>!File.Exists(file)?[]:File.ReadLines(file).Where(Valid)
        .Distinct(StringComparer.OrdinalIgnoreCase).Take(10).ToArray();
    void Write(IEnumerable<string> names)
    {
        Directory.CreateDirectory(folder);
        string tmp=file+"."+Guid.NewGuid()+".tmp";
        try{File.WriteAllLines(tmp,names);File.Move(tmp,file,true);}
        finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
    internal void Remember(string name)
    {
        if(!Valid(name))return;
        Write(Read().Prepend(name).Distinct(StringComparer.OrdinalIgnoreCase).Take(10));
    }
    internal void Clear()=>Write([]);
}
public partial class MainWindow
{
    internal Recent? history;
    void Remember(string file)
    {
        try{history?.Remember(file);}
        catch(Exception ex){Status.Text=L.T("Recent list unavailable · ","Недостъпен списък с последни проекти · ")+ex.Message;}
    }
    internal Form RecentForm(string[] names,out Func<string?> choice,out Action apply)
    {
        var f=new Form(this,"Recent projects"){Width=Math.Min(730,SystemParameters.WorkArea.Width*.92)};
        var list=new ListBox{Height=Math.Min(300,SystemParameters.WorkArea.Height*.42)};
        foreach(var name in names){
            var line=new StackPanel{Margin=new Thickness(3)};
            line.Children.Add(new TextBlock{Text=Path.GetFileName(name),FontWeight=FontWeights.SemiBold});
            line.Children.Add(new TextBlock{Text=name,FontSize=12});
            list.Items.Add(new ListBoxItem{Content=line,Tag=name,ToolTip=name});
        }
        f.Add(list);
        f.Hint(names.Length==0?L.T("No recent projects.","Няма последни проекти."):
            L.T("Clear list removes only shortcuts. Project files are kept.","Изчистването премахва само списъка. Проектните файлове се запазват."));
        string? selected=null;
        void Choose(){
            if(list.SelectedItem is not ListBoxItem item)return;
            var name=(string)item.Tag;
            if(!File.Exists(name))throw new FileNotFoundException(L.T("File unavailable. Use Open to locate it.","Файлът е недостъпен. Намерете го чрез Отвори."),name);
            selected=name;
        }
        if(names.Length>0){
            list.SelectedIndex=0;
            list.MouseDoubleClick+=(_,e)=>{
                if(Ancestor<ListBoxItem>(e.OriginalSource as DependencyObject)==null)return;
                Run(()=>{Choose();f.DialogResult=true;});
            };
            f.Buttons((L.T("Clear list","Изчисти списъка"),()=>Run(()=>{
                if(MessageBox.Show(f,L.T("Clear the recent list?","Изчистване на списъка?"),f.Title,MessageBoxButton.OKCancel)!=MessageBoxResult.OK)return;
                history?.Clear();f.Close();
            })));
        }
        f.Loaded+=(_,_)=>list.Focus();
        apply=Choose;
        choice=()=>selected;
        return f;
    }
    void RecentProjects()
    {
        var names=history?.Read()??[];
        var f=RecentForm(names,out var choice,out var apply);
        f.ShowForm(apply);
        if(f.DialogResult==true&&choice() is string name)OpenFile(name);
    }
}
