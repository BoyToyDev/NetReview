using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Collections.Generic;
using System.Net;
public partial class App {
 DataGrid CaseGrid{get{return Get<DataGrid>("Timeline");}}
 List<string> caseKeys=new List<string>{""};
 IncidentCard Chosen{get{var x=CaseGrid.SelectedItem as OutageRow;return x==null?null:x.Card;}}
 void PopulateCases(){
  var box=Get<ComboBox>("CaseSession");var keep=pendingSession??caseKeys.ElementAtOrDefault(box.SelectedIndex);pendingSession=null;
  var groups=sessions.Where(x=>x.Сбоев>0).ToList();caseKeys=new[]{""}.Concat(groups.Select(x=>x.Key)).ToList();
  box.ItemsSource=new[]{"Все сеансы"}.Concat(groups.Select(x=>x.Начало+"   "+x.Ресурс)).ToList();
  box.SelectedIndex=Math.Max(0,caseKeys.IndexOf(keep));ShowCases19();
 }
 void ShowCases19(){
  var search=Box("EventFilter").Text.Trim();string k=caseKeys.ElementAtOrDefault(Choice("CaseSession"));
  var list=Cases19(saved).Concat(cards.Values.Where(x=>cfg==null||Data.Full(cfg.Database)==dbpath)).GroupBy(x=>x.Key).Select(g=>g.OrderByDescending(x=>x.Latest).First())
   .Where(x=>(String.IsNullOrEmpty(k)||x.Session==k)&&Period19(x.Start,Choice("CasePeriod"))&&Match(x.Site+" "+x.Stage+" "+x.Address+" "+x.Start.ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss"),search))
   .OrderByDescending(x=>x.Start).Select(x=>new OutageRow{Card=x}).ToList();
  var key=selectedCase;CaseGrid.ItemsSource=list;CaseGrid.SelectedItem=list.FirstOrDefault(x=>x.Card.Key==key)??list.FirstOrDefault();
  Label("EventMode",list.Count==0?"Подтверждённых сбоев по этим условиям нет.":"Сбоев "+list.Count+"   •   время местное   •   ≥ восстановление не подтверждено");
  Display19();
 }
 string pendingSession;
 void GoCase(string session,string key=null){
  pendingSession=session;selectedCase=key;Tab(8);Box("EventFilter").Clear();Get<ComboBox>("CasePeriod").SelectedIndex=0;
  Get<ComboBox>("CaseSession").SelectedIndex=Math.Max(0,caseKeys.IndexOf(session));selectedCase=key;ShowCases19();
 }
 List<Result> Around(IncidentCard c){
  return saved.Where(r=>Key19(r)==c.Session&&r.Target==c.Site).OrderBy(r=>r.Id).ToList();
 }
 string Windows19(IncidentCard c){
  var result=c.Mtr19(true);var rows=Around(c);
  if(c.Failure==null||rows.Count==0)return result;
  Func<DateTime,DateTime,Result> near=(a,b)=>rows.Where(r=>Stamp(r)>=a&&Stamp(r)<=b).OrderBy(r=>Stamp(r)).FirstOrDefault();
  var before=near(c.Start.AddMinutes(-5),c.Start.AddSeconds(-1));
  var after=c.After==null?null:rows.LastOrDefault(r=>Stamp(r)>c.End.AddSeconds(1)&&Stamp(r)<=c.End.AddMinutes(5));
  if(before!=null){before=Full19(before);result+="\r\n\r\nДо сбоя   •   от "+before.Date+"\r\n"+IncidentCard.Delta(before.Route,c.Failure.Route,c.Address,true,before.RouteTotals,c.Failure.RouteTotals);}
  if(after!=null){after=Full19(after);result+="\r\n\r\nПосле восстановления   •   до "+after.Date+"\r\n"+IncidentCard.Delta(c.After.Route,after.Route,c.Address,true,c.After.RouteTotals,after.RouteTotals);}
  return result+"\r\n\r\nОкна до и после — до 5 минут. Пропуски ICMP промежуточного узла сами по себе не означают потери до цели.";
 }
 string Chronology(IncidentCard c){
  var all=Around(c);var first=all.LastOrDefault(r=>Stamp(r)<c.Start.AddSeconds(-1)&&r.Ok);
  var lines=all.Where(r=>Stamp(r)>=c.Start.AddSeconds(-1)&&Stamp(r)<=c.Latest.AddSeconds(1)).Select(Line19);
  return (first==null?"":Line19(first)+"\r\n")+String.Join("\r\n",lines);
 }
 string Overview19(IncidentCard c){
  var prior=Around(c).Where(r=>Stamp(r)<c.Start.AddSeconds(-1)&&r.Ok&&r.TlsMs>=0).Reverse().Take(20).ToList();
  var similar=Cases19(saved).Count(x=>x.Site==c.Site&&x.Stage==c.Stage&&x.Start<c.Start&&x.Start>=c.Start.AddDays(-1));
  string normal=c.Stage=="TLS"&&prior.Count>0?"\r\nОбычно TLS   "+prior.Average(r=>r.TlsMs).ToString("F0")+" мс   •   успешных замеров до сбоя "+prior.Count:"";
  if(similar>0)normal+="\r\nЗа предыдущие сутки на этом этапе уже было сбоев   "+similar;
  string review=c.Interference==null?"":"\r\nАнализ ТСПУ   •   "+Review.Levels[Math.Max(0,Math.Min(4,c.Interference.Level))]+"\r\n"+c.Interference.Reason;
  return c.Brief()+"\r\n\r\n"+c.Comparison()+normal+review+"\r\n"+c.Mtr19(false)+(String.IsNullOrEmpty(c.Control)?"":"\r\n"+c.Control);
 }
 string Technical19(IncidentCard c){
  return (c.Interference==null?"":"Анализ ТСПУ   •   "+c.ReviewDate+"\r\n"+c.Interference.Text()+"\r\n\r\n")+c.FirstError+"\r\n"+c.Changes+"\r\n"+Snapshot.Compare(c.Before,c.Failure,c.After);
 }
 void Display19(){
  var c=Chosen;foreach(string k in new[]{"CopyCard","Support","CaseExport","ToSession"})Get<Button>(k).IsEnabled=c!=null;
  Get<StackPanel>("OverviewPanel").Children.Clear();
  if(c==null){Box("Card").Clear();return;}
  bool same=selectedCase==c.Key;selectedCase=c.Key;
  var m=Choice("CaseMode");string body=m==1?Windows19(c):m==2?Chronology(c):m==3?Technical19(c):Overview19(c);
  if(same)RefreshLog(Box("Card"),body);else Box("Card").Text=body;
  Box("Card").Visibility=m==0?Visibility.Collapsed:Visibility.Visible;
  Get<ScrollViewer>("OverviewScroll").Visibility=m==0?Visibility.Visible:Visibility.Collapsed;
  if(m==0){RenderCard19(c,body);if(!same)Get<ScrollViewer>("OverviewScroll").ScrollToTop();}
 }
 void ExportCase(){
  var c=Chosen;if(c==null)return;
  var dialog=new Microsoft.Win32.SaveFileDialog{FileName="Incident-"+c.Start.ToLocalTime().ToString("yyyyMMdd-HHmmss"),Filter="Краткий отчёт HTML|*.html|Технический отчёт TXT|*.txt|Карточка JSON|*.json"};
  if(dialog.ShowDialog(w)!=true)return;
  string body;
  if(dialog.FilterIndex==1){
   var table=String.Join("",c.Comparison().Split('\n').Take(6).Select(line=>"<tr>"+String.Join("",System.Text.RegularExpressions.Regex.Split(line.Trim(),@"\s{2,}").Select(v=>"<td>"+WebUtility.HtmlEncode(v)+"</td>"))+"</tr>"));
   body="<!doctype html><html lang='ru'><meta charset=utf-8><title>NetReview</title><style>body{font:16px Segoe UI,sans-serif;color:#19324b;margin:4% auto;max-width:950px}table{border-collapse:collapse;width:100%}td{padding:10px;border-bottom:1px solid #d6e2ee}tr:first-child{background:#edf4fd;font-weight:bold}pre{font:inherit;white-space:pre-wrap;line-height:1.6}</style><h2>NetReview · Инцидент</h2><pre>"+WebUtility.HtmlEncode(c.Brief())+"</pre><table>"+table+"</table><pre>"+WebUtility.HtmlEncode(c.Mtr19(false)+"\r\n"+c.Control+(c.Interference==null?"":"\r\nАнализ ТСПУ • "+c.Interference.Text()))+"</pre></html>";
  }else if(dialog.FilterIndex==3)body=Data.Json(c);
  else body=Overview19(c)+"\r\n\r\n"+Windows19(c)+"\r\n\r\n"+Technical19(c)+"\r\n\r\n"+Chronology(c);
  Data.Write(dialog.FileName,body);
 }
 void RenderCard19(IncidentCard c,string body){
  var panel=Get<StackPanel>("OverviewPanel");
  Action<string,string,bool> line=(caption,color,bold)=>{
   var text=new TextBlock{Text=caption,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(4,2,0,2),FontSize=bold?15:14,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal};
   text.SetResourceReference(TextBlock.ForegroundProperty,color);panel.Children.Add(text);};
  var head=c.Brief().Split(new[]{"\r\n"},StringSplitOptions.None);
  for(int i=0;i<head.Length;i++)line(head[i],i==0?"Strong":i==2?"Ink":"Muted",i==0||i==2);
  var table=new System.Windows.Controls.Grid{Margin=new Thickness(0,7,0,6)};
  for(int i=0;i<4;i++)table.ColumnDefinitions.Add(new ColumnDefinition());
  foreach(var row in c.Comparison().Split(new[]{"\r\n"},StringSplitOptions.RemoveEmptyEntries).Take(6)){
   int n=table.RowDefinitions.Count;table.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
   int j=0;
   foreach(var value in System.Text.RegularExpressions.Regex.Split(row.Trim(),@"\s{2,}").Take(4)){
    var text=new TextBlock{Text=value,Padding=new Thickness(8,3,8,3),TextWrapping=TextWrapping.Wrap,FontWeight=n==0||j==0||j==2&&row.StartsWith(c.Stage)?FontWeights.SemiBold:FontWeights.Normal};
    text.SetResourceReference(TextBlock.BackgroundProperty,n==0?"Control":n%2==0?"Canvas":"Panel");
    text.SetResourceReference(TextBlock.ForegroundProperty,j==2&&row.StartsWith(c.Stage)?"Strong":"Ink");
    System.Windows.Controls.Grid.SetRow(text,n);System.Windows.Controls.Grid.SetColumn(text,j++);table.Children.Add(text);
   }
  }
  panel.Children.Add(table);
  var extra=body.Substring(c.Brief().Length).TrimStart().Split(new[]{"\r\n"},StringSplitOptions.RemoveEmptyEntries).Skip(6);
  foreach(var x in extra)line(x,x.StartsWith("MTR")?"Strong":"Ink",x.StartsWith("MTR"));
 }
 void CaseHooks(){
  CaseGrid.SelectionChanged+=(s,e)=>Safe(Display19);
  foreach(var k in new[]{"CaseSession","CasePeriod"})Get<ComboBox>(k).SelectionChanged+=(s,e)=>Safe(ShowCases19);
  Box("EventFilter").TextChanged+=(s,e)=>Safe(ShowCases19);Get<ComboBox>("CaseMode").SelectionChanged+=(s,e)=>Safe(Display19);
  Click("ReloadCases",()=>Reload(true));Click("CopyCard",()=>Clipboard.SetText(Box("Card").Text));
  Click("Support",Support20);
  Click("CaseExport",ExportCase);
  Click("ToSession",()=>{var c=Chosen;if(c!=null){if(!sessions.Any(x=>x.Key==c.Session)){Label("Status","Обновите список после сохранения замера.");Reload(false);return;}Tab(5);Enter19(c.Session);}});
  Click("ToCases",()=>GoCase(SelectedRows()[0].Key));
  Get<TabControl>("Tabs").SelectionChanged+=(s,e)=>{if(e.OriginalSource==s&&Page==8)Reload(false);};
 }
}
