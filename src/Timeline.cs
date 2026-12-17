using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Controls;

public partial class IncidentCard
{
    public string Key="", Site="", Stage="", FirstError="", Address="", Control="", Note="", Changes="";
    public DateTime Start,Latest,End,Confirmed,Attempt;public Snapshot Candidate;public string Session="";
    public Review Interference;public string ReviewDate="";
    public int Failed;public Snapshot Before,Failure,After;
    public string Text(){return Brief()+"\r\n\r\nСравнение замеров\r\n"+Comparison()+"\r\n"+Control+"\r\n"+Changes;}
    public override string ToString(){return Start.ToLocalTime().ToString("dd.MM HH:mm:ss")+"   "+Site+"   "+(End==default(DateTime)?"• нет подтверждения":"• восстановлено");}
}
public class HistoryPoint
{
    public string Время{get;set;}
    public string Ресурс{get;set;}
    public string Этап{get;set;}
    public string Событие{get;set;}
}
public partial class App
{
    List<HistoryPoint> timeline=new List<HistoryPoint>();
    Dictionary<string,IncidentCard> cards=new Dictionary<string,IncidentCard>();

    string selectedCase;
    List<Uri> controlSites=new List<Uri>();
    Task<string> groupTask;DateTime groupCheck;
    void Point(string site,string stage,string message){
        timeline.Add(new HistoryPoint{Время=DateTime.Now.ToString("dd.MM HH:mm:ss"),Ресурс=site,Этап=stage,Событие=message});
        if(timeline.Count>3000)timeline.RemoveRange(0,100);
        if(Page==1)ShowEvents();
    }
    void CurrentEvents(){ShowCases19();}
    static void StepCard(MonitorItem t,Result r,DateTime at,bool wasDown){
        if(!r.Ok){
            if(t.Pending==null)t.Pending=new IncidentCard{Session=r.Session,Before=Snapshot.Take(t.LastGood),Failure=Snapshot.Take(r),Key=Guid.NewGuid().ToString("N"),Site=r.Target,Start=at,Address=r.Ip,FirstError=r.Conclusion,Stage=r.Stage,Control=r.ControlSummary};
            t.Pending.Failed++;
        }
        if(r.Ok&&!t.Detector.Down)t.LastGood=r;
        if(t.Pending==null)return;
        var c=t.Pending;c.Latest=at;
        if(!String.IsNullOrEmpty(r.RouteEvents))c.Changes=(c.Changes+"\r\n"+r.RouteEvents).Trim();
        if(c.Changes.Length>4000)c.Changes=c.Changes.Substring(c.Changes.Length-4000);
        if((r.Event??"").Contains("Проблема замечена"))c.Note=(c.Note+"\r\n"+r.Event).Trim();
        if(c.Note.Length>2000)c.Note=c.Note.Substring(c.Note.Length-2000);
        if(!r.Ok&&r.Analysis!=null&&(c.Interference==null||r.Analysis.Level>=c.Interference.Level)){
            c.Interference=r.Analysis;c.ReviewDate=r.Date;
        }
        if(!r.Ok){c.Candidate=null;c.Attempt=default(DateTime);}
        else if(wasDown&&c.Candidate==null){c.Attempt=at;c.Candidate=Snapshot.Take(r);}
        if(wasDown&&!t.Detector.Down){c.End=c.Attempt;c.After=c.Candidate;c.Confirmed=at;c.Candidate=null;}
        if(t.Detector.Down||wasDown)r.Card=Data.Read<IncidentCard>(Data.Json(c));
        if(r.Ok&&!t.Detector.Down)t.Pending=null;
    }
    static List<Uri> ParseGroup(Options o,List<Uri> targets){
        if(!o.UseControls)return new List<Uri>();
        var refs=o.ControlUrls.Split(new[]{';','\n','\r'},StringSplitOptions.RemoveEmptyEntries).Where(x=>x.Trim()!="").Select(Probe.Parse).Distinct().ToList();
        if(refs.Count<1||refs.Count>4||refs.Any(x=>targets.Contains(x)||x.Query!=""||x.Fragment!=""))
            throw new Exception("Для контроля укажите от 1 до 4 других URL без параметров и фрагментов.");
        return refs;
    }
    static async Task<string> Control(Uri u,int timeout,CancellationToken ct){
        var opts=new Options{Dns=true,Echo=false,Web=true,Tcp=false,Tls=false,Route=false,Timeout=timeout};
        var result=await Probe.Test(u,opts,1,ct);
        return u.GetLeftPart(UriPartial.Path)+"   "+result.State+"   "+result.Stage+" "+result.Code+"   "+result.Ms+" мс";
    }
    async Task<string> Group(CancellationToken ct){
        var stamp=DateTime.Now;
        var values=await Task.WhenAll(controlSites.Select(x=>Control(x,cfg.Timeout,ct)));
        string text=stamp.ToString("HH:mm:ss")+"   "+cfg.GroupName+"\r\n"+String.Join("\r\n",values);
        ct.ThrowIfCancellationRequested();return text;
    }
    static void IncludeControls(Result r){
        if(String.IsNullOrEmpty(r.ControlSummary)||r.Findings==null)return;
        var lines=r.ControlSummary.Split(new[]{"\r\n"},StringSplitOptions.RemoveEmptyEntries).Skip(1).ToArray();
        if(lines.Length==0)return;
        int ok=lines.Count(x=>x.Contains("   Успешно   "));
        r.ControlTotal=lines.Length;r.ControlOk=ok;
        string note=String.Format("Ответили успешно {0} из {1}. ",ok,lines.Length);
        if(ok>0&&!r.Ok)note+="Во время сбоя часть других сайтов открывалась.";
        if(ok==0&&!r.Ok)note+="Проблема затронула и другие адреса. Проверьте локальную сеть и шлюз.";
        r.Findings=r.Findings.Concat(new[]{new Finding("Контрольная группа",ok==lines.Length?"Доступна":ok==0?"Нет успехов":"Частично",note)}).ToArray();
    }
    Task<string> CheckGroup(CancellationToken ct){
        if(controlSites.Count==0)return Task.FromResult("");
        if(groupTask==null||(groupTask.IsCompleted&&(DateTime.UtcNow-groupCheck).TotalSeconds>=Math.Max(5,cfg.Period-1))){
            groupCheck=DateTime.UtcNow;groupTask=Group(ct);}
        return groupTask;
    }
    void AddCase(MonitorItem t,Result r,DateTime started,bool wasDown){
        StepCard(t,r,started,wasDown);
        if(r.Card!=null){
            cards[r.Card.Key]=r.Card;
            if(cards.Count>500)cards.Remove(cards.Values.OrderBy(x=>x.Latest).First().Key);
            if(Page==8)ShowCases19();
        }
    }
    void RouteChanged(MonitorItem t,string s){
        if(!targets.Contains(t))return;
        var line=DateTime.Now.ToString("HH:mm:ss")+"   "+s;
        t.Changes.Add(line);if(t.Changes.Count>60)t.Changes.RemoveAt(0);
        Point(t.U.Host,"MTR",s);Log(t.U.Host+"   "+s);
    }
    void Setup14(){
        Get<ComboBox>("Span").SelectedIndex=0;
        foreach(var key in new[]{"Span","HopIndex"})Get<ComboBox>(key).SelectionChanged+=(s,e)=>DrawRoute();
        Get<Canvas>("HopGraph").SizeChanged+=(s,e)=>DrawRoute();
        Click("OpenCases",()=>Tab(8));
    }
}
