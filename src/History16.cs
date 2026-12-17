using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

public partial class App {
 static string HistoryStats(IEnumerable<Result> source){
  var all=source.ToList();
  if(all.Count==0)return "Нет измерений по заданным условиям.";
  var sb=new StringBuilder();
  var measured=all.Where(r=>r.Known&&r.WebRequested).ToList();
  sb.AppendLine("Проверки сайта   "+measured.Count+"    •    исключено "+(all.Count-measured.Count)+" без HTTP-проверки или с неопределённым исходом");
  sb.AppendLine("Доля успехов рассчитана по замерам. Она не показывает долю времени в сети.");
  if(measured.Count==0)return sb.ToString();
  foreach(var site in measured.GroupBy(r=>r.Target).OrderBy(x=>x.Key)){
   sb.AppendLine().AppendLine(Explain.Header(site.Key));
   foreach(var network in site.GroupBy(r=>String.IsNullOrWhiteSpace(r.External)?"Внешняя сеть не записана":r.External).OrderByDescending(x=>x.Count())){
    var count=network.Count();var ok=network.Count(r=>r.Ok);
    sb.AppendLine(network.Key);
    sb.AppendFormat("Успешно {0} из {1} ({2:P1})    •    ошибок {3}\r\n",ok,count,(double)ok/count,count-ok);
    var failed=network.Where(r=>!r.Ok).GroupBy(r=>String.IsNullOrWhiteSpace(r.Stage)?"Не указан":r.Stage).OrderByDescending(x=>x.Count()).Select(x=>x.Key+" × "+x.Count());
    if(ok<count)sb.AppendLine("Этапы сбоев   "+String.Join("   •   ",failed));
    var ms=network.Where(r=>r.Ok&&r.Stage=="HTTP"&&r.Ms>=0).Select(r=>r.Ms).OrderBy(v=>v).ToArray();
    if(ms.Length>0){
     double median=(ms[(ms.Length-1)/2]+(double)ms[ms.Length/2])/2;
     sb.AppendFormat("HTTP до заголовков   медиана {0:0.#} мс   •   P95 {1} мс   •   замеров {2}\r\n",median,ms[(int)Math.Ceiling(ms.Length*.95)-1],ms.Length);
    }
    var addresses=network.Select(r=>r.Ip).Where(x=>!String.IsNullOrWhiteSpace(x)).Distinct().ToList();
    if(addresses.Count>0)sb.AppendLine("IP сайта   "+String.Join(", ",addresses.Take(8))+(addresses.Count>8?" …":""));
    sb.AppendLine();
   }
  }
  return sb.ToString();
 }
 void ShowStats(){
  if(opened!=dbpath)Refresh();
  var rows=Grid.SelectedItems.Count>0?Grid.SelectedItems.Cast<SessionRow>():Grid.Items.Cast<SessionRow>();
  var ids=new HashSet<long>(rows.SelectMany(x=>x.Rows).Select(x=>x.Id));
  if(ids.Count==0)throw new Exception("Нет записей. Включите запись в историю или измените поиск.");
  string text=HistoryStats(saved.Where(x=>ids.Contains(x.Id)));
  Report20("Сводка по сайтам и сетям",text);
 }
 void Report20(string heading,string text){
  var d=new Window{Owner=w,Title="NetReview  •  "+heading,Width=Math.Min(w.ActualWidth,920),Height=Math.Min(w.ActualHeight,640),MinWidth=540,MinHeight=340,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=(Brush)w.FindResource("Panel"),Foreground=(Brush)w.FindResource("Ink")};
  var panel=new DockPanel{Margin=new Thickness(16)};
  var header=new TextBlock{Text=heading,FontSize=18,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,10)};
  DockPanel.SetDock(header,Dock.Top);panel.Children.Add(header);
  var actions=new WrapPanel{Margin=new Thickness(0,10,0,0)};DockPanel.SetDock(actions,Dock.Bottom);panel.Children.Add(actions);
  Action<string,Action> add=(title,act)=>{var button=new Button{Content=title,Padding=new Thickness(14,6,14,6),Margin=new Thickness(0,0,8,0)};button.Click+=(s,e)=>Safe(act);actions.Children.Add(button);};
  add("Копировать",()=>Clipboard.SetText(text));
  add("Сохранить TXT…",()=>{var save=new SaveFileDialog{FileName="NetReview-summary.txt",Filter="Текст|*.txt"};if(save.ShowDialog(d)==true)Data.Write(save.FileName,text);});
  add("Сохранить HTML…",()=>{var save=new SaveFileDialog{FileName="NetReview-summary.html",Filter="HTML|*.html"};if(save.ShowDialog(d)==true)Data.Write(save.FileName,Html20(heading,text,null));});
  add("Закрыть",()=>d.Close());
  panel.Children.Add(new TextBox{IsReadOnly=true,Text=text,FontFamily=new FontFamily("Consolas"),FontSize=14,TextWrapping=TextWrapping.Wrap,Padding=new Thickness(12),VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Background=(Brush)w.FindResource("Canvas"),Foreground=d.Foreground});
  d.Content=panel;d.ShowDialog();
 }
 static void Tests16(){
  var list=Enumerable.Range(1,20).Select(i=>new Result{Target="example.org",External="AS1",WebRequested=true,Stage="HTTP",Known=true,Ok=true,Ms=i}).ToList();
  list.Add(new Result{Target="example.org",External="AS1",WebRequested=true,Stage="TLS",Known=true});
  list.Add(new Result{Target="example.org",External="AS2",WebRequested=true,Stage="DNS",Known=true});
  list.Add(new Result{Target="example.org",Known=true,Ok=true});
  list.Add(new Result{WebRequested=true,Known=false});
  var text=HistoryStats(list);
  foreach(var part in new[]{"исключено 2","20 из 21","0 из 1","TLS × 1","DNS × 1","P95 19 мс","AS2"})if(!text.Contains(part))throw new Exception("History stats "+part);
 }
}
