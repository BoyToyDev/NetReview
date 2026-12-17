using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

public partial class App {
 public sealed class OutageRow {
  public IncidentCard Card;
  public string Начало { get {return Card.Start.ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss");} }
  public string Сайт { get {return Card.Site;} }
  public string Длительность { get {
   bool closed=Card.End!=default(DateTime);
   return (closed?"":"≥ ")+Incident.Duration((closed?Card.End:Card.Latest)-Card.Start);
  } }
  public string Восстановление { get {return Card.End==default(DateTime)?"Не подтверждено":Card.End.ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss");} }
  public string Этап { get {return Card.Stage;} }
  public int Ошибок { get {return Card.Failed;} }
  public string IP { get {return Card.Address;} }
 }
 static List<OutageRow> ReadOutages(string file){
  var incidents=new Dictionary<string,IncidentCard>();
  if(File.Exists(file))using(var db=new Store(file)){
   long before=long.MaxValue;
   while(true){
    var batch=db.Run("SELECT id,body FROM netreview WHERE id<"+before+" AND instr(body,'\"Card\":{')>0 ORDER BY id DESC LIMIT 128");
    foreach(var r in batch){
     var c=r.Card;if(c==null||String.IsNullOrWhiteSpace(c.Key))continue;
     IncidentCard previous;
     if(!incidents.TryGetValue(c.Key,out previous)||c.Latest>previous.Latest)incidents[c.Key]=c;
    }
    if(batch.Count<128)break;
    before=batch.Last().Id;
   }
  }
  return incidents.Values.OrderByDescending(x=>x.Start).Select(x=>new OutageRow{Card=x}).ToList();
 }
}
