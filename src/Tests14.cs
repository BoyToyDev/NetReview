using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Controls;

public partial class App
{
    void Demo14(Action<string> snapshot){
        Tab(2);
        var path=new Route();
        path.Reset("192.0.2.80",3);
        for(int n=0;n<94;n++){
            for(int i=0;i<3;i++)path.Rows[i].Add(i==0?"192.0.2.1":i==1?(n<55?"192.0.2.4":"192.0.2.5"):(n==37||n==38?null:"192.0.2.80"),2+7*i+Math.Abs(5*Math.Sin(n*.22))+(i==2&&n>30&&n<43?36:0));
            path.SaveRound(3,DateTime.Now.AddSeconds(n-94));
        }
        Box("Mtr").Text="Пример   •   94 цикла\r\n №  Узел                                Нет     Отв./все     Мин     Ср   Макс   Посл.\r\n"+String.Join("\r\n",path.Rows.Select((v,i)=>" "+(i+1)+"  "+v));
        ShowPath(path);snapshot("route-demo");ShowPath(null);Box("Mtr").Clear();
        var start=new DateTime(2026,12,16,10,15,0,DateTimeKind.Local);
        var card=new IncidentCard{Key="demo",Start=start,Latest=start.AddMinutes(2),End=start.AddMinutes(2),Site="https://example.org",Address="192.0.2.80",Stage="TLS",Failed=3,FirstError="Согласование TLS не завершилось за 3500 мс."};
        card.Before=new Snapshot{Date="2026-12-16 10:14:30",Ip="192.0.2.80",Dns="7 мс",Ping="1/1",Tcp="20 мс",Tls="45 мс",Http="200"};
        card.Failure=new Snapshot{Date="2026-12-16 10:15:00",Ip="192.0.2.80",Dns="8 мс",Ping="1/1",Tcp="21 мс",Tls="Тайм-аут",Http="—"};
        card.After=new Snapshot{Date="2026-12-16 10:17:00",Ip="192.0.2.80",Dns="9 мс",Ping="1/1",Tcp="20 мс",Tls="43 мс",Http="200"};
        card.Interference=new Review{Level=2,Reason="TCP установлен. Ответ на ClientHello не зафиксирован. Сам по себе тайм-аут не доказывает вмешательство."};card.ReviewDate=card.Failure.Date;
        card.Confirmed=card.End.AddSeconds(30);cards.Add(card.Key,card);
        string[] stages={"TLS","Контроль","MTR","HTTP"};
        string[] events={"Истекло время ожидания","Доступны 2 сайта из 2","Узел 2   192.0.2.4 → 192.0.2.5","HTTP 200   •   восстановлено"};
        for(int i=0;i<4;i++)timeline.Add(new HistoryPoint{Время=start.AddSeconds(i*40).ToString("dd.MM HH:mm:ss"),Ресурс="example.org",Этап=stages[i],Событие=events[i]});
        Tab(8);CurrentEvents();snapshot("incident-demo");cards.Clear();timeline.Clear();CurrentEvents();
    }
    void Tests14(){
        var path=new Route();
        var now=DateTime.Now;
        path.Observe(0,"192.0.2.1",11,now.AddMinutes(-2));
        path.Observe(0,null,0,now.AddSeconds(-3));
        if(path.Changes()!="")throw new Exception("Timeout must not change route");
        path.Observe(0,"192.0.2.2",22,now);
        if(path.Window(0,1).Length!=2||path.Window(0,5).Length!=3||!path.Changes().Contains("192.0.2.2"))throw new Exception("Route history");
        var options=new Options{UseControls=true,ControlUrls="https://example.org;https://example.org;https://example.net"};
        var check=new Result{Stage="TCP",ControlSummary="Группа\r\nexample.org   Успешно   HTTP 200"};
        check.Findings=Assessment.Evaluate(check);IncludeControls(check);
        if(!check.Findings.Any(x=>x.Area=="Контрольная группа"&&x.Verdict=="Доступна"))throw new Exception("Control evidence");
        if(ParseGroup(options,new List<Uri>()).Count!=2)throw new Exception("Control group");
        if(WindowsCapture.Run(new[]{"--windows-capture","invalid"})!=2)throw new Exception("Capture validation");
        var item=new MonitorItem();var at=now.ToUniversalTime();
        Result r=null;
        foreach(bool ok in new[]{false,true,false,false,true,true}){
            bool down=item.Detector.Down;
            r=new Result{Target="https://example.org",Ok=ok,Stage=ok?"HTTP":"TLS",ControlSummary="sample control",RouteEvents="sample change",Conclusion="sample failure"};
            r.Event=item.Detector.Update(ok,options,at);
            StepCard(item,r,at,down);
            at=at.AddSeconds(30);
        }
        if(r.Card==null||r.Card.Before==null||r.Card.Failure==null||r.Card.After==null||!r.Card.Text().Contains("Сравнение замеров"))throw new Exception("Incident snapshots");
        if(r.Card==null||r.Card.Failed!=2||(r.Card.End-r.Card.Start).TotalSeconds!=60||(r.Card.Confirmed-r.Card.Start).TotalSeconds!=90||item.Pending!=null)throw new Exception("Incident lifetime");
        foreach(var fmt in new[]{"HTML","TXT","CSV","JSON"}){
            var data=Data.Export(r,fmt);
            if(!data.Contains("sample failure")||!data.Contains("sample control")||!data.Contains("sample change"))throw new Exception("Export "+fmt);
        }
        if(Data.Read<Result>(Data.Json(r)).Card.Key!=r.Card.Key)throw new Exception("Card JSON");
    }
}
