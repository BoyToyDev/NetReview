using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Controls;

public class IncidentCard
{
    public string Key="", Site="", Stage="", FirstError="", Address="", Control="", Note="", Changes="";
    public DateTime Start,Latest,End;
    public int Failed;public Snapshot Before,Failure,After;
    public string Text(){
        var duration=(End==default(DateTime)?Latest:End)-Start;
        return Site+"\r\n"+(End==default(DateTime)?"Восстановление не подтверждено":"Связь восстановлена")+
            "\r\nНачало   "+Start.ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss")+
            "\r\n"+(End==default(DateTime)?"Последний замер   ":"Подтверждено   ")+(End==default(DateTime)?Latest:End).ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss")+
            "\r\nИнтервал   "+(duration.Days>0?duration.Days+" дн. ":"")+duration.ToString(@"hh\:mm\:ss")+"   •   ошибок "+Failed+
            "\r\nЭтап   "+Stage+"   •   IP   "+Address+Explain.Section("Первый сбой",FirstError)+Explain.Section("Сравнение замеров",Snapshot.Compare(Before,Failure,After))+Explain.Section("Контрольные сайты",Control)+Explain.Section("Изменения",Changes)+Explain.Section("Заметки",Note);
    }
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
    bool fromHistory;
    string selectedCase;
    List<Uri> controlSites=new List<Uri>();
    Task<string> groupTask;DateTime groupCheck;
    void Point(string site,string stage,string message){
        timeline.Add(new HistoryPoint{Время=DateTime.Now.ToString("dd.MM HH:mm:ss"),Ресурс=site,Этап=stage,Событие=message});
        if(timeline.Count>3000)timeline.RemoveRange(0,100);
        if(Page==8&&!fromHistory)ShowEvents();
    }
    void ShowEvents(){
        if(fromHistory)return;
        var filter=Box("EventFilter").Text.Trim();
        Get<DataGrid>("Timeline").ItemsSource=timeline.AsEnumerable().Reverse().Where(e=>(e.Ресурс+" "+e.Этап+" "+e.Событие).IndexOf(filter,StringComparison.OrdinalIgnoreCase)>=0).Take(600).ToList();
    }
    void ShowCases(IEnumerable<IncidentCard> values){
        var box=Get<ComboBox>("Cases");
        var list=values.OrderByDescending(x=>x.Start).ToList();
        string keep=selectedCase;
        box.ItemsSource=list;box.SelectedItem=list.FirstOrDefault(x=>x.Key==keep)??list.FirstOrDefault();
        if(list.Count==0)Box("Card").Text="Подтверждённых сбоев пока нет. Порог ошибок задаётся в настройках.";
    }
    void CasesFromHistory(){
        Refresh();fromHistory=true;
        var source=saved.Where(x=>x.Card!=null).GroupBy(x=>x.Card.Key).Select(x=>x.OrderByDescending(y=>y.Card.Latest).First().Card);
        ShowCases(source);
        Get<DataGrid>("Timeline").ItemsSource=saved.Select(r=>new HistoryPoint{Время=r.Date,Ресурс=r.Target,Этап=r.Stage,Событие=r.State+" "+r.Code+" "+r.Event+" "+r.ControlSummary+" "+r.RouteEvents}).ToList();
        Label("EventMode","История SQLite • последние сохранённые измерения");Box("EventFilter").IsEnabled=false;
    }
    void CurrentEvents(){fromHistory=false;Box("EventFilter").IsEnabled=true;ShowCases(cards.Values);ShowEvents();Label("EventMode","Текущий запуск • до 600 последних совпадений");}
    static void StepCard(MonitorItem t,Result r,DateTime at,bool wasDown){
        if(!r.Ok){
            if(t.Pending==null)t.Pending=new IncidentCard{Before=Snapshot.Take(t.LastGood),Failure=Snapshot.Take(r),Key=Guid.NewGuid().ToString("N"),Site=r.Target,Start=at,Address=r.Ip,FirstError=r.Conclusion,Stage=r.Stage,Control=r.ControlSummary};
            t.Pending.Failed++;
        }
        if(r.Ok&&!t.Detector.Down)t.LastGood=r;
        if(t.Pending==null)return;
        var c=t.Pending;c.Latest=at;
        if(!String.IsNullOrEmpty(r.RouteEvents))c.Changes=(c.Changes+"\r\n"+r.RouteEvents).Trim();
        if(c.Changes.Length>4000)c.Changes=c.Changes.Substring(c.Changes.Length-4000);
        if(!String.IsNullOrEmpty(r.Event))c.Note=(c.Note+"\r\n"+r.Event).Trim();
        if(c.Note.Length>2000)c.Note=c.Note.Substring(c.Note.Length-2000);
        if(wasDown&&!t.Detector.Down){c.End=at;c.After=Snapshot.Take(r);}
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
        ct.ThrowIfCancellationRequested();Point(cfg.GroupName,"Контроль",String.Join(" | ",values));return text;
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
            if(!fromHistory)ShowCases(cards.Values);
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
        Get<ComboBox>("Cases").SelectionChanged+=(s,e)=>{
            var c=Get<ComboBox>("Cases").SelectedItem as IncidentCard;
            if(c!=null){bool same=selectedCase==c.Key;selectedCase=c.Key;if(same)RefreshLog(Box("Card"),c.Text());else Box("Card").Text=c.Text();}};
        Click("SavedCases",CasesFromHistory);Click("ThisRun",CurrentEvents);
        Click("OpenCases",()=>{Tab(8);CurrentEvents();});
        Click("CopyCard",()=>System.Windows.Clipboard.SetText(Box("Card").Text));
        Box("EventFilter").TextChanged+=(s,e)=>ShowEvents();
        Get<TabControl>("Tabs").SelectionChanged+=(s,e)=>{if(e.OriginalSource==s&&Page==8&&!fromHistory)CurrentEvents();};
        CurrentEvents();
    }
}
