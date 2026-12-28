using System.Globalization;
namespace OrclGANTT;

// Positions count working minutes from the common project origin.
internal sealed class Intervals
{
    internal record struct Slot(int Start,int End);
    readonly Dictionary<string,Slot[]> rules=new();
    readonly Slot[] standard;
    readonly Axis axis;
    readonly List<int> starts=[0];
    internal Intervals(Job job,Axis calendar)
    {
        axis=calendar;
        standard=[new(job.ShiftStart,job.ShiftStart+job.ShiftMinutes)];
        if(job.Elapsed)throw new FormatException(L.T("Remove intervals before choosing elapsed time.","Премахнете интервалите преди непрекъснат режим."));
        int line=0;
        foreach(string raw in job.Intervals.Split('\n'))
        {
            line++;
            if(string.IsNullOrWhiteSpace(raw))continue;
            FormatException Invalid()=>new(L.T("Invalid or overlapping intervals on line ","Невалидни или застъпващи се интервали на ред ")+line);
            int Minute(string value)
            {
                if(value=="24:00")return 1440;
                if(!TimeOnly.TryParseExact(value,"HH:mm",CultureInfo.InvariantCulture,DateTimeStyles.None,out var t))throw Invalid();
                return t.Hour*60+t.Minute;
            }
            var parts=raw.Split('=',StringSplitOptions.TrimEntries);
            var key=parts[0];
            if(parts.Length!=2||rules.ContainsKey(key)||key!="*"&&!(key.Length==1&&key[0]>='1'&&key[0]<='7')&&
                !DateOnly.TryParseExact(key,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out _))throw Invalid();
            var slots=new List<Slot>();
            foreach(string window in parts[1].Split(',',StringSplitOptions.TrimEntries))
            {
                var range=window.Split('-',StringSplitOptions.TrimEntries);
                if(range.Length!=2)throw Invalid();
                int a=Minute(range[0]),b=Minute(range[1]);
                if(a>=b||slots.Count>0&&a<slots[^1].End)throw Invalid();
                slots.Add(new(a,b));
            }
            rules.Add(key,slots.ToArray());
        }
    }
    internal Slot[] On(DateTime date)
    {
        if(rules.TryGetValue(date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture),out var slots))return slots;
        if(rules.TryGetValue((((int)date.DayOfWeek+6)%7+1).ToString(),out slots))return slots;
        return rules.GetValueOrDefault("*",standard);
    }
    int Offset(int day)
    {
        while(starts.Count<=day){
            var slots=On(axis.At(starts.Count-1));
            starts.Add(starts[^1]+slots.Sum(s=>s.End-s.Start));
        }
        return starts[day];
    }
    internal int Start(DateTime date)=>Offset(Math.Max(0,axis.Index(date.Date)));
    internal DateTime At(int position,bool finish)
    {
        bool end=finish&&position>0;
        int target=end?position-1:position;
        while(starts[^1]<=target)Offset(starts.Count);
        int day=starts.BinarySearch(target);
        if(day<0)day=~day-1;
        var date=axis.At(day);
        int remaining=target-starts[day];
        foreach(var slot in On(date))
        {
            int length=slot.End-slot.Start;
            if(remaining<length)return date.AddMinutes(slot.Start+remaining+(end?1:0));
            remaining-=length;
        }
        throw new InvalidOperationException();
    }
    internal int Position(DateTime date,bool finish)
    {
        int position=Start(date);
        if(axis.Working(date)){
            int minutes=(int)date.TimeOfDay.TotalMinutes;
            foreach(var slot in On(date))position+=Math.Clamp(minutes-slot.Start,0,slot.End-slot.Start);
        }
        if(finish&&(position==0||At(position,true)<date))position++;
        return position;
    }
}
