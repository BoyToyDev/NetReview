using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Text;
using System.Runtime.InteropServices;
using System.ServiceProcess;
using System.Windows;
using System.Windows.Controls;
using System.Security.Principal;

// PktMon on Windows 10 has one shared filter list. Never join a loaded driver.
static class WindowsCapture
{
    public static readonly string Program=Path.Combine(Environment.SystemDirectory,"pktmon.exe");
    [DllImport("kernel32.dll")] static extern uint GetOEMCP();
    static string Command(string args,string directory){
        var info=new ProcessStartInfo(Program,args){
            UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=directory,
            RedirectStandardOutput=true,RedirectStandardError=true,
            StandardOutputEncoding=Encoding.GetEncoding((int)GetOEMCP()),
            StandardErrorEncoding=Encoding.GetEncoding((int)GetOEMCP())};
        using(var proc=Process.Start(info)){
            var stdout=proc.StandardOutput.ReadToEndAsync();var stderr=proc.StandardError.ReadToEndAsync();
            if(!proc.WaitForExit(30000))throw new System.TimeoutException("PktMon не завершил операцию за 30 с.");
            string text=stdout.Result+"\n"+stderr.Result;
            if(proc.ExitCode!=0)throw new InvalidOperationException(text.Trim());
            return text.Trim();
        }
    }
    public static string Folder(Guid id){return Path.Combine(Path.GetTempPath(),"NetReview-"+id.ToString("N"));}
    public static string EventName(Guid id,string name){return @"Local\NetReview-"+id.ToString("N")+name;}
    public static int Run(string[] args){
        Guid id;IPAddress addr;int seconds;
        if(args.Length!=4||!Guid.TryParseExact(args[1],"N",out id)||!IPAddress.TryParse(args[2],out addr)||
           !int.TryParse(args[3],out seconds)||seconds<5||seconds>120)return 2;
        try{
            if(!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator))
                throw new Exception("Для режима PktMon требуется подтверждение администратора.");
            using(var done=EventWaitHandle.OpenExisting(EventName(id,"stop")))
            using(var ready=EventWaitHandle.OpenExisting(EventName(id,"ready")))
            using(var svc=new ServiceController("PktMon")){
                if(svc.Status!=ServiceControllerStatus.Stopped)
                    throw new Exception("Драйвер PktMon уже загружен. Чтобы сохранить чужие фильтры и сеансы, запись не начата. Выберите dumpcap.");
                if(MessageBox.Show("Записать заголовки TCP/443 для "+addr+" на сетевых адаптерах Windows? Длительность до "+seconds+
                    " с. PktMon использует общий драйвер. Во время записи не запускайте другие сеансы PktMon.",
                    "NetReview • Windows Packet Monitor",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return 3;
                if(done.WaitOne(0))return 3;
                var dir=Folder(id);
                if(Directory.Exists(dir))throw new Exception("Временная папка уже существует.");
                Directory.CreateDirectory(dir);
                string tag="NR"+id.ToString("N").Substring(0,8);
                bool own=false,started=false;
                try{
                    svc.Start();own=true;
                    svc.WaitForStatus(ServiceControllerStatus.Running,TimeSpan.FromSeconds(6));
                    var before=Command("filter list",dir);
                    if(System.Text.RegularExpressions.Regex.IsMatch(before,@"(?m)^\s*\d+[\s.:]"))
                        throw new Exception("Обнаружены фильтры PktMon.");
                    Command("filter add "+tag+" -i "+addr+" -t TCP -p 443",dir);
                    if(!Command("filter list",dir).Contains(tag))throw new Exception("Не удалось подтвердить фильтр PktMon.");
                    Command("start --capture --comp nics --pkt-size 128 --file-name session.etl --file-size 16 --log-mode circular",dir);
                    started=true;ready.Set();done.WaitOne(seconds*1000);
                }finally{
                    if(own){
                        if(started)Command("stop",dir);
                        string filters=Command("filter list",dir);
                        if(filters.Contains(tag)&&!System.Text.RegularExpressions.Regex.IsMatch(filters,@"(?m)^\s*(?:[2-9]|\d{2,})[\s.:]"))
                            Command("unload",dir);
                    }
                }
                Command("etl2pcap session.etl --out session.pcapng",dir);
                return 0;
            }
        }catch(Exception ex){MessageBox.Show(ex.GetBaseException().Message,"NetReview • PktMon",MessageBoxButton.OK,MessageBoxImage.Warning);return 1;}
    }
}

public partial class App
{
    EventWaitHandle windowsStop;
    bool WindowsMode {get{return Get<ComboBox>("Engine").SelectedIndex==1;}}
    void Backend(){
        Get<ComboBox>("Adapter").IsEnabled=!WindowsMode;
        string missing=WindowsMode?(File.Exists(WindowsCapture.Program)?"":"В Windows нет PktMon. Выберите Wireshark с dumpcap и Npcap.") :
          !File.Exists(Dumpcap)?"Нет dumpcap. Выберите Windows PktMon или установите Wireshark (раздел «Компоненты»).":
          Has(@"Npcap\wpcap.dll")=="не найден"?"Не найден Npcap. Можно использовать PktMon. Ссылка на Npcap есть в разделе «Компоненты».":"";
        if(missing!=""){Label("CaptureNote",missing);Get<Button>("Record").IsEnabled=false;return;}
        Get<Button>("Record").IsEnabled=!standalone&&!reading&&!recording&&File.Exists(WindowsMode?WindowsCapture.Program:Dumpcap);
        Label("CaptureNote",WindowsMode?
            "Windows • все сетевые карты, первые 128 байт кадра, TCP/443 одного адреса. Нужны права администратора. Фильтруйте результат по IP.":
            File.Exists(Dumpcap)?"Выберите адаптер. Запись TCP/443 для одного IP, до 16 МиБ.":"dumpcap не найден. Выберите Windows PktMon.");
    }
    async Task CaptureWindows(IPAddress addr,string host,int duration,string dest,bool sample){
        var id=Guid.NewGuid();var folder=WindowsCapture.Folder(id);
        using(var ready=new EventWaitHandle(false,EventResetMode.ManualReset,WindowsCapture.EventName(id,"ready")))
        using(var cancel=new EventWaitHandle(false,EventResetMode.ManualReset,WindowsCapture.EventName(id,"stop"))){
            windowsStop=cancel;
            try{
                var si=new ProcessStartInfo(AssemblyPath(),"--windows-capture "+id.ToString("N")+" "+addr+" "+duration){Verb="runas",UseShellExecute=true};
                using(var process=Process.Start(si)){
                    Get<Button>("EndCapture").IsEnabled=true;
                    Label("CaptureNote","Ожидание подтверждения Windows и запуска PktMon…");
                    string result="";var sw=new Stopwatch();
                    while(!process.HasExited){
                        if(ready.WaitOne(0)){
                            if(!sw.IsRunning)sw.Start();
                            if(sample&&!manualEnd){sample=false;result=await ObserveSite(addr,host);}
                            Label("CaptureNote","Windows PktMon   •   "+addr+"   •   осталось "+Math.Max(0,duration-(int)sw.Elapsed.TotalSeconds)+" с   "+result);
                        }
                        await Task.Delay(200);
                    }
                    if(process.ExitCode!=0){WireRefresh(shown,"PktMon • запись не завершена.");Label("CaptureNote","PktMon • запись не завершена.");return;}
                    var source=Path.Combine(folder,"session.pcapng");
                    File.Copy(source,dest,false);
                    captureStatus="PktMon • первые 128 байт кадра. "+result;
                    Box("A").Text=dest;Box("B").Clear();Box("Filter").Text=addr.ToString();Analyze(true);
                }
            }finally{
                windowsStop=null;
                try{
                    if(Directory.Exists(folder)&&(File.GetAttributes(folder)&FileAttributes.ReparsePoint)==0){
                        foreach(var file in new[]{"session.etl","session.pcapng"})File.Delete(Path.Combine(folder,file));
                        Directory.Delete(folder,false);
                    }
                }catch(IOException){Label("CaptureNote","Проверьте временные файлы PktMon в "+folder);}
            }
        }
    }
}
