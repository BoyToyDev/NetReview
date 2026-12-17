using System;
using System.IO;
using System.Linq;
using System.Threading;
public partial class App{
 void Test(){
 AssessmentTests.Run();Tests14();Tests15();Tests16();Tests17();
  w.Width=1160;w.Height=760;var panel=(System.Windows.FrameworkElement)w.Content;
 Action<string> snapshot=name=>{ panel.Measure(new System.Windows.Size(1160,760));panel.Arrange(new System.Windows.Rect(0,0,1160,760));panel.UpdateLayout();
 var image=new System.Windows.Media.Imaging.RenderTargetBitmap(1160,760,96,96,System.Windows.Media.PixelFormats.Pbgra32);
 image.Render(panel);var enc=new System.Windows.Media.Imaging.PngBitmapEncoder();enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(image));using(var stream=File.Create(name+".png"))enc.Save(stream);
};
 snapshot("ui-check");Tests18(snapshot);
 var sample = new Result {
     Date="Пример отчёта", Target="https://example.org/", Stage="TLS", State="Ошибка",
     Ip="192.0.2.1", TcpConnected=true, TlsRequested=true, WebRequested=true,
     PingSent=3, PingReceived=3, ErrorKind="TimedOut", Ms=3500,
     Conclusion="TCP подключён. За 3,5 секунды не удалось согласовать TLS. HTTP-запрос не отправлялся.",
     Details="DNS   192.0.2.1\r\nTCP   Подключено за 46 мс\r\nTLS   Превышено время ожидания"
 };
 sample.Known=true;sample.TlsEvents="TLS   2 мс   → ClientHello";sample.Analysis=Review.Evaluate(sample,Read(),new Result[0]);sample.Findings=Assessment.Evaluate(sample);
 Box("Target").Text="example.org";
 Label("Summary","Пример   /   Превышено время ожидания TLS");
 Box("Details").Text=sample.Report();
 ColorResult(sample);snapshot("example");
 Tab(9);Box("Adapters").Text="Ethernet   •   1000 Мбит/с\r\nIP   192.0.2.20     Шлюз   192.0.2.1\r\n↓ 4,5 Мбит/с    ↑ 2,5 Мбит/с";snapshot("network-demo");
 Demo14(snapshot);Tests19();Tests20(snapshot);
 Tab(0);
 Box("Target").Clear();
 for(int i=1;i<=8;i++){Get<System.Windows.Controls.ComboBox>("Theme").SelectedIndex=i%6;Tab(i);snapshot("screen"+i);}
 Get<System.Windows.Controls.ComboBox>("Theme").SelectedIndex=0;Tab(0);
  Apply(new Options());var o=Read();var inc=new Incident();var now=DateTime.UtcNow;
 if(inc.Update(false,o,now)!=""||inc.Update(false,o,now)==""||inc.Update(true,o,now)!=""||inc.Update(true,o,now)=="")throw new Exception("incident");
 string file=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".db");
 using(var store=new Store(file)){store.Save(new Result{Target="https://example.org",State="Тест ' OK"});if(store.Run("SELECT id,body FROM netreview").Single().State!="Тест ' OK")throw new Exception("sqlite");store.Run("DELETE FROM netreview");}
 File.Delete(file);
 o.Count=1;o.Rounds=2;o.Hops=2;
 var route=new Route();System.Threading.Tasks.Task.Run(()=>route.Run(new Uri("https://127.0.0.1"),o,false,s=>{},CancellationToken.None,()=>false)).GetAwaiter().GetResult();
 if(route.Rounds!=2)throw new Exception(route.Body);
  string tmp=Path.Combine(Path.GetTempPath(),"NR-test-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(tmp);
 var set=new Options{CheckLan=false,Target="http://127.0.0.1",Database=Path.Combine(tmp,"history.db"),Folder=tmp,Db=false,Auto=true,Notify=false,Period=5,Hops=2,Timeout=500,Count=1,Rounds=1,Tls=false,Mode=2};
 Apply(set);
 Action waitOther=()=>{var f=new System.Windows.Threading.DispatcherFrame();var tick=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(60)};var sw=System.Diagnostics.Stopwatch.StartNew();tick.Tick+=(x,y)=>{if(other==null||sw.ElapsedMilliseconds>4000){tick.Stop();f.Continue=false;}};tick.Start();System.Windows.Threading.Dispatcher.PushFrame(f);if(other!=null)throw new Exception("tool timeout");};
 Tab(2);StartRoute(false);waitOther();if(Page!=2||!Box("Mtr").Text.Contains("127.0.0.1"))throw new Exception("tracert");
 StartRoute(true);Pause();if(!routePaused)throw new Exception("pause route");Pause();CancelAll();waitOther();
 Tab(3);Tool("Families");waitOther();if(!Box("ToolLog").Text.Contains("IPv6   нет адреса"))throw new Exception("family");Tool("Dns");waitOther();if(!Box("ToolLog").Text.Contains("Указан IP"))throw new Exception("DNS");
 Tool("Ping");waitOther();if(!Box("ToolLog").Text.Contains("ICMP"))throw new Exception("ping");
 Box("Port").Text="80";Tool("Port");waitOther();if(Box("ToolLog").Text.Length<30)throw new Exception("tcp");
 var listener=new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback,0);listener.Start();
 try{
  int httpPort=((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
  var server=System.Threading.Tasks.Task.Run(async ()=>{
   for(int j=0;j<10;j++)using(var peer=await Probe.Limit(listener.AcceptTcpClientAsync(),10000,CancellationToken.None)){
    var buf=new byte[4096];var stream=peer.GetStream();if(await Probe.Limit(stream.ReadAsync(buf,0,buf.Length),3000,CancellationToken.None)==0){j--;continue;}
    var bytes=System.Text.Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: 2\r\nConnection: close\r\n\r\nOK");await stream.WriteAsync(bytes,0,bytes.Length);
   }
  });
  var performance=Slow20(new Uri("http://127.0.0.1:"+httpPort+"/"),set,CancellationToken.None,Box("ToolLog"));
  var slowFrame=new System.Windows.Threading.DispatcherFrame();var t20=DateTime.UtcNow;
  var timer20=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(100)};
  timer20.Tick+=(s,e)=>{if(performance.IsCompleted||(DateTime.UtcNow-t20).TotalSeconds>24){timer20.Stop();slowFrame.Continue=false;}};
  timer20.Start();System.Windows.Threading.Dispatcher.PushFrame(slowFrame);
  if(performance.IsFaulted)throw performance.Exception;if(!performance.IsCompleted||!Box("ToolLog").Text.Contains("10/10 успешно"))throw new Exception("slow tool did not complete 10 local rounds "+Box("ToolLog").Text.Substring(0,Math.Min(180,Box("ToolLog").Text.Length)));
  server.GetAwaiter().GetResult();
 }finally{listener.Stop();Apply(set);}
 Tab(1);
 var frame=new System.Windows.Threading.DispatcherFrame();var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(250)};var begin=DateTime.Now;
 timer.Tick+=(sender,args)=>{if((DateTime.Now-begin).TotalSeconds>8)Stop();if(stop==null||(DateTime.Now-begin).TotalSeconds>14){timer.Stop();frame.Continue=false;}};
 timer.Start();Launch();Pause();if(!paused)throw new Exception("pause");Pause();Tab(0);Launch();if(side==null||!monitoring)throw new Exception("Parallel start");Tab(1);System.Windows.Threading.Dispatcher.PushFrame(frame);if(side!=null||last==null||last.Monitoring)throw new Exception("Parallel result");
 Refresh();Tab(1);snapshot("live19");if(sessions.Count!=1||sessions[0].Замеров<2)throw new Exception("grouping");
 if(On("Db"))throw new Exception("Manual save option changed");
 if(saved.Count<2||targets.First().Path.Rounds<2||Directory.GetFiles(tmp,"*.html").Length<2)throw new Exception("monitor "+saved.Count+" "+targets.First().Path.Rounds+" "+Box("Events").Text);
  if(Data.Read<Result>(Data.Export(saved[0],"JSON")).Session!=saved[0].Session)throw new Exception("JSON");
 if(saved.All(v=>v.Stage=="TCP"&&!v.Ok)&&saved.Count(v=>v.Event.StartsWith("Сбой с"))!=1)throw new Exception("no event");
 File.WriteAllText("test-monitor.txt",saved.Count+" snapshots, "+targets.First().Path.Rounds+" rounds, "+saved.First().State+" / "+saved.First().Stage);
 foreach(var path in Directory.GetFiles(tmp))File.Delete(path);Directory.Delete(tmp);
 tray.Visible=false;tray.Dispose();File.WriteAllText("test-ok.txt",route.Body);
 }}
