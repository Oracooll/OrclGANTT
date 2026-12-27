using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Net.Http;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
namespace OrclGANTT;
public record Holiday(DateTime Date,string Name,string Bulgarian)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public string Label=>L.T(Name,Bulgarian);
    public override string ToString()=>Date.ToString("dd.MM.yyyy")+"    "+Label;
}
internal static class BulgarianDays
{
    static readonly HttpClient Http=new(){Timeout=TimeSpan.FromSeconds(30),MaxResponseContentBufferSize=256000};
    static readonly Dictionary<int,string> Fixed=new(){
        [101]="Нова година",[303]="Освобождение на България",[501]="Ден на труда",
        [506]="Гергьовден",[524]="Ден на българската просвета и култура и на славянската писменост",
        [906]="Съединение на България",[922]="Независимост на България",
        [1224]="Бъдни вечер",[1225]="Рождество Христово",[1226]="Рождество Христово"};
    internal static (int First,int Last) Range(Row[] rows,Prefs s)
    {
        int first=(s.ProjectStart??DateTime.Today).Year;
        if(rows.Length==0)return (first,s.Target is DateTime t?Math.Max(t.Year,first):first);
        int start=Math.Min(s.ProjectStart?.Year??9800,rows.Min(r=>r.Start.Year));
        int finish=rows.Max(r=>Math.Max(r.Finish.Year,r.Job.Deadline?.Year??0));
        return (start,Math.Max(finish,s.Target?.Year??0));
    }
    internal static Holiday[] Parse(int year,string json)
    {
        using var doc=JsonDocument.Parse(json);
        var dates=new Dictionary<DateTime,Holiday>();
        foreach(var entry in doc.RootElement.EnumerateArray())
        {
            if(entry.GetProperty("countryCode").GetString()!="BG"||!entry.GetProperty("nationalHoliday").GetBoolean()||
                !entry.GetProperty("holidayTypes").EnumerateArray().Any(k=>k.GetString()=="Public"))continue;
            var date=DateTime.ParseExact(entry.GetProperty("date").GetString()!,"yyyy-MM-dd",CultureInfo.InvariantCulture);
            if(date.Year!=year||date.Month==11&&date.Day==1)continue;
            string name=entry.GetProperty("name").GetString()??"Public holiday";
            string local=name switch{
                "Good Friday"=>"Разпети петък","Holy Saturday"=>"Велика събота","Easter Sunday"=>"Великден","Easter Monday"=>"Великденски понеделник",
                _=>Fixed.GetValueOrDefault(date.Month*100+date.Day,"Неприсъствен ден")};
            if(dates.TryGetValue(date,out var old)){
                if(old.Name==name)continue;
                name=old.Name+" / "+name;local=old.Bulgarian+" / "+local;
            }
            dates[date]=new(date,name,local);
        }
        if(dates.Count==0||year>=2017&&Fixed.Keys.Any(k=>!dates.ContainsKey(new DateTime(year,k/100,k%100))))
            throw new InvalidDataException(L.T("Incomplete holiday data for ","Непълни данни за ")+year);
        return Observed(year,dates);
    }
    static Holiday[] Observed(int year,Dictionary<DateTime,Holiday> dates)
    {
        // Article 154(2) applies to fixed holidays, not to the Easter weekend.
        if(year>=2017)foreach(var k in Fixed.Keys.Order()){
            var day=new DateTime(year,k/100,k%100);
            if(!Strip.Weekend(day))continue;
            var next=day.AddDays(1);
            while(Strip.Weekend(next)||dates.ContainsKey(next))next=next.AddDays(1);
            dates[next]=new(next,"Day off for "+day.ToString("dd.MM"),"Почивен ден за "+day.ToString("dd.MM"));
        }
        return dates.Values.OrderBy(x=>x.Date).ToArray();
    }
    static readonly System.Collections.Concurrent.ConcurrentDictionary<int,Holiday[]> cache=new();
    internal static Holiday[] Local(int year)=>cache.GetOrAdd(year,Build);
    static Holiday[] Build(int year)
    {
        if(year is <2017 or >9800)return [];
        var days=new Dictionary<DateTime,Holiday>();
        void Add(DateTime date,string name,string bg){
            if(days.TryGetValue(date,out var old)){name=old.Name+" / "+name;bg=old.Bulgarian+" / "+bg;}
            days[date]=new(date,name,bg);
        }
        foreach(var pair in Fixed)Add(new DateTime(year,pair.Key/100,pair.Key%100),"BG • "+pair.Value,pair.Value);
        int d=(19*(year%19)+15)%30;
        int n=d+(2*(year%4)+4*(year%7)-d+34)%7+114;
        var easter=new JulianCalendar().ToDateTime(year,n/31,n%31+1,0,0,0,0);
        Add(easter.AddDays(-2),"Good Friday","Разпети петък");
        Add(easter.AddDays(-1),"Holy Saturday","Велика събота");
        Add(easter,"Easter Sunday","Великден");
        Add(easter.AddDays(1),"Easter Monday","Великденски понеделник");
        if(year==2025)Add(new(2025,12,31),"Day off","Неприсъствен ден");
        if(year==2026)Add(new(2026,1,2),"Day off","Неприсъствен ден");
        return Observed(year,days);
    }
    internal static IEnumerable<Holiday> ForYear(Prefs p,int year)=>
        p.BulgarianCalendar&&!p.ImportYears.Contains(year)?Local(year):p.PublicDays.Where(x=>x.Date.Year==year);
    internal static async Task<Holiday[]> Download(int first,int last,CancellationToken cancel)
    {
        if(first<1900||last>9800||last<first||last-first>100)throw new ArgumentOutOfRangeException(nameof(first),L.T("Choose a range up to 101 years.","Изберете период до 101 години."));
        var list=new List<Holiday>();
        for(int year=first;year<=last;year++){
            using var request=new HttpRequestMessage(HttpMethod.Get,$"https://nagerholidays.com/api/v4/Holidays/BG/{year}");
            request.Headers.UserAgent.ParseAdd("OrclGANTT/1.0.2");
            using var response=await Http.SendAsync(request,cancel).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            list.AddRange(Parse(year,await response.Content.ReadAsStringAsync(cancel).ConfigureAwait(false)));
        }
        return list.ToArray();
    }
}
public partial class MainWindow
{
    void HolidayDialog()
    {
        var p=Plan.Settings;
        var range=BulgarianDays.Range(Plan.Rows,p);
        var f=new Form(this,"BG holidays"){Width=585};
        f.Hint(L.T("Bulgaria • Nager.Holidays • Only country and years are sent. Review dates before applying. Weekend substitutes are calculated locally from 2017.",
            "България • Nager.Holidays • Изпращат се само държавата и годините. Проверете датите преди прилагане. Заместващите почивни дни се изчисляват от 2017 г. нататък."));
        var first=f.Text(L.T("From year","От година"),range.First.ToString());
        var last=f.Text(L.T("Through year","До година"),range.Last.ToString());
        var fetch=new Button{Content=L.T("Find holidays online","Намери празниците онлайн"),Padding=new Thickness(10,6,10,6)};
        var note=new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,8)};
        var choices=new ListBox{Height=240};
        var selected=new List<CheckBox>();
        var status=new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,5,0,5)};
        void Load(IEnumerable<Holiday> holidays){
            choices.Items.Clear();selected.Clear();
            foreach(var item in holidays.OrderBy(x=>x.Date)){
                var line=new CheckBox{Tag=item,Content=item.ToString(),IsChecked=true,Padding=new Thickness(4,0,4,0)};
                choices.Items.Add(line);selected.Add(line);
            }
            note.Text=L.T("Dates in this project • ","Дати в проекта • ")+selected.Count;
        }
        if(range.Last-range.First>100)throw new FormatException(L.T("Check project dates.","Проверете датите на проекта."));
        var years=Enumerable.Range(range.First,range.Last-range.First+1).ToHashSet();
        Load(years.SelectMany(y=>BulgarianDays.ForYear(p,y)));
        using var cancel=new CancellationTokenSource();
        bool loading=false;
        fetch.Click+=async (_,_)=>{
            if(loading)return;
            loading=true;fetch.IsEnabled=false;first.IsEnabled=last.IsEnabled=false;
            status.Text=L.T("Looking up holidays…","Търсене на празници…");
            try{
                int a=int.Parse(first.Text),b=int.Parse(last.Text);
                var result=await BulgarianDays.Download(a,b,cancel.Token);
                if(cancel.IsCancellationRequested)return;
                var keep=selected.Where(x=>x.IsChecked==true).Select(x=>(Holiday)x.Tag).Where(x=>x.Date.Year<a||x.Date.Year>b);
                years.UnionWith(Enumerable.Range(a,b-a+1));
                Load(keep.Concat(result).DistinctBy(x=>x.Date).ToArray());
                status.Text=L.T("Loaded ","Заредени дати: ")+result.Length+"  •  "+a+" – "+b;
            }catch(Exception ex){
                status.Text=L.T("No change. Check the connection or years. ","Без промяна. Проверете връзката или годините. ")+ex.GetBaseException().Message;
            }finally{loading=false;first.IsEnabled=last.IsEnabled=fetch.IsEnabled=true;}
        };
        f.Closed+=(_,_)=>cancel.Cancel();
        f.Add(fetch);f.Add(status);f.Add(note);f.Add(choices);
        var off=f.Check(L.T("Also exclude from work","И като неработни дни"),p.ExcludePublic);
        f.Hint(L.T("Checked dates use weekend shading. Excluding them also recalculates the schedule. Manual calendar exceptions stay unchanged.","Избраните дати се оцветяват като събота и неделя. Отметката за неработни дни преизчислява графика. Ръчно добавените почивни дни се запазват."));
        f.ShowForm(()=>{
            if(loading)throw new InvalidOperationException(L.T("Wait for the download.","Изчакайте изтеглянето."));
            var days=selected.Where(x=>x.IsChecked==true).Select(x=>(Holiday)x.Tag).ToArray();
            var saved=p.PublicDays.Where(x=>!years.Contains(x.Date.Year)).Concat(days).ToArray();
            Configure(p with{PublicDays=saved,ImportYears=p.ImportYears.Concat(years).Distinct().Order().ToArray(),ExcludePublic=off.IsChecked==true,Shade=days.Length>0||p.Shade});
        });
    }
}
