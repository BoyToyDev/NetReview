using System;
using System.Linq;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

public partial class App {
 CancellationTokenSource inspect;
 WireViewer inspectViewer;
 Inspection inspection;
 sealed class Inspection {
  public string Source,Heading,Body;
  public List<WireFlow> Flows=new List<WireFlow>();
  public int Level;
  public Result Measured;
  public bool CanSave;
  public string Text(){return Source+"\r\n"+Heading+"\r\n\r\n"+Body;}
  public static Inspection From(Result r,string source,bool canSave){
   var a=r.Analysis;
   var item=new Inspection{Measured=r,CanSave=canSave,Source=source+"   •   "+r.Target+"   •   "+r.Date,Level=a.Level,Heading=Review.Levels[a.Level]};
   string evidence=a.Evidence.TrimEnd();
   var b=new StringBuilder(a.Reason+"\r\n\r\n"+evidence);
   if(!String.IsNullOrWhiteSpace(r.TlsEvents)){
    var flow=new WireFlow{Source="Журнал TLS",Label=r.Target+"   "+r.Ip};
    foreach(var line in r.TlsEvents.Split('\n')){
     var match=Regex.Match(line,@"^\s*(?:TLS\s+)?(?:(\d{1,9})\s*мс\s*)?([→←])\s*(.+?)\s*$");
     if(!match.Success)continue;int ms;
     if(!Int32.TryParse(match.Groups[1].Value,out ms))continue;
     flow.Add(ms,match.Groups[2].Value=="→",match.Groups[3].Value);
    }
    if(flow.Rows.Count>0)item.Flows.Add(flow);
    b.AppendLine().AppendLine().AppendLine("Журнал согласования TLS").AppendLine(r.TlsEvents.TrimEnd());
   }
   if(!String.IsNullOrWhiteSpace(r.ControlSummary))b.AppendLine().AppendLine().AppendLine("Контрольные ответы").AppendLine(r.ControlSummary.TrimEnd());
   if(!String.IsNullOrWhiteSpace(r.Redirects))b.AppendLine().AppendLine().AppendLine("Переходы HTTP").AppendLine(r.Redirects.TrimEnd());
   if(!String.IsNullOrWhiteSpace(r.External))b.AppendLine().AppendLine("Внешняя сеть   "+r.External);
   if(!r.Ok&&!String.IsNullOrWhiteSpace(r.Conclusion))b.AppendLine().AppendLine().AppendLine("Результат проверки").AppendLine(r.Conclusion);
   item.Body=b.ToString().TrimEnd();return item;
  }
 }
 void ShowInspection(Inspection item){
  inspection=item;
  Label("ReviewTarget",item.Source);Label("ReviewLevel",item.Heading);
  Get<TextBlock>("ReviewLevel").Foreground=LevelInk(item.Level);
  Box("ReviewText").Text=item.Body;Box("ReviewText").ScrollToHome();
  if(inspectViewer!=null)inspectViewer.WireRefresh(item.Flows,item.Source);
  InspectionButtons();
 }
 void InspectionButtons(){
  bool free=inspect==null;
  foreach(string name in new[]{"InspectJson","PriorReview","ViewWire","ReadWire","ReviewMode","InspectTimeout","InspectIp","InspectControls","InspectOptions"})
   Get<UIElement>(name).IsEnabled=free;
  foreach(string name in new[]{"CopyReview","ExportReview"})Get<Button>(name).IsEnabled=free&&inspection!=null;
  Get<Button>("StoreReview").IsEnabled=free&&inspection!=null&&inspection.CanSave;
  Get<Button>("InspectWire").IsEnabled=free&&inspection!=null&&inspection.Flows.Count>0;
 }
 async void InspectRun(string title,Func<CancellationToken,Task<Inspection>> execute){
  if(inspect!=null)return;
  var source=new CancellationTokenSource();inspect=source;var ct=source.Token;
  Busy();InspectionButtons();Label("Status","Идёт анализ ТСПУ");Label("ReviewTarget",title);Label("ReviewLevel","Идёт анализ…");Box("ReviewText").Clear();
  Get<TextBlock>("ReviewLevel").SetResourceReference(TextBlock.ForegroundProperty,"Strong");
  string problem=null;
  try{
   var item=await execute(ct);ct.ThrowIfCancellationRequested();if(exit)return;
   if(item!=null)ShowInspection(item);else problem="Выбор отменён";
  }catch(OperationCanceledException){problem="Анализ отменён";}
   catch(Exception e){problem=e.GetBaseException().Message;}
  finally{
   source.Dispose();inspect=null;
   if(!exit){
    if(problem!=null){
     if(inspection!=null){ShowInspection(inspection);Label("ReviewTarget",problem+"   •   Предыдущий результат   •   "+inspection.Source);}
     else{Label("ReviewTarget","Анализ ТСПУ");Label("ReviewLevel",problem);Box("ReviewText").Clear();}
    }
    Busy();InspectionButtons();if(Page==10)Label("Status",problem??"Анализ завершён");
   }
  }
 }
 void InspectSite(){
  if(inspect!=null)return;
  var uri=OneTarget();var o=Read(10);
  if(!o.Dns&&!o.Tcp&&!o.Web&&!o.Tls)throw new Exception("Выберите DNS, TCP, TLS или HTTP в параметрах анализа.");
  var refs=ParseGroup(o,new List<Uri>{uri});
  o.Target=uri.GetLeftPart(UriPartial.Path);Remember(new List<Uri>{uri});
  InspectRun(o.Target,async ct=>{
   var prior=ReadPrior(o,o.Target);var mark=DateTime.Now.ToString("HH:mm:ss");
   var control=Task.WhenAll(refs.Select(u=>Control(u,o.Timeout,ct)));
   var ip=o.Ip?Probe.External(ct):Task.FromResult("");
   var job=Task.Run(()=>Probe.Test(uri,o,1,ct,msg=>UI(()=>{
    if(inspect==null||inspect.Token!=ct||ct.IsCancellationRequested)return;
    Box("ReviewText").AppendText(msg+"\r\n");
   })),ct);
   await Task.WhenAll(job,control,ip,prior);ct.ThrowIfCancellationRequested();
   var r=await job;r.Session=Guid.NewGuid().ToString("N");r.RunMode=2;r.StandaloneAnalysis=true;r.Profile=Data.Json(o);r.External=await ip;
   if(refs.Count!=0){r.ControlSummary=mark+"\r\n"+String.Join("\r\n",await control);IncludeControls(r);}
   r.Analysis=Review.Evaluate(r,o,await prior);
   return Inspection.From(r,"Разовый анализ",true);
  });
 }
 async Task<Inspection> InspectRecord(Result r,string source,Options o,CancellationToken ct,bool fromHistory){
  if(r==null||String.IsNullOrWhiteSpace(r.Target)||String.IsNullOrWhiteSpace(r.Date)||String.IsNullOrWhiteSpace(r.Stage))
   throw new InvalidDataException("Выберите JSON отдельной проверки. Для сеансов есть раздел «Сравнение сетей».");
  // Re-evaluate a detached record. Never repeat requests or apply settings from a report.
  var prior=fromHistory?await ReadPrior(o,r.Target,r.Id):new List<Result>();
  ct.ThrowIfCancellationRequested();r.Analysis=Review.Evaluate(r,o,prior);
  return Inspection.From(r,source,false);
 }
 Result PickMeasurement(List<Result> rows){
  if(rows.Count==0)throw new Exception("В истории пока нет сохранённых измерений.");
  var dialog=new Window{Owner=w,Title="Анализ сохранённого замера",Width=Math.Min(920,w.ActualWidth),Height=510,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=PaintKey("Panel"),Foreground=PaintKey("Ink")};
  var root=new DockPanel{Margin=new Thickness(14)};var q=new TextBox{Padding=new Thickness(7),Margin=new Thickness(0,0,0,10),FontSize=14};
  var label=new TextBlock{Text="Поиск по адресу, дате, этапу или IP   •   повторного запроса к сайту не будет",Margin=new Thickness(0,0,0,6)};
  var button=new Button{Content="Разобрать замер",HorizontalAlignment=HorizontalAlignment.Right,IsDefault=true,Padding=new Thickness(15,6,15,6),Margin=new Thickness(0,8,0,0)};
  DockPanel.SetDock(label,Dock.Top);DockPanel.SetDock(q,Dock.Top);DockPanel.SetDock(button,Dock.Bottom);
  root.Children.Add(label);root.Children.Add(q);root.Children.Add(button);
  var list=new ListBox{FontSize=14};root.Children.Add(list);dialog.Content=root;
  var shownRows=new List<Result>();
  Action filter=()=>{
   shownRows=rows.Where(r=>Match(r.Date+" "+r.Target+" "+r.Stage+" "+r.Ip+" "+r.State,q.Text.Trim())).ToList();
   list.ItemsSource=shownRows.Select(r=>r.Date+"    "+r.Target+"    "+r.State+"   "+r.Stage+" "+r.Code+"    "+r.Ip).ToList();
   button.IsEnabled=shownRows.Count>0;if(button.IsEnabled)list.SelectedIndex=0;
  };
  q.TextChanged+=(s,e)=>filter();filter();
  button.Click+=(s,e)=>{if(list.SelectedIndex>=0)dialog.DialogResult=true;};
  list.MouseDoubleClick+=(s,e)=>{if(list.SelectedIndex>=0)dialog.DialogResult=true;};
  return dialog.ShowDialog()==true?shownRows[list.SelectedIndex]:null;
 }
 void InspectHistory(){
  var o=Read(10);var file=dbpath;
  InspectRun("Локальная история",async ct=>{
   var rows=await Task.Run(()=>Load19(file),ct);ct.ThrowIfCancellationRequested();
   var picked=PickMeasurement(rows);if(picked==null)return null;
   var r=await Task.Run(()=>{using(var db=new Store(file))return db.Run("SELECT id,body FROM netreview WHERE id="+picked.Id).Single();},ct);
   return await InspectRecord(r,"История",o,ct,true);
  });
 }
 static Inspection InspectPackets(List<WireFlow> flows,Options o,string source){
  if(!o.ReviewPackets&&!o.ReviewPairs)throw new Exception("Включите события в дампе или сопоставление A / B.");
  if(flows.Count==0)throw new Exception("Нет подходящих соединений. Проверьте фильтр PCAP и содержимое дампа.");
  var b=new StringBuilder();
  bool pair=flows.Any(f=>f.Source=="B");if(!o.ReviewPackets&&!pair)throw new Exception("Для сопоставления нужны два дампа.");
  if(o.ReviewPairs&&pair)b.AppendLine(Evidence.Pairs(flows.Where(x=>x.Source=="A"),flows.Where(x=>x.Source=="B")));
  if(o.ReviewPackets)foreach(var f in flows.Take(100))b.AppendLine(f.ToString()).AppendLine(f.Summary()).AppendLine();
  bool anomaly=o.ReviewPackets&&flows.Any(f=>f.Conflict||f.ResetAfter||f.OddFrame>0||f.AlertSeen);
  b.AppendLine("По записи нельзя достоверно установить участие ТСПУ или место вмешательства.");
  return new Inspection{Flows=flows,Source=source+"   •   соединений "+flows.Count+(flows.Count>100?"   •   в тексте первые 100":""),
   Body=b.ToString(),Level=anomaly?2:0,Heading=anomaly?"Обнаружены аномалии":"Анализ записанных соединений"};
 }
 void InspectFiles(){
  var dialog=new OpenFileDialog{Multiselect=true,Filter="PCAP и PCAPNG|*.pcap;*.pcapng;*.cap"};
  if(dialog.ShowDialog(w)!=true)return;
  var files=dialog.FileNames;if(files.Length>2)throw new Exception("Выберите один или два дампа.");
  var o=Read(10);var filter=Box("InspectFilter").Text.Trim();
  InspectRun("Чтение дампов",ct=>Task.Run(()=>{
   var flows=new List<WireFlow>();var names=new List<string>();
   for(int i=0;i<files.Length;i++){
    ct.ThrowIfCancellationRequested();var dump=new Dump{Cancellation=ct};dump.Read(files[i],filter,false);
    string name=i==0?"A":"B";names.Add(name+" • "+Path.GetFileName(files[i]));
    foreach(var f in dump.Flows){f.Source=name;flows.Add(f);}
   }
   return InspectPackets(flows,o,String.Join("   ",names));
  },ct));
 }
 void Setup18(){
  Navigation18();Get<ComboBox>("SiteSelect").SelectionChanged+=(s,e)=>ShowSite();
  var mode=Get<ComboBox>("ReviewMode");
  var basic=new[]{"ReviewDns","ReviewTcp","ReviewTls","ReviewHttp","ReviewCert","ReviewRepeat","ReviewPast"};
  var extra=new[]{"ReviewBody","ReviewSpeed","ReviewNetworks","ReviewPairs"};
  mode.SelectionChanged+=(s,e)=>{
   if(loading||mode.SelectedIndex==2)return;
   foreach(var key in basic)Get<CheckBox>(key).IsChecked=true;
   foreach(var key in extra)Get<CheckBox>(key).IsChecked=mode.SelectedIndex==1;
   Get<CheckBox>("ReviewPackets").IsChecked=true;
  };
  foreach(string key in basic.Concat(extra).Concat(new[]{"ReviewPackets"}))Get<CheckBox>(key).Click+=(s,e)=>mode.SelectedIndex=2;
  Click("PriorReview",InspectHistory);
  Click("InspectJson",()=>{
   string path=Open("Отчёт отдельной проверки|*.json");if(path==null)return;
   var o=Read(10);InspectRun("Отчёт JSON",async ct=>{
    if(new FileInfo(path).Length>16000000)throw new InvalidDataException("Файл превышает 16 МБ.");
    var r=await Task.Run(()=>Data.Read<Result>(File.ReadAllText(path)),ct);
    o.ReviewPast=o.ReviewNetworks=o.ReviewRepeat=false;
    return await InspectRecord(r,"Отчёт из файла",o,ct,false);
   });
  });
  Click("ViewWire",InspectFiles);
  Click("ReadWire",()=>{
   var files=shown.Where(x=>x.Source=="A"||x.Source=="B").Select(f=>f.Copy()).ToList();
   ShowInspection(InspectPackets(files,Read(10),"Из раздела «Дампы»"));
  });
  Click("InspectWire",()=>{
   if(inspection==null||inspection.Flows.Count==0)return;
   if(inspectViewer==null)inspectViewer=new WireViewer(this);
   inspectViewer.WireRefresh(inspection.Flows,inspection.Source);inspectViewer.WireOpen();
  });
  Click("CopyReview",()=>Clipboard.SetText(inspection.Text()));
  Click("ExportReview",()=>{
   var file=SaveAs("NetReview-analysis.txt","Текст|*.txt|HTML|*.html");
   if(file!=null)Data.Write(file,file.EndsWith(".html",StringComparison.OrdinalIgnoreCase)?Html20("Анализ ТСПУ",inspection.Text(),null):inspection.Text());
  });
  Click("StoreReview",()=>{
   if(inspection==null||!inspection.CanSave)return;
   using(var db=new Store(dbpath))SaveMeasurement(db,inspection.Measured,On("ReviewKeep"));
   inspection.CanSave=false;InspectionButtons();Label("Status","Разовый анализ сохранён в истории");
  });
  InspectionButtons();
 }
}
