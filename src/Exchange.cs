using System.IO;
using System.Xml.Linq;
namespace OrclGANTT;
public static class Exchange
{
    public static Project ImportProject(string path)
    {
        var jobs=Import(path);
        return new(jobs,new Prefs{Hourly=jobs.Any(j=>j.TailMinutes>0||j.Edges.Any(e=>e.HourLag))});
    }
    public static Job[] Import(string path)
    {
        var file=new MPXJ.Net.UniversalProjectReader().Read(path);
        var list=file.Tasks.Where(t=>t.UniqueID>0&&!string.IsNullOrWhiteSpace(t.Name)).ToArray();
        if(list.Length==0) throw new InvalidDataException(L.T("No named tasks were found.","Няма задачи с име."));
        var ids=list.Select((t,i)=>(Id:Convert.ToInt32(t.UniqueID),Number:i+1)).ToDictionary(x=>x.Id,x=>x.Number);
        int previous=-1;
        return list.Select(t=>{
            var links=t.Predecessors.Where(l=>t.Summary!=true&&l.PredecessorTask?.Summary==false).Select(l=>
                new Edge(ids.GetValueOrDefault(Convert.ToInt32(l.PredecessorTask.UniqueID)),l.Type switch{
                    MPXJ.Net.RelationType.StartStart=>"SS",MPXJ.Net.RelationType.FinishFinish=>"FF",MPXJ.Net.RelationType.StartFinish=>"SF",_=>"FS"},
                    (int)Math.Round(l.Lag?.Units is MPXJ.Net.TimeUnit.Percent or MPXJ.Net.TimeUnit.Hours?l.Lag.DurationValue:l.Lag?.ConvertUnits(MPXJ.Net.TimeUnit.Days,file.ProjectProperties).DurationValue??0,MidpointRounding.AwayFromZero),
                    l.Lag?.Units==MPXJ.Net.TimeUnit.Percent,l.Lag?.Units==MPXJ.Net.TimeUnit.Hours))
                .Where(e=>e.Id>0).DistinctBy(e=>e.Id).ToArray();
            double duration=t.Duration?.ConvertUnits(MPXJ.Net.TimeUnit.Days,file.ProjectProperties).DurationValue??1;
            int durationMinutes=t.Milestone==true?0:checked((int)Math.Round(duration*480,MidpointRounding.AwayFromZero));
            int level=Math.Clamp(Convert.ToInt32(t.OutlineLevel)-1,0,previous+1);previous=level;
            var rule=t.ConstraintType switch{
                MPXJ.Net.ConstraintType.MustStartOn=>"Must start on",MPXJ.Net.ConstraintType.MustFinishOn=>"Must finish on",
                MPXJ.Net.ConstraintType.StartNoEarlierThan=>"Start no earlier than",MPXJ.Net.ConstraintType.StartNoLaterThan=>"Start no later than",
                MPXJ.Net.ConstraintType.FinishNoEarlierThan=>"Finish no earlier than",MPXJ.Net.ConstraintType.FinishNoLaterThan=>"Finish no later than",
                MPXJ.Net.ConstraintType.AsLateAsPossible=>"As late as possible",_=>"Flexible"};
            if(t.ConstraintDate==null&&rule!="As late as possible")rule="Flexible";
            return new Job(t.Name,(t.Start??DateTime.Today).Date,checked((durationMinutes+479)/480),Convert.ToInt32(t.PercentageComplete),[]){TailMinutes=durationMinutes%480,Level=level,Rule=rule,Limit=rule=="Flexible"?null:t.ConstraintDate?.Date,Deadline=t.Deadline?.Date,Cost=Convert.ToDecimal(t.FixedCost),ActualStart=t.ActualStart?.Date,
                ActualFinish=t.ActualStart!=null&&Convert.ToInt32(t.PercentageComplete)==100?t.ActualFinish?.Date:null,
                BaseStart=t.BaselineStart?.Date,BaseFinish=t.BaselineFinish?.Date,Notes=t.Notes?.ToString()??""}.Link(links);
        }).ToArray();
    }
    public static void Export(string path,Row[] rows,string? projectName=null)
    {
        XNamespace ns="http://schemas.microsoft.com/project";
        XElement E(string key,object value)=>new(ns+key,value);
        var root=new XElement(ns+"Project",E("SaveVersion",14),E("Name",projectName??Path.GetFileNameWithoutExtension(path)),
            E("ScheduleFromStart",1),E("StartDate",(rows.Length==0?DateTime.Today:rows.Min(r=>r.Start)).AddHours(8)),
            E("MinutesPerDay",480),E("MinutesPerWeek",2400),
            E("Tasks",rows.Select(r=>new XElement(ns+"Task",E("UID",r.Id),E("ID",r.Id),E("Name",r.Job.Name),E("Type",1),
            E("OutlineLevel",r.Job.Level+1),E("Start",r.ClockStart??r.Start.AddHours(8)),E("Finish",r.ClockFinish??r.Finish.AddHours(r.Job.Days==0?8:17)),
            E("Duration",r.ClockStart!=null&&!r.Summary?System.Xml.XmlConvert.ToString(TimeSpan.FromMinutes(Shifts.Minutes(r.Job))):$"PT{8*r.Job.Days}H0M0S"),E("DurationFormat",7),E("Milestone",r.Job.Days==0?1:0),E("Summary",r.Summary?1:0),
            E("FixedCost",r.Summary?0:r.Job.Cost*100m),E("PercentComplete",r.Job.Progress),
            r.Job.ActualStart is DateTime a?E("ActualStart",a.AddHours(8)):null,
            r.Job.ActualFinish is DateTime b?E("ActualFinish",b.AddHours(17)):null,
            E("ConstraintType",r.Job.Rule=="Flexible"?4:r.Job.Rule=="As late as possible"?1:Array.IndexOf(Rules.Types,r.Job.Rule)+1),
            E("ConstraintDate",(r.Job.Limit??r.Job.Earliest).Date.AddHours(r.Job.Rule.Contains("finish",StringComparison.OrdinalIgnoreCase)?17:8)),
            r.Job.Deadline is DateTime d?E("Deadline",d.AddHours(17)):null,E("Notes",r.Job.Notes),
            r.Job.Edges.Select(n=>new XElement(ns+"PredecessorLink",E("PredecessorUID",n.Id),E("Type",n.Type switch{"FF"=>0,"SF"=>2,"SS"=>3,_=>1}),E("LinkLag",n.Lag*(n.Percentage?1:n.HourLag?600:4800)),E("LagFormat",n.Percentage?19:n.HourLag?5:7))),
            r.Job.BaseStart is DateTime bs&&r.Job.BaseFinish is DateTime bf?new XElement(ns+"Baseline",E("Number",0),E("Start",bs.AddHours(8)),E("Finish",bf.AddHours(17))):null))));
        var temp=path+Guid.NewGuid()+".tmp";
        try{root.Save(temp);File.Move(temp,path,true);}finally{if(File.Exists(temp))File.Delete(temp);}
    }
}
