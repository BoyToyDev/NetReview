using System;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Text.RegularExpressions;
public partial class IncidentCard {
 public TimeSpan Elapsed19(){var until=End==default(DateTime)?Latest:End;return until<Start?TimeSpan.Zero:until-Start;}
 public string Length19(){return (End==default(DateTime)?"≥ ":"")+Incident.Duration(Elapsed19());}
 static string When(DateTime t){return t.ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss zzz");}
 static string Human(string v){return String.IsNullOrWhiteSpace(v)?"—":v.Replace("TimedOut","Тайм-аут").Replace("ConnectionReset","Сброс соединения").Replace("ConnectionRefused","Отказ");}
 string Reason(){
  string s=(FirstError??"").Split(new[]{"\r\n","Следующий шаг"},StringSplitOptions.None)[0].Trim();
  if(Stage=="TLS"&&Failure!=null&&Failure.Tls=="TimedOut"){
   var ms=Regex.Match(s,@"\d+\s*мс");
   return (Failure.Tcp!=null&&Failure.Tcp.EndsWith(" мс")?"TCP установлен. ":"")+
    (s.Contains("ServerHello не зарегистрирован")?"После ClientHello не зафиксирован ServerHello":"Тайм-аут согласования TLS")+(ms.Success?" за "+ms.Value:"")+".";
  }
  return s==""?"Ошибка на этапе "+Stage:s;
 }
 string Reply(){
  if(After==null)return "Восстановление не подтверждено";
  var a=new List<string>();
  if(Stage=="DNS")a.Add("DNS "+After.Ip);
  if(Stage=="TCP")a.Add("TCP "+Human(After.Tcp));
  if(After.Tls!=null&&After.Tls.EndsWith(" мс"))a.Add("TLS "+After.Tls);
  if(!String.IsNullOrEmpty(After.Http)&&After.Http!="—")a.Add("HTTP "+After.Http);
  return a.Count==0?"Проверка успешна":String.Join(", ",a);
 }
 public string Brief(){
  var info=Site+"   •   "+Address+"   •   "+Stage+"   •   ошибок "+Failed+"\r\n"+
    When(Start)+"   Начало сбоя\r\n"+Reason()+"\r\n"+
    (End==default(DateTime)?"Последний замер   "+When(Latest)+"   •   восстановление не подтверждено":
    When(End)+(Confirmed==default(DateTime)?"   Восстановление подтверждено":"   Связь восстановлена")+"   •   "+Reply())+
    "\r\n"+(End!=default(DateTime)&&Confirmed==default(DateTime)?"До подтверждения":"Длительность по замерам")+"   "+Length19();
  if(Confirmed>End)info+="   •   подтверждено "+Confirmed.ToLocalTime().ToString("HH:mm:ss");
  if(Confirmed==default(DateTime)&&End!=default(DateTime)&&Candidate!=null&&Attempt>=Start&&Attempt<End)
   info+="\r\nПервый успешный замер по журналу   "+When(Attempt)+"   •   через "+Incident.Duration(Attempt-Start);
  return info;
 }
 public string Comparison(){
  if(Failure==null)return "Снимки не сохранены.";
  var sb=new StringBuilder();Action<string,Func<Snapshot,string>> line=(name,get)=>{
   var cells=new[]{Before,Failure,After}.Select(x=>x==null?"—":Human(get(x))).ToArray();
   sb.AppendLine(String.Format("{0,-10} {1,-20} {2,-20} {3}",name,cells[0],cells[1],cells[2]));};
  sb.AppendLine("Проверка   До                   При первой ошибке    Восстановление");
  line("DNS",s=>s.Dns);line("Ping",s=>s.Ping);line("TCP",s=>s.Tcp);line("TLS",s=>s.Tls);line("HTTP",s=>s.Http);
  if(new[]{Before,Failure,After}.Where(x=>x!=null).Select(x=>x.Ip).Distinct().Count()>1)line("IP",s=>s.Ip);
  if(Before==null)sb.AppendLine("Успешного замера до сбоя нет.");
  if(!String.IsNullOrEmpty(Failure.Gateway))sb.AppendLine("Шлюз   "+Failure.Gateway);
  return sb.ToString();
 }
 public string Support19(string mtr){
  return "Добрый день!\r\n\r\nПри обращении к "+Site+" зафиксированы ошибки на этапе "+Stage+
   ". Адрес назначения "+Address+".\r\n"+(Failure==null||String.IsNullOrWhiteSpace(Failure.External)?"":"Сеть   "+Failure.External+"\r\n")+
   "Первая ошибка "+When(Start)+". "+Reason()+"\r\nВсего ошибок "+Failed+". "+
   (End==default(DateTime)?"По состоянию на "+When(Latest)+" восстановление не подтверждено.":
    (Confirmed==default(DateTime)?"Восстановление подтверждено ":"Первый успешный замер в подтверждённой серии ")+When(End)+". "+Reply()+".")+
   "\r\nИнтервал по замерам "+Length19()+".\r\n\r\n"+Comparison()+"\r\n"+mtr+
   (String.IsNullOrWhiteSpace(Control)?"":"\r\nКонтрольные сайты\r\n"+Control)+"\r\n\r\nПросьба проверить доступность ресурса и события на маршруте в указанный период.";
 }
 public class Counter {public string Host;public long Got,Sent;}
 static Dictionary<int,Counter> Parse(string s){
  var rows=new Dictionary<int,Counter>();
  foreach(Match m in Regex.Matches(s??"", @"(?m)^[ \t]*(\d+)\s+(\S+)\s+[\d.,]+%\s+(\d+)/(\d+)")){
   int i;long a,b;if(int.TryParse(m.Groups[1].Value,out i)&&long.TryParse(m.Groups[3].Value,out a)&&long.TryParse(m.Groups[4].Value,out b)&&a<=b)
   rows[i]=new Counter{Host=m.Groups[2].Value,Got=a,Sent=b};
  }return rows;
 }
 public static string Delta(string left,string right,string ip,bool full,double[] start=null,double[] end=null){
  var a=Parse(left);var b=Parse(right);var lines=new List<string>();
  if(a.Count==0||b.Count==0)return "Недостаточно снимков MTR.";
  bool same=a.Count==b.Count&&a.All(p=>b.ContainsKey(p.Key)&&b[p.Key].Host==p.Value.Host);
  foreach(int i in a.Keys.Union(b.Keys).OrderBy(x=>x)){
   Counter x,y;
   if(!a.TryGetValue(i,out x)||!b.TryGetValue(i,out y)||x.Host!=y.Host){
    lines.Add("Узел "+i+"   "+(a.ContainsKey(i)?a[i].Host:"—")+" → "+(b.ContainsKey(i)?b[i].Host:"—"));continue;}
   if(!full&&x.Host!=ip)continue;
   long n=y.Sent-x.Sent,g=y.Got-x.Got;
   string value=n<=0||g<0||g>n?"нет сопоставимых проб":x.Host=="*"?"нет ответов ICMP":g+"/"+n+" ответов   •   без ответа "+((n-g)/(double)n).ToString("P1");
   if(n>0&&g>0&&g<=n&&start!=null&&end!=null&&i>0&&i<=start.Length&&i<=end.Length&&end[i-1]>=start[i-1])
    value+="   •   среднее "+((end[i-1]-start[i-1])/g).ToString("F1")+" мс";
   lines.Add((x.Host==ip?"Цель   ":i+"   ")+x.Host+"   "+value);
  }
  if(!b.Values.Any(x=>x.Host==ip))lines.Add("Ответы цели не определены.");
  return (same?"Узлы на двух снимках совпадают.":"Состав узлов различается.")+"\r\n"+String.Join("\r\n",lines);
 }
 public string Mtr19(bool full){
  return Failure==null||After==null?"MTR   •   нет пары снимков сбоя и восстановления.":"MTR   •   между снимками первой ошибки и восстановления\r\n"+Delta(Failure.Route,After.Route,Address,full,Failure.RouteTotals,After.RouteTotals);
 }
}
