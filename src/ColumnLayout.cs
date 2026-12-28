using System.Windows;
using System.Windows.Media;

namespace OrclGANTT;
public partial class MainWindow
{
    internal Form SaveTableForm(out Action apply)
    {
        var f=new Form(this,L.T("Save table","Запази таблица"));
        var name=f.Text(L.T("Table name","Име на таблица"),"");
        f.Hint(L.T("Save the current columns, order and widths in this project. Titles and alignment are shared across tables.",
            "Запазва колоните, реда и ширините в проекта. Заглавията и подравняването са общи за всички таблици."));
        f.Loaded+=(_,_)=>name.Focus();
        apply=()=>SaveNamedTable(name.Text);
        return f;
    }
    internal void SaveNamedTable(string name)
    {
        name=name.Trim();
        var s=Plan.Settings;
        if(s.NamedTables.Keys.Contains(name,StringComparer.OrdinalIgnoreCase))
            throw new FormatException(L.T("Table name already exists.","Името на таблицата вече съществува."));
        var next=s with{NamedTables=new Dictionary<string,string>(s.NamedTables){[name]=s.Columns}};
        next.Validate();Configure(next);
    }
    internal void LoadNamedTable(string name)
    {
        var s=Plan.Settings;
        if(s.NamedTables.TryGetValue(name,out var columns)&&columns!=s.Columns)Configure(s with{Columns=columns});
    }
    string ColumnTitle(string key)=>Plan.Settings.ColumnTitles.GetValueOrDefault(key,Header(key));
    internal Form ColumnProperties(string key,out Action apply)
    {
        var settings=Plan.Settings;
        var width=Fields.Parse(settings.Columns).Single(c=>c.Key==key).Width;
        var f=new Form(this,L.T("Column properties","Свойства на колоната"));
        f.Hint(L.T("Field","Поле")+"   "+Header(key));
        var title=f.Text(L.T("Custom title","Заглавие"),settings.ColumnTitles.GetValueOrDefault(key,""));
        var size=f.Text(L.T("Width (36–600 px)","Ширина (36–600 px)"),width.ToString());
        f.Hint(L.T("Leave the title blank to use the field name in the grid and printout.","Оставете заглавието празно за името на полето в таблицата и при печат."));
        var align=f.Pick(L.T("Align data","Подравняване на данните"),settings.Alignment(key),["Left","Center","Right"]);
        apply=()=>SetColumn(key,title.Text,size.Text,(string)align.SelectedValue);
        return f;
    }
    internal void SetColumn(string key,string title,string size,string? alignment=null)
    {
        if(!int.TryParse(size,out int width)||width is <36 or >600)
            throw new FormatException(L.T("Widths must be between 36 and 600.","Ширината трябва да е от 36 до 600."));
        var settings=Plan.Settings;
        var columns=Fields.Parse(settings.Columns);
        int i=columns.FindIndex(c=>c.Key==key);
        title=title.Trim();
        alignment??=settings.Alignment(key);
        if(i<0||columns[i].Width==width&&settings.ColumnTitles.GetValueOrDefault(key,"")==title&&alignment==settings.Alignment(key))return;
        var alignments=new Dictionary<string,string>(settings.Alignments);
        if(alignment=="Left")alignments.Remove(key);else alignments[key]=alignment;
        var titles=new Dictionary<string,string>(settings.ColumnTitles);
        if(title=="")titles.Remove(key);else titles[key]=title;
        columns[i]=(key,width);
        var next=settings with{Alignments=alignments,ColumnTitles=titles,Columns=string.Join(",",columns.Select(c=>c.Key+":"+c.Width))};
        next.Validate();Configure(next);
    }
    internal void MoveColumn(string key,int offset)
    {
        var columns=Fields.Parse(Plan.Settings.Columns);
        int i=columns.FindIndex(c=>c.Key==key),to=i+offset;
        if(i<0||to<0||to>=columns.Count||to==i)return;
        (columns[i],columns[to])=(columns[to],columns[i]);
        SaveLayout(columns);
    }

    internal void FitColumns(string? key)
    {
        var columns=Fields.Parse(Plan.Settings.Columns);
        var face=new Typeface(Table.FontFamily,Table.FontStyle,Table.FontWeight,Table.FontStretch);
        var bold=new Typeface(Table.FontFamily,Table.FontStyle,FontWeights.SemiBold,Table.FontStretch);
        var culture=Language.GetSpecificCulture();
        double dpi=VisualTreeHelper.GetDpi(Table).PixelsPerDip;
        double Measure(string text,Typeface font)
        {
            if(string.IsNullOrEmpty(text))return 0;
            var formatted=new FormattedText(text,culture,Table.FlowDirection,font,Table.FontSize,Brushes.Black,dpi);
            return formatted.WidthIncludingTrailingWhitespace;
        }
        for(int i=0;i<columns.Count;i++)
        {
            var field=columns[i].Key;
            if(key!=null&&field!=key)continue;
            double width=Measure(ColumnTitle(field),bold)+22;
            var seen=new HashSet<string>();
            foreach(var row in VisibleJobs())
            {
                string text=row[field];
                if(!seen.Add(text))continue;
                width=Math.Max(width,Measure(text,face)+18);
                if(width>=600)break;
            }
            columns[i]=(field,(int)Math.Ceiling(Math.Clamp(width,36,600)));
        }
        SaveLayout(columns);
    }

    void SaveLayout(List<(string Key,int Width)> columns)
    {
        string value=string.Join(",",columns.Select(c=>c.Key+":"+c.Width));
        if(value!=Plan.Settings.Columns)Configure(Plan.Settings with{Columns=value});
    }
}
