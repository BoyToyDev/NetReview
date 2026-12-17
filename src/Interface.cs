using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Net;
using System.Net.Sockets;
using System.Diagnostics;
public partial class App {
 CancellationTokenSource other;bool routeOnly,routePaused;
 string[] palettes={
 "F2F4F8 FFFFFF 1D2939 516079 E8EDF5 D2DAE7 DEE9FF 214DB0 2558CC",
 "14171C 20242B EDEFF4 ADB7C7 303640 404957 243F63 9BC9FF 285EC8",
 "EEF5F0 FFFFFF 173A2D 476857 DDEDE4 BCD6C6 C9E9D8 086143 087550",
 "21222C 282A36 F8F8F2 CBC8DF 3B3E52 535775 494261 BFA6FF 7752C8",
 "16161E 1A1B26 C0CAF5 A9B5E0 24283B 394064 2B3B62 7DCFFF 3959AC",
 "242933 2E3440 ECEFF4 C0CAD8 3B4252 4C566A 434F67 8FCEDE 42658C"};
 void Theme(int i){
 if(i<0||i>=palettes.Length)i=0;
 var colors=palettes[i].Split(' ');var keys="Canvas Panel Ink Muted Control Line Selected Strong Accent".Split(' ');
 for(int k=0;k<keys.Length;k++)w.Resources[keys[k]]=new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+colors[k]));
 ((DockPanel)w.Content).SetResourceReference(Panel.BackgroundProperty,"Canvas");
 }
 void Appearance(){
 Theme(0);Get<ComboBox>("Theme").SelectionChanged+=(s,e)=>Theme(Get<ComboBox>("Theme").SelectedIndex);
 using(var icon=System.Drawing.Icon.ExtractAssociatedIcon(AssemblyPath())){
 if(icon!=null){w.Icon=System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(icon.Handle,Int32Rect.Empty,System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());Get<Image>("Logo").Source=w.Icon;}}
 var addr=Box("Target");Action hint=()=>Get<TextBlock>("Hint").Visibility=addr.Text.Length==0&&!addr.IsKeyboardFocusWithin?Visibility.Visible:Visibility.Collapsed;
 addr.TextChanged+=(s,e)=>hint();addr.IsKeyboardFocusWithinChanged+=(s,e)=>hint();hint();
 }
 string AssemblyPath(){return System.Reflection.Assembly.GetExecutingAssembly().Location;}
 void Controls(){
 Click("StartLive",StartLive);Click("PauseLive",Pause);Click("CancelLive",Stop);
 Click("RouteOnce",()=>StartRoute(false));Click("RouteRun",()=>StartRoute(true));Click("CancelRoute",()=>{if(routeOnly)CancelTool();else Stop();});Click("PauseRoute",Pause);
 foreach(var key in new[]{"Dns","Ping","Tls","Http","Net","Port","Families"})Click("Tool"+key,()=>Tool(key));
 Click("ToolCopy",()=>Clipboard.SetText(Box("ToolLog").Text));Click("ToolCancel",CancelTool);
 Get<ComboBox>("RouteSelect").SelectionChanged+=(s,e)=>{int i=Get<ComboBox>("RouteSelect").SelectedIndex;if(i>=0&&!routeOnly)Get<ComboBox>("Select").SelectedIndex=i;};
 Get<ComboBox>("Select").SelectionChanged+=(s,e)=>{if(!routeOnly)Get<ComboBox>("RouteSelect").SelectedIndex=Get<ComboBox>("Select").SelectedIndex;};
 Get<TabControl>("Tabs").SelectionChanged+=(s,e)=>{if(e.OriginalSource==s){SwitchTarget();Busy();}};Busy();
 }
 int Page{get{return Get<TabControl>("Tabs").SelectedIndex;}}
 void Busy(){
 bool live=stop!=null,active=live||other!=null;
 bool site=Page==0,review=Page==10;
 foreach(var key in new[]{"Run","Stop"})Get<Button>(key).Visibility=site||review?Visibility.Visible:Visibility.Collapsed;
 Get<ComboBox>("Select").Visibility=targets.Count>0?Visibility.Visible:Visibility.Collapsed;
 Get<ComboBox>("RouteSelect").Visibility=targets.Count>0||routeOnly?Visibility.Visible:Visibility.Collapsed;
 Get<TextBlock>("RouteLabel").Visibility=Get<ComboBox>("RouteSelect").Visibility;
 foreach(var k in new[]{"StartLive","RouteOnce","RouteRun","ToolDns","ToolPing","ToolTls","ToolHttp","ToolNet","ToolSlow","ToolPort","ToolFamilies"})Get<Button>(k).IsEnabled=!active;
 foreach(var key in new[]{"PriorReview","ViewWire","ReadWire"})Get<Button>(key).IsEnabled=inspect==null;
 Get<Button>("Run").Content=review?"Начать анализ":"Начать проверку";
 Get<Button>("Run").IsEnabled=review?inspect==null:side==null;
 Get<Button>("Stop").IsEnabled=review?inspect!=null:side!=null;
 Get<Button>("Pause").IsEnabled=live||routeOnly;
 Get<StackPanel>("LiveOptions").IsEnabled=!live;
 Get<Button>("CancelLive").IsEnabled=live;Get<Button>("PauseLive").IsEnabled=live;
 Get<Button>("CancelRoute").IsEnabled=routeOnly||live;
 Get<Button>("PauseRoute").IsEnabled=routeOnly||live;
 Get<Button>("ToolCancel").IsEnabled=other!=null&&!routeOnly;
 Get<Button>("Mark").IsEnabled=Get<Button>("Now").IsEnabled=live&&!paused;
 Get<ComboBox>("RouteSelect").IsEnabled=!routeOnly&&targets.Count>1&&Get<ComboBox>("RouteSelect").ItemsSource==Get<ComboBox>("Select").ItemsSource;
 Box("Target").IsReadOnly=review?inspect!=null:Page==1?live:site?side!=null:other!=null;
 Get<Button>("Pause").Visibility=Visibility.Collapsed;
 foreach(var k in new[]{"Period","Duration"})Box(k).IsReadOnly=live;
 foreach(var key in new[]{"Pause","PauseLive","PauseRoute"})Get<Button>(key).Content=(routeOnly?routePaused:live&&paused)?"Продолжить":"Пауза";
 }
 void Launch(){if(Page==10)InspectSite();else if(Page==1)StartLive();else if(Page==2)StartRoute(true);else if(Page==3)Tool("Port");else if(Page==0)ParallelCheck();}
 void StartLive(){StartMonitoring();}
 void CancelPage(){if(Page==10){if(inspect!=null)inspect.Cancel();}else if(Page==0&&side!=null)side.Cancel();}
 void CancelTool(){if(other!=null){other.Cancel();Label("Status","Отмена…");}}
 void CancelAll(){if(side!=null)side.Cancel();if(inspect!=null)inspect.Cancel();CancelTool();Stop();}
 void RoutePause(){routePaused=!routePaused;Label("Status",routePaused?"Маршрут • пауза":"Измерение маршрута");Busy();}
 Uri OneTarget(){var v=Box("Target").Text.Trim();if(v.Length==0||v.Contains(";"))throw new Exception("Введите один адрес в верхней строке.");return Probe.Parse(v);}
 void FinishOther(string status){other.Dispose();other=null;routeOnly=false;routePaused=false;Busy();Label("Status",status);}
 async void StartRoute(bool continuous){
 if(stop!=null||other!=null)return;
 try{
 var uri=OneTarget();var o=Read(0);o.Trace=!continuous;bool unlimited=continuous&&On("Endless");var engine=new Route();engine.Changed=line=>UI(()=>Point(uri.Host,"MTR",line));ShowPath(engine);
 routeOnly=true;other=new CancellationTokenSource();var ct=other.Token;
 var select=Get<ComboBox>("RouteSelect");select.ItemsSource=new[]{uri.Host};select.SelectedIndex=0;
 Busy();Box("Mtr").Text="Определяю маршрут…";Label("Status",unlimited?"MTR • до отмены":continuous?"MTR • проходов "+o.Rounds:"Tracert • один проход");
 try{await Task.Run(()=>engine.Run(uri,o,unlimited,s=>UI(()=>{if(!ct.IsCancellationRequested&&routeOnly){RefreshLog(Box("Mtr"),s);ShowPath(engine);if(!routePaused)Label("Status",uri.Host+"   •   проход "+engine.Rounds+(unlimited?"":" из "+(continuous?o.Rounds:1)));}}),ct,()=>routePaused||muting));if(!ct.IsCancellationRequested){RefreshLog(Box("Mtr"),engine.Body);ShowPath(engine);}}
 catch(OperationCanceledException){}
 finally{FinishOther(ct.IsCancellationRequested?"Маршрут остановлен":"Маршрут построен");select.IsEnabled=false;select.Visibility=Visibility.Visible;Get<TextBlock>("RouteLabel").Visibility=Visibility.Visible;}
 }catch(Exception ex){Error(ex);}
 }
 async void Tool(string key){
 if(other!=null||stop!=null)return;
 var log=Box("ToolLog");log.Clear();
 try{
 if(key=="Net"){log.Text=Probe.Network();return;}
 var u=OneTarget();var o=Read(0);int port=443;
 if(key=="Port"&&(!int.TryParse(Box("Port").Text,out port)||port<1||port>65535))throw new Exception("Введите один номер TCP-порта от 1 до 65535.");
 if(key=="Tls"&&u.Scheme=="http")u=new UriBuilder("https",u.DnsSafeHost).Uri;
 o.Echo=key=="Ping";o.Web=key=="Http";o.Tls=key=="Tls";o.Tcp=key=="Port";o.Dns=true;
 other=new CancellationTokenSource();var ct=other.Token;Busy();Label("Status","Запущена проверка • "+u.Host);
 try{
 log.Text=u.Host+"   •   "+DateTime.Now.ToString("HH:mm:ss")+"\r\n";
 if(key=="Slow"){await Slow20(u,o,ct,log);}else if(key=="Families"){RefreshLog(log,log.Text+await Task.Run(()=>Families(u,o.Timeout,ct)));}else if(key=="Dns"){RefreshLog(log,log.Text+"Системный запрос…\r\n");RefreshLog(log,log.Text+await Task.Run(()=>DnsDetails.Read(u.DnsSafeHost,true,o.Timeout,ct),ct));RefreshLog(log,log.Text+"\r\nПроверка выполнена.");}else if(key=="Port"){
 var sw=Stopwatch.StartNew();RefreshLog(log,log.Text+"TCP   "+u.Host+":"+port+"   подключение…\r\n");
 using(var socket=new TcpClient()){
 var connect=socket.ConnectAsync(u.DnsSafeHost,port);if(await Task.WhenAny(connect,Task.Delay(o.Timeout,ct))!=connect){ct.ThrowIfCancellationRequested();throw new TimeoutException("Ответ не получен за "+o.Timeout+" мс. Причина неизвестна.");}await connect;
 RefreshLog(log,log.Text+"Соединение установлено   •   "+socket.Client.RemoteEndPoint+"   •   "+sw.ElapsedMilliseconds+" мс\r\n");}}
 else{
 var r=await Task.Run(()=>Probe.Test(u,o,o.Count,ct,s=>UI(()=>{if(other!=null&&other.Token==ct){RefreshLog(log,log.Text+s+"\r\n");}})));
 RefreshLog(log,log.Text+"\r\n"+r.State+"   •   "+r.Stage+"\r\n"+r.Conclusion+"\r\n\r\n"+Explain.Parts(r.Details));}
 }catch(OperationCanceledException){RefreshLog(log,log.Text+"Отменено");}
 catch(Exception ex){var err=ex.GetBaseException();RefreshLog(log,log.Text+err.Message+(err is SocketException?"   •   "+((SocketException)err).SocketErrorCode:""));}
 finally{FinishOther(ct.IsCancellationRequested?"Проверка отменена":"Проверка завершена");}
 }catch(Exception e){log.Text=e.Message;Label("Status",e.Message);}
 }
}
