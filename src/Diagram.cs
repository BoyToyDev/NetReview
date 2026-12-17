using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Threading.Tasks;
using System.Threading;

// This observer wraps only the application's own TLS stream, before decryption.
sealed class TlsObserver : Stream {
 readonly Stream inner;readonly Action<bool,string> onRecord;
 readonly VisibleTls tx=new VisibleTls(),rx=new VisibleTls();
 public TlsObserver(Stream source,Action<bool,string> sink){inner=source;onRecord=sink;}
 void Observe(bool send,byte[] b,int offset,int n){
  if(n>0)(send?tx:rx).Feed(b,offset,n,x=>onRecord(send,x));
 }
 public override int Read(byte[] b,int o,int n){int got=inner.Read(b,o,n);Observe(false,b,o,got);return got;}
 public override void Write(byte[] b,int o,int n){inner.Write(b,o,n);Observe(true,b,o,n);}
 public override async Task<int> ReadAsync(byte[] b,int o,int n,CancellationToken ct){var got=await inner.ReadAsync(b,o,n,ct).ConfigureAwait(false);Observe(false,b,o,got);return got;}
 public override async Task WriteAsync(byte[] b,int o,int n,CancellationToken ct){await inner.WriteAsync(b,o,n,ct).ConfigureAwait(false);Observe(true,b,o,n);}
 public override bool CanRead{get{return inner.CanRead;}}
 public override bool CanWrite{get{return inner.CanWrite;}}
 public override bool CanSeek{get{return false;}}
 public override long Length{get{throw new NotSupportedException();}}
 public override long Position{get{throw new NotSupportedException();}set{throw new NotSupportedException();}}
 public override void Flush(){inner.Flush();}
 public override void SetLength(long n){throw new NotSupportedException();}
 public override long Seek(long n,SeekOrigin o){throw new NotSupportedException();}
 protected override void Dispose(bool disposing){if(disposing)inner.Dispose();base.Dispose(disposing);}
}
public partial class App {
 bool standalone,reading;
 Brush PaintKey(string key){return (Brush)w.FindResource(key);}
 WireViewer captureViewer;
 WireViewer CaptureViewer{get{return captureViewer??(captureViewer=new WireViewer(this));}}
 Window wireWindow{get{return CaptureViewer.wireWindow;}}
 Canvas wireCanvas{get{return CaptureViewer.wireCanvas;}}
 List<WireFlow> shown{get{return CaptureViewer.shown;}}
 WireFlow ownFlow{get{return CaptureViewer.ownFlow;}set{CaptureViewer.ownFlow=value;}}
 bool diagramTest{get{return CaptureViewer.diagramTest;}set{CaptureViewer.diagramTest=value;}}
 void WireOpen(){CaptureViewer.WireOpen();}
 void WireDraw(){CaptureViewer.WireDraw();}
 void WireRefresh(List<WireFlow> flows,string mode){CaptureViewer.WireRefresh(flows,mode);}
 sealed class WireViewer {
 readonly App app;
 Window w{get{return app.w;}}
 public WireViewer(App owner){app=owner;}
 public Window wireWindow; ComboBox wireList; public Canvas wireCanvas;TextBlock wireInfo,wireState,wireFacts; ScrollViewer wireScroll;
 public List<WireFlow> shown=new List<WireFlow>();public WireFlow ownFlow;
 bool updatingWire;public bool diagramTest;
 string wireMode="Выберите файл и нажмите «Разобрать / сравнить» или запустите «Эфир TLS».";
 Brush PaintKey(string key){return (Brush)w.FindResource(key);}
 public void WireOpen(){
  if(wireWindow!=null){wireWindow.WindowState=WindowState.Normal;wireWindow.Activate();return;}
  wireWindow=new Window{Title="NetReview   •   Хронология соединения",Width=Math.Min(990,SystemParameters.WorkArea.Width),Height=Math.Min(730,SystemParameters.WorkArea.Height),MinWidth=720,MinHeight=420,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=PaintKey("Canvas"),Foreground=PaintKey("Ink"),FontFamily=new FontFamily("Segoe UI"),FontSize=14,Icon=w.Icon};
  if(w.IsLoaded)wireWindow.Owner=w;
  var panel=new DockPanel{Background=PaintKey("Canvas"),LastChildFill=true};
  Action<UIElement,Dock> dock=(el,side)=>{DockPanel.SetDock(el,side);panel.Children.Add(el);};
  var head=new DockPanel{Margin=new Thickness(16,14,16,0)};dock(head,Dock.Top);
  var copy=new Button{Content="Копировать",Padding=new Thickness(14,6,14,6)};
  copy.Click+=(s,e)=>app.Safe(()=>{var f=wireList.SelectedItem as WireFlow;if(f!=null)Clipboard.SetText(f.Report());});
  DockPanel.SetDock(copy,Dock.Right);head.Children.Add(copy);
  head.Children.Add(new TextBlock{Text="Хронология соединения",FontSize=23,FontWeight=FontWeights.SemiBold});
  wireState=new TextBlock{Foreground=PaintKey("Strong"),Margin=new Thickness(16,8,16,10),TextWrapping=TextWrapping.Wrap};dock(wireState,Dock.Top);
  wireList=new ComboBox{Margin=new Thickness(16,0,16,0),Height=34,Padding=new Thickness(8,4,8,4)};
  wireList.SelectionChanged+=(s,e)=>{if(!updatingWire){wireScroll.ScrollToTop();WireDraw();}};
  dock(wireList,Dock.Top);
  wireInfo=new TextBlock{Margin=new Thickness(16,10,16,8),TextWrapping=TextWrapping.Wrap};dock(wireInfo,Dock.Top);
  wireFacts=new TextBlock{Foreground=PaintKey("Muted"),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(16,8,16,14)};dock(wireFacts,Dock.Bottom);
  wireCanvas=new Canvas{Background=PaintKey("Panel"),ClipToBounds=true};
  wireScroll=new ScrollViewer{Margin=new Thickness(16,0,16,0),Content=wireCanvas,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
  panel.Children.Add(wireScroll);wireCanvas.SizeChanged+=(s,e)=>{if(e.WidthChanged)WireDraw();};
  wireWindow.Content=panel;wireWindow.Closed+=(s,e)=>{wireWindow=null;wireCanvas=null;wireList=null;wireScroll=null;};
  if(!diagramTest)wireWindow.Show();WireRefresh(shown,wireMode);
 }
 public void WireRefresh(List<WireFlow> flows,string mode){
  shown=flows;wireMode=mode;if(wireWindow==null)return;
  string old=wireList.SelectedItem==null?"":wireList.SelectedItem.ToString();
  updatingWire=true;wireList.ItemsSource=flows;
  wireList.SelectedItem=flows.FirstOrDefault(x=>x.ToString()==old)??flows.FirstOrDefault();
  updatingWire=false;WireDraw();
 }
 public void WireDraw(){
  if(wireWindow==null)return;
  var c=wireCanvas;c.Children.Clear();wireState.Text=wireMode;
  var f=wireList.SelectedItem as WireFlow;wireInfo.Text=f==null?"Нет событий для отображения.":f.Summary();
  wireFacts.Text=f==null?"":f==ownFlow||f.Source=="Журнал TLS"?"Собственное соединение приложения • видны открытые сообщения TLS. Для TTL и флагов TCP нужен захват пакетов.":
   "Клиент   "+f.Client+"    •    Входящий TCP   "+f.Received+" Б с повторами    •    Пауза перед данными   "+f.Gap.ToString("0.000")+" с после "+f.BeforeGap+" Б.\nTTL/HL — остаточное значение в кадре. Стороны определены по началу соединения или оценены по заголовкам.";
  if(f==null){c.Height=60;return;}
  double width=c.ActualWidth;if(width<200)return;
  var ink=PaintKey("Ink");var faint=PaintKey("Muted");var blue=PaintKey("Strong");
  bool dark=app.Get<ComboBox>("Theme").SelectedIndex!=0&&app.Get<ComboBox>("Theme").SelectedIndex!=2;
  Brush teal=dark?Brushes.Turquoise:Brushes.Teal,red=dark?Brushes.LightSalmon:Brushes.Firebrick;
  Action<double,double,double,string,Brush> label=(x,y,len,text,color)=>{
   var t=new TextBlock{Width=len,Text=text,ToolTip=text,TextTrimming=TextTrimming.CharacterEllipsis,Foreground=color,TextAlignment=TextAlignment.Center,FontSize=13};
   Canvas.SetLeft(t,x);Canvas.SetTop(t,y);c.Children.Add(t);};
  Action<double,double,double,double,Brush> line=(a,b,d,e,color)=>c.Children.Add(new Line{X1=a,Y1=b,X2=d,Y2=e,Stroke=color,StrokeThickness=1.6});
  double left=137,right=width-162;int count=f.Rows.Count;c.Height=55+count*42;
  label(3,12,87,"Время, мс",faint);label(left-46,12,92,"Клиент",blue);label(right-46,12,92,"Сервер",teal);
  label(right+46,12,110,"Кадр · TTL/HL",faint);
  foreach(var x in new[]{left,right})line(x,38,x,c.Height-9,PaintKey("Line"));
  int i=0;
  foreach(var v in f.Rows){
   double y=65+42*i++;var brush=v.Warning?red:v.Right?blue:teal;
   label(0,y-17,100,v.Ms.ToString("0.0"),faint);
   label(left+8,y-23,right-left-16,v.Text,brush);
   if(v.Frame!=0)label(right+18,y-17,132,"#"+v.Frame+"   ·   "+v.Hop,ink);
   if(v.Frame==0&&v.Text=="TCP подключён")continue;
   line(left,y,right,y,brush);
   double tip=v.Right?right:left,back=tip+(v.Right?-9:9);
   line(tip,y,back,y-5,brush);line(tip,y,back,y+5,brush);
  }
 }
 }
 void LockWire(){
  Get<Button>("DirectTls").IsEnabled=Get<Button>("Analyze").IsEnabled=!(standalone||reading||recording);
  Get<Button>("Record").IsEnabled=!(standalone||reading||recording)&&File.Exists(WindowsMode?WindowsCapture.Program:Dumpcap);
 }
 void BeginWire(string msg){ownFlow=null;WireRefresh(new List<WireFlow>(),msg);WireOpen();}
 async void DirectTls(){
  if(standalone||recording||reading)return;
  try{
   var u=OneTarget();if(u.Scheme!="https")throw new Exception("Для наблюдения TLS нужен адрес HTTPS.");
   standalone=true;LockWire();BeginWire("Эфир TLS   •   "+u.DnsSafeHost+"   •   DNS…");
   var ips=await Probe.Limit(Dns.GetHostAddressesAsync(u.DnsSafeHost),5000,CancellationToken.None);
   var addr=ips.FirstOrDefault(x=>x.AddressFamily==System.Net.Sockets.AddressFamily.InterNetwork)??ips.First();
   if(exit)return;
   var result=await ObserveSite(addr,u.DnsSafeHost);
   WireRefresh(shown,"Эфир TLS   •   "+result);Label("CaptureNote",result);
  }catch(Exception e){if(standalone)WireRefresh(shown,e.GetBaseException().Message);else Error(e);}
  finally{standalone=false;LockWire();}
 }
 async Task<string> ObserveSite(IPAddress ip,string host){
  var f=new WireFlow{Source="TLS приложения",Label=host+"   ·   "+ip};ownFlow=f;
  var sw=Stopwatch.StartNew();
  var list=new List<WireFlow>{f};list.AddRange(shown.Where(v=>v.Source!="TLS приложения"));
  WireRefresh(list,"Эфир TLS   •   подключение к "+host);
  Action<bool,string> observe=(send,name)=>{
   double ms=sw.Elapsed.TotalMilliseconds;
   UI(()=>{if(ownFlow!=f)return;f.Add(ms,send,name);WireDraw();});
  };
  string status=await Sample(ip,host,observe);
  await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);
  if(!exit&&ownFlow==f){
   f.Note=status;WireRefresh(shown,status);
  }
  return status;
 }
}
