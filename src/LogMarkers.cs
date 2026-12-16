using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

// A margin marker preserves native text selection, wrapping and scrolling.
class LogMarkers : Adorner {
 readonly TextBox log;
 public LogMarkers(TextBox box):base(box){
  log=box;IsHitTestVisible=false;ClipToBounds=true;
  log.TextChanged+=(s,e)=>InvalidateVisual();
  log.AddHandler(ScrollViewer.ScrollChangedEvent,new ScrollChangedEventHandler((s,e)=>InvalidateVisual()));
 }
 protected override void OnRender(DrawingContext dc){
  if(!log.IsArrangeValid||log.LineCount<1)return;
  int first=log.GetFirstVisibleLineIndex(),last=log.GetLastVisibleLineIndex();
  if(first<0)return;
  for(int i=first;i<=last&&i<log.LineCount;i++){
   string line=log.GetLineText(i).ToLowerInvariant();
   Brush color=null;
   if(line.Contains("ошибка")||line.Contains("тайм-аут")||line.Contains("сбой этапа")||line.Contains("срок истёк")||line.Contains("сбой с ")||line.Contains("нет ответа за")||line.Contains("превышено время"))color=Brushes.IndianRed;
   else if(line.Contains("мало данных")||line.Contains("нет ответа")||line.Contains("менее 30 дней")||line.Contains("ухудшение")||line.Contains("нет данных"))color=Brushes.DarkOrange;
   else if(line.Contains("успешно")||line.Contains("подключено за")||line.Contains("восстановлена")||line.Contains("цепочка подтверждены"))color=Brushes.SeaGreen;
   if(color==null)continue;
   var rect=log.GetRectFromCharacterIndex(log.GetCharacterIndexFromLineIndex(i));
   if(!rect.IsEmpty)dc.DrawRoundedRectangle(color,null,new Rect(4,rect.Top,4,rect.Height),2,2);
  }
 }
}
