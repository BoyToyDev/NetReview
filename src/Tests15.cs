using System;
using System.Linq;
public partial class App {
 void Tests15(){
  var series=new Series();
  for(int i=0;i<50000;i++)series.Add(new Result{Date=i.ToString(),Ok=i%10!=0,Ms=i%300});
  if(series.Bins.Count>600||series.Bins.Sum(x=>x.Count)!=50000||series.Bins.Sum(x=>x.Errors)!=5000||series.Bins.First().First!="0"||series.Bins.Last().Last!="49999")throw new Exception("Full session");
  if(Newer("v"+typeof(App).Assembly.GetName().Version.ToString(3))||!Newer("v999.0.0")||Newer("garbage"))throw new Exception("Version compare");
  var c=new IncidentCard{Failure=Snapshot.Take(new Result{Date="2026-01-01 12:00:01",Stage="TLS",ErrorKind="TimedOut",Gateway="example gateway"})};
  var report=Data.Read<IncidentCard>(Data.Json(c)).Text();
  if(!report.Contains("Тайм-аут")||!report.Contains("example gateway")||!report.Contains("Успешного замера до сбоя нет"))throw new Exception("First failure");
  if(String.IsNullOrEmpty(LocalHealth.Stats())||String.IsNullOrEmpty(LocalHealth.Stats()))throw new Exception("Adapter stats");
  var db=Data.Full("incident-test.db");
  using(var store=new Store(db)){
   store.Save(new Result{Card=c});
   if(store.Run("SELECT id,body FROM netreview").Single().Card.Failure.Gateway!="example gateway")throw new Exception("Incident SQLite");
  }
  System.IO.File.Delete(db);
  SaveLayout();if(Data.Read<LayoutData>(System.IO.File.ReadAllText(Data.Full("layout.json"))).Hosts.Count!=0)throw new Exception("layout");
 }
}
