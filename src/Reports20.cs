using System;
using System.Collections.Generic;
using System.Text;
using System.Linq;
using System.Globalization;

public sealed class View20 {
 public string Source,Site;
 public List<Measure20> Data;
 public List<Break20> Cases;
 public static IEnumerable<View20> Views(string name,Session20 pack){
  foreach(var g in pack.Samples.GroupBy(r=>r.Site))
   yield return new View20{Source=name,Site=g.Key,Data=g.OrderBy(x=>x.At).ToList(),Cases=pack.Incidents.Where(i=>i.Site==g.Key).OrderBy(i=>i.Begin).ToList()};
 }
 static DateTime Whole(DateTime d){return d.AddTicks(-d.Ticks%TimeSpan.TicksPerSecond);}
 public static string Time(DateTime d){return d.ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss");}
 public static string Range(DateTime a,DateTime b){
  var first=a.ToLocalTime();var last=b.ToLocalTime();
  return Time(a)+" – "+last.ToString(first.Date==last.Date?"HH:mm:ss":"dd.MM.yyyy HH:mm:ss")+" (UTC"+first.ToString("zzz")+(first.ToString("zzz")==last.ToString("zzz")?"":" → "+last.ToString("zzz"))+")";
 }
 static string V(string s){return String.IsNullOrWhiteSpace(s)?"—":s;}
 public string Network(){return String.Join(" → ",Data.Select(x=>V(x.External)).Distinct().Take(6));}
 public string Cadence(){
  int p=Data.First().Period;
  var deltas=Data.Skip(1).Select((r,i)=>(r.At-Data[i].At).TotalSeconds).OrderBy(x=>x).ToList();
  return (p>0?"по расписанию каждые "+p+" с":"заданный интервал неизвестен")+(deltas.Count==0?"":deltas[0]==deltas.Last()?"  ·  фактический интервал "+deltas[0]+" с":"  ·  фактически от "+deltas[0].ToString("0.#")+" до "+deltas.Last().ToString("0.#")+" с, медиана "+deltas[deltas.Count/2].ToString("0.#")+" с");
 }
 // Bounds of incident cards may carry sub-second timestamps also on legacy databases.
 int Lower(DateTime at){
  int lo=0,hi=Data.Count;while(lo<hi){int m=lo+(hi-lo)/2;if(Data[m].At<at)lo=m+1;else hi=m;}return lo;
 }
 public List<Measure20> Window(Break20 i){
  int start=Lower(Whole(i.Begin)),end=Lower(Whole(i.Until).AddSeconds(i.Closed?0:1));
  return Data.GetRange(start,Math.Max(0,end-start));
 }
 public static string Reasons(IEnumerable<Measure20> errors){
  return String.Join(", ",errors.GroupBy(x=>x.Reason()).Select(g=>g.Key+" × "+g.Count()));
 }
 static bool Gap(Measure20 a,Measure20 b){return a.Period>0&&(b.At-a.At).TotalSeconds>Math.Max(2*a.Period,a.Period+5);}
 public string Summary(Break20 i){
  var rows=Window(i);var bad=rows.Where(x=>x.Known&&!x.Ok).ToList();
  var ok=i.Closed?Data.Skip(Lower(Whole(i.Until))).FirstOrDefault(x=>x.Ok&&x.At<Whole(i.Until).AddSeconds(2)):null;
  var tcp=bad.Where(r=>r.TcpConnected&&!String.IsNullOrEmpty(r.Ip)).ToList();
  var parts=new List<string>{Range(i.Begin,i.Until)+"  ·  "+(i.Closed?"":"не менее ")+Incident.Duration(i.Until-i.Begin),
   bad.Count==0?"нет сохранённых ошибок в интервале":Reasons(bad)};
  if(tcp.Count>0)parts.Add("TCP к "+String.Join(", ",tcp.Select(r=>(r.Ip.Contains(":")?"["+r.Ip+"]":r.Ip)+":"+new Uri(Site).Port).Distinct())+" установлен в "+tcp.Count+" из "+bad.Count+" неуспешных замеров");
  if(i.Closed)parts.Add("Восстановление в "+i.Until.ToLocalTime().ToString("HH:mm:ss")+(ok==null?"":String.IsNullOrEmpty(ok.Code)?" • "+ok.Stage+" успешно":" • HTTP "+ok.Code));
  else parts.Add("Восстановление не подтверждено. Указан последний замер инцидента");
  if(rows.Skip(1).Where((r,j)=>Gap(rows[j],r)).Any())parts.Add("Внутри интервала есть пропуски измерений");
  return String.Join(". ",parts)+".";
 }
 public string Overview(){
  var b=new StringBuilder();
  if(!String.IsNullOrEmpty(Source))b.AppendLine(Source+"   ·   "+Site);else b.AppendLine(Site);
  var first=Data.First();
  b.AppendLine("Проверки • "+Cadence()+".");
  if(Cases.Count==0)b.AppendLine("Подтверждённых сбоев нет.");
  for(int n=0;n<Cases.Count;n++)b.AppendLine((n+1)+". "+Summary(Cases[n]));
  b.AppendLine("Период наблюдения   "+Range(first.At,Data.Last().At));
  b.AppendLine("Внешний IP / сеть   "+Network()+"   ·   адреса цели   "+String.Join(", ",Data.Select(r=>V(r.Ip)).Distinct().Take(10)));
  var bad=Data.Where(x=>x.Known&&!x.Ok).ToList();
  b.AppendLine("Замеров "+Data.Count+"   ·   успешных "+Data.Count(x=>x.Ok)+"   ·   ошибок "+bad.Count+"   ·   без оценки "+Data.Count(x=>!x.Known)+"   ·   сбоев "+Cases.Count);
  if(first.Fail>0)b.AppendLine("Порог сбоя / восстановления   "+first.Fail+" / "+first.Recover+" подряд   ·   тайм-аут "+first.Timeout+" мс");
  int covered=Cases.Sum(i=>Window(i).Count(x=>x.Known&&!x.Ok));
  if(covered<bad.Count)b.AppendLine("Ошибок вне подтверждённых инцидентов   "+(bad.Count-covered));
  if(Data.Any(x=>x.HasQuery))b.AppendLine("Параметры URL не сохранены. Содержимое запросов могло различаться.");
  for(int j=1;j<Data.Count;j++){
   var r=Data[j];var p=Data[j-1];if(Gap(p,r))b.AppendLine("Перерыв между замерами   "+Range(p.At,r.At)+"   ·   доступность внутри неизвестна");
   if(r.External!=p.External)b.AppendLine(Time(r.At)+"   смена внешнего адреса / сети   "+V(p.External)+" → "+V(r.External));
  }
  return b.ToString();
 }
 static string Ms(int value){return value<0?"—":value+" мс";}
 static string Line(Measure20 r){
  if(r==null)return "нет данных";
  return Time(r.At)+"   "+V(r.Ip)+"   DNS "+Ms(r.Dns)+"   Ping "+Ms(r.Ping)+"   TCP "+Ms(r.Tcp)+"   TLS "+Ms(r.Tls)+"   HTTP "+V(r.Code)+"   "+(r.Ok?Ms(r.Ms):r.Reason());
 }
 public string Details(){
  var b=new StringBuilder();int n=0;
  foreach(var i in Cases){
   b.AppendLine().AppendLine("━━━  Сбой "+(++n)+"   ·   технические данные  ━━━");
   int start=Lower(Whole(i.Begin));var rows=Window(i);var first=rows.FirstOrDefault(r=>!r.Ok);
   var before=Data.Take(start).LastOrDefault(r=>r.Ok);var after=Data.ElementAtOrDefault(Lower(Whole(i.Until)));
   if(!i.Closed||after==null||!after.Ok||after.At>i.Until.AddSeconds(2))after=null;
   b.AppendLine("До          "+Line(before)).AppendLine("Ошибка      "+Line(first)).AppendLine("После       "+Line(after));
   if(!String.IsNullOrEmpty(i.Confirmed))b.AppendLine("Восстановление подтверждено   "+Time(Session20.Parse(i.Confirmed)));
   if(first==null)continue;
   b.AppendLine("Сеть   "+V(first.External)+"   ·   шлюз   "+V(first.Gateway));
   if(!String.IsNullOrWhiteSpace(first.Controls))b.AppendLine("Контрольные сайты   "+first.Controls);
   if(!String.IsNullOrEmpty(first.Redirects))b.AppendLine("Переходы   "+first.Redirects);
   if(before!=null&&before.Ip!=first.Ip)b.AppendLine("Изменился IP назначения   "+before.Ip+" → "+first.Ip);
   if(before!=null&&!String.IsNullOrEmpty(first.Certificate)&&!String.IsNullOrEmpty(before.Certificate)&&first.Certificate!=before.Certificate)b.AppendLine("Сменился сертификат   "+before.Certificate+" → "+first.Certificate);
   var end=after??rows.LastOrDefault();
   b.AppendLine("MTR   ·   между первой ошибкой и "+(after==null?"последним замером":"первым успешным ответом"));
   if(end!=null&&end!=first&&first.Ip==end.Ip)b.AppendLine(IncidentCard.Delta(first.Route??"",end.Route??"",first.Ip,true,first.Totals,end.Totals));
   else b.AppendLine("Нет двух сопоставимых снимков маршрута.");
   if(!String.IsNullOrEmpty(first.Route))b.AppendLine("Накопленные счётчики к началу сбоя").AppendLine(first.Route);
   foreach(string changes in rows.Select(r=>r.Changes).Where(s=>!String.IsNullOrEmpty(s)).Distinct())b.AppendLine(changes);
   string reason=first.Reason();
   foreach(var row in rows){if(row.Reason()!=reason){reason=row.Reason();b.AppendLine("Смена результата   "+Line(row));}}
  }
  return b.ToString();
 }
 public string Support(){return Overview()+"\r\nГраницы указаны по замерам. Пропуски ICMP у промежуточных узлов сами по себе не доказывают потери трафика сайта.\r\n"+Details();}
 static void Match(StringBuilder b,View20 a,View20 other,bool reverse){
  foreach(var i in a.Cases){
   var left=Whole(i.Begin);var right=Whole(i.Until);
   var hits=other.Cases.Where(j=>Whole(j.Begin)<right&&Whole(j.Until)>left).ToList();
   if(hits.Count==0){
    var samples=other.Data.Skip(other.Lower(left)).TakeWhile(x=>x.At<right).ToList();
    string outcome=samples.Count==0?"нет замеров в это время":samples.All(x=>x.Ok)?"успешных замеров "+samples.Count:"ошибки без совпавшего интервала • "+Reasons(samples.Where(x=>!x.Ok));
    b.AppendLine(a.Source+"   "+Range(left,right)+"   ·   пересечения с подтверждёнными сбоями "+other.Source+" нет. "+other.Source+" — "+outcome+".");
   }else if(!reverse)foreach(var j in hits){
    DateTime lo=Whole(j.Begin)>left?Whole(j.Begin):left,hi=Whole(j.Until)<right?Whole(j.Until):right;
    var one=a.Window(i).Where(r=>!r.Ok&&r.Known&&r.At>=lo&&r.At<hi).ToList();
    var two=other.Window(j).Where(r=>!r.Ok&&r.Known&&r.At>=lo&&r.At<hi).ToList();
    var aa=one.Select(x=>x.Reason()).Distinct().ToList();var bb=two.Select(x=>x.Reason()).Distinct().ToList();
    string verdict=aa.Count==0||bb.Count==0?"мало данных для сравнения причин":aa.Intersect(bb).Count()==Math.Max(aa.Count,bb.Count)?"признаки совпадают":aa.Intersect(bb).Any()?"признаки частично совпадают":"признаки различаются";
    b.AppendLine("Пересечение   "+Range(lo,hi)+"  ·  "+Incident.Duration(hi-lo)+"  ·  "+verdict+".");
    b.AppendLine("   "+a.Source+"   "+V(Reasons(one))+"   |   "+other.Source+"   "+V(Reasons(two)));
   }
  }
 }
 public static string Compare(List<View20> items){
  var b=new StringBuilder();foreach(var x in items)b.AppendLine(x.Overview());
  if(items.Select(x=>x.Source).Distinct().Count()<2)return b.AppendLine("Добавьте второй сеанс для сравнения.").ToString();
  b.AppendLine("━━━  Совпадения и различия  ━━━");
  for(int k=0;k<items.Count;k++)for(int l=k+1;l<items.Count;l++){
   var x=items[k];var y=items[l];if(x.Source==y.Source)continue;
   b.AppendLine().AppendLine(x.Source+"  ↔  "+y.Source+"   ·   "+x.Site);
   if(x.Site!=y.Site){b.AppendLine("Цели различаются ("+y.Site+"). Интервалы не сопоставлялись.");continue;}
   if(x.Data.First().At>y.Data.Last().At||y.Data.First().At>x.Data.Last().At){b.AppendLine("Общего периода наблюдения нет.");continue;}
   if(x.Cases.Count+y.Cases.Count==0)b.AppendLine("В обоих сеансах нет подтверждённых сбоев.");
   Match(b,x,y,false);Match(b,y,x,true);
  }
  return b.AppendLine().AppendLine("Время приведено к часовому поясу этого ПК. Сравниваются наблюдаемые ошибки между первым сбоем и первым устойчивым ответом или последним замером. Совпадение по времени не устанавливает общую причину. Проверьте часы компьютеров и пропуски измерений.").ToString();
 }
}
