using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Controls;
using System.Windows.Media;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

public class Snapshot {
 public string Date,Ip,External,Network,Gateway,Route,Control,Tcp,Tls,Http,Ping,Dns;
 public static Snapshot Take(Result r){
  if(r==null)return null;
  return new Snapshot{Date=r.Date,Ip=r.Ip,External=r.External,Network=r.Network,Gateway=r.Gateway,Route=r.Route,Control=r.ControlSummary,
   Dns=r.DnsMs<0?"—":r.DnsMs+" мс",Ping=r.PingSent==0?"—":r.PingReceived+"/"+r.PingSent,
   Tcp=r.TcpConnected?r.TcpMs+" мс":r.Stage=="TCP"?r.ErrorKind:"—",
   Tls=r.TlsConnected?r.TlsMs+" мс":r.Stage=="TLS"?r.ErrorKind:"—",
   Http=r.Code!=""?r.Code:r.Stage=="HTTP"?r.ErrorKind:"—"};
 }
 static string Cell(Snapshot s,Func<Snapshot,string> f){return s==null?"—":f(s)??"—";}
 public static string Compare(Snapshot a,Snapshot b,Snapshot c){
  if(b==null)return "";
  var lines=new List<string>();
  Action<string,Func<Snapshot,string>> row=(k,f)=>lines.Add(String.Format("{0,-12} {1,-20} {2,-20} {3}",k,Cell(a,f),Cell(b,f),Cell(c,f)));
  lines.Add("             До                   Сбой                 Восстановление");
  row("Время",x=>(x.Date??"").Split(' ').ElementAtOrDefault(1));row("DNS",x=>x.Dns);row("Ping",x=>x.Ping);
  row("TCP",x=>x.Tcp);row("TLS",x=>x.Tls);row("HTTP",x=>x.Http);row("IP",x=>x.Ip);
  if(c==null)lines.Add("Восстановление пока не подтверждено.");
  if(a==null)lines.Add("Успешного замера до сбоя нет.");
  if(a!=null&&a.Ip!=b.Ip)lines.Add("Изменился результат разрешения имени. Само по себе это не признак неисправности.");
  if(a!=null&&a.Network!=b.Network)lines.Add("Изменилась конфигурация адаптеров.");
  if(a!=null&&a.Gateway!=null&&b.Gateway!=null&&a.Gateway.Contains(" мс")&&!b.Gateway.Contains(" мс"))lines.Add("Во время сбоя пропал ответ шлюза. Проверьте состояние локального подключения.");
  if(a!=null&&a.External!=b.External)lines.Add("Изменились данные внешней сети.");
  int i=0;
  foreach(var x in new[]{a,b,c}){
   var caption=new[]{"До сбоя","Первый сбой","Восстановление"}[i++];
   if(x!=null)lines.Add(Explain.Section(caption+" • "+x.Date,x.Gateway+"\r\n"+x.External+"\r\n"+x.Control+"\r\n"+x.Network+"\r\n"+x.Route));
  }
  return String.Join("\r\n",lines);
 }
}
public partial class App {
 class Bucket {public int Count,Errors,Max,Anomalies,Highest=-1;public string First,Last;}
 class Series {
  public List<Bucket> Bins=new List<Bucket>();int step=1;
  public void Add(Result r){
   if(Bins.Count==600&&Bins.Last().Count==step){
    for(int i=0;i<300;i++){var a=Bins[2*i];var b=Bins[2*i+1];a.Count+=b.Count;a.Errors+=b.Errors;a.Anomalies+=b.Anomalies;a.Highest=Math.Max(a.Highest,b.Highest);a.Max=Math.Max(a.Max,b.Max);a.Last=b.Last;Bins[i]=a;}
    Bins.RemoveRange(300,300);step*=2;
   }
   if(Bins.Count==0||Bins.Last().Count==step)Bins.Add(new Bucket{First=r.Date});
   var item=Bins.Last();item.Count++;if(r.Analysis!=null){item.Highest=Math.Max(item.Highest,r.Analysis.Level);if(r.Analysis.Level>=2)item.Anomalies++;}if(!r.Ok)item.Errors++;item.Max=Math.Max(item.Max,r.Ms);item.Last=r.Date;
  }
 }
 void PaintChart(){
  var t=Current();var c=Get<Canvas>("Chart");c.Children.Clear();if(t==null||t.Series.Bins.Count==0)return;
  var list=t.Series.Bins;double wBar=c.ActualWidth/Math.Max(20,list.Count),max=Math.Max(1,list.Max(x=>x.Max));int i=0;
  Label("PeriodLabel",list[0].First+"   →   "+list.Last().Last+"    •    пик "+max+" мс");
  foreach(var b in list){
   var bar=new System.Windows.Shapes.Rectangle{Width=Math.Max(1,wBar-1),Height=b.Errors==0?Math.Max(4,90*b.Max/max):92,Fill=b.Errors==0?Brushes.Teal:b.Errors==b.Count?Brushes.IndianRed:Brushes.DarkOrange,ToolTip=b.First+" — "+b.Last+"\nОшибок "+b.Errors+" из "+b.Count+"   •   до "+b.Max+" мс"};
   Canvas.SetBottom(bar,0);Canvas.SetLeft(bar,wBar*i++);c.Children.Add(bar);
  }
 }
 static async Task<string> Families(Uri u,int timeout,CancellationToken ct){
  var ips=await Probe.Limit(Dns.GetHostAddressesAsync(u.DnsSafeHost),timeout,ct);
  var rows=await Task.WhenAll(new[]{AddressFamily.InterNetwork,AddressFamily.InterNetworkV6}.Select(async family=>{
   var ip=ips.FirstOrDefault(x=>x.AddressFamily==family);var title=family==AddressFamily.InterNetwork?"IPv4":"IPv6";
   if(ip==null)return title+"   нет адреса этого семейства";
   try{
    var r=await Probe.Test(u,new Options{Web=false,Echo=false,Tcp=true,Tls=true,Route=false,Timeout=timeout},1,ct,null,ip);
    return title+"   "+ip+"   "+r.State+"\r\n"+r.Details+"\r\n"+r.Conclusion;
   }catch(OperationCanceledException){throw;}catch(Exception e){return title+"   "+e.GetBaseException().Message;}
  }));
  return "Системный DNS, первый адрес каждого семейства. HTTP не запрашивается.\r\n\r\n"+String.Join("\r\n\r\n",rows);
 }
}
