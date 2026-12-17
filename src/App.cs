using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Windows.Markup;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Diagnostics;

using System.Runtime.InteropServices;
using F=System.Windows.Forms;
using D=Microsoft.Win32;
using Brush=System.Windows.Media.Brush;
public partial class App {
 Window w; F.NotifyIcon tray; bool exit,muting,loading,paused;DateTime quiet;
 CancellationTokenSource stop;Options cfg;Result last;List<Result> saved=new List<Result>();
 List<MonitorItem> targets=new List<MonitorItem>();
 T Get<T>(string k) where T:class{return w.FindName(k) as T;}
 TextBox Box(string k){return Get<TextBox>(k);}
 void Label(string k,string v){Get<TextBlock>(k).Text=v;}
 bool On(string k){return Get<CheckBox>(k).IsChecked==true;}
 void Click(string k,Action a){Get<Button>(k).Click+=(s,e)=>Safe(a);}
 void Safe(Action a){try{a();}catch(Exception e){Error(e);}}
 void Error(Exception e){MessageBox.Show(w,e.GetBaseException().Message,"NetReview",MessageBoxButton.OK,MessageBoxImage.Warning);}
 void Tab(int i){Get<TabControl>("Tabs").SelectedIndex=i;}
 void UI(Action a){if(!exit)w.Dispatcher.BeginInvoke(a);}
 string dbpath{get{return Data.Full(Box("Database").Text);}}
 [STAThread]static void Main(string[] args){
 AppContext.SetSwitch("Switch.System.Net.DontEnableSystemDefaultTlsVersions",false);
 AppContext.SetSwitch("Switch.System.Net.DontEnableSchUseStrongCrypto",false);
 if(args.Length>0 && args[0]=="--windows-capture"){Environment.ExitCode=WindowsCapture.Run(args);return;}
 try{if(args.Contains("--selftest")){var tmp=Path.Combine(Path.GetTempPath(),"NetReview-test-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(tmp);Directory.SetCurrentDirectory(tmp);Data.Base=tmp;File.WriteAllText(Path.Combine(tmp,"location.txt"),tmp);}var app=new Application();var a=new App();a.Init();if(args.Contains("--selftest")){a.Test();return;}app.Run(a.w);}
 catch(Exception e){if(args.Contains("--selftest"))File.WriteAllText("test-error.txt",e.ToString());else MessageBox.Show(e.Message,"NetReview");Environment.ExitCode=1;}}
 void Init(){
 w=(Window)XamlReader.Load(Assembly.GetExecutingAssembly().GetManifestResourceStream("Main.xaml"));
 Appearance();var mode=Get<ComboBox>("Mode");
 mode.SelectionChanged+=(s,e)=>{if(loading||mode.SelectedIndex==2)return;foreach(string k in new[]{"Dns","Echo","Web","Tls","Tcp","Route","Trace"})Get<CheckBox>(k).IsChecked=k!="Trace"&&(k!="Route"||mode.SelectedIndex==1);Box("Count").Text="10";Box("Rounds").Text="30";};
 foreach(string k in new[]{"Dns","Echo","Web","Tls","Tcp","Route","Trace"})Get<CheckBox>(k).Click+=(s,e)=>{mode.SelectedIndex=2;if(k=="Trace"&&On(k))Get<CheckBox>("Route").IsChecked=true;};
 Options initial=new Options();try{if(File.Exists(Data.Full("settings.json")))initial=Data.Read<Options>(File.ReadAllText(Data.Full("settings.json")));}catch{Label("Status","Не удалось загрузить настройки");}initial.Target="";Apply(initial);
 Click("Run",Launch);Click("Stop",()=>{if(side!=null)side.Cancel();else if(!monitoring)CancelAll();});Click("Tray",Hide);Click("Pause",Pause);Click("Now",Now);
 Click("Mark",()=>{var t=Current();if(t!=null){t.Marker="Проблема замечена в "+DateTime.Now.ToString("HH:mm:ss");Point(t.U.Host,"Отметка",t.Marker);Log(t.U.Host+"   "+t.Marker);Now();}});
 Click("Settings",()=>{var options=Read();options.Target="";Data.Write(Data.Full("settings.json"),Data.Json(options));Label("Status","Настройки сохранены");});
 Get<ComboBox>("Select").SelectionChanged+=(s,e)=>Paint();
 Get<Canvas>("Chart").SizeChanged+=(s,e)=>PaintChart();
 Files();SetupTray();SetupCapture();Controls();Setup14();SetupNetwork();
 w.StateChanged+=(s,e)=>{if(w.WindowState==WindowState.Minimized&&On("Min"))Hide();};
 w.Closing+=(s,e)=>{if(!exit&&stop!=null&&monitoring&&On("Close")){e.Cancel=true;Hide();return;}exit=true;if(side!=null)side.Cancel();EndCapture();CancelAll();tray.Visible=false;tray.Dispose();foreach(var icon in icons.Values)icon.Dispose();};
 Setup15();Setup18();Setup19();Setup20(); Microsoft.Win32.SystemEvents.PowerModeChanged+=(s,e)=>UI(()=>{if(stop==null)return;if(e.Mode==D.PowerModes.Suspend){muting=true;Log("Сон • измерения приостановлены");}if(e.Mode==D.PowerModes.Resume){muting=false;foreach(var t in targets){t.Pending=null;t.LastGood=null;t.Detector=new Incident();t.Losses.Clear();t.Next=DateTime.UtcNow.AddSeconds(10);}Log("Пробуждение • пауза 10 секунд");}});
 }
 void Apply(Options o){loading=true;foreach(var f in typeof(Options).GetFields()){
 var el=w.FindName(f.Name);if(el is TextBox)((TextBox)el).Text=f.GetValue(o).ToString();if(el is CheckBox)((CheckBox)el).IsChecked=(bool)f.GetValue(o);}
 Get<ComboBox>("Theme").SelectedIndex=Math.Max(0,Math.Min(5,o.Theme));Get<ComboBox>("Mode").SelectedIndex=o.Mode;Get<ComboBox>("Format").SelectedIndex=Math.Max(0,Array.IndexOf(new[]{"HTML","JSON","TXT","CSV"},o.Format));loading=false;}
 Options Read(){
 var o=new Options();foreach(var f in typeof(Options).GetFields()){
 var el=w.FindName(f.Name);if(el is TextBox){var v=Box(f.Name).Text.Trim();if(f.FieldType==typeof(int)){int n;if(!int.TryParse(v,out n)||n<0||n>86400)throw new Exception("Проверьте число в поле "+f.Name);f.SetValue(o,n);}else f.SetValue(o,v);}
 if(el is CheckBox)f.SetValue(o,On(f.Name));}
 o.Theme=Get<ComboBox>("Theme").SelectedIndex;o.Mode=Get<ComboBox>("Mode").SelectedIndex;o.Format=Get<ComboBox>("Format").Text;
 if(o.Rounds<1||o.Rounds>1000||o.Count<1||o.Count>100||o.Hops<1||o.Hops>64||o.Speed<1||o.Period<5||o.Timeout<200||o.Timeout>30000||o.Fail<1||o.Recover<1||o.Loss>100)throw new Exception("Ping 1–100, проходов MTR 1–1000, узлов 1–64, пауза MTR от 1 с, интервал от 5 с, тайм-аут 200–30000 мс. Пороги событий от 1.");

 return o;}
 class MonitorItem {
 public Task<List<Result>> Prior;public double[] RouteTotals;
 public List<Result> Samples=new List<Result>();public int Alerts,Incidents,PreviousLevel;public TimeSpan Downtime,Longest;public DateTime FirstMeasurement,LastMeasurement;
 public Series Series=new Series();public Result LastGood;public IncidentCard Pending;public List<string> Changes=new List<string>();public Uri U;public Route Path=new Route();public Incident Detector=new Incident();public List<Result> Items=new List<Result>();public DateTime Next,LastIp;public string Journal="",Marker="",Ext="",Route="",Session=Guid.NewGuid().ToString("N");public int Total,Good;public bool Poor,DbFailed;public Queue<int> Losses=new Queue<int>();
 public Result Latest{get{return Items.LastOrDefault();}}
 }
 MonitorItem Current(){int i=Get<ComboBox>("Select").SelectedIndex;return i<0||i>=targets.Count?null:targets[i];}

 bool monitoring;
 void Start(bool live=false){
 if(side!=null)return;if(stop!=null){if(monitoring&&!live)ParallelCheck();return;}cfg=Read();if(live){cfg.Tcp=cfg.Web=cfg.Route=true;cfg.Trace=false;}
 var urls=cfg.Target.Split(new[]{';'},StringSplitOptions.RemoveEmptyEntries).Select(Probe.Parse).Distinct().ToList();
 controlSites=ParseGroup(cfg,urls);groupTask=null;if(urls.Count==0||urls.Count>4)throw new Exception("Укажите от 1 до 4 адресов через точку с запятой.");
 if(!(cfg.Dns||cfg.Echo||cfg.Web||cfg.Route||cfg.Tcp||cfg.Tls))throw new Exception("Выберите проверку.");
 if(live&&!(cfg.Web||cfg.Tcp))throw new Exception("Для мониторинга выберите HTTP или TCP.");
 cfg.Target=String.Join("; ",urls.Select(u=>u.GetLeftPart(UriPartial.Path)));
 monitoring=live;if(live){cfg.Db=true;Get<ComboBox>("Stream").SelectedIndex=0;}
 var session=Guid.NewGuid().ToString("N");
 Remember(urls);targets=urls.Select(u=>new MonitorItem{U=u,Session=live?session:Guid.NewGuid().ToString("N")}).ToList();if(!live){last=null;CheckBegin20();}
 foreach(var target in targets)target.Prior=ReadPrior(cfg,target.U.GetLeftPart(UriPartial.Path));
 Label("ReviewTarget","Ожидание первого измерения");Box("ReviewText").Clear();Get<Canvas>("ReviewGraph").Children.Clear();Label("ReviewCounts","");Get<TextBlock>("ReviewLevel").SetResourceReference(TextBlock.ForegroundProperty,"Strong");Label("ReviewLevel","Идёт проверка");
 timeline.Clear();cards.Clear();CurrentEvents();ShowPath(null);foreach(var t in targets)t.Path.Changed=line=>UI(()=>RouteChanged(t,line));var list=Get<ComboBox>("Select");list.ItemsSource=targets.Select(t=>t.U.GetLeftPart(UriPartial.Path)).ToList();Get<ComboBox>("RouteSelect").ItemsSource=list.ItemsSource;list.SelectedIndex=0;Get<ComboBox>("RouteSelect").SelectedIndex=0;
 paused=false;Get<Button>("Pause").Content="Пауза";Box("Events").Clear();if(!live)Box("Details").Text="Идёт проверка…";Box("Mtr").Clear();Get<TextBlock>("Summary").SetResourceReference(TextBlock.ForegroundProperty,"Strong");Label("PeriodLabel","Ожидание первого измерения");if(!live)Label("Summary","Выполняется диагностика");Label("Status",live?"Наблюдение • автоматическая запись в SQLite":"Начало проверки");
 stop=new CancellationTokenSource();if(live&&cfg.Duration>0)stop.CancelAfter(TimeSpan.FromMinutes(Math.Min(cfg.Duration,30000)));
 Get<Button>("Run").IsEnabled=false;Get<Button>("Stop").IsEnabled=true;
 Busy();IconState("blue","Идёт проверка");if(Page!=10){if(live)Tab(1);else Tab(0);}
 RunAll(live,"",stop.Token);}
 async void RunAll(bool live,string token,CancellationToken ct){
 try{await Task.WhenAll(targets.Select(t=>Monitor(t,live,token,ct)));}
 catch(OperationCanceledException){}catch(Exception e){if(!exit)Error(e);}
 finally{if(!exit){stop.Dispose();stop=null;monitoring=false;Busy();Label("Status",(ct.IsCancellationRequested?"Проверка остановлена":"Проверка завершена")+"   ·   "+DateTime.Now.ToString("HH:mm:ss"));IconState("gray","Мониторинг остановлен");Paint();}}}
 async Task Monitor(MonitorItem t,bool live,string token,CancellationToken ct){
 var o=cfg;var prof=Data.Json(o);
 using(var child=CancellationTokenSource.CreateLinkedTokenSource(ct)){
 var path=o.Route?Task.Run(()=>t.Path.Run(t.U,o,live,v=>{var totals=t.Path.Rows==null?null:t.Path.Rows.Select(h=>h.Total).ToArray();UI(()=>{t.Route=v;t.RouteTotals=totals;if(t==Current()&&!ct.IsCancellationRequested){RefreshLog(Box("Mtr"),v);ShowPath(t.Path);if(!live){Label("Status","MTR   •   циклов "+t.Path.Rounds+" из "+(o.Trace?1:o.Rounds));RenderLive(t);}}});},child.Token,()=>paused||muting),child.Token):Task.FromResult(0);
 try{
 do{
 ct.ThrowIfCancellationRequested();
 if(paused||muting||DateTime.UtcNow<t.Next){await Task.Delay(300,ct);continue;}
 t.Next=DateTime.UtcNow.AddSeconds(o.Period);
 var started=DateTime.UtcNow;
 var gateway=live&&o.CheckLan?Task.Run(()=>LocalHealth.Gateway(),ct):Task.FromResult("");var group=CheckGroup(ct);var extended=o.RichDns&&o.Dns&&(!live||t.Total%10==0)?Task.Run(()=>DnsDetails.Read(t.U.DnsSafeHost,false,o.Timeout,ct),ct):Task.FromResult("");t.Journal="";var job=Task.Run(()=>Probe.Test(t.U,o,live?1:o.Count,ct,msg=>UI(()=>{if(ct.IsCancellationRequested||!targets.Contains(t))return;Log(t.U.Host+"   "+msg);t.Journal+=msg+"\r\n";if(Current()==t&&!live){Label("Status",msg);RenderLive(t);}})),ct);
 if(o.Ip&&(started-t.LastIp).TotalMinutes>=5){t.Ext=await Probe.External(ct);t.LastIp=started;}
 var r=await job;
 if(live)r.Date=new DateTimeOffset(started).ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss zzz",System.Globalization.CultureInfo.InvariantCulture);
 if(live&&o.Ip&&t.Latest!=null&&r.Ok!=t.Latest.Ok&&(started-t.LastIp).TotalSeconds>=30){t.Ext=await Probe.External(ct);t.LastIp=started;}
 r.Gateway=await gateway;r.ControlSummary=await group;r.DnsSummary=await extended;if(!live){if(!path.IsCompleted)Label("Status","Измерение маршрута…");await path;}ct.ThrowIfCancellationRequested();if(muting||paused||(live&&(DateTime.UtcNow-started).TotalSeconds>Math.Max(120,o.Timeout/1000*8)))continue;
 r.Network=await Task.Run(()=>Probe.Network());r.Monitoring=live;r.RunMode=o.Mode;r.Profile=prof;r.External=t.Ext;r.Session=t.Session;r.Route=live?t.Route:t.Path.Body;r.RouteTotals=live?t.RouteTotals:null;
 if(!o.Route)r.Route="";
 IncludeControls(r);
 if(!String.IsNullOrEmpty(r.Gateway)){
  bool replied=r.Gateway.Contains(" мс");
  bool offline=r.Gateway=="Нет активного адаптера";
  var note=offline?"Windows не обнаружила активных адаптеров. Проверьте кабель или подключение Wi-Fi.":replied?"Есть ответ хотя бы одного шлюза. Доступ в интернет этим не подтверждается.":"Шлюз может не отвечать на ICMP. Сопоставьте результат с TCP и контрольными сайтами.";
  r.Findings=(r.Findings??new Finding[0]).Concat(new[]{new Finding("Локальная сеть",offline?"Нет подключения":replied?"Есть ответ":"Мало данных",r.Gateway+". "+note)}).ToArray();
 }
 if(!o.Web&&!o.Tcp&&!o.Tls&&!o.Echo&&o.Route){r.Findings=null;r.State="Маршрут";r.Conclusion="Проверьте ответы узлов в разделе маршрута. Запрос страницы не выполнялся.";r.Stage="ICMP";r.Known=false;}
 var wasDown=t.Detector.Down;
 r.RouteEvents=String.Join("\r\n",t.Changes);t.Changes.Clear();
 if(t.Latest!=null&&t.Latest.Ip!=""&&r.Ip!=""&&r.Ip!=t.Latest.Ip)Point(t.U.Host,"DNS",t.Latest.Ip+" → "+r.Ip);
 if(t.Latest!=null&&r.External!=t.Latest.External)Point(t.U.Host,"Сеть",r.External);
 string ev=live?t.Detector.Update(r.Ok,o,started):"";
  if(live&&o.Echo&&r.Loss>=0){
 t.Losses.Enqueue(r.Loss);while(t.Losses.Count>20)t.Losses.Dequeue();
 r.Loss=(int)Math.Round(t.Losses.Average());
 r.Details+="ICMP за последние "+t.Losses.Count+" проверок: без ответа "+r.Loss+"%\r\n";
 }
 bool poor=r.Ok&&o.Echo&&(r.Avg>=o.Delay||((!live||t.Losses.Count>=5)&&r.Loss>=o.Loss&&r.Loss>0&&r.Loss<100));
 if(live&&!t.Poor&&poor&&ev=="")ev="Ухудшение качества ICMP";t.Poor=poor;
 r.Event=(ev+" "+t.Marker).Trim();t.Marker="";
 if(live)AddCase(t,r,started,wasDown);
 var prior=await t.Prior;ct.ThrowIfCancellationRequested();
 r.Analysis=Review.Evaluate(r,o,t.Items.AsEnumerable().Reverse().Concat(prior));

 if(t.Total==0)t.FirstMeasurement=started;t.LastMeasurement=started;
 TrackReview(t,r,o,live,wasDown);
 if(live)LiveSample(t,r);
 t.Series.Add(r);t.Total++;if(r.Ok)t.Good++;t.Items.Add(r);if(t.Items.Count>100)t.Items.RemoveAt(0);
 if(ev!="")Notify(t.U.Host+" • "+ev,r.Stage+"   "+r.Code+"   "+r.External);
 Log(t.U.Host+"   "+r.State+"   "+r.Stage+"   "+r.Code+"    "+r.Ms+" мс   "+r.Event);
 if(t==Current()){Paint();Label("Status",live?"Наблюдение • следующая проверка "+t.Next.ToLocalTime().ToString("HH:mm:ss"):"Измерение завершено");}
 UpdateIcon();
 if(o.Db)try{
  using(var db=new Store(Data.Full(o.Database)))SaveMeasurement(db,r,o.ReviewKeep);
  if(live&&(Page==5||Page==8)&&opened==Data.Full(o.Database))Reload(false);
  if(t.DbFailed){Log("Запись в SQLite возобновлена");t.DbFailed=false;Get<CheckBox>("Db").Content="Записывать в историю";}
 }catch(Exception e){
  if(!live)o.Db=false;
  if(!t.DbFailed){Log("Ошибка записи SQLite • "+e.Message);if(live)Notify("NetReview • ошибка истории","Не удалось записать замер. Проверьте путь и права на папку базы.");}
  t.DbFailed=true;Get<CheckBox>("Db").Content="Ошибка записи в историю";Label("Status","Ошибка БД • см. журнал");
 }
 if(o.Auto)try{WriteReport(r,o);}catch(Exception e){o.Auto=false;Log("Экспорт отключён: "+e.Message);Label("Status","Ошибка экспорта • см. журнал");}
 if(!live)break;
 }while(live);
 }finally{child.Cancel();}}
 }
 void Log(string msg){var box=Box("Events");RefreshLog(box,DateTime.Now.ToString("HH:mm:ss")+"  "+msg+"\r\n"+box.Text.Substring(0,Math.Min(30000,box.Text.Length)),true);}
 void Stop(){if(stop!=null){Label("Status","Остановка…");stop.Cancel();}}
 void Pause(){if(routeOnly){RoutePause();return;}if(stop==null||!monitoring)return;paused=!paused;
 if(paused){foreach(var t in targets){Point(t.U.Host,"Пауза","Измерения приостановлены");t.Detector=new Incident();t.Pending=null;t.LastGood=null;t.Losses.Clear();}}
 else{groupTask=null;foreach(var t in targets){t.Marker="После паузы";Point(t.U.Host,"Наблюдение","Измерения возобновлены");}}
 Get<Button>("Pause").Content=paused?"Продолжить":"Пауза";Label("Status",paused?"Пауза":"Наблюдение продолжается");Busy();if(!paused)Now();}
 void Now(){if(stop==null||!monitoring||paused)return;Log("Запрошено внеочередное измерение");foreach(var t in targets)t.Next=DateTime.MinValue;}
 // Only follow the tail when the reader has actually scrolled to it.
 static void RefreshLog(TextBox box,string text,bool newestFirst=false){
   string old=box.Text;
   if(old==text)return;
   double y=box.VerticalOffset,x=box.HorizontalOffset,height=box.ExtentHeight;
   int start=box.SelectionStart,length=box.SelectionLength;
   bool tail=(!(box.Tag is CheckBox)||((CheckBox)box.Tag).IsChecked==true)&&!newestFirst && y>0 && height-box.ViewportHeight-y<1 && length==0;
   int anchor=-1,shift=0;
   double top=0;
   if(y>0 && !tail && box.IsArrangeValid && box.LineCount>0){
     int line=box.GetFirstVisibleLineIndex();
     for(int n=0;line>=0 && line<box.LineCount && n<4;line++,n++){
       string row=box.GetLineText(line).TrimEnd('\r','\n');
       if(row.Length<4)continue;
       int index=box.GetCharacterIndexFromLineIndex(line);
       int match=text.IndexOf(row,StringComparison.Ordinal);
       if(match<0 || text.IndexOf(row,match+1,StringComparison.Ordinal)>=0)continue;
       top=box.GetRectFromCharacterIndex(index).Top;
       anchor=match;shift=match-index;break;
     }
   }
   if(text.StartsWith(old,StringComparison.Ordinal))box.AppendText(text.Substring(old.Length));
   else box.Text=text;
   if(length>0){
     string selected=old.Substring(start,length);
     int pos=text.IndexOf(selected,Math.Min(start+Math.Max(0,shift),text.Length),StringComparison.Ordinal);
     if(pos<0)pos=text.IndexOf(selected,StringComparison.Ordinal);
     if(pos>=0)box.Select(pos,length);
   }
   box.UpdateLayout();
   if(anchor>=0 && box.LineCount>0){
     double delta=box.GetRectFromCharacterIndex(anchor).Top-top;
     if(!Double.IsNaN(delta) && !Double.IsInfinity(delta))y=box.VerticalOffset+delta;
   }
   box.ScrollToVerticalOffset(tail?box.ExtentHeight:y);
   box.ScrollToHorizontalOffset(x);
 }
 void RenderLive(MonitorItem t){if(t.Latest!=null && (Box("Details").VerticalOffset>0||Box("Details").SelectionLength>0))return;
 RefreshLog(Box("Details"),Explain.Parts(t.Journal)+Explain.Section("Маршрут и потери",t.Route));}
 void Paint(){var t=Current();if(t==null)return;RefreshLog(Box("Mtr"),t.Route);ShowPath(t.Path);var current=t.Latest;PaintChart();if(!monitoring&&(current==null||!current.Monitoring))last=current;
 if(current==null){Label("ReviewTarget",t.U.Host);Box("ReviewText").Clear();Label("ReviewLevel","Ожидание измерения");Label("ReviewCounts","");graphTarget=null;PaintReviewGraph();Label("Stats","Ожидание первого результата…");return;}
 if(current.Monitoring){Dashboard(t);ShowReview(current,t);return;}
 Label("Summary",last.Target+"    /    "+last.State+"    ·    "+last.Stage+" "+last.Code);RefreshLog(Box("Details"),last.Report());ColorResult(last);CheckEnd20(last);ShowReview(last,t);}
}

