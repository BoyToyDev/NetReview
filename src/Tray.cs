using System;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Windows;
using F=System.Windows.Forms;
public partial class App{
 Dictionary<string,Icon> icons=new Dictionary<string,Icon>();
 [DllImport("user32.dll")]static extern bool DestroyIcon(IntPtr i);
 Icon Dot(Color color){
 using(var image=new Bitmap(32,32)){
 using(var g=Graphics.FromImage(image)){g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
 using(var brush=new SolidBrush(color))g.FillEllipse(brush,1,1,30,30);
 using(var pen=new Pen(Color.White,2.7f))g.DrawLines(pen,new[]{new System.Drawing.Point(4,17),new System.Drawing.Point(10,17),new System.Drawing.Point(14,9),new System.Drawing.Point(18,23),new System.Drawing.Point(22,15),new System.Drawing.Point(28,15)});}
 var h=image.GetHicon();var icon=(Icon)Icon.FromHandle(h).Clone();DestroyIcon(h);return icon;}}
 void Menu(F.ContextMenuStrip m,string label,Action action){m.Items.Add(label,null,(s,e)=>UI(()=>Safe(action)));}
 void SetupTray(){
 icons.Add("gray",Dot(Color.SlateGray));icons.Add("green",Dot(Color.SeaGreen));icons.Add("yellow",Dot(Color.DarkOrange));icons.Add("red",Dot(Color.Firebrick));icons.Add("blue",Dot(Color.RoyalBlue));
 tray=new F.NotifyIcon();IconState("gray","Готово");tray.Visible=true;tray.DoubleClick+=(s,e)=>Show();tray.BalloonTipClicked+=(s,e)=>{Show();Tab(1);};
 var m=new F.ContextMenuStrip();Menu(m,"Открыть NetReview",Show);Menu(m,"Пауза / продолжить",Pause);Menu(m,"Проверить сейчас",Now);Menu(m,"Остановить наблюдение",Stop);m.Items.Add(new F.ToolStripSeparator());
 Menu(m,"Журнал событий",()=>{Show();Tab(1);});Menu(m,"Сохранить отчёт наблюдения",()=>{Show();var current=Current();Export(current==null?null:current.Latest);});Menu(m,"Папка отчётов",()=>{var f=Data.Full(Box("Folder").Text);if(System.IO.Directory.Exists(f))System.Diagnostics.Process.Start("explorer.exe","\""+f+"\"");else Show();});
 Menu(m,"Тишина на час / вернуть звук и уведомления",()=>{quiet=quiet>DateTime.Now?DateTime.MinValue:DateTime.Now.AddHours(1);Label("Status",quiet>DateTime.Now?"Уведомления отключены на час":"Уведомления включены");});
 m.Items.Add(new F.ToolStripSeparator());Menu(m,"Выход",()=>{exit=true;w.Close();});tray.ContextMenuStrip=m;
 }
 void Show(){w.Show();w.WindowState=WindowState.Normal;w.Activate();}
 void Hide(){w.Hide();}
 void IconState(string color,string msg){tray.Icon=icons[color];var s="NetReview • "+msg;tray.Text=s.Substring(0,Math.Min(63,s.Length));}
 void UpdateIcon(){
 var t=targets.OrderByDescending(x=>x.Detector.Down?3:x.Poor?2:x.Latest!=null&&!x.Latest.Ok?1:0).First();
 var r=t.Latest;if(r==null)return;
 IconState(t.Detector.Down?"red":(t.Poor||!r.Ok?"yellow":"green"),t.U.Host+" "+(t.Detector.Down?"Сбой":r.State)+" "+r.Code+" "+r.Ms+" мс");}
 void Notify(string title,string body){if(!On("Notify")||quiet>DateTime.Now)return;
 tray.ShowBalloonTip(6000,title,body==""?"NetReview":body,F.ToolTipIcon.None);if(On("Sound"))System.Media.SystemSounds.Exclamation.Play();}
}

