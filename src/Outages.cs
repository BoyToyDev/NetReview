using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

public partial class App {
 public sealed class OutageRow {
  public IncidentCard Card;
  public string Начало { get {return Card.Start.ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss");} }
  public string Сайт { get {return Card.Site;} }
  public string Длительность { get {
   bool closed=Card.End!=default(DateTime);
   return (closed?"":"≥ ")+Incident.Duration((closed?Card.End:Card.Latest)-Card.Start);
  } }
  public string Восстановление { get {return Card.End==default(DateTime)?"Не подтверждено":Card.End.ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss");} }
  public string Этап { get {return Card.Stage;} }
  public int Ошибок { get {return Card.Failed;} }
  public string IP { get {return Card.Address;} }
 }
 static List<OutageRow> ReadOutages(string file){
  var incidents=new Dictionary<string,IncidentCard>();
  if(File.Exists(file))using(var db=new Store(file)){
   long before=long.MaxValue;
   while(true){
    var batch=db.Run("SELECT id,body FROM netreview WHERE id<"+before+" AND instr(body,'\"Card\":{')>0 ORDER BY id DESC LIMIT 128");
    foreach(var r in batch){
     var c=r.Card;if(c==null||String.IsNullOrWhiteSpace(c.Key))continue;
     IncidentCard previous;
     if(!incidents.TryGetValue(c.Key,out previous)||c.Latest>previous.Latest)incidents[c.Key]=c;
    }
    if(batch.Count<128)break;
    before=batch.Last().Id;
   }
  }
  return incidents.Values.OrderByDescending(x=>x.Start).Select(x=>new OutageRow{Card=x}).ToList();
 }
 async void Outages(){
  var btn=Get<Button>("Outages");btn.IsEnabled=false;
  try{
   var file=dbpath;var rows=await Task.Run(()=>ReadOutages(file));if(exit)return;
   var d=new Window{Owner=w,Title="NetReview   •   История сбоев",WindowStartupLocation=WindowStartupLocation.CenterOwner,Width=Math.Min(1080,SystemParameters.WorkArea.Width),Height=Math.Min(700,SystemParameters.WorkArea.Height),MinWidth=630,MinHeight=430,Background=PaintKey("Canvas"),Foreground=PaintKey("Ink"),FontFamily=new FontFamily("Segoe UI"),FontSize=14,Icon=w.Icon};
   var panel=new DockPanel{Margin=new Thickness(18)};
   var heading=new TextBlock{FontSize=21,FontWeight=FontWeights.SemiBold,Text="Сбои за всё время   •   "+rows.Count};
   var filter=new TextBox{Padding=new Thickness(6),Margin=new Thickness(0,8,0,10),ToolTip="Поиск по дате, сайту, IP и этапу"};
   var help=new TextBlock{Text=rows.Count==0?"Подтверждённых сбоев в этой базе пока нет.":"От первой ошибки до подтверждения восстановления. Знак ≥ показывает интервал до последнего записанного замера.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,6,0,0)};
   foreach(var obj in new UIElement[]{heading,help,filter}){DockPanel.SetDock(obj,Dock.Top);panel.Children.Add(obj);}
   var grid=new DataGrid{AutoGenerateColumns=true,IsReadOnly=true,SelectionMode=DataGridSelectionMode.Single,RowHeight=29,HeadersVisibility=DataGridHeadersVisibility.Column,CanUserSortColumns=false};
   var details=new TextBox{Padding=new Thickness(10),IsReadOnly=true,FontFamily=new FontFamily("Consolas"),Background=PaintKey("Panel"),Foreground=d.Foreground,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto};
   var body=new Grid();body.RowDefinitions.Add(new RowDefinition());body.RowDefinitions.Add(new RowDefinition{Height=new GridLength(6)});body.RowDefinitions.Add(new RowDefinition());
   var split=new GridSplitter{HorizontalAlignment=HorizontalAlignment.Stretch,Background=PaintKey("Line")};
   System.Windows.Controls.Grid.SetRow(split,1);System.Windows.Controls.Grid.SetRow(details,2);
   body.Children.Add(grid);body.Children.Add(split);body.Children.Add(details);panel.Children.Add(body);
   grid.SelectionChanged+=(s,e)=>{var row=grid.SelectedItem as OutageRow;details.Text=row==null?"":row.Card.Text();};
   Action show=()=>{var q=filter.Text.Trim();grid.ItemsSource=rows.Where(r=>(r.Начало+" "+r.Сайт+" "+r.IP+" "+r.Этап+" "+r.Восстановление).IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0).ToList();if(grid.Items.Count>0)grid.SelectedIndex=0;};
   filter.TextChanged+=(s,e)=>show();show();d.Content=panel;d.ShowDialog();
  }catch(Exception e){Error(e);}finally{btn.IsEnabled=true;}
 }
}
