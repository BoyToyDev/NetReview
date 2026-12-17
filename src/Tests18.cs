using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
public partial class App {
 void Tests18(Action<string> snapshot){
  var o=Read();if(!o.ReviewOn||!o.ReviewKeep||o.ReviewNotify||o.ReviewSave)throw new Exception("Review defaults");
  var prior=new List<Result>();
  Func<int,bool,string,Result> sample=(i,ok,net)=>new Result{
   Target="https://example.org/",Ip="192.0.2.80",Date=new DateTimeOffset(2026,12,16,11,20,0,TimeSpan.Zero).AddSeconds(i*30).ToString("yyyy-MM-dd HH:mm:ss zzz"),
   Session=net=="AS1"?"a":"b",Stage=ok?"HTTP":"TLS",Ok=ok,Known=true,TcpConnected=true,WebRequested=true,TlsRequested=true,TlsConnected=ok,
   ControlOk=2,ControlTotal=2,ErrorKind=ok?"":"TimedOut",TlsEvents="TLS   2 мс   → ClientHello",External="192.0.2.10  ·  "+net+"  ·  Example",Code=ok?"200":""
  };
  var r=sample(0,false,"AS1");
  Action<int> expect=n=>{r.Analysis=Review.Evaluate(r,o,prior);if(r.Analysis.Level!=n)throw new Exception("Review level "+n+" got "+r.Analysis.Level);};
  expect(2);
  prior.Add(sample(-1,false,"AS1"));prior.Add(sample(-2,false,"AS1"));expect(2);
  prior.Add(sample(-3,true,"AS2"));expect(3);
  r.HasQuery=true;expect(2);r.HasQuery=false;
  prior[2].Ip="192.0.2.81";expect(2);prior[2].Ip=r.Ip;
  prior[2].Date=sample(-70,true,"AS2").Date;expect(2);prior[2].Date=sample(-3,true,"AS2").Date;
  r.ControlOk=0;expect(2);r.ControlOk=2;
  prior.Add(sample(-4,true,"AS3"));prior.Add(sample(-5,true,"AS1"));
  prior.Insert(0,sample(-3,false,"AS1"));prior.Insert(0,sample(-4,false,"AS1"));expect(4);
  o.ReviewNetworks=false;expect(2);o.ReviewNetworks=true;
  o.ReviewOn=false;if(Review.Evaluate(r,o,prior)!=null)throw new Exception("Disabled");o.ReviewOn=true;
  prior.RemoveAt(0);expect(3);
  Box("Target").Text="example.org";var t=new MonitorItem{FirstMeasurement=DateTime.Today,LastMeasurement=DateTime.Today.AddMinutes(3),Incidents=1,Downtime=TimeSpan.FromSeconds(90),Longest=TimeSpan.FromSeconds(90)};foreach(var v in prior.AsEnumerable().Reverse().Concat(new[]{r})){
   v.Analysis=Review.Evaluate(v,o,v==r?prior:new List<Result>());t.Series.Add(v);t.Total++;if(v.Analysis.Level>=2)t.Alerts++;
  }
  expect(3);Tab(10);ShowInspection(Inspection.From(r,"Пример • сохранённый замер",false));snapshot("review-demo");Tab(0);
  var file=Data.Full("review-test.db");
  using(var db=new Store(file)){
   SaveMeasurement(db,r,false);SaveMeasurement(db,r,true);
   var rows=db.Run("SELECT id,body FROM netreview ORDER BY id");
   if(rows.Count!=2||rows[0].Analysis!=null||rows[1].Analysis.Level!=3)throw new Exception("Save review");
  }
  o.Database=file;
  var known=System.Threading.Tasks.Task.Run(()=>ReadPrior(o,r.Target)).GetAwaiter().GetResult();
  if(known.Count!=2)throw new Exception("Review history lookup");
  File.Delete(file);
  foreach(var fmt in new[]{"TXT","HTML","JSON","CSV"})if(!Data.Export(r,fmt).Contains("Возможное сетевое вмешательство")&&fmt!="JSON")throw new Exception("Review export");
  r=sample(0,true,"AS1");expect(1);
  r=new Result();expect(0);
  r=sample(0,true,"AS1");r.Ok=false;r.BodyStarted=true;r.BodyBytes=16384;r.BodyMs=1000;expect(2);
  if(!r.Analysis.Evidence.Contains("16384")||r.Rate()!=16)throw new Exception("Transfer");
  var a=new WireFlow{HandshakeId="abc",Server=true};var b=new WireFlow{HandshakeId="abc"};
  if(!Evidence.Pairs(new[]{a},new[]{b}).Contains("только в A")||!Evidence.Pairs(new[]{a,a},new[]{b}).Contains("неоднозначных 1"))throw new Exception("Capture match");
 }
}
