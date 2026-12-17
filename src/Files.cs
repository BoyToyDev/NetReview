using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Threading.Tasks;
using System.Diagnostics;
using F=System.Windows.Forms;
using D=Microsoft.Win32;
public partial class App {
 DataGrid Grid{get{return Get<DataGrid>("Grid");}}
 void Delete(bool all){if(!File.Exists(dbpath))return;if(side!=null||stop!=null)throw new Exception("Сначала остановите наблюдение.");
 if(opened!=dbpath)throw new Exception("Обновите историю.");
 string where=all?"":" WHERE id IN ("+String.Join(",",SelectedRows().SelectMany(x=>x.Rows).Select(r=>r.Id))+")";
 if(MessageBox.Show(w,(all?"Удалить ВСЕ записи, включая скрытые фильтром?":"Удалить выбранные строки со всеми входящими замерами?")+"\n"+dbpath+"\nОтдельные отчёты и дампы останутся на диске.","Очистка истории",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
 using(var db=new Store(dbpath)){db.Run("DELETE FROM netreview"+where);if(all)db.Run("VACUUM");}cards.Clear();Refresh();}
 string Open(string filter){var d=new D.OpenFileDialog{Filter=filter};return d.ShowDialog(w)==true?d.FileName:null;}
 string SaveAs(string file,string filter){var d=new D.SaveFileDialog{FileName=file,Filter=filter,OverwritePrompt=true};return d.ShowDialog(w)==true?d.FileName:null;}
 static string ReportName(Result r){return DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss-fff")+"_"+String.Join("_",new Uri(r.Target).Host.Split(Path.GetInvalidFileNameChars()));}
 void WriteReport(Result r,Options o){var fn=Data.Full(Path.Combine(o.Folder,ReportName(r)+"."+o.Format.ToLowerInvariant()));if(File.Exists(fn))fn=Path.ChangeExtension(fn,Guid.NewGuid().ToString("N")+"."+o.Format.ToLowerInvariant());Data.Write(fn,Data.Export(r,o.Format));}
 void Export(Result r){if(r==null)throw new Exception("Пока нет результатов.");
 string folder=Data.Full(Box("Folder").Text);Directory.CreateDirectory(folder);
 var d=new D.SaveFileDialog{InitialDirectory=folder,FileName=ReportName(r),Filter="HTML|*.html|JSON|*.json|TXT|*.txt|CSV|*.csv",FilterIndex=Get<ComboBox>("Format").SelectedIndex+1};if(d.ShowDialog(w)==true){Data.Write(d.FileName,Data.Export(r,new[]{"HTML","JSON","TXT","CSV"}[d.FilterIndex-1]));Label("Status","Сохранено   "+d.FileName);}}
 void OpenRecord(Result r){if(stop!=null||side!=null){Box("Preview").Text=r.Report();return;}last=r;ShowReview(r,null);ColorResult(r);Box("Details").Text=r.Report();Box("Mtr").Text=r.Route;Label("Summary","Из истории   ·   "+r.Date);Tab(0);}
 void Browse(string name,string url){Click(name,()=>Process.Start(new ProcessStartInfo(url){UseShellExecute=true}));}
 void Files(){
 Click("Save",()=>{if(last==null)throw new Exception("Нет результата.");using(var db=new Store(dbpath))SaveMeasurement(db,last,On("ReviewKeep"));Label("Status","Записано в историю");});
 Click("Export",()=>Export(last));Click("Copy",()=>Clipboard.SetText(Box("Details").Text));
 Click("History",()=>Tab(5));Click("Refresh",()=>Reload(true));Click("HistoryStats",ShowStats);Click("Outages",()=>Tab(8));Click("Delete",()=>Delete(false));Click("Clear",()=>Delete(true));
 Get<TabControl>("Tabs").SelectionChanged+=(s,e)=>{if(e.OriginalSource==s&&Get<TabControl>("Tabs").SelectedIndex==5)Reload(false);};
 Box("Search").TextChanged+=(s,e)=>FilterHistory();
 Click("View",View19);Grid.MouseDoubleClick+=(s,e)=>Safe(View19);
 Click("Again",()=>{var r=Selected().First();if(!String.IsNullOrEmpty(r.Profile)){var o=Data.Read<Options>(r.Profile);o.Database=Box("Database").Text;o.Folder=Box("Folder").Text;o.Auto=false;o.Db=false;o.Ip=false;Apply(o);}Box("Target").Text=r.Target;Tab(0);Label("Status","Проверьте параметры и нажмите «Начать»");});
 Click("HistoryExport",Export19);
 Click("Import",()=>{var f=Open("Отчёт JSON|*.json");if(f==null)return;var r=Data.Read<Result>(File.ReadAllText(f));if(r==null||String.IsNullOrEmpty(r.Date)||String.IsNullOrEmpty(r.Target))throw new Exception("Нет данных отчёта.");r.Target=Probe.Parse(r.Target).GetLeftPart(UriPartial.Path);r.Profile="";r.Session=Guid.NewGuid().ToString("N");if(r.Card!=null){r.Card.Key=Guid.NewGuid().ToString("N");r.Card.Session=r.Session;}using(var db=new Store(dbpath))db.Save(r);Refresh();});
 Click("Compare",()=>{var a=SelectedRows();if(a.Count<2)throw new Exception("Выделите несколько строк с Ctrl.");Box("Details").Text="Начало / ресурс / режим / замеры / сбои / успех / сеть\r\n\r\n"+String.Join("\r\n\r\n",a.Select(r=>String.Join("   ·   ",r.Начало,r.Ресурс,r.Режим,r.Замеров,r.Сбоев,r.Успех,r.Сеть)));Label("Summary","Сравнение измерений   ·   "+a.Count);last=null;Tab(0);});
 Click("Comment",()=>{var r=Selected().First();var dialog=new Window{Title="Комментарий",Owner=w,Width=470,Height=180,WindowStartupLocation=WindowStartupLocation.CenterOwner};var panel=new DockPanel{Margin=new Thickness(12)};var save=new Button{Content="Сохранить",Height=35};var box=new TextBox{Text=r.Comment,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap};save.Click+=(s,e)=>dialog.DialogResult=true;DockPanel.SetDock(save,Dock.Bottom);panel.Children.Add(save);panel.Children.Add(box);dialog.Content=panel;if(dialog.ShowDialog()==true){r.Comment=box.Text;using(var db=new Store(dbpath))db.Run("UPDATE netreview SET body='"+Data.Json(r).Replace("'","''")+"' WHERE id="+r.Id);Refresh();}});
 Click("Backup",()=>{if(!File.Exists(dbpath))throw new Exception("Нет базы.");var f=SaveAs("NetReview-backup.db","SQLite|*.db");if(f!=null)File.Copy(dbpath,f,false);});
 Click("Compact",()=>{if(File.Exists(dbpath)){using(var db=new Store(dbpath))db.Run("VACUUM");Refresh();}});
 Click("ChooseFolder",()=>{using(var f=new F.FolderBrowserDialog())if(f.ShowDialog()==F.DialogResult.OK)Box("Folder").Text=f.SelectedPath;});
 Click("ChooseDb",()=>{var d=new D.OpenFileDialog{Filter="База NetReview|*.db",CheckFileExists=false};if(d.ShowDialog(w)==true)Box("Database").Text=d.FileName;});
 Click("WriteProfile",()=>{var f=SaveAs("Profile.json","Профиль|*.json");if(f!=null){var o=Read();o.Target=String.Join("; ",o.Target.Split(';').Select(t=>Probe.Parse(t).GetLeftPart(UriPartial.Path)));Data.Write(f,Data.Json(o));}});
 Click("LoadProfile",()=>{var f=Open("Профиль|*.json");if(f!=null){var o=Data.Read<Options>(File.ReadAllText(f));o.Folder=Box("Folder").Text;o.Database=Box("Database").Text;o.Db=o.Auto=o.Ip=false;Apply(o);Tab(0);}});
 Click("TestNote",()=>Notify("NetReview","Уведомления работают"));
 Click("OpenPcap",()=>{var f=Open("Дамп|*.pcap;*.pcapng;*.cap");if(f!=null)Box("A").Text=f;});
 Click("OpenPcap2",()=>{var f=Open("Дамп|*.pcap;*.pcapng;*.cap");if(f!=null)Box("B").Text=f;});
 Click("UseTarget",()=>Box("Filter").Text=Probe.Parse(Box("Target").Text.Split(';')[0]).DnsSafeHost);
 Click("Analyze",Analyze);Click("SavePcap",()=>{var f=SaveAs("TCP.txt","Текст|*.txt");if(f!=null)Data.Write(f,Box("Pcap").Text);});
 Browse("Fx","https://dotnet.microsoft.com/en-us/download/dotnet-framework/net48");Browse("Npcap","https://npcap.com/#download");Browse("Wireshark","https://www.wireshark.org/download.html");Browse("DumpLink","https://www.wireshark.org/download.html");
 Label("Framework","Установлен");Label("SQLite",Has("winsqlite3.dll"));Label("Shark",File.Exists(Path.Combine(Path.GetDirectoryName(Dumpcap),"Wireshark.exe"))?"Установлен":"Не найден");Label("Dumpcap",File.Exists(Dumpcap)?"Установлен":"Не найден");Label("Driver",Has(@"Npcap\wpcap.dll"));
 }
 string Has(string file){return File.Exists(Path.Combine(Environment.SystemDirectory,file))?"обнаружен":"не найден";}
 void Analyze(){Analyze(false);}
 async void Analyze(bool fresh){
 if(reading||standalone||recording&&!fresh)return;
 var a=Box("A").Text.Trim('"',' ');var b=Box("B").Text.Trim('"',' ');var filter=Box("Filter").Text.Trim();bool subs=On("Subs");
 if(a==""){Label("CaptureNote","Выберите файл A.");return;}
 reading=true;LockWire();Box("Pcap").Text="Чтение…";
 if(!fresh){ownFlow=null;WireRefresh(new List<WireFlow>(),"Чтение файла…");}
 var dump=new Dump();var second=new Dump();
 try{
  string body=await Task.Run(()=>{
   string first=dump.Read(a,filter,subs);if(b=="")return first;
   string next=second.Read(b,filter,subs);
   return Evidence.Pairs(dump.Flows,second.Flows)+"\r\nСРАВНЕНИЕ   A / B\r\n"+String.Join("\r\n",first.Split('\n').Take(3))+"\r\n"+String.Join("\r\n",next.Split('\n').Take(3))+"\r\n\r\n"+first+"\r\n\r\n"+next;
  });
  if(exit)return;
  var flows=dump.Flows;foreach(var f in flows)f.Source="A";
  foreach(var f in second.Flows)f.Source="B";flows.AddRange(second.Flows);

  if(fresh&&ownFlow!=null)flows.Add(ownFlow);
  Box("Pcap").Text=body;
  var mode=(b==""?"Файл A":"Файлы A и B")+"   •   "+(dump.FrameCount+second.FrameCount)+" кадров   •   выберите соединение";
  WireRefresh(flows,flows.Count==0?"Совпадений нет. Проверьте фильтр и полноту захвата.":mode);
  if(flows.Count>0&&(!fresh||wireWindow!=null))WireOpen();
  Label("CaptureNote",fresh?captureStatus+"   •   кадров "+dump.FrameCount:mode);
 }catch(Exception e){Box("Pcap").Text=e.GetBaseException().Message;WireRefresh(new List<WireFlow>(),Box("Pcap").Text);}
 finally{reading=false;LockWire();}
 }
}
