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
    internal Sheets Pages(PrintSettings? print=null)
    {
        var visible=VisibleJobs().ToArray();
        var rows=visible;
        if(print?.SelectionOnly==true){
            var ids=Selection().Select(r=>r.Id).ToHashSet();
            rows=visible.Where(r=>ids.Contains(r.Id)).ToArray();
        }
        if(rows.Length==0)throw new FormatException(L.T("Select visible tasks to print.","Изберете видими задачи за печат."));
        return new(path==null?L.Tr("Gantt Chart"):Path.GetFileNameWithoutExtension(path),rows,
            Fields.Parse(Plan.Settings.Columns).Select(v=>(v.Key,ColumnTitle(v.Key),v.Width)).ToArray(),Plan.Settings,print,
            rows.Length==visible.Length?null:visible);
    }
    void PreviewPages(Sheets pages)
    {
        int index=0;
        var f=new Form(this,L.T("Print preview","Преглед преди печат")){Width=Math.Min(970,SystemParameters.WorkArea.Width*.92)};
        var image=new Image{Height=Math.Min(580,SystemParameters.WorkArea.Height*.68),Stretch=Stretch.Uniform};
        f.Add(image);
        void Draw(int next)
        {
            index=Math.Clamp(next,0,pages.PageCount-1);
            using var page=pages.GetPage(index);
            var bitmap=new RenderTargetBitmap(1200,848,96,96,PixelFormats.Pbgra32);
            bitmap.Render(page.Visual);image.Source=bitmap;
            f.Title=L.T("Preview","Преглед")+$"   {pages.FirstPage+index} / {pages.TotalPages}";
        }
        f.Buttons(("◀",()=>Draw(index-1)),("▶",()=>Draw(index+1)),(L.T("Close","Затвори"),f.Close));
        Draw(0);f.ShowDialog();
    }
    internal Form PageSetup(out Func<Sheets> create,out Action copyDates,out Action clearDates)
    {
        var setup=new Form(this,L.T("Page setup","Настройка на страницата"));
        var paper=setup.Pick(L.T("Paper","Хартия"),"A4",["A4","A3"]);
        var from=setup.Field(L.T("From","От"),new DatePicker());
        var to=setup.Field(L.T("Through","До включително"),new DatePicker());
        copyDates=()=>{from.SelectedDate=query.From;to.SelectedDate=query.Through;};
        clearDates=()=>{from.SelectedDate=null;to.SelectedDate=null;};
        if(query.From!=null||query.Through!=null){
            setup.Hint(L.T("Current filter","Активен филтър")+"   "+query.PeriodLabel());
            setup.Buttons((L.T("Use filter dates","Вземи периода от филтъра"),copyDates),
                (L.T("Clear dates","Изчисти датите"),clearDates));
        }else setup.Buttons((L.T("Clear dates","Изчисти датите"),clearDates));
        var width=setup.Text(L.T("Pages wide (0 = auto)","Страници по ширина (0 = авто)"),"0");
        var legend=setup.Check(L.T("Legend","Легенда"),true);
        int count=Selection().Length;
        var selected=setup.Check(L.T("Selected tasks only","Само избраните задачи")+$" ({count})",false);
        selected.IsEnabled=count>0;
        var right=L.T("Across, then down","Надясно, после надолу");
        var down=L.T("Down, then across","Надолу, после надясно");
        var order=setup.Pick(L.T("Page order","Ред на страниците"),right,[right,down]);
        var range=setup.Text(L.T("Pages (e.g. 2 or 3–5)","Страници (напр. 2 или 3–5)"),"");
        setup.Hint(L.T("Leave dates blank for the whole chart. Task columns repeat on each page. The range clips the timeline only.",
            "Оставете датите празни за целия график. Колоните се повтарят на всяка страница. Периодът ограничава само диаграмата."));
        Sheets Create()=>Pages(new PrintSettings((string)paper.SelectedValue=="A3",from.SelectedDate,to.SelectedDate,int.Parse(width.Text),legend.IsChecked==true,selected.IsChecked==true,(string)order.SelectedValue==down,range.Text));
        setup.Buttons((L.T("Preview","Преглед"),()=>Run(()=>PreviewPages(Create()))));
        create=Create;
        return setup;
    }
    void Output(bool pdf)
    {
        if(!VisibleJobs().Any())return;
        var setup=PageSetup(out var create,out _,out _);
        Sheets? pages=null;setup.ShowForm(()=>pages=create());
        if(setup.DialogResult!=true||pages==null)return;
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
            if(dialog.PrintQueue!=null){
                dialog.PrintTicket.PageOrientation=System.Printing.PageOrientation.Landscape;
                dialog.PrintTicket.PageMediaSize=new System.Printing.PageMediaSize(pages.Settings.A3?System.Printing.PageMediaSizeName.ISOA3:System.Printing.PageMediaSizeName.ISOA4);
            }
            if(dialog.ShowDialog()!=true)return;
            pages.PageSize=new Size(dialog.PrintableAreaWidth,dialog.PrintableAreaHeight);
            dialog.PrintDocument(pages,"OrclGANTT");
        }
    }
}
internal record PrintSettings(bool A3=false,DateTime? From=null,DateTime? To=null,int Across=0,bool Legend=true,bool SelectionOnly=false,bool DownFirst=false,string Range="");
internal sealed class Sheets:DocumentPaginator
{
    const int W=1200,H=848;
    readonly Row[] rows;
    readonly Row[]? screen;
    internal IEnumerable<int> TaskIds=>rows.Select(r=>r.Id);
    readonly string title;
    readonly (string Key,string Header,int Width)[] columns;
    readonly int across,perPage;
    readonly double gridWidth,scale,tileWidth,start;
    readonly DateTime origin;
    readonly Prefs prefsForPrint;
    internal PrintSettings Settings {get;}
    public Sheets(string title,Row[] rows,(string Key,string Header,int Width)[] columns,Prefs prefs,PrintSettings? settings=null,Row[]? screen=null)
    {
        Settings=settings??new();prefsForPrint=prefs;
        if(Settings.Across is <0 or >100||Settings.From>Settings.To)
            throw new FormatException(L.T("Check date order and page width (0–100).","Проверете реда на датите и броя страници (0–100)."));
        this.title=title;this.rows=rows;this.columns=columns;
        origin=Strip.Origin;
        gridWidth=columns.Sum(c=>c.Width)+44;
        scale=Math.Min(1,690/gridWidth);
        double available=W-64-gridWidth*scale;
        int pad=rows.Any(r=>r.Job.Labels is {Left:not ("Default" or "None")})?250:prefs.Left=="None"?18:180;
        start=Math.Max(0,(rows.Min(Schedule.First)-origin).Days*prefs.Zoom-pad);
        var firstDate=origin.AddDays(Math.Floor(start/prefs.Zoom));
        if(prefs.ScaleMode=="Monthly")start=Math.Max(0,(new DateTime(firstDate.Year,firstDate.Month,1)-origin).Days*prefs.Zoom);
        else if(prefs.ScaleMode=="Weekly"||prefs.ScaleMode=="Auto"&&prefs.Zoom<22)
        {
            int tick=prefs.Zoom<9?28:7;
            start=Math.Floor(start/(tick*prefs.Zoom))*tick*prefs.Zoom;
        }
        double end=(rows.Max(Schedule.Last)-origin).Days*prefs.Zoom+prefs.Zoom+(prefs.Right=="None"?20:220);
        if(Settings.From is DateTime from)start=Math.Max(0,(from.Date-origin).TotalDays*prefs.Zoom);
        if(Settings.To is DateTime to)end=((to.Date-origin).TotalDays+1)*prefs.Zoom;
        double span=end-start;
        if(span<=0)throw new FormatException(L.T("The period is outside the chart.","Периодът е извън диаграмата."));
        across=Settings.Across>0?Settings.Across:Math.Max(1,(int)Math.Ceiling(span/(available*1.35)));
        tileWidth=Settings.From!=null||Settings.To!=null||Settings.Across>0?span/across:Math.Max(available,Math.Ceiling(span/across));
        this.screen=screen;
        perPage=(int)((H-186)/Strip.RowHeight(prefs,rows));
        TotalPages=across*((rows.Length+perPage-1)/perPage);
        if(TotalPages>500)throw new InvalidOperationException(L.T("Over 500 pages. Zoom out or filter first.","Над 500 страници. Намалете мащаба или филтрирайте."));
        FirstPage=1;PageCount=TotalPages;
        if(!string.IsNullOrWhiteSpace(Settings.Range)){
            var parts=Settings.Range.Replace('–','-').Split('-',StringSplitOptions.TrimEntries);
            if(parts.Length>2||!int.TryParse(parts[0],NumberStyles.None,CultureInfo.InvariantCulture,out int first)
                ||!int.TryParse(parts[^1],NumberStyles.None,CultureInfo.InvariantCulture,out int last)
                ||first<1||last<first||last>TotalPages)
                throw new FormatException(L.T($"Enter a page or range between 1 and {TotalPages}.",$"Въведете страница или диапазон от 1 до {TotalPages}."));
            FirstPage=first;PageCount=last-first+1;
        }
    }
    internal int FirstPage{get;}
    internal int TotalPages{get;}
    public override bool IsPageCountValid=>true;
    public override int PageCount{get;}
    public override Size PageSize {get;set;}=new(W,H);
    public override IDocumentPaginatorSource Source=>null!;
    public override DocumentPage GetPage(int page)
    {
        if(page<0||page>=PageCount)return DocumentPage.Missing;
        if(screen==null)return RenderPage(page);
        try{Strip.Layout(prefsForPrint,rows);return RenderPage(page);}
        finally{Strip.Layout(prefsForPrint,screen);}
    }
    internal (int Column,int Band) Tile(int page)
    {
        page+=FirstPage-1;
        int bands=TotalPages/across;
        return Settings.DownFirst?(page/bands,page%bands):(page%across,page/across);
    }
    DocumentPage RenderPage(int page)
    {
        var (column,band)=Tile(page);
        int top=band*perPage;
        double offset=start+column*tileWidth;
        var visual=new DrawingVisual();
        using var dc=visual.RenderOpen();
        var ink=new SolidColorBrush(Color.FromRgb(22,48,74));
        var blue=new SolidColorBrush(Color.FromRgb(230,239,249));
        var pen=new Pen(Brushes.LightSteelBlue,.6);
        var cellPen=new Pen(new SolidColorBrush((Color)ColorConverter.ConvertFromString(prefsForPrint.GridColour)),.6);
        double fit=Math.Min(PageSize.Width/W,PageSize.Height/H);
        dc.PushTransform(new ScaleTransform(fit,fit));
        dc.DrawRectangle(Brushes.White,null,new Rect(0,0,W,H));
        void Text(string value,double x,double y,double max,int size=13,bool bold=false,TextAlignment alignment=TextAlignment.Left,Brush? colour=null)
        {
            var ft=new FormattedText(value.Replace('\n',' ').Replace('\r',' '),CultureInfo.CurrentCulture,FlowDirection.LeftToRight,
                new Typeface(bold?"Segoe UI Semibold":"Segoe UI"),size,colour??ink,1){MaxTextWidth=Math.Max(2,max),MaxLineCount=1,Trimming=TextTrimming.CharacterEllipsis};
            ft.TextAlignment=alignment;
            dc.DrawText(ft,new Point(x,y));
        }
        Text(title,32,24,790,23,true);Text("OrclGANTT  /  "+MainWindow.VersionText,985,28,185,16,true);
        Text((Settings.From??rows.Min(r=>r.Start)).ToString("dd.MM.yyyy")+" – "+(Settings.To??rows.Max(r=>r.Finish)).ToString("dd.MM.yyyy"),32,55,420);
        if(Settings.Legend){
            void Key(double x,Brush colour,string label){
                dc.DrawRectangle(colour,null,new Rect(x,56,24,9));Text(label,x+30,52,135);
            }
            Key(480,new SolidColorBrush((Color)ColorConverter.ConvertFromString(prefsForPrint.Bar)),L.Tr("Bar"));
            if(prefsForPrint.ProgressStyle!="Hidden"){
                dc.DrawRectangle(new SolidColorBrush((Color)ColorConverter.ConvertFromString(prefsForPrint.Done)),null,
                    Strip.ProgressBounds(prefsForPrint.ProgressStyle,650,60.5,24,9));
                Text(L.Tr("Progress"),680,52,135);
            }
            Strip.DrawMilestone(dc,new SolidColorBrush((Color)ColorConverter.ConvertFromString(prefsForPrint.Diamond)),prefsForPrint.MilestoneShape,832,60);
            Text(L.Tr("Milestone"),850,52,135);
            if(prefsForPrint.HasBaseline(rows)){
                dc.DrawRectangle(new SolidColorBrush((Color)ColorConverter.ConvertFromString(prefsForPrint.BaselineColour)),null,
                    new Rect(990,60,24,prefsForPrint.BaselineHeight));
                Text(L.Tr("Baseline"),1020,52,135);
            }
        }
        double boundary=32+gridWidth*scale,available=W-32-boundary;
        void Line(Row? row,double y,double h)
        {
            dc.DrawRectangle(row==null?blue:row.Summary?Brushes.AliceBlue:Brushes.White,null,new Rect(32,y,W-64,h));
            dc.PushTransform(new TranslateTransform(32,y));
            dc.PushTransform(new ScaleTransform(scale,1));
            Text(row?.Id.ToString()??"#",3,h/2-9,38,12,true);
            double x=44;
            var format=row==null?null:prefsForPrint.RowStyle(row);
            var rowInk=format==null?null:new SolidColorBrush((Color)ColorConverter.ConvertFromString(format.Colour));
            foreach(var c in columns)
            {
                if(prefsForPrint.Grid&&prefsForPrint.ColumnLines)dc.DrawLine(cellPen,new Point(x,0),new Point(x,h));
                Text(row==null?c.Header:row[c.Key],x+4,h/2-9,c.Width-6,12,row==null||format?.Bold==true,
                    row==null?TextAlignment.Left:Enum.Parse<TextAlignment>(prefsForPrint.Alignment(c.Key)),rowInk);
                x+=c.Width;
            }
            dc.Pop();dc.Pop();
            dc.PushClip(new RectangleGeometry(new Rect(boundary,y,Math.Min(available,tileWidth),h)));
            dc.PushTransform(new TranslateTransform(boundary,y));
            dc.PushTransform(new ScaleTransform(Math.Min(1,available/tileWidth),1));
            dc.PushTransform(new TranslateTransform(-offset,0));
            var strip=new Strip{Item=row,PrintOffset=offset};
            strip.Measure(new Size(offset+tileWidth,h));strip.Arrange(new Rect(0,0,offset+tileWidth,h));
            strip.Paint(dc);dc.Pop();dc.Pop();dc.Pop();dc.Pop();
            if(row==null||prefsForPrint.Grid&&prefsForPrint.RowLines)dc.DrawLine(row==null?pen:cellPen,new Point(32,y+h),new Point(W-32,y+h));
            dc.DrawLine(pen,new Point(boundary,y),new Point(boundary,y+h));
        }
        Line(null,80,69);
        for(int i=top;i<Math.Min(top+perPage,rows.Length);i++)Line(rows[i],149+(i-top)*Strip.Size,Strip.Size);
        Text($"{page+FirstPage} / {TotalPages}",1064,H-34,110);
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
                    int pw=Settings.A3?1191:842,ph=Settings.A3?842:595;
                    Obj();Put($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {pw} {ph}] /Resources << /XObject << /Im {4+3*i} 0 R >> >> /Contents {5+3*i} 0 R >>\nendobj\n");
                    Obj();Put($"<< /Type /XObject /Subtype /Image /Width {W*2} /Height {H*2} /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /FlateDecode /Length {buffer.Length} >>\nstream\n");
                    buffer.Position=0;buffer.CopyTo(file);Put("\nendstream\nendobj\n");
                    string draw=$"q {pw} 0 0 {ph} 0 0 cm /Im Do Q\n";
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
