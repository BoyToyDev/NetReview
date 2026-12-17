using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Threading.Tasks;
using Microsoft.Win32;
public partial class App {
 class Source20 {
  public Session20 Pack;
  public string Сеанс{get;set;}
  public string Сеть{get;set;}
  public string Сайт{get;set;}
  public string Начало{get;set;}
  public int Замеров{get;set;}
  public int Сбоев{get;set;}
 }
 readonly List<Source20> sources20=new List<Source20>();
 void Config20(int active){
  for(int j=0;j<6;j++){
   Get<StackPanel>("ConfigPane"+j).Visibility=active==j?Visibility.Visible:Visibility.Collapsed;
   Get<Button>("Config"+j).SetResourceReference(Button.BackgroundProperty,active==j?"Selected":"Canvas");
  }
 }
 void Setup20(){
  for(int i=0;i<6;i++){int index=i;Click("Config"+index,()=>Config20(index));}Config20(0);
  Get<ComboBox>("CheckView").SelectionChanged+=(s,e)=>Stage20(last);
  Get<ComboBox>("CompareView").SelectionChanged+=(s,e)=>CrossMode20();
  Get<Canvas>("CompareTime").SizeChanged+=(s,e)=>NetworkGraph20();
  Click("ToolSave",()=>{if(Box("ToolLog").Text.Length==0)return;string path=SaveAs("NetReview-tool.txt","Текст|*.txt|HTML|*.html");
   if(path!=null)Data.Write(path,path.EndsWith(".html",StringComparison.OrdinalIgnoreCase)?Html20("Результаты проверки",Box("ToolLog").Text,null):Box("ToolLog").Text);});
  Click("ToolSlow",()=>Tool("Slow"));
  Click("AddFiles",Import20);Click("AddLocal",Local20);
  Click("DropFile",()=>{var row=Get<DataGrid>("Sources").SelectedItem as Source20;if(row!=null)sources20.Remove(row);Show20();});
  Click("ClearFiles",()=>{sources20.Clear();Show20();});
  Click("CopyFiles",()=>Clipboard.SetText(Box("Cross").Text));
  Click("ShareFiles",()=>{
   var path=SaveAs("NetReview-networks.txt","Текст|*.txt|HTML|*.html");if(path==null)return;
   string body=comparisonText;
   if(path.EndsWith(".html",StringComparison.OrdinalIgnoreCase))body=Html20("Сравнение сетей",body,networks20);
   Data.Write(path,body);
  });
  Get<DataGrid>("HopsGrid").SelectionChanged+=(s,e)=>{var i=Get<DataGrid>("HopsGrid").SelectedIndex;if(i>=0&&i<Get<ComboBox>("HopIndex").Items.Count)Get<ComboBox>("HopIndex").SelectedIndex=i;};
  Show20();
 }
 void Show20(){
  var list=Get<DataGrid>("Sources");list.ItemsSource=sources20.ToList();list.SelectedItem=sources20.LastOrDefault();
  foreach(var name in new[]{"ClearFiles","DropFile","CopyFiles","ShareFiles"})Get<Button>(name).IsEnabled=sources20.Count!=0;
  networks20=sources20.SelectMany(x=>View20.Views(x.Сеанс,x.Pack)).ToList();
  var labels=Get<StackPanel>("CompareNames");labels.Children.Clear();
  foreach(var view in networks20){
   var title=view.Source+(sources20.Count==networks20.Count?"":" · "+view.Site);
   labels.Children.Add(new TextBlock{Height=22,Text=title,ToolTip=title,TextTrimming=TextTrimming.CharacterEllipsis,FontSize=12});
  }
  Get<ScrollViewer>("SourcesTime").Visibility=sources20.Count==0?Visibility.Collapsed:Visibility.Visible;
  Get<ComboBox>("CompareView").IsEnabled=sources20.Count>0;
  NetworkGraph20();
  Label("CrossTitle",sources20.Count==0?"Добавьте сеансы наблюдения":"Сеансов   "+sources20.Count+"    ·    зелёный — успех, красный — ошибка, пробел — нет данных");
  comparisonText=sources20.Count==0?"Для сравнения проведите наблюдение за одним и тем же URL одновременно в разных сетях. При необходимости включите «Внешний IP и ASN». Названия сетей можно указать в именах файлов.\r\n\r\nМожно выбрать сразу несколько файлов. Локальный сеанс добавляется по желанию. Нет автоматической загрузки с других компьютеров.":View20.Compare(networks20);
  CrossMode20();
 }
 void Add20(string name,Session20 pack){
  if(sources20.Any(x=>x.Pack.Id==pack.Id))throw new Exception("Этот сеанс уже добавлен. Чтобы обновить данные, сначала уберите его из списка.");
  string label=name;int k=2;while(sources20.Any(x=>x.Сеанс==label))label=name+" ("+(k++)+")";
  sources20.Add(new Source20{Pack=pack,Сеанс=label,Сеть=View20.Views(name,pack).First().Network(),Сайт=String.Join(", ",pack.Samples.Select(r=>r.Site).Distinct()),Начало=View20.Time(pack.Samples.First().At),Замеров=pack.Samples.Count,Сбоев=pack.Incidents.Count});
 }
 async void Import20(){
  var button=Get<Button>("AddFiles");button.IsEnabled=false;
  try{
   var d=new OpenFileDialog{Filter="Сеансы NetReview|*.json",Multiselect=true};if(d.ShowDialog(w)!=true)return;
   var errors=new List<string>();
   foreach(var file in d.FileNames){
    try{var pack=await Task.Run(()=>Session20.Read(file));if(exit)return;Add20(Path.GetFileNameWithoutExtension(file),pack);}
    catch(Exception e){errors.Add(Path.GetFileName(file)+" — "+e.GetBaseException().Message);}
   }
   Show20();if(errors.Count>0)throw new Exception(String.Join("\r\n",errors));
  }catch(Exception ex){if(!exit)Error(ex);}finally{button.IsEnabled=true;}
 }
 async void Local20(){
  var button=Get<Button>("AddLocal");button.IsEnabled=false;
  try{
   var file=dbpath;
   var groups=await Task.Run(()=>Load19(file).GroupBy(Key19).Select(g=>new SessionRow(g)).Where(x=>x.Live).ToList());if(exit)return;
   if(groups.Count==0)throw new Exception("Нет сохранённых наблюдений. Вы можете добавить JSON с другого компьютера.");
   var dialog=new Window{Owner=w,Title="Выбор наблюдения из истории",Width=Math.Min(860,w.ActualWidth),Height=400,WindowStartupLocation=WindowStartupLocation.CenterOwner};
   var p=new DockPanel{Margin=new Thickness(12)};var add=new Button{Content="Добавить сеанс",IsDefault=true,HorizontalAlignment=HorizontalAlignment.Right,Padding=new Thickness(14,6,14,6)};
   DockPanel.SetDock(add,Dock.Bottom);p.Children.Add(add);
   var choices=new ListBox{ItemsSource=groups.Select(g=>g.Начало+"   "+g.Ресурс+"   •   "+g.Замеров+" замеров   "+g.Сеть).ToList(),SelectedIndex=0,FontSize=14};
   p.Children.Add(choices);dialog.Content=p;add.Click+=(s,e)=>dialog.DialogResult=true;choices.MouseDoubleClick+=(s,e)=>dialog.DialogResult=true;
   if(dialog.ShowDialog()!=true||choices.SelectedIndex<0)return;
   var picked=groups[choices.SelectedIndex];var pack=await Task.Run(()=>Pack20(file,picked));if(exit)return;
   Add20("Этот ПК • "+picked.Начало,pack);Show20();
  }catch(Exception ex){if(!exit)Error(ex);}finally{button.IsEnabled=true;}
 }
 async void ExportSession20(){
  var button=Get<Button>("Import");button.IsEnabled=false;
  try{
   var selected=SelectedRows();if(selected.Count!=1)throw new Exception("Выберите одно наблюдение.");
   var row=sessions.FirstOrDefault(x=>x.Key==selected[0].Key&&x.Live);
   if(row==null)throw new Exception("Выберите наблюдение. Для разовой проверки используйте обычный экспорт отчёта.");
   var file=dbpath;
   var path=SaveAs("NetReview-"+Stamp(row.Rows.Last()).ToLocalTime().ToString("yyyyMMdd-HHmmss")+"-"+row.Rows.Last().Id+".json","Сеанс наблюдения с IP, маршрутами и контрольными URL|*.json");if(path==null)return;
   Label("Status","Экспорт наблюдения…");await Task.Run(()=>Pack20(file,row).Write(path));
   if(!exit)Label("Status","Сеанс сохранён   •   "+path);
  }catch(Exception ex){if(!exit)Error(ex);}finally{button.IsEnabled=true;}
 }
 async void Support20(){
  var c=Chosen;if(c==null)return;
  try{
   var file=dbpath;var session=sessions.FirstOrDefault(x=>x.Key==c.Session);
   if(session==null||!session.Rows.Any(r=>r.Card!=null&&r.Card.Key==c.Key&&r.Card.Latest>=c.Latest))
    session=await Task.Run(()=>Load19(file).GroupBy(Key19).Where(g=>g.Key==c.Session).Select(g=>new SessionRow(g)).FirstOrDefault());
   if(exit)return;
   if(session==null||!session.Rows.Any(r=>r.Card!=null&&r.Card.Key==c.Key&&r.Card.Latest>=c.Latest)){
    var current=cards.Values.Where(x=>x.Session==c.Session&&x.Site==c.Site).OrderBy(x=>x.Start).ToList();
    Report20("Для техподдержки","Неполные данные. Замеры сеанса недоступны в истории.\r\n"+(cfg==null?"":"Заданный интервал "+cfg.Period+" с\r\n")+String.Join("\r\n\r\n",current.Select(x=>x.Support19(x.Mtr19(true)))));return;
   }
   var text=await Task.Run(()=>View20.Views("",Pack20(file,session)).Single(x=>x.Site==c.Site).Support());
   var notes=Cases19(session.Rows).Where(x=>x.Site==c.Site&&x.Interference!=null).OrderBy(x=>x.Start).Select(x=>"Анализ ТСПУ   •   "+x.ReviewDate+"\r\n"+x.Interference.Text()).ToList();
   if(notes.Count>0)text+="\r\n"+String.Join("\r\n\r\n",notes);
   if(!exit)Report20("Для техподдержки • все сбои выбранного сайта за сеанс",text);
  }catch(Exception ex){if(!exit)Error(ex);}
 }
}
