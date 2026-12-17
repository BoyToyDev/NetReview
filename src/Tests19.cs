using System;
using System.Linq;
using System.IO;
using System.Windows.Controls;
public partial class App {
 void Tests19(){
  var before=" 1  192.0.2.80   0,1%  90/100   11,6";
  var after=" 1  192.0.2.80   0,1%  99/110   11,6";
  var delta=IncidentCard.Delta(before,after,"192.0.2.80",false,new[]{900.0},new[]{1008.0});
  if(!delta.Contains("9/10")||!delta.Contains("12"+System.Globalization.CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator+"0 мс"))throw new Exception("MTR delta");
  var path=Data.Full("sessions.db");string old=Box("Database").Text;Box("Database").Text=path;
  using(var db=new Store(path)){
   db.Save(new Result{Target="https://example.org",Date="2026-12-17 09:01:00 +03:00",Known=true,Ok=true,Session="session"});
   db.Save(new Result{Target="https://example.org",Date="2026-12-17 09:02:00 +03:00",Known=true,Session="session"});
   db.Save(new Result{Target="https://example.net",Date="2026-12-17 09:03:00 +03:00"});
   db.Save(new Result{Target="https://example.net",Date="2026-12-17 09:04:00 +03:00"});
  }
  Tab(5);Refresh();if(Grid.Items.Count!=3)throw new Exception("legacy grouping");
  Enter19("session");if(Grid.Items.Count!=2)throw new Exception("session details");Enter19("");
  var at=DateTime.UtcNow;
  var original=new IncidentCard{Site="https://example.org",Key="old",Stage="TLS",Start=at,Latest=at.AddSeconds(30),Failure=new Snapshot{Tls="TimedOut"}};
  using(var db=new Store(path)){
   var good=new Result{Target=original.Site,Session="session",Ok=true,Card=original,Code="200"};
   db.Save(good);original.End=original.Latest=at.AddSeconds(60);original.After=Snapshot.Take(good);db.Save(good);
  }
  Tab(8);Refresh();
  if(Chosen==null||Chosen.Candidate==null||CaseGrid.Items.Count!=1||Get<StackPanel>("OverviewPanel").Children.OfType<System.Windows.Controls.Grid>().Single().RowDefinitions.Count!=6)throw new Exception("legacy incident");
  if(!Chosen.Support19(Chosen.Mtr19(false)).Contains("HTTP 200"))throw new Exception("support");
  Box("Database").Text=old;Refresh();Tab(0);
 }
}
