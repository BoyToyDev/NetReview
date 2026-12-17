using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Controls;
using System.Net.NetworkInformation;

static partial class LocalHealth {
 internal class Nic20 {
  public string Name,Wifi;public long Rx,Tx,Errors,Discards;public DateTime At;
 }
 internal static Dictionary<string,Nic20> Snapshot20(){
  var result=new Dictionary<string,Nic20>();
  foreach(var nic in Active())try{
   var n=nic.GetIPStatistics();
   var row=new Nic20{Name=nic.Name,At=DateTime.UtcNow,Rx=n.BytesReceived,Tx=n.BytesSent,Errors=n.IncomingPacketsWithErrors+n.OutgoingPacketsWithErrors,Discards=n.IncomingPacketsDiscarded+n.OutgoingPacketsDiscarded};
   if(nic.NetworkInterfaceType==NetworkInterfaceType.Wireless80211)try{row.Wifi=Signal(nic.Id);}catch{row.Wifi="недоступно";}
   result[nic.Id]=row;
  }catch(NetworkInformationException){}
  return result;
 }
 internal static string Traffic20(Dictionary<string,Nic20> from,Dictionary<string,Nic20> to){
  var b=new StringBuilder();
  foreach(var k in to.Keys){
   var y=to[k];Nic20 x;
   if(!from.TryGetValue(k,out x)||x.Rx>y.Rx||x.Tx>y.Tx||x.Errors>y.Errors||x.Discards>y.Discards){b.AppendLine(y.Name+"   ·   изменились счётчики");continue;}
   double sec=(y.At-x.At).TotalSeconds;if(sec<=0)continue;
   b.AppendFormat("{0}   ↓ {1:F2}   ↑ {2:F2} Мбит/с   ·   ошибок +{3}   отброшено +{4}",y.Name,(y.Rx-x.Rx)*8e-6/sec,(y.Tx-x.Tx)*8e-6/sec,y.Errors-x.Errors,y.Discards-x.Discards);
   if(y.Wifi!=null)b.Append("   ·   Wi-Fi "+x.Wifi+" → "+y.Wifi);
   b.AppendLine();
  }
  return b.Length==0?"Нет двух сопоставимых снимков адаптеров.":b.ToString();
 }
}
public partial class App {
 static double Median20(IEnumerable<int> data){
  var a=data.Where(x=>x>=0).OrderBy(x=>x).ToList();
  return a.Count==0?-1:(a[(a.Count-1)/2]+(double)a[a.Count/2])/2;
 }
 static string SlowSummary20(List<Result[]> rounds,List<string> gateways){
  var b=new StringBuilder("ИТОГ   ·   медиана времени до заголовков HTTP\r\n");
  var medians=new List<double>();
  for(int j=0;j<rounds[0].Length;j++){
   var all=rounds.Select(x=>x[j]).ToList();var good=all.Where(r=>r.Ok).ToList();
   double median=Median20(good.Select(x=>x.Ms));medians.Add(median);
   b.AppendLine((j==0?"Сайт        ":"Контроль    ")+all[0].Target+"   •   "+good.Count+"/"+all.Count+" успешно   •   "+(median<0?"нет времени ответа":median.ToString("0.#")+" мс   •   максимум "+good.Max(r=>r.Ms)+" мс"));
  }
  int targetOnly=rounds.Count(x=>!x[0].Ok&&x.Length>1&&x.Skip(1).All(r=>r.Ok));
  int together=rounds.Count(x=>!x[0].Ok&&x.Skip(1).Any(r=>!r.Ok));
  int gw=gateways.Count(x=>x.Contains(" мс"));
  if(gateways.All(x=>x=="проверка отключена"))b.AppendLine("Проверка шлюза отключена.");else{
  b.AppendLine("Шлюз   •   хотя бы один ответ ICMP в "+gw+" из "+gateways.Count+" раундов.");
  if(gw<rounds.Count)b.AppendLine("Проверьте тот же шлюз по кабелю. Он может ограничивать ответы ICMP.");}
  if(medians.Count<2)b.AppendLine("Для сравнения укажите в настройках другие сайты и включите «Контрольные сайты». По одному URL нельзя судить обо всём подключении.");
  else{
   b.AppendLine("Сбои только основной цели   "+targetOnly+"   •   вместе с контрольными адресами   "+together+".");
   if(together>0)b.AppendLine("В тех же раундах не ответили несколько сайтов. Сопоставьте время с Wi-Fi, задержкой до шлюза и счётчиками WAN.");
   if(targetOnly>0)b.AppendLine("При отдельных сбоях остальные сайты отвечали. Проверьте IP назначения, TLS и сам сервис.");
   if(medians.Skip(1).All(m=>m>=0)&&rounds.All(a=>a.All(r=>r.Ok))&&medians[0]>=Math.Max(500,3*medians.Skip(1).Max()))
    b.AppendLine("Основной сайт отвечал медленнее всех контрольных (медиана от 500 мс и минимум втрое выше). Сравните его с тем же URL на другом ПК.");
   else if(rounds.All(a=>a.All(r=>r.Ok)))b.AppendLine("Ошибок за время теста нет. Сравните задержки с замерами в то время, когда жалоб нет.");
  }
  return b.AppendLine("Это трафик адаптеров текущего ПК. Потребление всего офиса и загрузку линии смотрите на WAN маршрутизатора отдельно по направлениям. HTTP не измеряет скорость линии или отрисовку страницы.").ToString();
 }
 async Task Slow20(Uri uri,Options o,CancellationToken ct,TextBox log){
  var urls=new List<Uri>{uri};urls.AddRange(ParseGroup(o,urls));
  var probes=new List<Result[]>();var gateways=new List<string>();
  var text=new StringBuilder(DateTimeOffset.Now.ToString("dd.MM.yyyy HH:mm:ss zzz")+"   •   10 раундов   •   сайтов "+urls.Count+"\r\n");
  if(urls.Count==1)text.AppendLine("Контрольные сайты выключены. Сравнение ограничено одной целью.");
  log.Text=text.ToString();
  var before=await Task.Run(()=>LocalHealth.Snapshot20(),ct);
  for(int i=1;i<=10;i++){
   ct.ThrowIfCancellationRequested();Label("Status","Медленный интернет   •   замер "+i+"/10");
   var now=DateTime.Now.ToString("HH:mm:ss");var gateway=o.CheckLan?Task.Run(()=>LocalHealth.Gateway(),ct):Task.FromResult("проверка отключена");
   var requests=urls.Select(u=>Task.Run(()=>Probe.Test(u,new Options{Timeout=o.Timeout,Echo=false,Route=false,Web=true,Tls=true,Tcp=true},1,ct),ct));
   var round=await Task.WhenAll(requests);var reply=await gateway;ct.ThrowIfCancellationRequested();
   probes.Add(round);gateways.Add(reply);
   text.AppendLine(now+"   •   "+i+"/10   •   шлюз   "+reply);
   foreach(var r in round)text.AppendLine("   "+r.Target+"   "+r.Ip+"   "+(r.Ok?"HTTP "+r.Code+"   "+r.Ms+" мс":r.Stage+"   "+(r.Code==""?r.ErrorKind:r.Code))+"   •   DNS / TCP / TLS, мс   "+String.Join(" / ",new[]{r.DnsMs,r.TcpMs,r.TlsMs}.Select(ms=>ms<0?"—":ms.ToString())));
   RefreshLog(log,text.ToString());if(i<10)await Task.Delay(1000,ct);
  }
  var after=await Task.Run(()=>LocalHealth.Snapshot20(),ct);ct.ThrowIfCancellationRequested();
  log.Text=SlowSummary20(probes,gateways)+"\r\n"+LocalHealth.Traffic20(before,after)+"\r\n"+text;log.ScrollToHome();
 }
}
