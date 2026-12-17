using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Threading;
using System.Threading.Tasks;

public partial class Options {
 public bool LiveReview=true,LiveIp=false,LiveControls=false,LivePing=true,LiveTls=true,LiveRichDns=false,LiveAuto=false;
 public int LiveTimeout=3500,LiveHops=30,LiveSpeed=1;
 public string LiveUrls="",LiveExpected="";
 public int InspectMode=1,InspectTimeout=3500;
 public bool InspectIp=false,InspectControls=false;
 public string InspectUrls="";
}
public partial class App {
 readonly Dictionary<int,string> addresses=new Dictionary<int,string>();
 int addressSection=0;
 void SwitchTarget(){
  int section=Page==1||Page==10?Page:0;
  if(section==addressSection)return;
  var box=Box("Target");addresses[addressSection]=box.Text;
  string next;
  if(!addresses.TryGetValue(section,out next)){
   if(!addresses.TryGetValue(0,out next))next="";
   if(section==10)next=next.Split(';').First().Trim();
  }
  addressSection=section;box.Text=next;
  if(section==10)Label("Status",inspect!=null?"Идёт анализ ТСПУ":inspection!=null?"Результат анализа доступен":"Готово к анализу");
  else if(section==1)Label("Status",stop==null?"Готово к наблюдению":paused?"Пауза":"Идёт наблюдение");
  else if(Page==0)Label("Status",side==null?"Проверка сайта":"Идёт проверка сайта");
  box.ToolTip=section==10?"Один адрес для разового анализа":section==1?"До четырёх адресов для наблюдения":"Домен, URL или IP. До четырёх адресов через точку с запятой";
 }
 // A run only reads its own controls. Incomplete edits on other pages must not block it.
 static int SectionOf(string field){
  switch(field){
   case "ReviewKeep":return -1;
   case "ReviewSave":case "ReviewNotify":case "Period":case "Duration":case "CheckLan":
   case "Fail":case "Recover":case "Loss":case "Delay":case "Repeat":return 1;
   case "ReviewOn":case "Dns":case "Echo":case "Tcp":case "Tls":case "Web":case "RichDns":
   case "Route":case "Trace":case "Count":case "Rounds":case "Hops":case "Speed":case "Timeout":
   case "Db":case "Auto":case "Ip":case "ControlUrls":case "GroupName":case "UseControls":case "Expected":return 0;
   default:return field.StartsWith("Live")?1:field.StartsWith("Inspect")||field.StartsWith("Review")?10:-1;
  }
 }
 static void ConfigureSection(Options o,int section){
  if((section<0||section==1)&&(o.LiveTimeout<200||o.LiveTimeout>30000||o.LiveHops<1||o.LiveHops>64||o.LiveSpeed<1))
   throw new Exception("Наблюдение • тайм-аут 200–30000 мс, узлов 1–64, пауза от 1 с.");
  if((section<0||section==10)&&(o.InspectTimeout<200||o.InspectTimeout>30000))
   throw new Exception("Анализ ТСПУ • тайм-аут от 200 до 30000 мс.");
  if(section==1){
   o.Db=true;o.Auto=o.LiveAuto;o.Ip=o.LiveIp;o.Echo=o.LivePing;o.Tls=o.LiveTls;o.RichDns=o.LiveRichDns;
   o.Count=1;o.Tcp=o.Web=o.Dns=o.Route=true;o.Trace=false;o.Expected=o.LiveExpected;
   o.Speed=o.LiveSpeed;o.Hops=o.LiveHops;o.Timeout=o.LiveTimeout;o.UseControls=o.LiveControls;o.ControlUrls=o.LiveUrls;
   o.ReviewOn=o.LiveReview;o.Mode=2;
  }else if(section==10){
   o.Mode=2;o.ReviewOn=true;o.Dns=o.ReviewDns;o.Tls=o.ReviewTls||o.ReviewCert;
   o.Web=o.ReviewHttp||o.ReviewBody||o.ReviewSpeed;o.Tcp=o.ReviewTcp||o.Tls;
   o.Echo=o.Route=o.Trace=o.Db=o.Auto=false;
   o.Timeout=o.InspectTimeout;o.Ip=o.InspectIp;o.UseControls=o.InspectControls;o.ControlUrls=o.InspectUrls;
  }else if(section==0&&o.Mode==0)o.ReviewBody=o.ReviewSpeed=o.ReviewNetworks=false;
 }
 // The check page owns these entries, including their journals and route snapshots.
 class SiteCheck {
  public Uri U;
  public readonly string Session=Guid.NewGuid().ToString("N");
  public readonly Route Path=new Route();
  public string Journal="",Route="";
  public Result Latest;
 }
 List<SiteCheck> siteChecks=new List<SiteCheck>();
 SiteCheck SelectedSite(){
  int i=Choice("SiteSelect");return i>=0&&i<siteChecks.Count?siteChecks[i]:null;
 }
 void ClearSiteList(){
  siteChecks.Clear();var picker=Get<ComboBox>("SiteSelect");picker.ItemsSource=null;picker.Visibility=Visibility.Collapsed;
 }
 void ShowSite(){
  var t=SelectedSite();if(t==null)return;last=t.Latest;
  if(last==null){CheckBegin20();Label("Summary",t.U.Host+"   •   "+(side==null?"Проверка отменена":"Идёт проверка"));RenderLive(t);return;}
  Label("Summary",last.Target+"   •   "+last.State+"   "+last.Stage+" "+last.Code);
  RefreshLog(Box("Details"),last.Report());ColorResult(last);CheckEnd20(last);
 }
 async void ParallelCheck(){
  if(side!=null)return;
  try{
   var o=Read(0);
   var urls=o.Target.Split(new[]{';'},StringSplitOptions.RemoveEmptyEntries).Select(Probe.Parse).Distinct().ToList();
   if(urls.Count<1||urls.Count>4)throw new Exception("Укажите от одного до четырёх адресов.");
   if(!(o.Dns||o.Echo||o.Tcp||o.Tls||o.Web||o.Route))throw new Exception("Выберите хотя бы одну проверку.");
   var refs=ParseGroup(o,urls);
   o.Target=String.Join("; ",urls.Select(u=>u.GetLeftPart(UriPartial.Path)));
   Remember(urls);side=new CancellationTokenSource();var ct=side.Token;
   last=null;Label("Status","Идёт проверка сайта");CheckBegin20();Box("Details").Clear();ClearSiteList();Busy();
   var picker=Get<ComboBox>("SiteSelect");
   siteChecks=urls.Select(u=>new SiteCheck{U=u}).ToList();
   picker.ItemsSource=urls.Select(u=>u.GetLeftPart(UriPartial.Path)).ToList();
   picker.Visibility=urls.Count>1?Visibility.Visible:Visibility.Collapsed;picker.SelectedIndex=0;
   var controls=Task.WhenAll(refs.Select(x=>Control(x,o.Timeout,ct)));
   var ip=o.Ip?Probe.External(ct):Task.FromResult("");
   var stamp=DateTime.Now.ToString("HH:mm:ss");
   await Task.WhenAll(siteChecks.Select(t=>CheckOne(t,o,controls,ip,stamp,ct)));
  }catch(OperationCanceledException){Label("Summary","Разовая проверка отменена");}
   catch(Exception e){if(!exit){Label("Summary","Проверка сайта • "+e.GetBaseException().Message);Error(e);}}
  finally{if(side!=null){side.Dispose();side=null;}if(!exit){Busy();if(Page==0)Label("Status",last!=null?"Проверка завершена":"Проверка сайта");}}
 }
 async Task CheckOne(SiteCheck t,Options o,Task<string[]> controls,Task<string> external,string stamp,CancellationToken ct){
  var prior=ReadPrior(o,t.U.GetLeftPart(UriPartial.Path));
  using(var child=CancellationTokenSource.CreateLinkedTokenSource(ct)){
   Action<Action> update=fn=>UI(()=>{if(side==null||ct.IsCancellationRequested||!siteChecks.Contains(t)||t.Latest!=null)return;
    fn();if(SelectedSite()==t)RenderLive(t);});
   var route=o.Route?Task.Run(()=>t.Path.Run(t.U,o,false,v=>update(()=>{t.Route=v;if(t==SelectedSite())Label("Summary",t.U.Host+"   •   MTR   "+t.Path.Rounds+" из "+(o.Trace?1:o.Rounds));}),child.Token,()=>false),child.Token):Task.FromResult(0);
   try{
    var r=await Task.Run(()=>Probe.Test(t.U,o,o.Count,ct,msg=>update(()=>{t.Journal+=msg+"\r\n";})),ct);
    if(o.RichDns&&o.Dns)r.DnsSummary=await Task.Run(()=>DnsDetails.Read(t.U.DnsSafeHost,false,o.Timeout,ct),ct);
    r.External=await external;
    if(o.UseControls){r.ControlSummary=stamp+"   "+o.GroupName+"\r\n"+String.Join("\r\n",await controls);IncludeControls(r);}
    await route;ct.ThrowIfCancellationRequested();
    r.Network=await Task.Run(()=>Probe.Network(),ct);r.Profile=Data.Json(o);r.Session=t.Session;r.RunMode=o.Mode;
    if(o.Route)r.Route=t.Path.Body;
    if(!o.Web&&!o.Tcp&&!o.Tls&&!o.Echo&&o.Route){r.Findings=null;r.State="Маршрут";r.Conclusion="Результаты Tracert / MTR приведены в отчёте. HTTP не запрашивался.";r.Stage="ICMP";r.Known=false;}
    r.Analysis=Review.Evaluate(r,o,await prior);ct.ThrowIfCancellationRequested();
    t.Latest=r;if(SelectedSite()==t)ShowSite();
    if(o.Db)using(var db=new Store(Data.Full(o.Database)))SaveMeasurement(db,r,o.ReviewKeep);
    if(o.Auto)WriteReport(r,o);
   }finally{child.Cancel();}
  }
 }
}
