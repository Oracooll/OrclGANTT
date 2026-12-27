using System.IO;
using System.Xml.Linq;
namespace OrclGANTT;
public static class Exchange
{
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
                    (int)Math.Round(l.Lag?.ConvertUnits(MPXJ.Net.TimeUnit.Days,file.ProjectProperties).DurationValue??0,MidpointRounding.AwayFromZero)))
                .Where(e=>e.Id>0).DistinctBy(e=>e.Id).ToArray();
            double duration=t.Duration?.ConvertUnits(MPXJ.Net.TimeUnit.Days,file.ProjectProperties).DurationValue??1;
            int level=Math.Clamp(Convert.ToInt32(t.OutlineLevel)-1,0,previous+1);previous=level;
            return new Job(t.Name,(t.Start??DateTime.Today).Date,t.Milestone==true?0:checked((int)Math.Ceiling(duration)),Convert.ToInt32(t.PercentageComplete),[]){Level=level}.Link(links);
        }).ToArray();
    }
    public static void Export(string path,Row[] rows)
    {
        XNamespace ns="http://schemas.microsoft.com/project";
        XElement E(string key,object value)=>new(ns+key,value);
        var root=new XElement(ns+"Project",E("SaveVersion",14),E("Name",Path.GetFileNameWithoutExtension(path)),
            E("ScheduleFromStart",1),E("StartDate",(rows.Length==0?DateTime.Today:rows.Min(r=>r.Start)).AddHours(8)),
            E("MinutesPerDay",480),E("MinutesPerWeek",2400),
            E("Tasks",rows.Select(r=>new XElement(ns+"Task",E("UID",r.Id),E("ID",r.Id),E("Name",r.Job.Name),E("Type",1),
            E("OutlineLevel",r.Job.Level+1),E("Start",r.Start.AddHours(8)),E("Finish",r.Finish.AddHours(r.Job.Days==0?8:17)),
            E("Duration",$"PT{8*r.Job.Days}H0M0S"),E("DurationFormat",7),E("Milestone",r.Job.Days==0?1:0),E("Summary",r.Summary?1:0),
            E("PercentComplete",r.Job.Progress),E("ConstraintType",4),E("ConstraintDate",r.Job.Earliest.Date.AddHours(8)),
            r.Job.Edges.Select(n=>new XElement(ns+"PredecessorLink",E("PredecessorUID",n.Id),E("Type",n.Type switch{"FF"=>0,"SF"=>2,"SS"=>3,_=>1}),E("LinkLag",n.Lag*4800),E("LagFormat",7)))))));
        var temp=path+Guid.NewGuid()+".tmp";
        try{root.Save(temp);File.Move(temp,path,true);}finally{if(File.Exists(temp))File.Delete(temp);}
    }
}



