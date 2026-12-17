using System;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Controls;
using System.Windows.Threading;

static partial class LocalHealth {
 [DllImport("wlanapi.dll")] static extern int WlanOpenHandle(int version,IntPtr reserved,out int negotiated,out IntPtr h);
 [DllImport("wlanapi.dll")] static extern int WlanQueryInterface(IntPtr h,ref Guid id,int op,IntPtr reserved,out int size,out IntPtr value,IntPtr type);
 [DllImport("wlanapi.dll")] static extern int WlanCloseHandle(IntPtr h,IntPtr reserved);
 [DllImport("wlanapi.dll")] static extern void WlanFreeMemory(IntPtr p);
 static string Signal(string id){
  IntPtr h,p;int v,size;Guid g;
  if(Guid.TryParse(id,out g)&&WlanOpenHandle(2,IntPtr.Zero,out v,out h)==0)try{
   if(WlanQueryInterface(h,ref g,7,IntPtr.Zero,out size,out p,IntPtr.Zero)==0)try{
    // WLAN_CONNECTION_ATTRIBUTES: association starts at 520, quality at 576.
    if(size>=580)return Marshal.ReadInt32(p,576)+"%";
   }finally{WlanFreeMemory(p);}
  }finally{WlanCloseHandle(h,IntPtr.Zero);}
  return "нет доступа к данным WLAN";
 }
 class Counter {public long Rx,Tx;public DateTime At;}
 static System.Collections.Concurrent.ConcurrentDictionary<string,Counter> previous=new System.Collections.Concurrent.ConcurrentDictionary<string,Counter>();
 static NetworkInterface[] Active(){return NetworkInterface.GetAllNetworkInterfaces().Where(n=>n.OperationalStatus==OperationalStatus.Up&&n.NetworkInterfaceType!=NetworkInterfaceType.Loopback).ToArray();}
 public static string Stats(){
  var b=new StringBuilder();var now=DateTime.UtcNow;
  foreach(var n in Active())try{
   var p=n.GetIPProperties();var s=n.GetIPStatistics();
   b.AppendLine(Explain.Header(n.Name)+"\r\n"+n.Description+"   •   "+n.Speed/1000000+" Мбит/с");
   if(n.NetworkInterfaceType==NetworkInterfaceType.Ppp||n.NetworkInterfaceType==NetworkInterfaceType.Tunnel||System.Text.RegularExpressions.Regex.IsMatch(n.Description+" "+n.Name,"VPN|WireGuard|TAP-Windows|Wintun",System.Text.RegularExpressions.RegexOptions.IgnoreCase))b.AppendLine("Возможный VPN или туннель");
   if(n.NetworkInterfaceType==NetworkInterfaceType.Wireless80211)try{b.AppendLine("Сигнал Wi-Fi   "+Signal(n.Id));}catch{b.AppendLine("Сигнал недоступен");}
   b.AppendLine("IP     "+String.Join(", ",p.UnicastAddresses.Select(x=>x.Address.ToString())));
   b.AppendLine("Шлюз   "+String.Join(", ",p.GatewayAddresses.Select(x=>x.Address.ToString()))+"    DNS   "+String.Join(", ",p.DnsAddresses));
   Counter c;
   if(previous.TryGetValue(n.Id,out c)&&(now-c.At).TotalSeconds>0){
    double k=8e-6/(now-c.At).TotalSeconds,rx=Math.Max(0,s.BytesReceived-c.Rx)*k,tx=Math.Max(0,s.BytesSent-c.Tx)*k;
    b.AppendFormat("↓ {0:F3} Мбит/с     ↑ {1:F3} Мбит/с",rx,tx);
    if(n.Speed>0)b.AppendFormat("     Загрузка ↓ {0:P1}  ↑ {1:P1}",rx*1e6/n.Speed,tx*1e6/n.Speed);
    b.AppendLine();
   }else b.AppendLine("Измерение скорости…");
   previous[n.Id]=new Counter{At=now,Rx=s.BytesReceived,Tx=s.BytesSent};
   b.AppendFormat("Ошибки ↓ {0} / ↑ {1}    Отброшено ↓ {2} / ↑ {3}\r\n\r\n",s.IncomingPacketsWithErrors,s.OutgoingPacketsWithErrors,s.IncomingPacketsDiscarded,s.OutgoingPacketsDiscarded);
  }catch(Exception e){b.AppendLine(n.Name+"   "+e.Message);}
  if(b.Length==0)b.AppendLine("Нет активных сетевых адаптеров.");
  using(var key=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Internet Settings"))
   if(key!=null)b.AppendLine("Прокси Windows   "+(Convert.ToString(key.GetValue("ProxyEnable"))=="1"?"включён":"ручной выключен")+(key.GetValue("AutoConfigURL")!=null?"   •   настроен сценарий PAC":""));
  return b.ToString();
 }
 public static async Task<string> Gateway(){
  try{
   var active=Active();
   if(active.Length==0)return "Нет активного адаптера";
   var ips=active.SelectMany(n=>n.GetIPProperties().GatewayAddresses.Cast<GatewayIPAddressInformation>()).Select(x=>x.Address).Distinct().Take(4).ToArray();
   if(ips.Length==0)return "Шлюз не указан";
   return String.Join(", ",await Task.WhenAll(ips.Select(async ip=>{
    try{using(var p=new Ping()){var r=await p.SendPingAsync(ip,900);return ip+" "+(r.Status==IPStatus.Success?r.RoundtripTime+" мс":"нет ответа ICMP");}}
    catch{return ip+" ICMP недоступен";}
   })));
  }catch{return "Данные шлюза недоступны";}
 }
 public static string Events(){
  var b=new StringBuilder();var cutoff=DateTime.Now.AddHours(-24);
  using(var log=new EventLog("System")){
   var entries=log.Entries;int found=0;
   for(int i=entries.Count-1;i>=0&&found<60;i--){
    var e=entries[i];if(e.TimeGenerated<cutoff)break;
    if(!System.Text.RegularExpressions.Regex.IsMatch(e.Source,"Tcpip|DNS.Client|Dhcp|WLAN|NDIS|NlaSvc|NetworkProfile|Netwtw|Schannel|RasClient",System.Text.RegularExpressions.RegexOptions.IgnoreCase))continue;
    b.AppendLine(e.TimeGenerated+"   "+e.Source+"   "+(e.InstanceId&65535)+"\r\n"+e.Message.Trim()+"\r\n");found++;
   }
  }
  return b.Length==0?"За 24 часа подходящих событий в журнале «Система» нет.":b.ToString();
 }
 public static string Connected(){
  try{using(var q=new System.Diagnostics.Eventing.Reader.EventLogReader(new System.Diagnostics.Eventing.Reader.EventLogQuery("Microsoft-Windows-NetworkProfile/Operational",System.Diagnostics.Eventing.Reader.PathType.LogName,"*[System[(EventID=10000 or EventID=10001)]]"){ReverseDirection=true}))
  using(var e=q.ReadEvent())if(e!=null&&e.Id==10000&&e.TimeCreated.HasValue)return "Последнее подключение по журналу Windows   "+e.TimeCreated.Value+"   •   прошло "+(DateTime.Now-e.TimeCreated.Value).ToString(@"d\.hh\:mm\:ss");}catch{}
  return "Время подключения неизвестно";
 }
}
public partial class App {
 bool sampling;
 async void SampleNetwork(){
  if(sampling||Page!=9||exit)return;sampling=true;
  try{var value=await Task.Run(()=>LocalHealth.Stats()+"\r\n"+LocalHealth.Connected());if(!exit)RefreshLog(Box("Adapters"),value);}
  catch(Exception e){Label("LocalStatus",e.Message);}finally{sampling=false;}
 }
 async void LocalAction(string key){
  var button=Get<Button>(key);button.IsEnabled=false;
  try{
   if(key=="SystemEvents")RefreshLog(Box("OsLog"),await Task.Run(()=>LocalHealth.Events()));
   else if(key=="PublicIp")Label("PublicResult",await Probe.External(CancellationToken.None));
   else Label("LocalStatus","Шлюзы   "+await Task.Run(()=>LocalHealth.Gateway())+"   •   Отсутствие ICMP-ответа само по себе не означает сбой.");
  }catch(Exception e){Label("LocalStatus",e.Message);}finally{button.IsEnabled=true;}
 }
 void SetupNetwork(){
  var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(2)};timer.Tick+=(s,e)=>SampleNetwork();
  Get<TabControl>("Tabs").SelectionChanged+=(s,e)=>{if(e.OriginalSource!=s)return;timer.Stop();if(Page==9){SampleNetwork();timer.Start();}};
  foreach(var k in new[]{"PublicIp","SystemEvents","CheckGateway"})Click(k,()=>LocalAction(k));
  w.Closed+=(s,e)=>timer.Stop();
 }
}
