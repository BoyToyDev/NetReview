using System;
using System.Linq;
using System.Text;
using System.IO;
using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
public partial class App {
 static string Dumpcap=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"Wireshark\dumpcap.exe");
 Process recorder;bool recording,manualEnd;string captureStatus="";
 System.Collections.Generic.List<NetworkInterface> adapters;
 static async Task<string> Sample(IPAddress ip,string host,Action<bool,string> observe){
 try{using(var c=new System.Net.Sockets.TcpClient(ip.AddressFamily)){
 await Probe.Limit(ConnectSample(c,ip),3000,System.Threading.CancellationToken.None);
 observe(false,"TCP подключён");
 using(var tls=new System.Net.Security.SslStream(new TlsObserver(c.GetStream(),observe),false)){
 await Probe.Limit(Handshake(tls,host),3500,System.Threading.CancellationToken.None);return "Контроль TLS успешен";}}}
 catch(Exception ex){return "Контроль TLS: "+ex.GetBaseException().Message;}}
 static async Task<bool> ConnectSample(System.Net.Sockets.TcpClient c,IPAddress ip){await c.ConnectAsync(ip,443);return true;}
 static async Task<bool> Handshake(System.Net.Security.SslStream tls,string host){await tls.AuthenticateAsClientAsync(host,null,System.Security.Authentication.SslProtocols.Tls12,false);return true;}

 void SetupCapture(){
 var cb=Get<ComboBox>("Adapter");
 var nets=NetworkInterface.GetAllNetworkInterfaces().Where(n=>n.OperationalStatus==OperationalStatus.Up&&n.NetworkInterfaceType!=NetworkInterfaceType.Loopback).ToList();
 adapters=nets;cb.ItemsSource=nets.Select(n=>n.Name+"  ·  "+String.Join(", ",n.GetIPProperties().UnicastAddresses.Where(x=>x.Address.AddressFamily==System.Net.Sockets.AddressFamily.InterNetwork).Select(x=>x.Address.ToString()))).ToList();cb.SelectedIndex=nets.FindIndex(n=>n.GetIPProperties().GatewayAddresses.Count>0);
 Get<Button>("Record").IsEnabled=File.Exists(Dumpcap);Get<Button>("EndCapture").IsEnabled=false;
 Click("DirectTls",DirectTls);Click("OpenWire",WireOpen);Click("Record",StartCapture);Click("EndCapture",EndCapture);
 var engine=Get<ComboBox>("Engine");engine.SelectionChanged+=(s,e)=>Backend();engine.SelectedIndex=File.Exists(Dumpcap)&&Has(@"Npcap\wpcap.dll")=="обнаружен"?0:1;Backend();
 }
 void EndCapture(){manualEnd=true;if(windowsStop!=null)windowsStop.Set();try{if(recorder!=null&&!recorder.HasExited)recorder.Kill();}catch(InvalidOperationException){}}
 async void StartCapture(){
 if(recording||standalone||reading)return;
 try{
 var u=Probe.Parse(Box("Target").Text.Split(';')[0]);if(u.Scheme!="https")throw new Exception("Запись доступна для HTTPS.");
 int index=Get<ComboBox>("Adapter").SelectedIndex;var adapter=index<0?null:adapters[index];bool sample=On("CheckCapture");int sec;manualEnd=false;
 if((!WindowsMode&&adapter==null)||!int.TryParse(Box("Seconds").Text,out sec)||sec<5||sec>120)throw new Exception("Выберите адаптер и длительность от 5 до 120 секунд.");
 recording=true;LockWire();Get<ComboBox>("Engine").IsEnabled=false;Get<Button>("Record").IsEnabled=false;
 var ips=await Dns.GetHostAddressesAsync(u.DnsSafeHost);
 var addr=ips.FirstOrDefault(a=>a.AddressFamily==System.Net.Sockets.AddressFamily.InterNetwork)??ips.First();
 if(exit)return;
 if(!WindowsMode&&MessageBox.Show(w,(sample?"NetReview выполнит контрольное TLS-подключение.\n":"")+"Записать TCP/443 для "+u.DnsSafeHost+" ("+addr+") на адаптере "+adapter.Name+"?\\nДамп может содержать данные других соединений с этим IP. Сохраняйте его локально и не передавайте без проверки.".Replace("\\n","\n"),"Запись "+sec+" с",MessageBoxButton.YesNo,MessageBoxImage.Information,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
 string folder=Data.Full("captures");Directory.CreateDirectory(folder);
 var dialog=new SaveFileDialog{FileName="HTTPS_"+DateTime.Now.ToString("yyyyMMdd_HHmmss")+".pcapng",Filter="PCAPNG|*.pcapng",InitialDirectory=folder};
 if(dialog.ShowDialog(w)!=true)return;
 var fn=dialog.FileName;if(File.Exists(fn))throw new Exception("Для записи выберите новое имя файла.");
 BeginWire(WindowsMode?"PktMon • пакеты появятся после конвертации. Во время записи виден контроль TLS, если выбран.":"Запись • ожидание пакетов от dumpcap…");
 if(WindowsMode){await CaptureWindows(addr,u.DnsSafeHost,sec,fn,sample);return;}
 var device=@"\Device\NPF_"+Guid.Parse(adapter.Id).ToString("B").ToUpperInvariant();
 var info=new ProcessStartInfo(Dumpcap,"-p -i \""+device+"\" -f \"tcp port 443 and host "+addr+"\" -a duration:"+sec+" -a filesize:16384 -w \""+fn+"\""){UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,StandardErrorEncoding=Encoding.UTF8};
 using(var p=Process.Start(info)){
 recorder=p;Get<Button>("EndCapture").IsEnabled=true;
 Label("CaptureNote","Запись • "+addr+" • до "+DateTime.Now.AddSeconds(sec).ToString("HH:mm:ss")+" • откройте сайт в браузере");
 var errors=p.StandardError.ReadToEndAsync();
 string result="";Task<string> check=null;
 var live=new Dump();long previous=-1;bool preview=true;
 var sw=Stopwatch.StartNew();
 while(!p.HasExited){
 if(sample&&sw.ElapsedMilliseconds>700&&File.Exists(fn)&&!manualEnd){
 sample=false;check=ObserveSite(addr,u.DnsSafeHost);
 }
 if(check!=null&&check.IsCompleted){result=await check;check=null;}
 if(preview&&!exit&&File.Exists(fn)){
  try{
   long size=new FileInfo(fn).Length;
   if(size>0&&size!=previous){
    await Task.Run(()=>live.Follow(fn,addr.ToString()));previous=size;
    if(!exit){
     var views=live.Flows.Select(v=>v.Copy()).ToList();foreach(var f in views)f.Source="Эфир";
     if(ownFlow!=null)views.Add(ownFlow);
     WireRefresh(views,"Запись dumpcap   •   "+live.FrameCount+" кадров   •   "+addr);
    }
   }
  }catch(IOException){WireRefresh(shown,"Файл временно недоступен. Ожидаю данные dumpcap…");}
   catch(Exception){preview=false;WireRefresh(shown,"Предпросмотр недоступен. Полный анализ после записи.");}
 }
 if(!p.HasExited&&!exit)Label("CaptureNote",adapter.Name+"   •   "+addr+"   •   осталось "+Math.Max(0,sec-(int)sw.Elapsed.TotalSeconds)+" с   "+result);
 await Task.Delay(250);}
 var output=await errors;if(check!=null)result=await check;
 if(exit)return;if(!manualEnd&&p.ExitCode!=0)throw new Exception("Ошибка dumpcap "+p.ExitCode+" — "+output);
 if(sample)result="Контроль TLS не успел запуститься.";captureStatus=(manualEnd?"Остановлено вручную. Конец файла может быть неполным.":"Запись завершена.")+" "+result;

 recorder=null;if(exit)return;
 if(!File.Exists(fn)||new FileInfo(fn).Length==0)throw new Exception("Нет данных. "+output);
 Box("A").Text=fn;Box("B").Clear();Box("Filter").Text=addr.ToString();
 Label("CaptureNote",captureStatus);
 Analyze(true);
 }
 }catch(Exception e){if(!exit){WireRefresh(shown,"Запись не выполнена. "+e.Message);Label("CaptureNote","Запись не выполнена. "+e.Message);Error(e);}}
 finally{recording=false;Get<ComboBox>("Engine").IsEnabled=true;recorder=null;LockWire();Get<Button>("EndCapture").IsEnabled=false;}
 }
}


