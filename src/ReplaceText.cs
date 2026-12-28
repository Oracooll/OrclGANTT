using System.Windows;
using System.Windows.Controls;
namespace OrclGANTT;

public partial class MainWindow
{
    internal static readonly string[] ReplaceFields=["Name","Notes","Text 1","Text 2","Text 3"];
    internal static string ReplaceValue(string value,string find,string replacement,bool exact,bool matchCase)
    {
        if(find.Length==0)throw new FormatException(L.T("Enter text to find.","Въведете текст за търсене."));
        var comparison=matchCase?StringComparison.Ordinal:StringComparison.OrdinalIgnoreCase;
        if(exact)return value.Equals(find,comparison)?replacement:value;
        return value.Replace(find,replacement,comparison);
    }
    internal Form ReplaceForm(out Action apply)
    {
        var f=new Form(this,L.T("Replace text","Замяна на текст")){Width=575};
        var field=f.Pick("Field",ReplaceFields.Contains(searchField)?searchField:"Name",ReplaceFields);
        var find=f.Text(L.T("Find text","Търсен текст"),lastSearch);
        var replacement=f.Text(L.T("Replace with","Замени с"),"");
        var exact=f.Check(L.T("Exact match","Точно съвпадение"),searchExact);
        var casing=f.Check(L.T("Match case","Различавай малки и главни букви"),searchCase);
        string[] scopes=[L.T("Selected tasks","Избрани задачи"),L.T("Visible tasks","Видими задачи"),L.T("Entire project","Целият проект")];
        var scope=f.Pick(L.T("Scope","Обхват"),Selection().Length>1?scopes[0]:scopes[1],scopes);
        var message=new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,6,0,6)};
        var list=new ListBox{Height=135};
        Job[]? preview=null;
        var original=Plan.Current;
        void Clear(){
            preview=null;list.ItemsSource=null;
            message.Text=L.T("Preview the changes before applying them.","Прегледайте промените преди прилагане.");
        }
        void Preview(){
            Clear();
            try{
                string key=(string)field.SelectedValue;
                var rows=scope.SelectedIndex switch{0=>Selection(),1=>VisibleJobs().ToArray(),_=>Plan.Rows};
                var changes=new List<string>();
                var jobs=(Job[])original.Jobs.Clone();
                foreach(var row in rows){
                    string before=row.Text(key);
                    string after=ReplaceValue(before,find.Text,replacement.Text,exact.IsChecked==true,casing.IsChecked==true);
                    if(before==after)continue;
                    if(key=="Name"&&string.IsNullOrWhiteSpace(after))throw new FormatException(L.T("Empty task name at row ","Празно име на задача на ред ")+row.Id);
                    var job=jobs[row.Id-1];
                    jobs[row.Id-1]=key switch{
                        "Name"=>job with{Name=after},"Notes"=>job with{Notes=after},"Text 1"=>job with{Text1=after},
                        "Text 2"=>job with{Text2=after},"Text 3"=>job with{Text3=after},_=>throw new FormatException()};
                    changes.Add("#"+row.Id+"   “"+before+"”  →  “"+after+"”");
                }
                list.ItemsSource=changes;
                message.Text=L.T("Tasks to change: ","Задачи за промяна: ")+changes.Count;
                if(changes.Count>0)preview=jobs;
            }catch(FormatException ex){message.Text=ex.Message;}
        }
        find.TextChanged+=(_,_)=>Clear();replacement.TextChanged+=(_,_)=>Clear();
        field.SelectionChanged+=(_,_)=>Clear();scope.SelectionChanged+=(_,_)=>Clear();
        foreach(var box in new[]{exact,casing}){box.Checked+=(_,_)=>Clear();box.Unchecked+=(_,_)=>Clear();}
        f.Buttons((L.T("Preview changes","Преглед на промените"),Preview));
        f.Add(message);f.Add(list);Clear();
        f.Loaded+=(_,_)=>{find.Focus();find.SelectAll();};
        apply=()=>{
            if(preview==null||!ReferenceEquals(Plan.Current,original))throw new FormatException(L.T("Preview a nonempty change first.","Първо прегледайте поне една промяна."));
            var index=Index;
            Plan.Set(preview);Refresh(index);
        };
        return f;
    }
    void ReplaceDialog(){var f=ReplaceForm(out var apply);f.ShowForm(apply);}
}
