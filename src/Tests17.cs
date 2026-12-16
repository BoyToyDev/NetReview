using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Collections.Generic;

public partial class App {
 // Synthetic offline records. No traffic is sent.
 static byte[] DemoFrame(bool reply,int flags,int ttl,int seq,byte[] body){
  var a=new byte[40+body.Length];
  a[0]=69;a[2]=(byte)(a.Length>>8);a[3]=(byte)a.Length;a[8]=(byte)ttl;a[9]=6;
  a[12]=a[16]=192;a[14]=a[18]=2;a[15]=(byte)(reply?80:1);a[19]=(byte)(reply?1:80);
  a[20]=(byte)(reply?1:192);a[21]=(byte)(reply?187:10);a[22]=(byte)(reply?192:1);a[23]=(byte)(reply?10:187);
  a[27]=(byte)seq;a[32]=80;a[33]=(byte)flags;a[34]=8;
  body.CopyTo(a,40);return a;
 }
 static byte[] MockHello(int kind){
  var prefix=new byte[]{22,3,3,0,42,(byte)kind,0,0,38,3,3};
  return prefix.Concat(new byte[36]).ToArray();
 }
 void Tests17(){
  var empty=new byte[0];var hello=MockHello(1);
  var samples=new[]{DemoFrame(false,2,128,10,empty),DemoFrame(true,18,52,30,empty),
    DemoFrame(false,16,128,11,empty),DemoFrame(false,24,128,11,hello.Take(12).ToArray()),
    DemoFrame(false,24,128,23,hello.Skip(12).ToArray()),DemoFrame(true,20,61,31,empty)};
  var file=Data.Full("fixture.pcapng");
  var live=new Dump();
  using(var b=new BinaryWriter(new FileStream(file,FileMode.Create,FileAccess.Write,FileShare.ReadWrite))){
   b.Write(0x0a0d0d0a);b.Write(28);b.Write(0x1a2b3c4d);b.Write(1);b.Write(-1L);b.Write(28);
   b.Write(1);b.Write(20);b.Write(101);b.Write(65535);b.Write(20);
   int n=0;
   foreach(var packet in samples){
    int size=32+((packet.Length+3)&~3);b.Write(6);b.Write(size);b.Write(0);b.Write(0);b.Write(n++*8000);
    b.Write(packet.Length);b.Write(packet.Length);b.Write(packet);b.Write(new byte[size-32-packet.Length]);b.Flush();
    live.Follow(file,"192.0.2.80");if(live.FrameCount!=n-1)throw new Exception("Incomplete PCAPNG block");
    b.Write(size);b.Flush();live.Follow(file,"192.0.2.80");if(live.FrameCount!=n)throw new Exception("Live PCAPNG");
   }
  }
  var dump=new Dump();dump.Read(file,"192.0.2.80",false);File.Delete(file);
  foreach(var flow in new[]{live.Flows.Single(),dump.Flows.Single()}){
   if(!flow.Hello||flow.Server||!flow.ResetAfter||flow.OddFrame!=6||flow.Conflict||flow.OutReset||flow.Rows.Last().Ms!=40)throw new Exception("Frame order or direction");
  }
  file=Data.Full("fixture.pcap");
  using(var b=new BinaryWriter(File.Create(file))){
   b.Write(0xa1b2c3d4u);b.Write(0x00040002);b.Write(0L);b.Write(65535);b.Write(101);
   foreach(var a in samples.Take(5).Concat(new[]{DemoFrame(true,24,52,31,MockHello(2)),DemoFrame(false,20,128,58,empty)})){
    b.Write(0L);b.Write(a.Length);b.Write(a.Length);b.Write(a);
   }
  }
  var other=new Dump();other.Read(file,"",false);File.Delete(file);
  var success=other.Flows.Single();
  if(!success.Server||!success.OutReset||success.ResetAfter||success.OddFrame!=0)throw new Exception("PCAP");
  var messages=new List<string>();var alert=new byte[]{21,3,3,0,2,2,40};
  using(var observer=new TlsObserver(new MemoryStream(alert), (send,name)=>messages.Add(name))){
   var buf=new byte[10];observer.Read(buf,0,2);observer.Read(buf,0,5);
  }
  if(!messages.Single().Contains("handshake_failure"))throw new Exception("TLS alert");
  messages.Clear();var parser=new VisibleTls();
  var encrypted=new byte[]{20,3,3,0,1,1}.Concat(alert).ToArray();
  parser.Feed(encrypted,0,encrypted.Length,messages.Add);
  if(messages.Count!=1)throw new Exception("Encrypted alert");
  System.Threading.Tasks.Task.Run(async ()=>{
   var listener=new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback,0);listener.Start();
   try{
    int port=((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
    var accept=listener.AcceptTcpClientAsync();
    var probe=Probe.Test(new Uri("https://127.0.0.1:"+port+"/"),new Options{Web=false,Tcp=true,Tls=true,Echo=false,Timeout=2000},1,System.Threading.CancellationToken.None);
    using(var local=await Probe.Limit(accept,3000,System.Threading.CancellationToken.None)){
     var sink=new byte[8192];await Probe.Limit(local.GetStream().ReadAsync(sink,0,sink.Length),3000,System.Threading.CancellationToken.None);
     local.GetStream().Write(alert,0,alert.Length);
     var response=await probe;
     if(!response.TlsEvents.Contains("→ ClientHello")||!response.TlsEvents.Contains("← TLS Alert")||response.Ok)throw new Exception("Local TLS observer: "+response.Details);
    }
   }finally{listener.Stop();}
  }).GetAwaiter().GetResult();
  var at=DateTime.UtcNow;var incident=new Incident();var settings=new Options{Fail=2,Recover=2};
  if(incident.Update(false,settings,at)!=""||incident.Update(false,settings,at.AddSeconds(30))==""||
     incident.Update(true,settings,at.AddSeconds(60))!=""||incident.Update(true,settings,at.AddSeconds(90))!="Восстановлено через 00:01:30")throw new Exception("Notification");
  var path=Data.Full("outages-test.db");
  using(var db=new Store(path)){
   var card=new IncidentCard{Key="test",Site="example.org",Start=at,Latest=at.AddSeconds(30)};
   db.Save(new Result{Card=card});card.End=card.Latest=at.AddSeconds(90);db.Save(new Result{Card=card});
   db.Save(new Result{Card=new IncidentCard{Key="other",Start=at,Latest=at.AddSeconds(15)}});
  }
  var outages=ReadOutages(path);File.Delete(path);
  if(outages.Count!=2||!outages.Any(v=>v.Длительность=="00:01:30")||!outages.Any(v=>v.Длительность=="≥ 00:00:15"))throw new Exception("Outage history");
  diagramTest=true;
  var demo=dump.Flows.Single();demo.Host="example.org";demo.Source="A";success.Source="B";
  WireRefresh(new List<WireFlow>{demo,success},"Пример • тестовые данные");WireOpen();
  var panel=(FrameworkElement)wireWindow.Content;
  Action layout=()=>{panel.Measure(new Size(940,600));panel.Arrange(new Rect(0,0,940,600));panel.UpdateLayout();};
  layout();WireDraw();layout();
  if(wireCanvas.Children.Count<15)throw new Exception("Diagram layout");
  var image=new RenderTargetBitmap(940,600,96,96,PixelFormats.Pbgra32);image.Render(panel);
  var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(image));using(var fileOut=File.Create("wire-demo.png"))enc.Save(fileOut);
  wireWindow.Close();diagramTest=false;shown.Clear();
 }
}
