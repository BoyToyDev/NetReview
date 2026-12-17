using System;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Globalization;
using System.Net;

public partial class App {
 string comparisonText="";
 List<View20> networks20=new List<View20>();
 class Strip20 {
  public double Offset,Width;public int Status;public string Hint;
 }
 static IEnumerable<Strip20> Bars20(View20 v,DateTime first,DateTime end){
  double total=Math.Max(1,(end-first).TotalSeconds);
  int width=400;
  foreach(var g in v.Data.GroupBy(r=>Math.Min(width-1,(int)((r.At-first).TotalSeconds*width/total)))){
   var item=g.First();var last=g.Last();int bad=g.Count(x=>x.Known&&!x.Ok);
   double start=(item.At-first).TotalSeconds;
   double stop=Math.Min(total,(last.At-first).TotalSeconds+Math.Max(1,last.Period));
   yield return new Strip20{Offset=Math.Min(0.9975,start/total),Width=Math.Max(1.0/width,(stop-start)/total),Status=bad>0?2:g.All(x=>x.Ok)?1:0,
    Hint=v.Source+"   "+View20.Time(item.At)+"   •   "+(bad>0?View20.Reasons(g.Where(x=>x.Known&&!x.Ok)):g.All(x=>x.Ok)?"успешно":"нет оценки")};
  }
 }
 static DateTime End20(View20 v){var r=v.Data.Last();return r.At.AddSeconds(Math.Max(1,r.Period));}
 void NetworkGraph20(){
  var canvas=Get<Canvas>("CompareTime");canvas.Children.Clear();double width=canvas.ActualWidth;int n=networks20.Count;
  canvas.Height=n==0?0:22*n+22;if(n==0||width<1)return;
  var from=networks20.Min(x=>x.Data.First().At);var until=networks20.Max(v=>End20(v));
  for(int k=0;k<n;k++){
   var row=networks20[k];
   foreach(var stripe in Bars20(row,from,until)){
    var bar=new System.Windows.Shapes.Rectangle{Width=Math.Max(1,Math.Min(1-stripe.Offset,stripe.Width)*width),Height=15,Fill=stripe.Status==2?Brushes.IndianRed:stripe.Status==1?Brushes.Teal:Brushes.SlateGray,ToolTip=stripe.Hint};
    Canvas.SetLeft(bar,width*stripe.Offset);Canvas.SetTop(bar,3+k*22);canvas.Children.Add(bar);
   }
  }
  Axis20(canvas,from,until);
 }
 static string Html20(string title,string text,List<View20> views){
  Func<string,string> h=s=>WebUtility.HtmlEncode(s??"");
  var b=new StringBuilder("<!doctype html><html lang='ru'><meta charset='utf-8'><meta name='viewport' content='width=device-width,initial-scale=1'><title>"+h(title)+"</title><style>body{margin:3% auto;max-width:1080px;color:#152942;padding:0 20px;font:15px/1.6 'Segoe UI',sans-serif}h2{color:#234bb3}pre{white-space:pre-wrap;overflow-wrap:anywhere;font:inherit}section{background:#eaeef4;height:15px;position:relative;overflow:hidden;margin:4px 0 8px}i{position:absolute;height:100%;print-color-adjust:exact}small{color:#475773}</style><h2>NetReview · "+h(title)+"</h2>");
  if(views!=null&&views.Count>0){
   var from=views.Min(x=>x.Data.First().At);var until=views.Max(v=>End20(v));
   b.Append("<p>"+h(View20.Range(from,until))+"<br><small>Зелёный — успех, красный — ошибка. Пробелы — нет измерений. Ширина полосы соответствует интервалу проверки.</small></p>");
   foreach(var v in views){
    b.Append("<strong>"+h(v.Source)+"</strong> "+h(v.Site)+"<section>");
    foreach(var s in Bars20(v,from,until))b.AppendFormat(CultureInfo.InvariantCulture,"<i title='{0}' style='left:{1:F4}%;width:{2:F4}%;background:{3}'></i>",h(s.Hint),s.Offset*100,s.Width*100,s.Status==2?"#c54144":s.Status==1?"#00857e":"#738192");
    b.Append("</section>");
   }
  }
  return b.Append("<pre>"+h(text)+"</pre></html>").ToString();
 }
 void CrossMode20(){
  int mode=Choice("CompareView");var output=Box("Cross");
  if(networks20.Count==0||mode==2)output.Text=comparisonText;
  else if(mode==1)output.Text=String.Join("\r\n",networks20.Select(v=>v.Overview()));
  else{
   int index=comparisonText.IndexOf("━━━  Совпадения",StringComparison.Ordinal);
   output.Text=index>=0?comparisonText.Substring(index):comparisonText;
  }
  output.ScrollToHome();
 }
 void Heat20(StackPanel panel,List<Result> rows){
  panel.Children.Add(new TextBlock{Text="Местное время  ·  зелёный — без ошибок, оранжевый — часть, красный — все  ·  серый — нет данных",FontSize=12,Margin=new Thickness(0,0,0,4)});
  var labels=new StackPanel{Orientation=Orientation.Horizontal};labels.Children.Add(new TextBlock{Width=94});
  for(int i=0;i<24;i++)labels.Children.Add(new TextBlock{Text=i.ToString("00"),Width=26,TextAlignment=TextAlignment.Center,FontSize=11});
  panel.Children.Add(labels);
  foreach(var day in rows.Where(r=>r.Known&&Stamp(r)!=DateTime.MinValue).GroupBy(r=>Stamp(r).ToLocalTime().Date).OrderByDescending(g=>g.Key)){
   var hours=day.ToLookup(r=>Stamp(r).ToLocalTime().Hour);
   var line=new StackPanel{Orientation=Orientation.Horizontal};line.Children.Add(new TextBlock{Text=day.Key.ToString("dd.MM.yyyy"),Width=94});
   for(int i=0;i<24;i++){
    int count=hours[i].Count(),bad=hours[i].Count(r=>!r.Ok);
    line.Children.Add(new System.Windows.Shapes.Rectangle{Width=24,Height=19,Margin=new Thickness(1),Fill=count==0?Brushes.LightSlateGray:bad==0?Brushes.Teal:bad==count?Brushes.IndianRed:Brushes.DarkOrange,
      ToolTip=day.Key.AddHours(i).ToString("dd.MM.yyyy HH:mm")+"   •   "+(count==0?"нет измерений":"ошибок "+bad+" из "+count)});
   }
   panel.Children.Add(line);
  }
 }
 void Stage20(Result r){
  var display=Get<DataGrid>("Stages");bool overview=Choice("CheckView")==1&&r!=null;
  display.Visibility=overview?Visibility.Visible:Visibility.Collapsed;
  Box("Details").Visibility=overview?Visibility.Collapsed:Visibility.Visible;
  if(!overview)return;
  var rows=new List<object>();
  Action<string,int,string> add=(stage,ms,info)=>rows.Add(new{Этап=stage,Время=ms<0?"—":ms+" мс",Результат=info});
  Func<string,string> missing=stage=>r.Stage==stage&&!r.Ok?(r.ErrorKind=="TimedOut"?"Тайм-аут":r.ErrorKind):"Нет измерения";
  add("DNS",r.DnsMs,r.LiteralIp?"Задан IP":String.IsNullOrEmpty(r.Ip)?missing("DNS"):r.Ip);
  if(r.PingSent>0)add("Ping",r.Avg,"Ответов "+r.PingReceived+" из "+r.PingSent);
  add("TCP",r.TcpMs,r.TcpConnected?"Подключено":missing("TCP"));
  if(r.TlsRequested)add("TLS",r.TlsMs,r.TlsConnected?"Согласовано":missing("TLS"));
  if(r.WebRequested){
   add("HTTP",String.IsNullOrEmpty(r.Code)?-1:r.Ms,!String.IsNullOrEmpty(r.Code)?"HTTP "+r.Code:r.Stage=="HTTP"?missing("HTTP"):"Запрос пропущен");
   if(r.BodyStarted)add("Чтение ответа",r.BodyMs,r.BodyBytes+" Б"+(r.BodyComplete?"":" • прервано"));
  }
  if(r.ControlTotal>0)add("Контроль",-1,"Успешных ответов "+r.ControlOk+" из "+r.ControlTotal);
  if(!String.IsNullOrWhiteSpace(r.Route))add("MTR",-1,r.Route.Split('\n')[0].Trim());
  display.ItemsSource=rows;
 }
 void CheckBegin20(){
  Get<ComboBox>("CheckView").SelectedIndex=0;Get<ComboBox>("CheckView").IsEnabled=false;Stage20(null);
 }
 void CheckEnd20(Result r){
  Get<ComboBox>("CheckView").IsEnabled=r!=null;Stage20(r);
 }
}
