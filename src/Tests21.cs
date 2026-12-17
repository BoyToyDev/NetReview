using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
public partial class App {
 static void Require21(bool ok,string name){if(!ok)throw new Exception("Independent sections • "+name);}
 void Tests21(Action<string> snapshot){
  var old=Read();
  var v=Data.Read<Options>("{\"Count\":20,\"Mode\":1,\"ReviewOn\":false,\"Ip\":true}");
  Require21(v.LiveReview&&!v.ReviewOn&&!v.InspectIp&&!v.LiveIp,"old settings / default consent");
  Apply(new Options());Tab(0);
  Require21(Read(0).ReviewOn&&Read(1).ReviewOn&&Read(10).ReviewOn,"defaults");
  Box("Target").Text="https://example.org/check";Get<CheckBox>("ReviewOn").IsChecked=false;
  Get<ComboBox>("Mode").SelectedIndex=0;
  Tab(10);Box("Target").Text="https://example.net/inspect";Get<ComboBox>("ReviewMode").SelectedIndex=1;
  Box("InspectTimeout").Text="2800";Get<CheckBox>("ReviewTls").IsChecked=false;
  Tab(1);Box("Target").Text="https://example.com/watch";Box("LiveTimeout").Text="6100";
  Get<CheckBox>("LiveControls").IsChecked=true;Box("LiveUrls").Text="https://example.net/";
  Require21(Read(1).ReviewOn&&Read(1).ReviewTls&&Read(1).Timeout==6100&&Read(1).UseControls,"watch");
  Require21(!Read(0).ReviewOn&&!Read(0).UseControls&&Read(0).Mode==0&&Read(0).Timeout==3500,"check");
  Require21(Read(10).ReviewOn&&!Read(10).ReviewTls&&Read(10).Timeout==2800&&!Read(10).UseControls,"analysis");
  Tab(0);Require21(Box("Target").Text.EndsWith("/check"),"site address");
  Tab(10);Require21(Box("Target").Text.EndsWith("/inspect"),"review address");
  Tab(1);Require21(Box("Target").Text.EndsWith("/watch"),"live address");
  Get<CheckBox>("LiveReview").IsChecked=false;
  Require21(!Read(1).ReviewOn&&Read(10).ReviewOn,"opt out");
  var savedSettings=Data.Read<Options>(Data.Json(Read()));Apply(savedSettings);
  Require21(!Read(1).ReviewOn&&Read(1).Timeout==6100&&Read(10).Timeout==2800,"stored parameters");
  Box("Period").Text="";Box("Timeout").Text="";Require21(Read(10).Timeout==2800,"partial input ignored");
  Tab(0);Apply(old);
  var r=new Result{Date="2026-12-17 10:48:00 +03:00",Target="https://example.org/",Known=true,Stage="TLS",ErrorKind="TimedOut",TcpConnected=true,TlsRequested=true,WebRequested=true,TlsEvents="TLS   5 мс   → ClientHello\r\nTLS   23 мс   ← TLS Alert"};
  var review=InspectRecord(r,"Тест",new Options(),CancellationToken.None,false).GetAwaiter().GetResult();
  Require21(review.Flows.Count==1&&review.Flows[0].Rows.Count==2&&review.Flows[0].AlertSeen&&review.Flows[0].Hello&&!review.CanSave,"offline chronology");
  var flow=new WireFlow{Source="A",Label="test",ResetAfter=true};
  var packet=InspectPackets(new List<WireFlow>{flow},new Options(),"demo");Require21(packet.Level==2,"packet review");
  var t=new MonitorItem();var o=new Options{Fail=1,Recover=1};
  var start=DateTime.UtcNow;t.Detector.Update(false,o,start);StepCard(t,r,start,false);
  Require21(r.Card!=null&&r.Card.Interference!=null&&r.Card.Interference.Level==2,"capture failure assessment");
  var ok=new Result{Date="2026-12-17 10:48:30 +03:00",Target=r.Target,Ok=true,Known=true,Code="200",Analysis=new Review{Level=1}};
  t.Detector.Update(true,o,start.AddSeconds(30));StepCard(t,ok,start.AddSeconds(30),true);
  Require21(ok.Card.Interference.Level==2&&ok.Card.ReviewDate==r.Date&&Overview19(ok.Card).Contains("Анализ ТСПУ"),"recovery keeps failure");
  using(var db=new Store(Data.Full("review21.db"))){
   SaveMeasurement(db,ok,true);SaveMeasurement(db,ok,false);
   var rows=db.Run("SELECT id,body FROM netreview ORDER BY id");
   Require21(rows[0].Card.Interference.Level==2&&rows[1].Card.Interference==null&&ok.Card.Interference!=null,"database keep flag");
  }
  Tab(10);Get<Expander>("InspectOptions").IsExpanded=true;snapshot("review-options");Get<Expander>("InspectOptions").IsExpanded=false;Tab(0);
 }
 void StartTriple21(){
  Tab(1);Box("Target").Text="http://127.0.0.1/live";Launch();Pause();
  Require21(paused,"pause");Pause();
  var session=Current().Session;
  Tab(10);
  var previous=inspection;
  InspectRun("Тест отмены",async ct=>{await Task.Delay(5000,ct);return null;});
  CancelPage();var f=new System.Windows.Threading.DispatcherFrame();
  var tick=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(15)};
  var start=DateTime.UtcNow;tick.Tick+=(x,y)=>{if(inspect==null||(DateTime.UtcNow-start).TotalSeconds>2){tick.Stop();f.Continue=false;}};
  tick.Start();System.Windows.Threading.Dispatcher.PushFrame(f);
  Require21(inspect==null&&inspection==previous&&stop!=null&&!stop.IsCancellationRequested&&Current().Session==session,"cancel analysis alone");

  Tab(0);Box("Target").Text="http://127.0.0.1/site";Launch();
  Require21(side!=null&&monitoring,"parallel check");
  Tab(10);Box("Target").Text="http://127.0.0.1/manual";Box("InspectTimeout").Text="500";Launch();
  Require21(inspect!=null&&monitoring&&side!=null&&Current().Session==session,"concurrent analysis");
  Tab(1);Require21(Box("Target").Text.EndsWith("/live"),"retained live address");
 }
 void FinishTriple21(){
  Require21(inspect==null&&side==null&&stop==null,"completion");
  Require21(last!=null&&!last.Monitoring&&last.Target.EndsWith("/site")&&Box("Details").Text.Contains("/site"),"site not overwritten");
  Require21(inspection!=null&&inspection.Measured!=null&&inspection.Measured.Target.EndsWith("/manual")&&inspection.CanSave&&Get<TextBlock>("ReviewTarget").Text.Contains("/manual"),"analysis not overwritten");
  Require21(Current()!=null&&Current().Latest!=null&&Current().Latest.Target.EndsWith("/live")&&Current().Latest.Analysis!=null,"watch not overwritten");
  Require21(Current().Session!=last.Session&&inspection.Measured.Session!=Current().Session&&last.Session!=inspection.Measured.Session,"separate sessions");
  Tab(10);Require21(Box("Target").Text.EndsWith("/manual"),"retained manual address");
  Tab(0);Require21(Box("Target").Text.EndsWith("/site"),"retained site address");
  Tab(1);
 }
}
