using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

static class Evidence {
 public static string Pairs(IEnumerable<WireFlow> one,IEnumerable<WireFlow> two){
  var a=one.Where(x=>x.HandshakeId!="").ToLookup(x=>x.HandshakeId);
  var b=two.Where(x=>x.HandshakeId!="").ToLookup(x=>x.HandshakeId);
  var sb=new StringBuilder("Сопоставление по ClientHello • A / B\r\n");
  int pairs=0,ambiguous=0;
  foreach(var group in a){
   var matches=b[group.Key];if(!matches.Any())continue;
   if(group.Count()!=1||matches.Count()!=1){ambiguous++;continue;}
   var x=group.First();var y=matches.First();pairs++;
   if(pairs>50)continue;
   sb.AppendLine("A "+x.Label+"   ↔   B "+y.Label);
   foreach(var key in new[]{"ClientHello","ServerHello","TLS Alert","RST","FIN"}){
    Func<WireFlow,string> value=f=>{
     var directions=f.Rows.Where(row=>row.Text.StartsWith(key)).Select(row=>row.Right?"→":"←").Distinct().ToArray();
     return directions.Length==0?"не виден":String.Join(" ",directions);
    };
    sb.AppendFormat("{0,-15} {1,-13} {2}\r\n",key,value(x),value(y));
   }
   if(x.Partial||y.Partial||x.Truncated||y.Truncated)sb.AppendLine("Данные неполные. Пропущенные сообщения могли не попасть в запись.");
   if(x.Server!=y.Server)sb.AppendLine("ServerHello виден только в "+(x.Server?"A":"B")+". Проверьте полноту обоих захватов.");
  }
  sb.AppendLine("Однозначных пар "+pairs+" • неоднозначных "+ambiguous+". Показано до 50 пар.");
  if(pairs==0)sb.AppendLine("Нужны записи одного TLS-сеанса с полным ClientHello. Прокси с завершением TLS создаёт новое соединение.");
  else sb.AppendLine("Отсутствие сообщения в одном файле не устанавливает причину или место потери.");
  return sb.ToString();
 }
}
public partial class App {
 readonly Dictionary<int,Button> sections=new Dictionary<int,Button>();
 MonitorItem graphTarget;
 void Navigation18(){
  var stack=Get<StackPanel>("Navigation");
  Action<string> group=title=>{
   var t=new TextBlock{Text=title,FontSize=11,FontWeight=FontWeights.SemiBold,Margin=new Thickness(10,9,0,3)};
   t.SetResourceReference(TextBlock.ForegroundProperty,"Muted");stack.Children.Add(t);
  };
  Action<int,string,string> add=(id,title,shape)=>{
   var row=new StackPanel{Orientation=Orientation.Horizontal};
   var icon=new System.Windows.Shapes.Path{Data=Geometry.Parse(shape),StrokeThickness=1.5,StrokeLineJoin=PenLineJoin.Round,Width=18,Height=18,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,9,0)};
   var btn=new Button{Content=row,HorizontalContentAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,1,6,1),Padding=new Thickness(10,7,5,7),ToolTip=title};
   icon.SetBinding(System.Windows.Shapes.Shape.StrokeProperty,new System.Windows.Data.Binding("Foreground"){Source=btn});
   row.Children.Add(icon);row.Children.Add(new TextBlock{Text=title,VerticalAlignment=VerticalAlignment.Center});
   btn.Click+=(s,e)=>Tab(id);stack.Children.Add(btn);sections.Add(id,btn);
  };
  group("ДИАГНОСТИКА");
  add(0,"Проверка сайта","M1,9 H5 L8,2 11,16 14,9 H17");
  add(10,"Анализ ТСПУ","M9,1 L16,4 V9 Q15,14 9,17 Q3,14 2,9 V4 Z M9,5 V10 M9,12 V14");
  add(3,"Инструменты","M1,3 H17 V15 H1 Z M4,6 L7,9 4,12 M9,12 H14");
  group("МОНИТОРИНГ");
  add(1,"Наблюдение","M1,2 H17 V13 H1 Z M9,13 V16 M5,16 H13 M4,9 L7,6 10,9 14,5");
  add(2,"Маршрут","M3,3 H13 Q17,3 17,6 Q17,9 13,9 H5 Q1,9 1,12 Q1,15 5,15 H14 M12,12 L16,15 12,18");
  add(8,"Инциденты","M9,1 L17,16 H1 Z M9,6 V10 M9,12 V14");
  group("АНАЛИТИКА");
  add(4,"Дампы","M2,4 L9,1 16,4 9,7 Z M2,8 L9,11 16,8 M2,12 L9,15 16,12");
  add(5,"История","M2,8 A7,7 0 1 1 3,13 M1,4 L2,9 6,7 M9,4 V9 L12,11");
  add(11,"Сравнение сетей","M1,15 H17 M3,13 V9 H5 V13 M8,13 V6 H10 V13 M13,13 V2 H15 V13");
  add(9,"Состояние сети","M6,1 H12 V6 H6 Z M9,6 V9 M4,12 V9 H14 V12 M1,12 H7 V17 H1 Z M11,12 H17 V17 H11 Z");
  group("ПРОГРАММА");
  add(6,"Компоненты","M2,2 H7 V7 H2 Z M11,2 H16 V7 H11 Z M2,11 H7 V16 H2 Z M11,11 H16 V16 H11 Z");
  add(7,"Настройки","M1,4 H5 M9,4 H17 M5,2 H9 V6 H5 Z M1,13 H10 M14,13 H17 M10,11 H14 V15 H10 Z");
  Action active=()=>{foreach(var pair in sections){
   pair.Value.SetResourceReference(System.Windows.Controls.Control.BackgroundProperty,pair.Key==Page?"Selected":"Canvas");
   pair.Value.SetResourceReference(System.Windows.Controls.Control.ForegroundProperty,pair.Key==Page?"Strong":"Ink");
  }};
  Get<TabControl>("Tabs").SelectionChanged+=(s,e)=>{if(s==e.OriginalSource)active();};active();
 }
 async Task<List<Result>> ReadPrior(Options o,string url){
  if(!o.ReviewOn||!(o.ReviewPast||o.ReviewNetworks))return new List<Result>();
  try{var file=Data.Full(o.Database);if(!File.Exists(file))return new List<Result>();return await Task.Run(()=>{
   using(var db=new Store(file)){
    var key=("\"Target\":"+Data.Json(url)).Replace("'","''");
    return db.Run("SELECT id,body FROM netreview WHERE instr(body,'"+key+"')>0 ORDER BY id DESC LIMIT 250")
     .Where(x=>x.Target==url).Select(x=>new Result{Date=x.Date,Target=x.Target,Ok=x.Ok,Known=x.Known,Ip=x.Ip,External=x.External,
      WebRequested=x.WebRequested,TlsRequested=x.TlsRequested,HasQuery=x.HasQuery,RedirectHost=x.RedirectHost,CertHash=x.CertHash,BodyBytes=x.BodyBytes,BodyMs=x.BodyMs,Session=x.Session}).ToList();
   }
  });}catch(Exception e){Log("История для анализа недоступна • "+e.Message);return new List<Result>();}
 }
 static void SaveMeasurement(Store store,Result r,bool keep){
  var review=r.Analysis;
  try{if(!keep)r.Analysis=null;store.Save(r);}finally{r.Analysis=review;}
 }
 void TrackReview(MonitorItem t,Result r,Options o,bool live,bool wasDown){

  if(live&&!wasDown&&t.Detector.Down)t.Incidents++;
  if(live&&wasDown&&!t.Detector.Down&&r.Card!=null){
   var span=r.Card.End-r.Card.Start;t.Downtime+=span;if(t.Longest<span)t.Longest=span;
  }
  if(r.Analysis==null)return;
  if(r.Analysis.Level>=2)t.Alerts++;
  if(o.ReviewNotify&&r.Analysis.Level>=3&&t.PreviousLevel<3)Notify(t.U.Host+" • сетевые аномалии",Review.Levels[r.Analysis.Level]);
  t.PreviousLevel=r.Analysis.Level;
  if(o.ReviewSave&&!o.Auto&&(live?!wasDown&&t.Detector.Down:!r.Ok&&r.Known)){
   try{WriteReport(r,o);}catch(Exception e){Log("Не удалось сохранить отчёт сбоя • "+e.Message);}
  }
 }
 Brush LevelInk(int n){
  int theme=Get<ComboBox>("Theme").SelectedIndex;
  bool dark=theme!=0&&theme!=2;
  if(n<=0)return PaintKey("Muted");
  if(dark)return n==1?Brushes.Turquoise:n==2?Brushes.Gold:n==3?Brushes.Orange:Brushes.LightSalmon;
  return n==1?Brushes.DarkGreen:n==2?Brushes.DarkGoldenrod:n==3?Brushes.Chocolate:Brushes.Firebrick;
 }
 static Brush Grade(int n){
  return n<1?Brushes.SlateGray:n==1?Brushes.Teal:n==2?Brushes.Goldenrod:n==3?Brushes.DarkOrange:Brushes.IndianRed;
 }
 void PaintReviewGraph(){
  var c=Get<Canvas>("ReviewGraph");c.Children.Clear();if(graphTarget==null)return;
  var bins=graphTarget.Series.Bins;
  double width=c.ActualWidth/Math.Max(1,bins.Count);int i=0;
  DateTimeOffset a,b;if(bins.Count>0&&DateTimeOffset.TryParse(bins.First().First,out a)&&DateTimeOffset.TryParse(bins.Last().Last,out b))Axis20(c,a.UtcDateTime,b.UtcDateTime);
  foreach(var bin in bins){
   var mark=new System.Windows.Shapes.Rectangle{Height=8+6*Math.Max(0,bin.Highest),Width=Math.Max(1,width-1),Fill=Grade(bin.Highest),
    ToolTip=bin.First+" — "+bin.Last+"\nАномалий "+bin.Anomalies+" из "+bin.Count};
   Canvas.SetLeft(mark,width*i++);Canvas.SetBottom(mark,18);c.Children.Add(mark);
  }
 }
 void ShowReview(Result r,MonitorItem t){
  graphTarget=t;PaintReviewGraph();var a=r.Analysis;
  Label("ReviewTarget",r.Target+"    •    "+r.Date);
  Label("ReviewLevel",a==null?"Нет сохранённой оценки":Review.Levels[Math.Max(0,Math.Min(4,a.Level))]);
  Get<TextBlock>("ReviewLevel").Foreground=LevelInk(a==null?0:a.Level);
  string stats="";
  if(t!=null&&a!=null){
   var open=t.Detector.Down&&t.Pending!=null?t.Pending.Latest-t.Pending.Start:TimeSpan.Zero;
   stats="Период "+Incident.Duration(t.LastMeasurement-t.FirstMeasurement)+"    •    замеров "+t.Total+"    •    с аномалиями "+t.Alerts+"    •    сбоев "+t.Incidents+"    •    суммарно "+Incident.Duration(t.Downtime+open)+"    •    самый долгий "+Incident.Duration(open>t.Longest?open:t.Longest);
  }
  Label("ReviewCounts",stats);
  RefreshLog(Box("ReviewText"),a==null?"Оценка отключена или отсутствует в этой записи. Для нового анализа нажмите «Проверить сайт».":a.Reason+"\r\n\r\n"+a.Evidence);
 }
 void ShowCaptureReview(){
  if(Page!=10)return;
  var files=shown.Where(x=>x.Source=="A"||x.Source=="B").ToList();
  if(!files.Any()){Label("Status","Сначала разберите файл в разделе «Дампы».");return;}
  graphTarget=null;PaintReviewGraph();Label("ReviewTarget","Локальные файлы A / B • отдельно от проверки сайта");
  var b=new StringBuilder();
  if(On("ReviewPackets"))foreach(var f in files.Take(100))b.AppendLine(f.ToString()+"\r\n"+f.Summary()+"\r\n");
  if(On("ReviewPairs")&&files.Any(f=>f.Source=="B"))b.AppendLine(Evidence.Pairs(files.Where(x=>x.Source=="A"),files.Where(x=>x.Source=="B")));
  bool anomaly=On("ReviewPackets")&&files.Any(f=>f.Conflict||f.ResetAfter||f.OddFrame>0||f.AlertSeen);
  Label("ReviewLevel",anomaly?"Обнаружены аномалии":"Анализ сохранённых соединений");
  Get<TextBlock>("ReviewLevel").Foreground=LevelInk(anomaly?2:0);
  Label("ReviewCounts","Соединений "+files.Count+" • показано до 100. По дампу нельзя установить участие ТСПУ.");
  Box("ReviewText").Text=b.Length>0?b.ToString():"Включите «Данные дампов» или разберите два файла для сопоставления.";
 }
 void Setup18(){
  Navigation18();
  Get<ComboBox>("Mode").SelectionChanged+=(s,e)=>{
   int mode=Get<ComboBox>("Mode").SelectedIndex;
   if(loading||mode==2)return;
   foreach(var key in new[]{"ReviewBody","ReviewSpeed","ReviewNetworks","ReviewPackets","ReviewPairs"})Get<CheckBox>(key).IsChecked=mode==1;
  };
  Click("SelectReview",()=>{var list=Get<ComboBox>("Select");if(list.Items.Count>0)list.SelectedIndex=(list.SelectedIndex+1)%list.Items.Count;});
  Click("ChecksReview",()=>Tab(0));Click("ReadWire",()=>Tab(4));Click("ViewWire",ShowCaptureReview);
  Click("PriorReview",()=>Tab(5));Click("CopyReview",()=>Clipboard.SetText(Box("ReviewText").Text));
  Get<Canvas>("ReviewGraph").SizeChanged+=(s,e)=>PaintReviewGraph();
  foreach(var full in new[]{false,true})Click(full?"FullReview":"QuickReview",()=>{
   foreach(var key in new[]{"ReviewDns","ReviewTcp","ReviewTls","ReviewHttp","ReviewCert","ReviewRepeat","ReviewPast","ReviewControl"})Get<CheckBox>(key).IsChecked=true;
   foreach(var key in new[]{"ReviewBody","ReviewSpeed","ReviewNetworks","ReviewPackets","ReviewPairs"})Get<CheckBox>(key).IsChecked=full;
   Get<ComboBox>("Mode").SelectedIndex=full?1:0;
   Get<CheckBox>("ReviewOn").IsChecked=true;
   Label("Status",(full?"Полная":"Быстрая")+" оценка выбрана. Нажмите «Проверить сайт».");
  });
 }
}
