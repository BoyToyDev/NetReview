using System;
using System.Text;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Linq;
public class Hop {
 public bool Answered; public string Name="*"; public int Sent,Got;public double Last,Total,Min=double.MaxValue,Max;
 public void Add(string name,double t){Answered=name!=null;Sent++;if(name==null)return;if(Name!=name){if(Name!="*"){Sent=1;Got=0;Min=double.MaxValue;Max=Total=0;}Name=name;}Got++;Total+=t;Min=Math.Min(Min,t);Max=Math.Max(Max,t);Last=t;}
 public override string ToString(){return String.Format("{0,-34} {1,5:F1}%  {2,4}/{3,-4}   {4}",Name,100.0*(Sent-Got)/Math.Max(1,Sent),Got,Sent,Got==0?"—":String.Format("{0,6:F1} {1,6:F1} {2,6:F1} {3,6:F1}",Min,Total/Got,Max,Last));}
}
public partial class Route {
 public Hop[] Rows;public string Target="",Body="Ожидание маршрута";public int Rounds;
 public void Reset(string ip,int limit){if(Target!=""&&Target!=ip)Event("IP назначения   "+Target+" → "+ip);Target=ip;Rows=Enumerable.Range(1,limit).Select(i=>new Hop()).ToArray();Rounds=0;}
 static async Task<bool> One(IPAddress ip,Hop row,int i,int wait){
 using(var ping=new Ping()){
 try{var sw=Stopwatch.StartNew();var reply=await ping.SendPingAsync(ip,wait,new byte[32],new PingOptions(i,false));double t=sw.Elapsed.TotalMilliseconds;
 bool answer=reply.Status==IPStatus.Success||reply.Status==IPStatus.TtlExpired;
 row.Add(answer&&reply.Address!=null?reply.Address.ToString():null,t);return reply.Status==IPStatus.Success;}
 catch(PingException){row.Add(null,0);return false;}
 }}
 public async Task Run(Uri u,Options o,bool live,Action<string> changed,CancellationToken token,Func<bool> paused){
 int end=o.Hops;int total=0;
 while(!token.IsCancellationRequested){
 try{
 if(paused()){await Task.Delay(300,token);continue;}if(total%30==0||Rows==null){
 var ips=await Probe.Limit(Dns.GetHostAddressesAsync(u.DnsSafeHost),o.Timeout,token);
 var a=ips.FirstOrDefault(x=>x.AddressFamily==System.Net.Sockets.AddressFamily.InterNetwork)??ips.First();
 if(Target!=a.ToString()){Reset(a.ToString(),o.Hops);end=o.Hops;}}
 var ip=IPAddress.Parse(Target);int found=0;
 for(int start=1;start<=end;start+=4){
 token.ThrowIfCancellationRequested();
 var group=Enumerable.Range(start,Math.Min(4,end-start+1)).Select(i=>One(ip,Rows[i-1],i,Math.Min(o.Timeout,1500))).ToArray();
 var done=await Task.WhenAll(group);
 for(int j=0;j<done.Length;j++)if(done[j]){found=start+j;break;}
 if(found!=0)break;
 if(total==0)changed(Render(Math.Min(start+3,end)));
 }
 SaveRound(found>0?found:end);if(found>0)end=found;else if(total%5==4)end=o.Hops;
 total++;Rounds++;Body=Render(end);changed(Body);
 if(!live && total>=(o.Trace?1:o.Rounds))return;
 }catch(OperationCanceledException){return;}catch(Exception ex){Body="MTR   "+ex.GetBaseException().Message;changed(Body);if(!live)return;}
 await Task.Delay(o.Speed*1000,token);
 }}
 string Render(int n){var sb=new StringBuilder("MTR   "+Target+"   ·   циклов "+Rounds+"   ·   "+DateTime.Now.ToString("HH:mm:ss")+"\r\n №  Узел                                Нет     Отв./все     Мин     Ср   Макс   Посл.\r\n");for(int i=0;i<n;i++)sb.AppendLine((i+1).ToString().PadLeft(2)+"  "+Rows[i]);return sb.Append("Время в мс. * — нет ответа ICMP. Пропуски на промежуточном узле не равны потерям сайта.").ToString();}
}

