using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Pane=System.Windows.Controls.Grid;

public partial class App {
 CancellationTokenSource side;
 async void ParallelCheck(){
  if(side!=null)return;
  try{
   var o=Read();var uri=OneTarget();var prior=ReadPrior(o,uri.GetLeftPart(UriPartial.Path));
   side=new CancellationTokenSource();var ct=side.Token;Busy();last=null;CheckBegin20();Box("Details").Clear();Label("Summary","Разовая проверка   •   "+uri.Host);
   using(var child=CancellationTokenSource.CreateLinkedTokenSource(ct)){
    var path=new Route();var task=o.Route?Task.Run(()=>path.Run(uri,o,false,s=>{},child.Token,()=>false),child.Token):Task.FromResult(0);
    try{
     var refs=o.UseControls?ParseGroup(o,new List<Uri>{uri}):new List<Uri>();
     var controls=Task.WhenAll(refs.Select(x=>Control(x,o.Timeout,ct)));
     var r=await Task.Run(()=>Probe.Test(uri,o,o.Count,ct,line=>UI(()=>{if(side!=null&&!ct.IsCancellationRequested)Box("Details").AppendText(line+"\r\n");})),ct);
     if(o.Ip)r.External=await Probe.External(ct);
     if(o.RichDns&&o.Dns)r.DnsSummary=await Task.Run(()=>DnsDetails.Read(uri.DnsSafeHost,false,o.Timeout,ct),ct);
     if(o.UseControls){r.ControlSummary=DateTime.Now.ToString("HH:mm:ss")+"\r\n"+String.Join("\r\n",await controls);IncludeControls(r);}
     await task;ct.ThrowIfCancellationRequested();r.Network=Probe.Network();r.Profile=Data.Json(o);r.Session=Guid.NewGuid().ToString("N");r.RunMode=o.Mode;if(o.Route)r.Route=path.Body;
     r.Analysis=Review.Evaluate(r,o,await prior);ct.ThrowIfCancellationRequested();last=r;
     Label("Summary",r.Target+"   •   "+r.State+"   "+r.Stage);Box("Details").Text=r.Report();ColorResult(r);CheckEnd20(r);
     if(o.Db)using(var db=new Store(Data.Full(o.Database)))SaveMeasurement(db,r,o.ReviewKeep);
     if(o.Auto)WriteReport(r,o);
    }finally{child.Cancel();}
   }
  }catch(OperationCanceledException){Label("Summary","Разовая проверка отменена");}catch(Exception ex){if(!exit)Error(ex);}
  finally{if(side!=null){side.Dispose();side=null;}Busy();}
 }
 void LiveSample(MonitorItem t,Result r){
  var sample=Light(r);sample.Card=null;t.Samples.Add(sample);
  if(!String.IsNullOrEmpty(r.Event))Point(t.U.Host,r.Stage,r.Event+"   "+r.Code);
  else if(!r.Ok&&(t.Latest==null||t.Latest.Ok||t.Latest.Stage!=r.Stage))Point(t.U.Host,r.Stage,"Ошибка   "+(r.ErrorKind=="TimedOut"?"Тайм-аут":r.ErrorKind));
  else if(r.Ok&&t.Latest!=null&&!t.Latest.Ok&&!t.Detector.Down)Point(t.U.Host,r.Stage,"Успешный ответ   "+r.Code);
 }
 void ShowEvents(){
  var feed=Get<DataGrid>("Feed");int i=Choice("Stream");var t=Current();
  feed.Visibility=i==2?Visibility.Collapsed:Visibility.Visible;Box("Events").Visibility=i==2?Visibility.Visible:Visibility.Collapsed;
  if(i==2){Label("LiveHint","Все цели   •   последние сообщения");return;}
  if(i==0){feed.ItemsSource=timeline.AsEnumerable().Reverse().Where(x=>t==null||x.Ресурс==t.U.Host).ToList();Label("LiveHint",feed.Items.Count==0?"Изменений пока нет":"Изменения состояния и отметки");}
  else if(t!=null){feed.ItemsSource=t.Samples.AsEnumerable().Reverse().Select(r=>new {Время=r.Date,Статус=r.State,Этап=r.Stage,HTTP=r.Code,мс=r.Ms,IP=r.Ip,Событие=r.Event}).ToList();Label("LiveHint","Одна строка на замер");}
 }
 void Dashboard(MonitorItem t){
  var good=t.Samples.Where(r=>r.Ok&&r.Stage=="HTTP").ToList();
  var recent=cards.Values.Where(x=>x.Session==t.Session&&x.Site==t.Latest.Target).OrderByDescending(x=>x.Start).FirstOrDefault();
  var open=t.Detector.Down&&t.Pending!=null?t.Pending.Elapsed19():TimeSpan.Zero;
  Label("Stats",t.U.Host+"   •   "+t.Latest.State+"    |    Успех "+((double)t.Good/t.Total).ToString("P1")+"    |    Проверок "+t.Total+"    |    Ошибок "+(t.Total-t.Good)+"    |    Сбоев "+t.Incidents+(good.Count==0?"":"    |    HTTP в среднем "+good.Average(r=>r.Ms).ToString("F0")+" мс")+
  "\r\nНаблюдение "+Incident.Duration(t.LastMeasurement-t.FirstMeasurement)+"    •    Простой по замерам "+Incident.Duration(t.Downtime+open)+(recent==null?"":"    •    Последний сбой "+recent.Start.ToLocalTime().ToString("dd.MM HH:mm:ss")));
  ShowEvents();
 }
 void PaintChart(){
  var t=Current();var c=Get<Canvas>("Chart");c.Children.Clear();if(t==null||t.Samples.Count==0)return;
  int mins=new[]{0,15,30,60,360,1440}[Math.Max(0,Choice("TimeScale"))];
  var rows=t.Samples;if(mins>0){var since=Stamp(rows.Last()).AddMinutes(-mins);rows=rows.AsEnumerable().Reverse().TakeWhile(r=>Stamp(r)>=since).Reverse().ToList();}
  Label("PeriodLabel",rows.First().Date+"   →   "+rows.Last().Date);
  Draw19(c,rows,Choice("Metric"));
 }
 static void Axis20(Canvas canvas,DateTime first,DateTime last){
  if(canvas.ActualWidth<50||first==DateTime.MinValue||last<first)return;
  int n=last==first?1:Math.Max(2,Math.Min(7,(int)(canvas.ActualWidth/118)));
  for(int k=0;k<n;k++){
   double f=k/(double)Math.Max(1,n-1);
   var stamp=first.AddTicks((long)((last-first).Ticks*f)).ToLocalTime();
   var tick=new TextBlock{Text=stamp.ToString(first.ToLocalTime().Date==last.ToLocalTime().Date?"HH:mm:ss":"dd.MM HH:mm"),FontSize=11,ToolTip=stamp.ToString("G")};
   tick.SetResourceReference(TextBlock.ForegroundProperty,"Muted");tick.Measure(new Size(double.PositiveInfinity,18));
   Canvas.SetLeft(tick,Math.Max(0,(canvas.ActualWidth-tick.DesiredSize.Width)*f));Canvas.SetBottom(tick,0);canvas.Children.Add(tick);
  }
 }
 void Draw19(Canvas c,List<Result> rows,int metric){
  c.Children.Clear();if(rows.Count==0||c.ActualWidth<1)return;
  Func<Result,int> value=r=>metric==1?r.Avg:metric==2?r.TcpMs:metric==3?r.TlsMs:metric==4?(r.Stage=="HTTP"?r.Ms:-1):r.Ms;
  Func<Result,bool> failed=r=>metric==1?r.PingSent>0&&r.PingReceived<r.PingSent:!r.Ok&&(metric<=0||r.Stage==(metric==2?"TCP":metric==3?"TLS":"HTTP"));
  var starts=rows.Select(r=>Stamp(r)).ToList();var from=starts.Min();var to=starts.Max();
  int bins=Math.Max(1,Math.Min(480,(int)(c.ActualWidth/3)));double span=Math.Max(1,(to-from).TotalSeconds);
  double width=c.ActualWidth/bins,height=Math.Max(3,c.ActualHeight-21),max=Math.Max(1,rows.Max(value));
  foreach(var group in Enumerable.Range(0,rows.Count).GroupBy(i=>(int)((starts[i]-from).TotalSeconds/span*(bins-1)))){
   var batch=group.Select(i=>rows[i]).ToList();var first=batch[0];var lastRow=batch.Last();int ms=batch.Max(value),errors=batch.Count(failed);
   var bar=new System.Windows.Shapes.Rectangle{Width=Math.Max(1,width-0.5),Height=errors>0?height:Math.Max(3,height*ms/max),Fill=errors>0?(errors==batch.Count?Brushes.IndianRed:Brushes.DarkOrange):ms<0?Brushes.SlateGray:Brushes.Teal,ToolTip=first.Date+" → "+lastRow.Date+"\nОшибок "+errors+" из "+batch.Count+"   •   "+(ms<0?"нет измерения":"до "+ms+" мс")};
   if(errors>0){bar.Cursor=System.Windows.Input.Cursors.Hand;bar.MouseLeftButtonUp+=(s,e)=>{
    var bad=batch.First(failed);var at=Stamp(bad);var match=Cases19(saved).Concat(cards.Values).FirstOrDefault(x=>x.Session==bad.Session&&x.Site==bad.Target&&at>=x.Start.AddSeconds(-1)&&at<=x.Latest.AddSeconds(1));
    if(match!=null)GoCase(bad.Session,match.Key);else Label("Status","Отдельная ошибка без подтверждённого инцидента");};}
   Canvas.SetLeft(bar,group.Key*width);Canvas.SetBottom(bar,19);c.Children.Add(bar);
  }
  Axis20(c,from,to);
  if(c.Name=="Chart")Label("PeriodLabel","Пик "+(rows.Max(value)<0?"—":rows.Max(value)+" мс")+"   ·   "+rows.Count+" замеров");
 }
 void Split19(string name){
  var pane=Get<Pane>(name+"Pane");var grip=Get<GridSplitter>(name+"Split");var button=Get<Button>(name+"Expand");
  var a=pane.RowDefinitions[0];var b=pane.RowDefinitions[2];var initial=a.Height;var title=button.Content;
  Action<double> ratio=v=>{a.Height=new GridLength(v,GridUnitType.Star);b.Height=new GridLength(1-v,GridUnitType.Star);};
  double savedRatio;if(layout.Splits.TryGetValue(name,out savedRatio)&&savedRatio>0&&savedRatio<1)ratio(savedRatio);
  grip.DragCompleted+=(s,e)=>{var total=a.ActualHeight+b.ActualHeight;if(total>0)layout.Splits[name]=a.ActualHeight/total;};
  grip.MouseDoubleClick+=(s,e)=>{a.Height=initial;b.Height=new GridLength(1,GridUnitType.Star);layout.Splits.Remove(name);};
  bool big=false;var top=(UIElement)pane.Children[0];var old=a.Height;
  Action toggle=()=>{if(!big)old=a.Height;big=!big;a.MinHeight=big?0:46;a.Height=big?new GridLength(0):old;
   top.Visibility=grip.Visibility=big?Visibility.Collapsed:Visibility.Visible;button.Content=big?"Вернуть":title;
   if(name=="Dump")Get<Button>("DumpBack").Visibility=big?Visibility.Visible:Visibility.Collapsed;};
  Click(name+"Expand",toggle);if(name=="Dump")Click("DumpBack",toggle);
 }
 void Setup19(){
  foreach(var name in new[]{"Live","Route","Dump","Case","History"})Split19(name);
  foreach(var key in new[]{"Metric","TimeScale"})Get<ComboBox>(key).SelectionChanged+=(s,e)=>PaintChart();
  Get<ComboBox>("Stream").SelectionChanged+=(s,e)=>ShowEvents();
  foreach(var key in new[]{"HistPeriod","HistType"})Get<ComboBox>(key).SelectionChanged+=(s,e)=>FilterHistory();
  Box("Provider").TextChanged+=(s,e)=>FilterHistory();Get<CheckBox>("ErrorsOnly").Click+=(s,e)=>FilterHistory();
  Grid.SelectionChanged+=(s,e)=>Safe(Preview19);Get<ComboBox>("PreviewMode").SelectionChanged+=(s,e)=>Safe(Preview19);
  Get<Canvas>("ArchiveChart").SizeChanged+=(s,e)=>{if(Choice("PreviewMode")==2)Safe(Preview19);};
  Click("BackSessions",()=>Enter19(""));CaseHooks();PopulateCases();ShowEvents();
 }
}
