using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
namespace OrclGANTT;

public partial class MainWindow
{
    internal sealed class Replacement(int id,string label,Action<int> change):CommunityToolkit.Mvvm.ComponentModel.ObservableObject
    {
        public int Id {get;}=id;
        public string Label {get;}=label;
        bool include=true;
        public bool Include{get=>include;set{if(SetProperty(ref include,value))change(value?1:-1);}}
    }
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
        var check=new FrameworkElementFactory(typeof(CheckBox));
        check.SetBinding(CheckBox.IsCheckedProperty,new Binding(nameof(Replacement.Include)){Mode=BindingMode.TwoWay,UpdateSourceTrigger=UpdateSourceTrigger.PropertyChanged});
        check.SetBinding(CheckBox.ContentProperty,new Binding(nameof(Replacement.Label)));
        list.ItemTemplate=new DataTemplate{VisualTree=check};
        var all=f.Check(L.T("Include all changes","Включи всички промени"),false);
        var changes=new List<Replacement>();
        int included=0;
        bool updating=false;
        void Count(){
            all.IsChecked=included==0?false:included==changes.Count?true:null;
            message.Text=L.T("Tasks to change: ","Задачи за промяна: ")+included+" / "+changes.Count;
        }
        all.Click+=(_,_)=>{
            updating=true;
            try{foreach(var entry in changes)entry.Include=all.IsChecked==true;}
            finally{updating=false;Count();}
        };
        Job[]? preview=null;
        var original=Plan.Current;
        void Clear(){
            preview=null;list.ItemsSource=null;
            changes.Clear();included=0;all.IsEnabled=false;all.IsChecked=false;
            message.Text=L.T("Preview the changes before applying them.","Прегледайте промените преди прилагане.");
        }
        void Preview(){
            Clear();
            try{
                string key=(string)field.SelectedValue;
                var rows=scope.SelectedIndex switch{0=>Selection(),1=>VisibleJobs().ToArray(),_=>Plan.Rows};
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
                    changes.Add(new(row.Id,"#"+row.Id+"   “"+before+"”  →  “"+after+"”",delta=>{included+=delta;if(!updating)Count();}));
                }
                list.ItemsSource=changes;
                included=changes.Count;all.IsEnabled=included>0;Count();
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
            if(included==0)throw new FormatException(L.T("Select at least one change.","Изберете поне една промяна."));
            var selected=(Job[])original.Jobs.Clone();
            foreach(var entry in changes)if(entry.Include)selected[entry.Id-1]=preview[entry.Id-1];
            Plan.Set(selected);Refresh(index);
        };
        return f;
    }
    void ReplaceDialog(){var f=ReplaceForm(out var apply);f.ShowForm(apply);}
}
