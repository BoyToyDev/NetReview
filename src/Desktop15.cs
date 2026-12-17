using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Net;
using System.Threading.Tasks;
using System.Diagnostics;
public partial class App {
 class LayoutData {
  public double Width,Height; public Dictionary<string,double> Splits=new Dictionary<string,double>();
  public Dictionary<string,double> Widths=new Dictionary<string,double>();
  public List<string> Hosts=new List<string>();
 }
 LayoutData layout=new LayoutData();
 void Remember(IEnumerable<Uri> urls){
  if(!On("RememberSites"))return;
  layout.Hosts=urls.Select(x=>x.Host).Concat(layout.Hosts).Distinct().Take(10).ToList();
 }
 void RecentMenu(){
  var menu=new ContextMenu();
  foreach(var h in layout.Hosts){
   var item=new MenuItem{Header=h};item.Click+=(s,e)=>{if(!Box("Target").IsReadOnly)Box("Target").Text=h;};menu.Items.Add(item);
  }
  if(layout.Hosts.Count==0)menu.Items.Add(new MenuItem{Header=On("RememberSites")?"Нет сохранённых адресов":"Включите сохранение в настройках",IsEnabled=false});
  else{var clear=new MenuItem{Header="Очистить список"};clear.Click+=(s,e)=>{layout.Hosts.Clear();SaveLayout();};menu.Items.Add(clear);}
  menu.PlacementTarget=Get<Button>("Recent");menu.IsOpen=true;
 }
 void SaveLayout(){
  try{
   if(w.WindowState==WindowState.Normal){layout.Width=w.ActualWidth;layout.Height=w.ActualHeight;}
   foreach(var name in new[]{"Grid","Timeline"})foreach(var c in Get<DataGrid>(name).Columns)
    if(c.Width.IsAbsolute&&c.ActualWidth>=24)layout.Widths[name+c.Header]=c.ActualWidth;
   if(!On("RememberSites"))layout.Hosts.Clear();
   Data.Write(Data.Full("layout.json"),Data.Json(layout));
  }catch(Exception e){Label("Status","Не удалось записать параметры окна. "+e.Message);}
 }
 void FindIn(TextBox target){
  if(target==null)return;
  var d=new Window{Owner=w,Title="Поиск по журналу",Width=440,Height=145,WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize};
  var panel=new StackPanel{Margin=new Thickness(12)};var q=new TextBox{Text=target.SelectedText,Padding=new Thickness(5)};
  var next=new Button{IsDefault=true,Content="Найти далее",Margin=new Thickness(0,6,0,0),Height=25};
  var hint=new TextBlock();panel.Children.Add(q);panel.Children.Add(next);panel.Children.Add(hint);d.Content=panel;
  bool old=target.IsInactiveSelectionHighlightEnabled;target.IsInactiveSelectionHighlightEnabled=true;
  next.Click+=(s,e)=>{
   if(q.Text=="")return;
   int pos=target.Text.IndexOf(q.Text,target.SelectionStart+target.SelectionLength,StringComparison.OrdinalIgnoreCase);
   if(pos<0)pos=target.Text.IndexOf(q.Text,StringComparison.OrdinalIgnoreCase);
   if(pos<0){hint.Text="Совпадений нет";return;}
   target.Select(pos,q.Text.Length);int line=target.GetLineIndexFromCharacterIndex(pos);if(line>=0)target.ScrollToLine(line);hint.Text="Строка "+(line+1);
  };
  d.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape)d.Close();};
  d.Loaded+=(s,e)=>{q.Focus();q.SelectAll();};d.ShowDialog();target.IsInactiveSelectionHighlightEnabled=old;target.Focus();
 }
 static bool Newer(string tag){
  Version parsed;
  return Version.TryParse(tag.TrimStart('v'),out parsed)&&parsed>typeof(App).Assembly.GetName().Version;
 }
 async void CheckVersion(){
  var b=Get<Button>("CheckUpdate");if(!b.IsEnabled)return;b.IsEnabled=false;
  try{
   Label("UpdateInfo","Проверяю выпуски на GitHub…");
   using(var wc=new WebClient()){
    wc.Headers["User-Agent"]="NetReview/2.0.0";
    var job=wc.DownloadStringTaskAsync("https://api.github.com/repos/BoyToyDev/NetReview/releases/latest");
    if(await Task.WhenAny(job,Task.Delay(8000))!=job){wc.CancelAsync();throw new TimeoutException("GitHub не ответил за 8 секунд");}
    var tag=(string)Data.Read<Dictionary<string,object>>(await job)["tag_name"];
    var message=Newer(tag)?"Доступна "+tag+" • откройте «Релизы» в настройках":"Более новых выпусков нет. На GitHub "+tag;
    Label("UpdateInfo",message);if(Newer(tag)&&stop==null)Label("Status",message);
   }
  }catch(Exception e){Label("UpdateInfo","Проверка не удалась. "+e.Message);}finally{b.IsEnabled=true;}
 }
 void ColorResult(Result r){
  bool dark=Get<ComboBox>("Theme").SelectedIndex!=0&&Get<ComboBox>("Theme").SelectedIndex!=2;
  Get<TextBlock>("Summary").Foreground=!r.Known||r.Loss>0&&r.Ok?(dark?Brushes.Gold:Brushes.DarkGoldenrod):r.Ok?(dark?Brushes.LightGreen:Brushes.DarkGreen):(dark?Brushes.LightSalmon:Brushes.Firebrick);
 }
 void Setup15(){
  Box("Details").Tag=Get<CheckBox>("Follow");
  Get<CheckBox>("Follow").Checked+=(s,e)=>Box("Details").ScrollToEnd();
  Click("CheckUpdate",CheckVersion);
  Click("ReleaseLink",()=>Process.Start("https://github.com/BoyToyDev/NetReview/releases"));
  Click("Recent",RecentMenu);
  try{
   var state=Data.Read<LayoutData>(File.ReadAllText(Data.Full("layout.json")));
   if(state!=null&&state.Widths!=null&&state.Hosts!=null)layout=state;
   if(layout.Width>=w.MinWidth&&layout.Height>=w.MinHeight){w.Width=Math.Min(layout.Width,SystemParameters.WorkArea.Width);w.Height=Math.Min(layout.Height,SystemParameters.WorkArea.Height);}
  }catch{}
  if(!On("RememberSites"))layout.Hosts.Clear();
  Get<CheckBox>("RememberSites").Unchecked+=(s,e)=>{layout.Hosts.Clear();SaveLayout();};
  foreach(var name in new[]{"Grid","Timeline"})Get<DataGrid>(name).AutoGeneratingColumn+=(s,e)=>{
   double n;if(layout.Widths.TryGetValue(name+e.Column.Header,out n)&&n>=24&&n<=4000)e.Column.Width=new DataGridLength(n);
  };
  w.Closing+=(s,e)=>{if(!e.Cancel)SaveLayout();};
  w.Loaded+=(s,e)=>{if(On("Updates"))CheckVersion();};
  string[] logs={"Details","Events","Mtr","ToolLog","Pcap",null,null,null,"Card","Adapters","ReviewText","Cross"};
  foreach(var name in logs.Concat(new[]{"OsLog","Changes"}).Where(x=>x!=null)){
   var box=Box(name);
   if(name=="Details"||name=="Events"||name=="ToolLog"){
    LogMarkers markers=null;
    box.Loaded+=(s,e)=>{var layer=System.Windows.Documents.AdornerLayer.GetAdornerLayer(box);if(layer!=null&&markers==null){markers=new LogMarkers(box);layer.Add(markers);}};
    box.Unloaded+=(s,e)=>{if(markers!=null){var parent=VisualTreeHelper.GetParent(markers) as System.Windows.Documents.AdornerLayer;if(parent!=null)parent.Remove(markers);}};
    box.Loaded+=(s,e)=>{if(markers!=null&&VisualTreeHelper.GetParent(markers)==null){var layer=System.Windows.Documents.AdornerLayer.GetAdornerLayer(box);if(layer!=null)layer.Add(markers);}};
   }
   var menu=new ContextMenu();
   Action<string,Action> add=(title,action)=>{var item=new MenuItem{Header=title};item.Click+=(s,e)=>Safe(action);menu.Items.Add(item);};
   add("Копировать",()=>box.Copy());add("Копировать всё",()=>Clipboard.SetText(box.Text));add("Выделить всё",()=>box.SelectAll());add("Найти…   Ctrl+F",()=>FindIn(box));box.ContextMenu=menu;
  }
  w.PreviewKeyDown+=(s,e)=>{
   if(e.Key!=Key.F||Keyboard.Modifiers!=ModifierKeys.Control)return;
   var box=Keyboard.FocusedElement as TextBox;
   if(box==null||!box.IsReadOnly)box=Page>=0&&Page<logs.Length&&logs[Page]!=null?Box(logs[Page]):null;
   if(box!=null){e.Handled=true;FindIn(box);}else if(Page==5){e.Handled=true;Box("Search").Focus();}
  };
 }
}
