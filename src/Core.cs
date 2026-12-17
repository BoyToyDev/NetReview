using System;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using System.Net.Security;

public partial class Options {
 public bool Updates=false,RememberSites=false,CheckLan=true; public bool UseControls=false, RichDns=false; public string GroupName="Контроль", ControlUrls="";
 public string Target="", Folder="reports", Database="NetReview.db", Extra="", Expected="";
 public bool Dns=true, Echo=true, Web=true, Route=true, Db=false, Auto=false, Notify=true, Sound=false, Min=true, Close=true, Ip=false, Trace=false, Tcp=true, Tls=true;
 public int Theme=0;public int Period=30, Count=10, Rounds=30, Timeout=3500, Fail=2, Recover=2, Hops=30, Speed=1, Loss=10, Delay=250, Repeat=15, Duration=0, Mode=1;
 public string Format="HTML";
}
public partial class Result {
 public double[] RouteTotals; public bool Monitoring; public int RunMode; public string ControlSummary="",RouteEvents="",DnsSummary="";public IncidentCard Card;
 public string Date="",Target="",State="",Stage="",Ip="",Network="",External="",Details="",Route="",Profile="",Session="",Event="",Comment="",Code="";
 public int DnsMs=-1,TcpMs=-1,TlsMs=-1; public string Redirects="";public int FirstBodyMs=-1; public string Gateway="",TlsEvents="";
 public int Ms,Loss=-1,Avg=-1;
 public long Id;
 public bool Ok,Known;
 public override string ToString(){return Date+"  "+Target+"  "+State;}
 public string Conclusion="",ErrorKind="";
 public Finding[] Findings;
 public bool TcpConnected,TlsConnected,LiteralIp,WebRequested,TlsRequested;
 public int PingSent,PingReceived;
 public string Report(){return Explain.Report(this);}
}
public static class Data {
 public static string Base=AppDomain.CurrentDomain.BaseDirectory;
 public static string Full(string path){return Path.GetFullPath(Path.Combine(Base,path));}
 public static string Json(object o){return new JavaScriptSerializer{MaxJsonLength=16000000}.Serialize(o);}
 public static T Read<T>(string s){return new JavaScriptSerializer{MaxJsonLength=16000000}.Deserialize<T>(s);}
 public static void Write(string file,string body){Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file)));File.WriteAllText(file,body,new UTF8Encoding(true));}
 public static string Export(Result r,string fmt){
 if(fmt=="JSON")return Json(r);
 if(fmt=="CSV")return "Date;Target;State;IP;Network;HTTP;ms;Stage;Event;Assessment;Controls;Changes;DNS;Incident;NetworkReview\r\n"+String.Join(";",new[]{r.Date,r.Target,r.State,r.Ip,r.External,r.Code,r.Ms.ToString(),r.Stage,r.Event,Assessment.Text(r),r.ControlSummary,r.RouteEvents,r.DnsSummary,r.Card==null?"":r.Card.Text(),r.Analysis==null?"":r.Analysis.Text()}.Select(x=>"\""+("=+-@\t\r".IndexOf((x??" ").DefaultIfEmpty(' ').First())>=0?"'":"")+(x??"").Replace("\"","\"\"")+"\""));
 if(fmt!="HTML")return r.Report();
 return "<!doctype html><meta charset=utf-8><title>NetReview</title><style>body{font:16px Segoe UI,sans-serif;background:#edf3f6;color:#163349;margin:6%}article{background:white;border-top:5px solid #118679;padding:32px}h1{font-weight:500}pre{white-space:pre-wrap;overflow-wrap:anywhere;line-height:1.6}</style><article><b>NETREVIEW &nbsp; / &nbsp; "+WebUtility.HtmlEncode(r.Date)+"</b><h1>"+WebUtility.HtmlEncode(r.Target)+"</h1>"+Assessment.Html(r)+"<pre>"+WebUtility.HtmlEncode(Explain.Report(r,false))+"</pre></article>";
 }
}
public class Store:IDisposable {
 IntPtr db;const string dll="winsqlite3.dll";
 [DllImport(dll,CallingConvention=CallingConvention.Cdecl,CharSet=CharSet.Unicode,ExactSpelling=true)]static extern int sqlite3_open16(string path,out IntPtr db);
 [DllImport(dll,CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_close(IntPtr d);
 [DllImport(dll,CallingConvention=CallingConvention.Cdecl)]static extern IntPtr sqlite3_errmsg16(IntPtr d);
 [DllImport(dll,CallingConvention=CallingConvention.Cdecl,CharSet=CharSet.Unicode,ExactSpelling=true)]static extern int sqlite3_prepare16_v2(IntPtr d,string sql,int n,out IntPtr s,IntPtr tail);
 [DllImport(dll,CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_step(IntPtr s);
 [DllImport(dll,CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_finalize(IntPtr s);
 [DllImport(dll,CallingConvention=CallingConvention.Cdecl)]static extern IntPtr sqlite3_column_text16(IntPtr s,int i);
 [DllImport(dll,CallingConvention=CallingConvention.Cdecl)]static extern long sqlite3_column_int64(IntPtr s,int i);
 [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_busy_timeout(IntPtr db,int ms);
 public Store(string path){
 Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
 try{Check(sqlite3_open16(path,out db));Check(sqlite3_busy_timeout(db,2500));Run("CREATE TABLE IF NOT EXISTS netreview(id INTEGER PRIMARY KEY AUTOINCREMENT,body TEXT NOT NULL)");}catch{Dispose();throw;}
 }
 void Check(int n){if(n!=0)throw new Exception("SQLite: "+Marshal.PtrToStringUni(sqlite3_errmsg16(db)));}
 public List<Result> Run(string sql){IntPtr s;Check(sqlite3_prepare16_v2(db,sql,-1,out s,IntPtr.Zero));var list=new List<Result>();try{int code;while((code=sqlite3_step(s))==100){var r=Data.Read<Result>(Marshal.PtrToStringUni(sqlite3_column_text16(s,1)));r.Id=sqlite3_column_int64(s,0);list.Add(r);}if(code!=101)Check(code);}finally{sqlite3_finalize(s);}return list;}
 public void Save(Result r){Run("INSERT INTO netreview(body) VALUES('"+Data.Json(r).Replace("'","''")+"')");}
 public void Dispose(){if(db!=IntPtr.Zero){sqlite3_close(db);db=IntPtr.Zero;}}
}
public class Incident {
 public static string Duration(TimeSpan value){
  return (value.Days>0?value.Days+" дн. ":"")+value.ToString(@"hh\:mm\:ss");
 }
 public int Bad,Good;public DateTime First,Last,FirstGood;public bool Down;
 public string Update(bool ok,Options o,DateTime now){
 if(!ok){Good=0;if(Bad++==0)First=now;if(!Down && Bad>=o.Fail){Down=true;Last=now;return "Сбой с "+First.ToLocalTime().ToString("HH:mm:ss");}
 if(Down && o.Repeat>0 && (now-Last).TotalMinutes>=o.Repeat){Last=now;return "Сбой продолжается с "+First.ToLocalTime().ToString("HH:mm:ss");}}
 else {if(!Down)Bad=0;if(Good==0)FirstGood=now;if(++Good>=o.Recover && Down){Down=false;Bad=0;return "Восстановлено через "+Duration(FirstGood-First);}}
 return "";
 }
}
public static class Probe { static Probe(){ServicePointManager.SecurityProtocol=SecurityProtocolType.SystemDefault;}
 public static Uri Parse(string text){
 text=text.Trim();IPAddress addr;if(IPAddress.TryParse(text,out addr)&&addr.AddressFamily==AddressFamily.InterNetworkV6)text="["+addr+"]";
 Uri u;if(!Uri.TryCreate(text.Contains("://")?text:"https://"+text,UriKind.Absolute,out u)||!(u.Scheme=="http"||u.Scheme=="https")||u.UserInfo!=""||!u.IsDefaultPort||u.Host=="")throw new Exception("Введите адрес HTTP или HTTPS без логина, с обычным портом сайта.");
 return u;
 }
 public static string Network(){
 return Environment.OSVersion+"   ·   "+TimeZoneInfo.Local.DisplayName+"\r\n"+String.Join("\r\n",NetworkInterface.GetAllNetworkInterfaces().Where(n=>n.OperationalStatus==OperationalStatus.Up&&n.NetworkInterfaceType!=NetworkInterfaceType.Loopback).Select(n=>{
 var p=n.GetIPProperties();return n.Name+" / "+n.NetworkInterfaceType+"   "+n.Speed/1000000+" Мбит/с   "+String.Join(", ",p.UnicastAddresses.Select(x=>x.Address.ToString()))+"\r\nШлюз "+String.Join(", ",p.GatewayAddresses.Select(x=>x.Address.ToString()))+"   DNS "+String.Join(", ",p.DnsAddresses);}));
 }
 static async Task<string> Fetch(string url,CancellationToken ct){
 using(var wc=new WebClient()){wc.Headers["User-Agent"]="curl/8.0";wc.Encoding=Encoding.UTF8;
 using(ct.Register(wc.CancelAsync)){return await Limit(wc.DownloadStringTaskAsync(url),4000,ct);}}}
 public static async Task<string> External(CancellationToken ct){
 IPAddress ip=null;
 try{
 if(!IPAddress.TryParse((await Fetch("https://2ip.io/",ct)).Trim(),out ip))return "Внешний IP не определён";
 var d=Data.Read<Dictionary<string,object>>(await Fetch("https://stat.ripe.net/data/network-info/data.json?resource="+ip,ct));
 var data=(Dictionary<string,object>)d["data"];var id=Convert.ToInt64(((System.Collections.IList)data["asns"])[0]);
 var net=Data.Read<Dictionary<string,object>>(await Fetch("https://stat.ripe.net/data/as-overview/data.json?resource=AS"+id,ct));
 return ip+"  ·  AS"+id+"  ·  "+((Dictionary<string,object>)net["data"])["holder"];
 }catch{ct.ThrowIfCancellationRequested();return ip==null?"Внешний IP недоступен":ip+"  ·  ASN не определён";}}
 public static async Task<T> Limit<T>(Task<T> t,int ms,CancellationToken ct){
 if(await Task.WhenAny(t,Task.Delay(ms,ct))!=t){ct.ThrowIfCancellationRequested();throw new TimeoutException("Нет ответа за "+ms+" мс");}return await t;}
 public static async Task<Result> Test(Uri u,Options o,int count,CancellationToken ct,Action<string> progress=null,IPAddress fixedIp=null){
 var r=new Result{Date=DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss zzz",System.Globalization.CultureInfo.InvariantCulture),Target=u.GetLeftPart(UriPartial.Path),HasQuery=u.Query!="",Stage="DNS",Known=true};
 IPAddress literal;r.LiteralIp=IPAddress.TryParse(u.DnsSafeHost,out literal);r.WebRequested=o.Web;r.TlsRequested=o.Tls&&u.Scheme=="https";if(progress==null)progress=x=>{};var b=new StringBuilder();var clock=Stopwatch.StartNew();
 try{
 progress("DNS   разрешение имени…");var ips=fixedIp==null?await Limit(Dns.GetHostAddressesAsync(u.DnsSafeHost),o.Timeout,ct):new[]{fixedIp};r.DnsMs=(int)clock.ElapsedMilliseconds;
 if(ips.Length==0)throw new Exception("Нет адресов");
 var ip=ips.FirstOrDefault(a=>a.AddressFamily==AddressFamily.InterNetwork)??ips.First();
 r.Ip=ip.ToString();
 if(o.Dns&&fixedIp==null)b.AppendLine("DNS   "+clock.ElapsedMilliseconds+" мс   "+String.Join("  ",ips.Select(a=>a.ToString())));
 progress("DNS   "+ip);if(o.Echo){r.Stage="ICMP";
 int ok=0;var times=new List<long>();
 using(var ping=new Ping())for(int i=0;i<count;i++){ct.ThrowIfCancellationRequested();string repText="нет ответа";try{r.PingSent++;var rep=await ping.SendPingAsync(ip,Math.Min(o.Timeout,1500));if(rep.Status==IPStatus.Success){repText=rep.RoundtripTime+" мс";times.Add(rep.RoundtripTime);ok++;}}catch(PingException){break;}progress("Ping   "+(i+1)+"/"+count+"   "+repText);if(i<count-1)await Task.Delay(250,ct);}
 r.PingReceived=ok;r.Loss=100*(r.PingSent-ok)/Math.Max(1,r.PingSent);
 b.AppendLine("ICMP   "+ip+"   "+ok+"/"+r.PingSent+"   без ответа "+r.Loss+"%");
 if(ok>0){r.Avg=(int)times.Average();var sort=times.OrderBy(v=>v).ToArray();b.AppendFormat("Мин / ср / макс   {0} / {1:F1} / {2} мс    медиана {3}    P95 {4}    джиттер {5:F1} мс\r\n",sort[0],times.Average(),sort[ok-1],sort[(ok-1)/2],sort[(int)Math.Ceiling(ok*0.95)-1],times.Skip(1).Select((v,j)=>Math.Abs(v-times[j])).DefaultIfEmpty().Average());}
 else b.AppendLine("Отсутствие ответов ICMP не доказывает недоступность сайта.");
 }
 if(o.Tcp || (o.Tls && u.Scheme=="https")){
 progress("TCP   подключение к "+ip+":"+u.Port);r.Stage="TCP";clock.Restart();
 using(var client=new TcpClient(ip.AddressFamily)){
 await Limit(Connect(client,ip,u.Port),o.Timeout,ct);
 r.TcpMs=(int)clock.ElapsedMilliseconds;r.TcpConnected=true;progress("TCP   подключено за "+clock.ElapsedMilliseconds+" мс");b.AppendLine("TCP   "+ip+"  ·  "+u.Port+"   подключено за "+clock.ElapsedMilliseconds+" мс");
 if(o.Tls && u.Scheme=="https"){
 progress("TLS   проверка сертификата…");r.Stage="TLS";clock.Restart();
 string trust="";
 var tlsLog=new List<string>();bool finished=false;
 using(var ssl=new SslStream(new TlsObserver(client.GetStream(),(sent,name)=>{
  lock(tlsLog){
   if(finished)return;
   string line="TLS   "+clock.ElapsedMilliseconds+" мс   "+(sent?"→ ":"← ")+name;
   tlsLog.Add(line);progress(line);
  }
 }),false,(sender,leaf,chain,errors)=>{
  if(leaf!=null){
   using(var hash=System.Security.Cryptography.SHA256.Create())r.CertHash=BitConverter.ToString(hash.ComputeHash(leaf.GetRawCertData())).Replace("-","");
   r.CertIssuer=leaf.Issuer;
  }
  if(errors!=SslPolicyErrors.None)r.CertError=errors.ToString();
  trust="Проверка Windows   "+(errors==SslPolicyErrors.None?"имя и цепочка подтверждены":errors.ToString());
  if(chain!=null)foreach(var element in chain.ChainElements.Cast<X509ChainElement>()){
   var certInfo=element.Certificate;
   trust+="\r\n  • "+certInfo.GetNameInfo(X509NameType.SimpleName,false)+"   до "+certInfo.NotAfter.ToString("dd.MM.yyyy")+"   "+String.Join(", ",element.ChainElementStatus.Select(x=>x.Status.ToString()));
   if(certInfo.NotAfter<DateTime.Now.AddDays(30))trust+=certInfo.NotAfter<DateTime.Now?"   Срок истёк":"   До истечения менее 30 дней";
  }
  return errors==SslPolicyErrors.None;
 })){try{await Limit(Auth(ssl,u.DnsSafeHost),o.Timeout,ct);}finally{
  lock(tlsLog){finished=true;r.TlsEvents=String.Join("\r\n",tlsLog);}
  if(r.TlsEvents!="")b.AppendLine(r.TlsEvents);
  if(trust!="")b.AppendLine(trust);
 }
 r.TlsMs=(int)clock.ElapsedMilliseconds;
 r.TlsConnected=true;progress("TLS   "+ssl.SslProtocol+"   "+clock.ElapsedMilliseconds+" мс");var cert=new X509Certificate2(ssl.RemoteCertificate);
 b.AppendLine("TLS   "+ssl.SslProtocol+"   "+clock.ElapsedMilliseconds+" мс\r\n"+cert.Subject+"\r\nИздатель   "+cert.Issuer+"\r\nДействует до "+cert.NotAfter.ToString("dd.MM.yyyy")+"   ("+(int)(cert.NotAfter-DateTime.Now).TotalDays+" дн.)");}
 }}
 }
 if(o.Web){
 progress("HTTP   ожидание ответа…");r.Stage="HTTP";clock.Restart();
 var next=u;var visited=new HashSet<Uri>();b.AppendLine("HTTP   отдельный запрос через сетевой стек Windows. Его адрес и маршрут могут отличаться от отдельной пробы TCP/TLS.");
 while(true){
 if(!visited.Add(next))throw new Exception("Цикл перенаправлений HTTP.");
 var req=(HttpWebRequest)WebRequest.Create(next);req.AllowAutoRedirect=false;req.KeepAlive=false;req.UserAgent="NetReview/2.0";req.AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate;
 using(ct.Register(req.Abort)){
 HttpWebResponse response;
 try{response=await Limit(Response(req),Math.Max(1,o.Timeout-(int)clock.ElapsedMilliseconds),ct);}catch(WebException we){response=we.Response as HttpWebResponse;if(response==null)throw;}catch{req.Abort();throw;}
 using(var res=response){
 progress("HTTP   "+(int)res.StatusCode+"   "+clock.ElapsedMilliseconds+" мс");r.Code=((int)res.StatusCode).ToString();r.Ms=(int)clock.ElapsedMilliseconds;
 b.AppendLine("HTTP/"+res.ProtocolVersion+"   "+r.Code+"   заголовки за "+r.Ms+" мс   "+res.ResponseUri.GetLeftPart(UriPartial.Path));
 if(!String.Equals(res.ResponseUri.DnsSafeHost,u.DnsSafeHost,StringComparison.OrdinalIgnoreCase))r.RedirectHost=res.ResponseUri.DnsSafeHost;
 int status=(int)res.StatusCode;
 if(status==301||status==302||status==303||status==307||status==308){
  Uri target;
  if(visited.Count>5)throw new Exception("Превышен предел в пять перенаправлений HTTP.");
  if(String.IsNullOrWhiteSpace(res.Headers["Location"])||!Uri.TryCreate(next,res.Headers["Location"],out target)||(target.Scheme!="https"&&target.Scheme!="http")||target.UserInfo!="")throw new Exception("Некорректный адрес перенаправления HTTP.");
  string redirect=r.Code+" → "+target.GetLeftPart(UriPartial.Path);
  r.Redirects+=redirect+"\r\n";progress(redirect);b.AppendLine("HTTP   "+redirect);
  next=target;r.Ms=0;r.Code="";continue;
 }
 if((int)res.StatusCode>=400)throw new Exception("Сервер ответил HTTP "+r.Code);
 var buf=new byte[65536];int read=0;
 r.BodyStarted=true;r.BodyLength=res.ContentLength;
 var bodyClock=Stopwatch.StartNew();
 try{using(var input=res.GetResponseStream()){
 while(read<buf.Length){var n=await Limit(input.ReadAsync(buf,read,buf.Length-read,ct),Math.Max(1,o.Timeout-(int)clock.ElapsedMilliseconds),ct);if(n==0)break;if(read==0){r.FirstBodyMs=(int)clock.ElapsedMilliseconds;b.AppendLine("Первая порция тела HTTP получена за "+r.FirstBodyMs+" мс от начала запроса.");}read+=n;}
 }
 if(r.BodyLength>read&&read<buf.Length)throw new EndOfStreamException("Ответ короче Content-Length");
 r.BodyComplete=true;
 }finally{
  r.BodyBytes=read;r.BodyMs=(int)bodyClock.ElapsedMilliseconds;
  if(!r.BodyComplete)b.AppendLine("Чтение прервано после "+read+" Б за "+r.BodyMs+" мс.");
 }
 b.AppendLine("Прочитано "+read+" байт (лимит 64 КиБ) за "+clock.ElapsedMilliseconds+" мс");
 if(!String.IsNullOrWhiteSpace(o.Expected)&&Encoding.UTF8.GetString(buf,0,read).IndexOf(o.Expected,StringComparison.OrdinalIgnoreCase)<0){r.Stage="Содержимое";throw new Exception("В начале страницы не найден ожидаемый текст UTF-8.");}
 break;
 }}}
 }else {r.Ms=(int)clock.ElapsedMilliseconds;if(!o.Tcp&&!(o.Tls&&u.Scheme=="https")&&o.Echo){r.Stage="ICMP";if(r.Loss==100){r.Known=false;throw new Exception("Ответов нет, доступность сайта неизвестна");}}}
 r.State="Успешно";r.Ok=true;
 if(o.Web)r.Conclusion="Получен HTTP "+r.Code+". "+(String.IsNullOrWhiteSpace(o.Expected)?"Сервер прислал ответ. Содержимое страницы, вход и работа скриптов не проверялись.":"Ожидаемый текст найден.");
 else r.Conclusion="Выбранные проверки завершены. HTTP не проверялся.";
 if(o.Echo&&r.Loss>0)r.Conclusion+=" Пропуски ответов Ping — "+r.Loss+"%. Для оценки сравните их с ошибками приложения.";
 }catch(Exception ex){ct.ThrowIfCancellationRequested();var err=ex.GetBaseException();r.State=r.Known?"Ошибка":"Нет данных";b.AppendLine(r.Stage+"   "+err.Message);if(err is SocketException)b.AppendLine("Windows   "+((SocketException)err).SocketErrorCode);r.ErrorKind=err is SocketException?((SocketException)err).SocketErrorCode.ToString():err is TimeoutException?"TimedOut":err.GetType().Name;r.Conclusion=Explain.Why(r,err,o,u);}
 if(r.Ms==0)r.Ms=(int)clock.ElapsedMilliseconds;r.Details=b.ToString();r.Findings=Assessment.Evaluate(r);return r;}
 static async Task<bool> Connect(TcpClient c,IPAddress ip,int port){await c.ConnectAsync(ip,port);return true;}
 static async Task<bool> Auth(SslStream s,string h){await s.AuthenticateAsClientAsync(h,null,System.Security.Authentication.SslProtocols.None,false);return true;}
 static async Task<HttpWebResponse> Response(HttpWebRequest req){return (HttpWebResponse)await req.GetResponseAsync();}
}





