using System.Windows;
using System.Windows.Media;

namespace OrclGANTT;
public partial class MainWindow
{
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
            double width=Measure(Header(field),bold)+22;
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
