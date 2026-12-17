using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
public partial class App {
 static DateTime Stamp(Result r){DateTimeOffset d;return DateTimeOffset.TryParse(r.Date,out d)?d.UtcDateTime:DateTime.MinValue;}
 static string Key19(Result r){return String.IsNullOrEmpty(r.Session)?"row-"+r.Id:r.Session;}
 static bool Match(string s,string q){return (s??"").IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0;}
 static bool Period19(DateTime at,int i){return i<=0||at.ToLocalTime().Date>=DateTime.Today.AddDays(i==1?0:i==2?-6:-29);}
 int Choice(string k){return Get<ComboBox>(k).SelectedIndex;}
 public class SessionRow {
  public List<Result> Rows;public string Key; public bool Live;
  public string Начало{get;set;}public string Ресурс{get;set;}public string Режим{get;set;}
  public string Длительность{get;set;}public int Замеров{get;set;}public int Ошибок{get;set;}public int Сбоев{get;set;}
  public string Успех{get;set;}public string Сеть{get;set;}public string Событие{get;set;}public string IP{get;set;}public string Заметка{get;set;}
  public SessionRow(IEnumerable<Result> source,bool detail=false){
   Rows=source.ToList();var a=Rows.Last();var b=Rows.First();Key=Key19(b);
   Событие=a.Event;IP=a.Ip;Начало=a.Date;Ресурс=String.Join(", ",Rows.Select(r=>r.Target).Distinct());
   Live=Rows.Count>1||a.Monitoring||Rows.Any(x=>x.Card!=null);
   Режим=detail?a.State+" • "+a.Stage+" "+a.Code:Live?"Наблюдение":a.StandaloneAnalysis?"Анализ ТСПУ":a.RunMode==1?"Полная":a.RunMode==2?"Выборочная":a.RunMode<0?"Разовая":"Быстрая";
   Длительность=Live&&!detail?Incident.Duration(Stamp(b)-Stamp(a)):a.Ms+" мс";
   Замеров=Rows.Count;Ошибок=Rows.Count(x=>x.Known&&!x.Ok);Сбоев=Cases19(Rows).Count;
   int known=Rows.Count(x=>x.Known);Успех=known==0?"—":((double)(known-Ошибок)/known).ToString("P1");
   Сеть=String.Join(", ",Rows.Select(x=>x.External).Where(x=>!String.IsNullOrEmpty(x)).Distinct().Take(3));Заметка=Rows.Select(r=>r.Comment).FirstOrDefault(s=>!String.IsNullOrEmpty(s));
  }
 }
 static List<IncidentCard> Cases19(IEnumerable<Result> rs){return rs.Where(x=>x.Card!=null).GroupBy(x=>x.Card.Key).Select(g=>g.OrderByDescending(x=>x.Card.Latest).First().Card).ToList();}
 static Result Light(Result r){
  return new Result{Id=r.Id,Date=r.Date,Target=r.Target,State=r.State,Stage=r.Stage,External=r.External,Ip=r.Ip,Session=r.Session,Comment=r.Comment,Event=r.Event,Code=r.Code,Ms=r.Ms,Ok=r.Ok,Known=r.Known,StandaloneAnalysis=r.StandaloneAnalysis,WebRequested=r.WebRequested,Monitoring=r.Monitoring,RunMode=r.RunMode,TcpMs=r.TcpMs,TlsMs=r.TlsMs,Avg=r.Avg,PingSent=r.PingSent,PingReceived=r.PingReceived,Card=r.Card};
 }
 static List<Result> Load19(string file,long after=0){
  var list=new List<Result>();if(!File.Exists(file))return list;
  using(var db=new Store(file)){
   long top=long.MaxValue;var seen=new HashSet<string>();var legacy=new Dictionary<string,IncidentCard>();
   while(true){
    var page=db.Run("SELECT id,body FROM netreview WHERE id>"+after+" AND id<"+top+" ORDER BY id DESC LIMIT 128");
    foreach(var r in page){
     if(r.Card!=null){r.Card.Session=Key19(r);var c=r.Card;
      if(!seen.Add(c.Key)){
       IncidentCard end;
       if(legacy.TryGetValue(c.Key,out end)){
        if(!r.Ok||Key19(r)!=end.Session||r.Target!=end.Site)legacy.Remove(c.Key);
        else {end.Attempt=c.Latest;end.Candidate=Snapshot.Take(r);}
       }
       r.Card=null;
      }else if(c.End!=default(DateTime)&&c.Confirmed==default(DateTime)&&r.Ok)legacy[c.Key]=c;}
     if(!r.Monitoring&&String.IsNullOrEmpty(r.Profile))r.RunMode=-1;
     if(!r.Monitoring&&!String.IsNullOrEmpty(r.Profile)){
      var m=System.Text.RegularExpressions.Regex.Match(r.Profile,"\"Mode\":([012])");if(m.Success)r.RunMode=int.Parse(m.Groups[1].Value);
     }
     list.Add(Light(r));
    }
    if(page.Count<128)break;top=page.Last().Id;
   }
  }return list;
 }
 string opened="",inside="";int generation;bool rebuilding;
 void Refresh(){generation++;opened=dbpath;saved=Load19(opened);Bind19();}
 async void Reload(bool all){
  int id=++generation;var file=dbpath;
  try{
   Label("Size","Чтение истории…");Label("EventMode","Чтение истории…");
   long after=all||!File.Exists(file)||opened!=file||saved.Count==0?0:saved[0].Id;
   var rows=await Task.Run(()=>Load19(file,after));
   if(exit||generation!=id||file!=dbpath)return;
   if(after!=0){if(rows.Count==0){if(Page==8)PopulateCases();Label("Size",(inside==""?"Сеансов ":"Замеров сеанса ")+Grid.Items.Count+"    •    всего замеров в базе "+saved.Count);return;}var updated=new HashSet<string>(rows.Where(r=>r.Card!=null).Select(r=>r.Card.Key));
    if(updated.Count!=0)foreach(var old in saved)if(old.Card!=null&&updated.Contains(old.Card.Key))old.Card=null;
    rows.AddRange(saved);}else if(file!=opened)inside="";
   opened=file;saved=rows;Bind19();
  }catch(Exception ex){if(id==generation&&!exit)Error(ex);}
 }
 List<SessionRow> sessions=new List<SessionRow>();
 void Bind19(){
  sessions=saved.GroupBy(Key19).Select(g=>new SessionRow(g)).ToList();
  if(!sessions.Any(x=>x.Key==inside))inside="";
  FilterHistory();PopulateCases();
 }
 void FilterHistory(){
  if(rebuilding)return;
  string q=Box("Search").Text.Trim(),network=Box("Provider").Text.Trim();int mode=Choice("HistType");
  bool detail=inside!="";
  var all=detail?saved.Where(x=>Key19(x)==inside).Select(x=>new SessionRow(new[]{x},true)):sessions.AsEnumerable();
  var period=Choice("HistPeriod");var errors=On("ErrorsOnly");var rows=all.Where(x=>(detail||mode<=0||(mode==1?x.Live:!x.Live&&(mode==2||x.Rows[0].RunMode==mode-3)))&&(!errors||x.Ошибок>0)&&x.Rows.Any(r=>(period==0||Period19(Stamp(r),period))&&Match(r.External,network)&&Match(r.Date+" "+r.Target+" "+r.State+" "+r.External+" "+r.Ip+" "+r.Stage+" "+r.Event+" "+r.Comment,q))).ToList();
  var previous=Grid.SelectedItem as SessionRow;
  Grid.AutoGenerateColumns=false;Grid.ItemsSource=rows;Grid.Columns.Clear();
  foreach(var name in (detail?"Начало Ресурс Режим Длительность IP Событие Сеть Заметка":"Начало Ресурс Режим Длительность Замеров Ошибок Сбоев Успех Сеть Заметка").Split(' ')){
   var header=detail&&name=="Режим"?"Результат":detail&&name=="Длительность"?"Отклик":name;
   double width;var col=new DataGridTextColumn{Header=header,Binding=new System.Windows.Data.Binding(name),MaxWidth=name=="Сеть"?265:420};
   if(layout.Widths.TryGetValue("Grid"+header,out width)&&width>=24)col.Width=new DataGridLength(width);
   Grid.Columns.Add(col);
  }Get<Button>("BackSessions").IsEnabled=detail;Get<ComboBox>("HistType").IsEnabled=!detail;
  Label("Size",(detail?"Замеры сеанса":"Сеансы")+"   "+rows.Count+"    •    измерений "+rows.Sum(x=>x.Замеров)+(File.Exists(opened)?"    •    "+(new FileInfo(opened).Length/1048576.0).ToString("F2")+" МБ":"")+"    •    Двойной щелчок для просмотра");
  if(rows.Count>0)Grid.SelectedItem=(previous==null?null:rows.FirstOrDefault(x=>detail?x.Rows[0].Id==previous.Rows[0].Id:x.Key==previous.Key))??rows[0];else Box("Preview").Text="Нет записей по выбранным условиям.";
 }
 List<SessionRow> SelectedRows(){
  if(opened!=dbpath)throw new Exception("Путь изменён. Обновите историю.");
  var rows=Grid.SelectedItems.Cast<SessionRow>().ToList();if(rows.Count==0)throw new Exception("Выберите строку.");return rows;
 }
 Result Full19(Result r){if(opened!=dbpath||!File.Exists(opened))throw new Exception("Обновите историю.");using(var db=new Store(opened))return db.Run("SELECT id,body FROM netreview WHERE id="+r.Id).Single();}
 List<Result> Selected(){return SelectedRows().Select(x=>Full19(x.Rows.First())).ToList();}
 void Enter19(string key){
  rebuilding=true;inside=key;Box("Search").Clear();Box("Provider").Clear();Get<CheckBox>("ErrorsOnly").IsChecked=false;
  foreach(var k in new[]{"HistPeriod","HistType","PreviewMode"})Get<ComboBox>(k).SelectedIndex=0;
  rebuilding=false;FilterHistory();
 }
 void View19(){var row=SelectedRows()[0];if(inside==""&&row.Live)Enter19(row.Key);else{Get<ComboBox>("PreviewMode").SelectedIndex=0;OpenRecord(Full19(row.Rows[0]));}}
 void Export19(){
  var row=SelectedRows()[0];if(row.Rows.Count==1){Export(Full19(row.Rows[0]));return;}
  var f=SaveAs("NetReview-session.txt","Сводка и замеры|*.txt");if(f!=null)Data.Write(f,HistoryStats(row.Rows)+"\r\n"+String.Join("\r\n",row.Rows.AsEnumerable().Reverse().Select(Line19)));
 }
 static string Line19(Result r){return r.Date+"  "+r.Target+"  "+r.Stage+"  "+r.State+" "+r.Code+"  "+r.Ms+" мс  "+r.Event;}
 void Preview19(){
  if(rebuilding)return;var row=Grid.SelectedItem as SessionRow;int mode=Choice("PreviewMode");var c=Get<Canvas>("ArchiveChart");
  var heat=Get<ScrollViewer>("HeatScroll");heat.Visibility=mode==5?Visibility.Visible:Visibility.Collapsed;
  var area=Get<StackPanel>("HeatRows");area.Children.Clear();
  if(mode==5&&row!=null)Heat20(area,row.Rows);
  c.Visibility=mode==2?Visibility.Visible:Visibility.Collapsed;Box("Preview").Visibility=(mode==2||mode==5)?Visibility.Collapsed:Visibility.Visible;
  Get<Button>("ToCases").IsEnabled=row!=null&&sessions.Any(x=>x.Key==row.Key&&x.Сбоев>0);Label("PreviewTitle",row==null?"":row.Ресурс);if(row==null){c.Children.Clear();Box("Preview").Clear();return;}
  var rs=row.Rows;var r=rs[0];var cases=Cases19(rs);
  if(mode==5)return;
  if(mode==2){Draw19(c,rs.AsEnumerable().Reverse().ToList(),0);return;}
  if(mode==4&&inside==""){Enter19(row.Key);return;}
  Box("Preview").Text=mode==1?(cases.Count==0?"Сбоев не зарегистрировано.":String.Join("\r\n",cases.Select(x=>x.ToString()+"   "+x.Length19()))):
    mode==3?Full19(r).Route:rs.Count==1?Full19(r).Report():
    rs.Last().Date+"  →  "+r.Date+"\r\nСбоев "+cases.Count+"    •    ошибок "+row.Ошибок+"    •    суммарно по ресурсам "+Incident.Duration(TimeSpan.FromTicks(cases.Sum(x=>x.Elapsed19().Ticks)))+"\r\n"+HistoryStats(rs);
 }
}
