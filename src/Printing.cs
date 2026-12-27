using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.IO;
using System.IO.Compression;
using System.Globalization;
using System.Text;
using Microsoft.Win32;

namespace OrclGANTT;
public partial class MainWindow
{
    internal Sheets Pages()=>new(path==null?L.Tr("Gantt Chart"):Path.GetFileNameWithoutExtension(path),Table.Items.Cast<Row>().ToArray(),
        Fields.Parse(Plan.Settings.Columns).Select(v=>(v.Key,Header(v.Key),v.Width)).ToArray(),Plan.Settings);
    void Output(bool pdf)
    {
        if(Table.Items.Count==0)return;
        var pages=Pages();
        if(pages.PageCount>20&&MessageBox.Show(this,pages.PageCount+L.T(" pages at current scale. Continue?"," страници в текущия мащаб. Продължаване?"),L.Tr("Output"),MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
        if(pdf)
        {
            var dialog=new SaveFileDialog{FileName=path==null?"Schedule.pdf":Path.GetFileNameWithoutExtension(path)+".pdf",Filter="PDF|*.pdf",DefaultExt=".pdf"};
            if(dialog.ShowDialog(this)!=true)return;
            if(!dialog.FileName.EndsWith(".pdf",StringComparison.OrdinalIgnoreCase))throw new FormatException(".pdf");
            try{IsEnabled=false;pages.WritePdf(dialog.FileName);Status.Text=L.T("PDF saved • ","PDF записан • ")+pages.PageCount;}
            finally{IsEnabled=true;}
        }
        else
        {
            var dialog=new PrintDialog();
            if(dialog.PrintQueue!=null)dialog.PrintTicket.PageOrientation=System.Printing.PageOrientation.Landscape;
            if(dialog.ShowDialog()!=true)return;
            pages.PageSize=new Size(dialog.PrintableAreaWidth,dialog.PrintableAreaHeight);
            dialog.PrintDocument(pages,"OrclGANTT");
        }
    }
}
internal sealed class Sheets:DocumentPaginator
{
    const int W=1200,H=848;
    readonly Row[] rows;
    readonly string title;
    readonly (string Key,string Header,int Width)[] columns;
    readonly int across,perPage;
    readonly double gridWidth,scale,tileWidth,start;
    readonly DateTime origin;
    public Sheets(string title,Row[] rows,(string Key,string Header,int Width)[] columns,Prefs prefs)
    {
        this.title=title;this.rows=rows;this.columns=columns;
        origin=Strip.Origin;
        gridWidth=columns.Sum(c=>c.Width)+44;
        scale=Math.Min(1,690/gridWidth);
        double available=W-64-gridWidth*scale;
        int pad=prefs.Left=="None"?18:180;
        start=Math.Max(0,(rows.Min(r=>prefs.Baseline&&r.Job.BaseStart is DateTime d&&d<r.Start?d:r.Start)-origin).Days*prefs.Zoom-pad);
        var firstDate=origin.AddDays(Math.Floor(start/prefs.Zoom));
        if(prefs.ScaleMode=="Monthly")start=Math.Max(0,(new DateTime(firstDate.Year,firstDate.Month,1)-origin).Days*prefs.Zoom);
        else if(prefs.ScaleMode=="Weekly"||prefs.ScaleMode=="Auto"&&prefs.Zoom<22)
        {
            int tick=prefs.Zoom<9?28:7;
            start=Math.Floor(start/(tick*prefs.Zoom))*tick*prefs.Zoom;
        }
        double end=(rows.Max(r=>prefs.Baseline&&r.Job.BaseFinish is DateTime d&&d>r.Finish?d:r.Finish)-origin).Days*prefs.Zoom+prefs.Zoom+(prefs.Right=="None"?20:220);
        double span=end-start;
        across=Math.Max(1,(int)Math.Ceiling(span/(available*1.35)));
        tileWidth=Math.Max(available,Math.Ceiling(span/across));
        perPage=(int)((H-165)/Strip.Size);
        PageCount=across*((rows.Length+perPage-1)/perPage);
        if(PageCount>500)throw new InvalidOperationException(L.T("Over 500 pages. Zoom out or filter first.","Над 500 страници. Намалете мащаба или филтрирайте."));
    }
    public override bool IsPageCountValid=>true;
    public override int PageCount{get;}
    public override Size PageSize {get;set;}=new(W,H);
    public override IDocumentPaginatorSource Source=>null!;
    public override DocumentPage GetPage(int page)
    {
        if(page<0||page>=PageCount)return DocumentPage.Missing;
        int top=page/across*perPage;
        double offset=start+(page%across)*tileWidth;
        var visual=new DrawingVisual();
        using var dc=visual.RenderOpen();
        var ink=new SolidColorBrush(Color.FromRgb(22,48,74));
        var blue=new SolidColorBrush(Color.FromRgb(230,239,249));
        var pen=new Pen(Brushes.LightSteelBlue,.6);
        double fit=Math.Min(PageSize.Width/W,PageSize.Height/H);
        dc.PushTransform(new ScaleTransform(fit,fit));
        dc.DrawRectangle(Brushes.White,null,new Rect(0,0,W,H));
        void Text(string value,double x,double y,double max,int size=13,bool bold=false)
        {
            var ft=new FormattedText(value.Replace('\n',' ').Replace('\r',' '),CultureInfo.CurrentCulture,FlowDirection.LeftToRight,
                new Typeface(bold?"Segoe UI Semibold":"Segoe UI"),size,ink,1){MaxTextWidth=Math.Max(2,max),MaxLineCount=1,Trimming=TextTrimming.CharacterEllipsis};
            dc.DrawText(ft,new Point(x,y));
        }
        Text(title,32,24,790,23,true);Text("OrclGANTT  /  "+MainWindow.VersionText,985,28,185,16,true);
        Text(rows.Min(r=>r.Start).ToString("dd.MM.yyyy")+" – "+rows.Max(r=>r.Finish).ToString("dd.MM.yyyy"),32,55,600);
        double boundary=32+gridWidth*scale,available=W-32-boundary;
        void Line(Row? row,double y,double h)
        {
            dc.DrawRectangle(row==null?blue:row.Summary?Brushes.AliceBlue:Brushes.White,null,new Rect(32,y,W-64,h));
            dc.PushTransform(new TranslateTransform(32,y));
            dc.PushTransform(new ScaleTransform(scale,1));
            Text(row?.Id.ToString()??"#",3,h/2-9,38,12,true);
            double x=44;
            foreach(var c in columns)
            {
                Text(row==null?c.Header:row[c.Key],x+4,h/2-9,c.Width-6,12,row==null||row.Summary);
                x+=c.Width;
            }
            dc.Pop();dc.Pop();
            dc.PushClip(new RectangleGeometry(new Rect(boundary,y,available,h)));
            dc.PushTransform(new TranslateTransform(boundary,y));
            dc.PushTransform(new ScaleTransform(available/tileWidth,1));
            dc.PushTransform(new TranslateTransform(-offset,0));
            var strip=new Strip{Item=row,PrintOffset=offset};
            strip.Measure(new Size(offset+tileWidth,h));strip.Arrange(new Rect(0,0,offset+tileWidth,h));
            strip.Paint(dc);dc.Pop();dc.Pop();dc.Pop();dc.Pop();
            dc.DrawLine(pen,new Point(32,y+h),new Point(W-32,y+h));
            dc.DrawLine(pen,new Point(boundary,y),new Point(boundary,y+h));
        }
        Line(null,80,48);
        for(int i=top;i<Math.Min(top+perPage,rows.Length);i++)Line(rows[i],128+(i-top)*Strip.Size,Strip.Size);
        Text($"{page+1} / {PageCount}",1084,H-34,90);
        Text(L.T("Schedule","График")+"  •  "+DateTime.Today.ToString("dd.MM.yyyy"),32,H-34,700);
        dc.Pop();return new DocumentPage(visual,PageSize,new Rect(PageSize),new Rect(PageSize));
    }
    // A single lossless RGB image per page preserves WPF typography, including Cyrillic.
    public void WritePdf(string path)
    {
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            using(var file=File.Create(temp))
            {
                void Put(string s)=>file.Write(Encoding.ASCII.GetBytes(s));
                var offsets=new List<long>();
                void Obj(){offsets.Add(file.Position);Put($"{offsets.Count} 0 obj\n");}
                Put("%PDF-1.4\n");Obj();Put("<< /Type /Catalog /Pages 2 0 R >>\nendobj\n");
                Obj();Put("<< /Type /Pages /Count "+PageCount+" /Kids ["+string.Join(" ",Enumerable.Range(0,PageCount).Select(n=>$"{3+n*3} 0 R"))+"] >>\nendobj\n");
                for(int i=0;i<PageCount;i++)
                {
                    using var page=GetPage(i);
                    var image=new RenderTargetBitmap(2*W,2*H,192,192,PixelFormats.Pbgra32);
                    image.Render(page.Visual);
                    var rgb=new FormatConvertedBitmap(image,PixelFormats.Rgb24,null,0);
                    var raw=new byte[W*H*12];rgb.CopyPixels(raw,6*W,0);
                    using var buffer=new MemoryStream();
                    using(var z=new ZLibStream(buffer,CompressionLevel.Fastest,true))z.Write(raw);
                    Obj();Put($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 842 595] /Resources << /XObject << /Im {4+3*i} 0 R >> >> /Contents {5+3*i} 0 R >>\nendobj\n");
                    Obj();Put($"<< /Type /XObject /Subtype /Image /Width {W*2} /Height {H*2} /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /FlateDecode /Length {buffer.Length} >>\nstream\n");
                    buffer.Position=0;buffer.CopyTo(file);Put("\nendstream\nendobj\n");
                    const string draw="q 842 0 0 595 0 0 cm /Im Do Q\n";
                    Obj();Put($"<< /Length {draw.Length} >>\nstream\n"+draw+"endstream\nendobj\n");
                }
                long xref=file.Position;
                Put($"xref\n0 {offsets.Count+1}\n0000000000 65535 f \n");
                foreach(var pos in offsets)Put($"{pos:0000000000} 00000 n \n");
                Put($"trailer\n<< /Size {offsets.Count+1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
            }
            File.Move(temp,path,true);
        }
        finally{if(File.Exists(temp))File.Delete(temp);}
    }
}
