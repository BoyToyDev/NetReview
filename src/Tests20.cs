using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Controls;
using System.Threading;
using System.Threading.Tasks;
using System.Net;
using System.Net.Sockets;
using System.Text;
public partial class App {
 static Session20 Demo20(int kind){
  var pack=Session20.Empty("NetReview-demo-"+kind);const string site="https://example.org/";
  var origin=new DateTimeOffset(2026,12,17,10,47,0,TimeSpan.FromHours(3));
  Func<int,string> stamp=n=>origin.AddSeconds(30*n).ToOffset(TimeSpan.FromHours(kind==1?3:5)).ToString("yyyy-MM-dd HH:mm:ss zzz");
  Action<int,int> outage=(start,end)=>pack.Incidents.Add(new Break20{Site=site,Start=stamp(start),Latest=stamp(end+1),End=stamp(end),Confirmed=stamp(end+1)});
  if(kind==1){outage(2,26);outage(30,34);outage(40,43);}
  else{outage(6,12);outage(31,35);outage(47,50);}
  var o=new Options{Period=30};
  for(int j=0;j<54;j++){
   var at=Session20.Parse(stamp(j));bool bad=pack.Incidents.Any(i=>i.Begin<=at&&i.Until>at);
   bool tcp=kind==2&&j>=31&&j<35;int n=20+j*25;
   var r=new Result{Date=stamp(j),Target=site,Stage=!bad?"HTTP":tcp?"TCP":"TLS",Ok=!bad,Known=true,ErrorKind=bad?"TimedOut":"",Code=bad?"":"200",Ip="192.0.2.80",
    DnsMs=3,TcpMs=tcp?-1:16,TcpConnected=!tcp,TlsConnected=!bad,TlsMs=bad?-1:21,Ms=bad?3500:118+(j%5)*3,Avg=14,
    External=kind==1?"198.51.100.24  ·  AS64500":"203.0.113.16  ·  AS64501",Gateway="192.0.2.1 1 мс",
    Route=" 1  192.0.2.1   0.0%  "+n+"/"+n+"   1.0\r\n 2  192.0.2.80   0.0%  "+n+"/"+n+"   14.0",RouteTotals=new[]{(double)n,14.0*n}};
   pack.Samples.Add(Measure20.Take(r,o));
  }
  return pack;
 }
 static void Http20(){
  Task.Run(async ()=>{
   var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();
   try{
    var ct=CancellationToken.None;int port=((IPEndPoint)listener.LocalEndpoint).Port;
    var job=Probe.Test(new Uri("http://127.0.0.1:"+port+"/"),new Options{Echo=false,Tcp=false,Tls=false,Expected="OK"},1,ct);
    for(int k=0;k<2;k++){
     using(var peer=await Probe.Limit(listener.AcceptTcpClientAsync(),4000,ct)){
      var stream=peer.GetStream();var input=new byte[8192];await Probe.Limit(stream.ReadAsync(input,0,input.Length),3000,ct);
      var bytes=Encoding.ASCII.GetBytes(k==0?"HTTP/1.1 302 Found\r\nLocation: /ok?hidden=1\r\nContent-Length: 0\r\nConnection: close\r\n\r\n":"HTTP/1.1 200 OK\r\nContent-Length: 2\r\nConnection: close\r\n\r\nOK");
      await stream.WriteAsync(bytes,0,bytes.Length);
     }
    }
    var result=await job;
    if(!result.Ok||result.FirstBodyMs<0||result.BodyBytes!=2||!result.Redirects.Contains("302")||result.Details.Contains("hidden=1"))throw new Exception("HTTP redirect / body "+result.Details);
   }finally{listener.Stop();}
  }).GetAwaiter().GetResult();
 }
 void Tests20(Action<string> snapshot){
  Http20();
  Config20(4);Tab(7);snapshot("diagnostics20");Config20(0);Tab(0);
  foreach(int index in Enumerable.Range(0,6))if(Get<StackPanel>("ConfigPane"+index).Children.Count==0)throw new Exception("settings");
  if(Get<ComboBox>("TimeScale").Items.Count!=6)throw new Exception("time ranges");
  if(!Get<Expander>("Parameters").IsExpanded||new Options().Count!=10||new Options().Rounds!=30)throw new Exception("check defaults");
  var sqlite=Data.Full("session20.db");
  using(var db=new Store(sqlite)){
   for(int j=0;j<135;j++)db.Save(new Result{Session="export",Monitoring=true,Date=new DateTimeOffset(2026,12,17,8,0,0,TimeSpan.Zero).AddSeconds(30*j).ToString("yyyy-MM-dd HH:mm:ss zzz"),Target="https://example.org/",Stage="HTTP",Known=true,Ok=true,Code="200",Profile=Data.Json(new Options{Expected="private-example-marker"}),Network="private-interface-marker",External="192.0.2.111",Route="MTR"});
  }
  var archive=Pack20(sqlite,new SessionRow(Load19(sqlite)));
  archive.Write("roundtrip.json");var again=Session20.Read("roundtrip.json");
  if(again.Samples.Count!=135||again.Samples.First().Period!=30||again.Samples.Last().Route!="MTR"||File.ReadAllText("roundtrip.json").Contains("private-"))throw new Exception("session exchange");
  var a=Demo20(1);var b=Demo20(2);
  a.Write("demo-A.json");b.Write("demo-B.json");
  var x=Session20.Read("demo-A.json");var y=Session20.Read("demo-B.json");
  if(x.Samples[0].At!=y.Samples[0].At)throw new Exception("timezone mismatch");
  var v=View20.Views("",x).Single();var body=v.Support();
  if(!body.Contains("тайм-аут × 24")||!body.Contains("каждые 30 с")||!body.Contains("Сбой 3")||!body.Contains("600/600")||!body.Contains("HTTP 200"))throw new Exception("report "+body);
  File.WriteAllText("support-demo.txt",body);
  Tab(11);Add20("demo-A",x);Add20("demo-B",y);Show20();var report=Box("Cross").Text;
  foreach(var word in new[]{"признаки совпадают","признаки различаются","пересечения с подтверждёнными сбоями demo-A нет","пересечения с подтверждёнными сбоями demo-B нет"})if(!report.Contains(word))throw new Exception(word+" "+report);
  File.WriteAllText("compare-demo.txt",report);snapshot("compare-demo");
  for(int i=3;i<=6;i++)Add20("demo-"+i,Demo20(i));Show20();if(Get<DataGrid>("Sources").Items.Count!=6)throw new Exception("6 sources");
  sources20.Clear();Show20();Tab(0);
  bool rejected=false;File.WriteAllText("wrong.json","{}");try{Session20.Read("wrong.json");}catch{rejected=true;}if(!rejected)throw new Exception("foreign report");
  var unlinked=Demo20(2);foreach(var r in unlinked.Samples)r.At=r.At.AddDays(1);
  if(!View20.Compare(View20.Views("x",x).Concat(View20.Views("y",unlinked)).ToList()).Contains("Общего периода наблюдения нет"))throw new Exception("disjoint observations");
  var notClosed=Demo20(2);notClosed.Incidents.Last().End=null;
  if(!View20.Views("",notClosed).Single().Overview().Contains("Восстановление не подтверждено"))throw new Exception("open incident");
  if(Html20("test","<script>",null).Contains("<script>"))throw new Exception("html");
  var legacyStart=x.Samples.First().At;
  if(Break20.Take(new IncidentCard{Start=legacyStart,End=legacyStart.AddSeconds(90),Attempt=legacyStart.AddSeconds(60),Candidate=new Snapshot()}).Until!=legacyStart.AddSeconds(60))throw new Exception("legacy recovery");
  var sample=new Result{Ok=true,Ms=120,Target="https://example.org/"};
  var slow=SlowSummary20(new List<Result[]>{new[]{new Result{Ok=false,Target="https://example.net/"},sample}},new List<string>{"192.0.2.1 3 мс"});
  if(!slow.Contains("только основной цели   1"))throw new Exception("slow internet");
  var cfg20=new Options{UseControls=true,ControlUrls="https://example.com;https://example.net"};
  if(ParseGroup(cfg20,new List<Uri>{new Uri("https://example.org/")}).Count!=2)throw new Exception("controls");
  var fake=new MonitorItem{U=new Uri("https://example.org/"),Route="MTR   2"};
  fake.Journal="DNS   192.0.2.80\r\nPing   1/10\r\n";RenderLive(fake);
  if(!Box("Details").Text.Contains("1/10")||!Box("Details").Text.Contains("MTR"))throw new Exception("live output");
  var marker=new Result{Ok=false,Known=true,Target="https://example.org/",Stage="TLS",TcpConnected=true,TlsRequested=true,WebRequested=true,ErrorKind="TimedOut"};
  last=marker;CheckEnd20(marker);Get<ComboBox>("CheckView").SelectedIndex=1;
  if(Get<DataGrid>("Stages").Items.Count<4)throw new Exception("stages");
  last=null;CheckBegin20();Tab(0);
 }
}
