using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace OrclGANTT;
public partial class Strip
{
    internal double ViewLeft,ViewWidth;
    internal static (int Days,string Period) Tiers(Prefs s)
    {
        var (step,period)=AutoTiers(s);
        if(s.ScaleMode=="Hourly")return (step,period);
        return (s.GroupDays==0?step:s.GroupDays,s.MiddleTier=="Auto"?period:s.MiddleTier);
    }
    static (int Days,string Period) AutoTiers(Prefs s)
    {
        if(s.ScaleMode=="Hourly")return (1,"Day");
        if(s.ScaleMode=="Daily")return (1,"Week");
        if(s.ScaleMode=="Weekly")return (7,"Month");
        if(s.ScaleMode=="Monthly")return (0,"Quarter");
        return s.Zoom switch{
            >=22=>(1,"Week"),>=17=>(3,"Week"),>=12=>(4,"Month"),
            >=8=>(7,"Month"),>=6=>(9,"Month"),>=4=>(14,"Quarter"),
            3=>(21,"Quarter"),_=>(28,"Quarter")};
    }
    internal static bool Weekend(DateTime d)=>d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
    internal static string? DayShade(Prefs settings,WorkWeek calendar,DateTime date,int step)
    {
        if(step!=1||!settings.Shade||settings.ShadeAlpha==0)return null;
        if(Weekend(date)||calendar.Public(date)!=null)return $"#{settings.ShadeAlpha:X2}{settings.WeekendColour[1..]}";
        return calendar.Working(date)?null:"#26DD912B";
    }
    internal static string WeekLabel(Prefs s,DateTime period,double room,CultureInfo culture)
    {
        var last=period.AddDays(6);
        string dates=period.ToString(period.Month==last.Month?"dd":"dd MMM",culture)+" – "+last.ToString("dd MMM",culture);
        if(s.FirstDay!=0||s.WeekLabels=="Dates")return room<95?period.ToString("dd MMM",culture):dates;
        var number=L.T("W","С")+ISOWeek.GetWeekOfYear(period).ToString("00");
        return s.WeekLabels=="Number"||room<135?number:number+" · "+dates;
    }
    static readonly string[] ShortDaysEn=["Su","Mo","Tu","We","Th","Fr","Sa"];
    static readonly string[] ShortDaysBg=["Нд","Пн","Вт","Ср","Чт","Пт","Сб"];
    internal static string DayLabel(Prefs s,DateTime date,double room,CultureInfo culture)
    {
        var number=date.ToString("dd",culture);
        if(s.DayLabels=="Date")return number;
        var day=(culture.TwoLetterISOLanguageName=="bg"?ShortDaysBg:ShortDaysEn)[(int)date.DayOfWeek];
        if(s.DayLabels=="Day")return day;
        return room>=36?day+" "+number:number;
    }
    void PaintCalendar(DrawingContext dc,CultureInfo culture,double dpi)
    {
        var s=Settings;var (step,tier)=Tiers(s);
        bool head=Item==null,hour=tier=="Day";
        double h=ActualHeight/3,from=ViewWidth>0?ViewLeft:PrintOffset;
        double to=ViewWidth>0?Math.Min(ActualWidth,from+ViewWidth):ActualWidth;
        if(to<=from)return;
        double lower=head?h*2:0;
        var grid=ColorOf(Night&&(head||s.GridColour=="#CBD6E1")?"#3A4C60":head?"#CDD9E5":s.GridColour);
        bool separators=head||s.Grid&&s.CalendarLines;
        void Label(string value,double a,double b,int band)
        {
            a=Math.Max(from,a);b=Math.Min(to,b);
            if(b-a<16)return;
            var text=new FormattedText(value,culture,FlowDirection.LeftToRight,
                new Typeface("Segoe UI Semibold"),band==0?12:11,ColorOf(band==0?"#FFFFFF":Night?"#E2ECF6":"#193D60"),dpi);
            if(text.Width>b-a-1)return;
            dc.DrawText(text,new Point((a+b-text.Width)/2,(band+.5)*h-text.Height/2));
        }
        if(head)
        {
            dc.DrawRectangle(ColorOf("#315774"),null,new Rect(from,0,to-from,h));
            dc.DrawRectangle(ColorOf(Night?"#2D4257":"#DBE8F3"),null,new Rect(from,h,to-from,h));
            dc.DrawRectangle(ColorOf(Night?"#263748":"#F2F6FB"),null,new Rect(from,2*h,to-from,h));
            var d=Origin.AddDays(Math.Floor(from/Zoom));
            for(var year=new DateTime(d.Year,1,1);X(year)<to;year=year.AddYears(1)){
                Label(year.ToString("yyyy"),X(year),X(year.AddYears(1)),0);
                if(X(year)>=from)dc.DrawRectangle(Brushes.White,null,new Rect(X(year),0,1,h));
            }
            DateTime period=tier switch{
                "Quarter"=>new DateTime(d.Year,1+(d.Month-1)/3*3,1),
                "Month"=>new DateTime(d.Year,d.Month,1),
                "Week"=>d.AddDays(-((int)d.DayOfWeek+6-s.FirstDay)%7),_=>d};
            while(X(period)<to)
            {
                var next=tier switch{"Quarter"=>period.AddMonths(3),"Month"=>period.AddMonths(1),"Week"=>period.AddDays(7),_=>period.AddDays(1)};
                double room=Math.Min(to,X(next))-Math.Max(from,X(period));
                string name=tier switch{
                    "Quarter"=>L.T("Q","Трим. ")+((period.Month-1)/3+1),
                    "Month"=>period.ToString("MMMM",culture),
                    "Week"=>WeekLabel(s,period,room,culture),
                    _=>period.ToString("dddd, dd MMMM",culture)};
                if(room<95&&tier=="Month")name=period.ToString("MMM",culture);
                Label(name,X(period),X(next),1);
                if(X(period)>=from)dc.DrawRectangle(ColorOf("#B6C8D9"),null,new Rect(X(period),h,1,h));
                period=next;
            }
        }
        int i=Math.Max(0,(int)Math.Floor(from/Zoom));
        if(step==0)i=Math.Max(0,i-Origin.AddDays(i).Day+1);else i-=i%step;
        while(i*Zoom<to)
        {
            var date=Origin.AddDays(i);int days=step==0?DateTime.DaysInMonth(date.Year,date.Month)-date.Day+1:step;
            double x=i*Zoom,end=x+days*Zoom;
            if(DayShade(s,week,date,step) is string tint)
                dc.DrawRectangle(ColorOf(tint),null,new Rect(x,lower,Zoom,ActualHeight-lower));
            if(head&&!hour){
                string title=step==0?date.ToString("MMM",culture):days==1?DayLabel(s,date,Math.Min(end,to)-Math.Max(x,from),culture):tier=="Quarter"||date.Month!=date.AddDays(days-1).Month?date.ToString("dd.MM"):date.ToString("dd")+"–"+date.AddDays(days-1).ToString("dd");
                Label(title,x,end,2);
            }
            if(hour)
            {
                int stride=Zoom<528?2:1;
                for(int k=0;k<24;k++){
                    double a=x+Zoom*k/24d;
                    if(head&&k%stride==0)Label(k.ToString("00"),a,a+Zoom*stride/24d,2);
                    if(k>0&&separators)dc.DrawRectangle(head?ColorOf(k%6==0?"#BBCFDF":"#DFE8F1"):grid,null,new Rect(a,lower,1,ActualHeight-lower));
                }
            }
            if(separators)dc.DrawRectangle(grid,null,new Rect(x,lower,1,ActualHeight-lower));
            i+=days;
        }
    }
}
