using System;
using System.Text;
using System.Net;
using System.Net.Sockets;
using System.Security.Authentication;

public static class Explain {
 public static string Header(string title){return "── "+title+" "+new string('─',Math.Max(3,54-title.Length));}
 public static string Title(string k){
 switch(k){case "DNS":return "DNS · адрес сайта";case "ICMP":case "Ping":return "Ping · время ответа";case "TCP":return "TCP · подключение";case "TLS":return "TLS · защищённое соединение";case "HTTP":return "HTTP · ответ сайта";default:return k;}}
 public static string Section(string title,string content){return String.IsNullOrWhiteSpace(content)?"":"\r\n\r\n"+Header(title)+"\r\n"+content.Trim();}
 public static string Parts(string text){
 var sb=new StringBuilder();string prev="";
 foreach(var raw in (text??"").Replace("\r","").Split('\n')){
 var s=raw.TrimEnd();if(s=="")continue;
 var key=s.Split(' ')[0].Split('/')[0];
 if(key=="ICMP"||key=="DNS"||key=="TCP"||key=="TLS"||key=="HTTP"||key=="Ping"||key=="Содержимое"){
 var title=Title(key);if(title!=prev){if(sb.Length>0)sb.AppendLine();sb.AppendLine(Header(title));prev=title;}
 }
 sb.AppendLine(s);
 }
 return sb.ToString().TrimEnd();}
 public static string Why(Result r,Exception err,Options o,Uri u){
 bool timeout=err is TimeoutException||(err is SocketException&&((SocketException)err).SocketErrorCode==SocketError.TimedOut);
 string reason="";
 switch(r.Stage){
 case "DNS":reason="Не удалось определить IP-адрес. До соединения с сайтом проверка не дошла. Проверьте написание имени и доступность корпоративного DNS.";break;
 case "ICMP":reason="Ответов на Ping нет. Узел может не отвечать на ICMP даже при работающем сайте. Проверьте HTTP отдельно.";break;
 case "TCP":
 var sock=err as SocketException;
 reason="Адрес определён, но соединение с "+r.Ip+":"+u.Port+" не установлено. ";
 if(timeout)reason+="За отведённое время подключение не завершилось. Возможны потери в сети, недоступность сервера или фильтрация.";
 else if(sock!=null&&sock.SocketErrorCode==SocketError.ConnectionRefused)reason+="Получен явный отказ. Проверьте, принимает ли веб-сервис подключения на этом порту.";
 else if(sock!=null&&sock.SocketErrorCode==SocketError.AccessDenied)reason+="Windows запретила подключение. Проверьте локальные правила доступа приложения.";
 else reason+="Сохраните код Windows и сопоставьте время ошибки с журналом сервера.";
 break;
 case "TLS":
 reason="TCP-соединение с "+r.Ip+":"+u.Port+" установлено. ";
 if(timeout)reason+="За "+o.Timeout+" мс не завершилось согласование TLS 1.2. Возможны задержка сервера, потеря пакетов или вмешательство сетевого оборудования.";
 else if(err is AuthenticationException)reason+="Не удалось подтвердить защищённое соединение. Проверьте системное время, имя сайта и доверие к цепочке сертификатов.";
 else reason+="Обмен TLS 1.2 прервался. Причину уточните по сообщению Windows и журналу TLS на сервере.";
 if(!String.IsNullOrEmpty(r.TlsEvents)){
  if(r.TlsEvents.Contains("← ServerHello"))reason+=" Получен ServerHello. Сбой произошёл позднее.";
  else if(r.TlsEvents.Contains("→ ClientHello"))reason+=" Приложение отправило ClientHello. До завершения проверки ServerHello не зарегистрирован.";
  if(r.TlsEvents.Contains("← TLS Alert"))reason+=" Получено предупреждение TLS Alert, подробности в журнале.";
 }
 reason+="\r\nСледующий шаг — повторите проверку с тайм-аутом 10 000 мс. Если ошибка повторяется, сопоставьте время и адрес с журналом TLS на сервере.";
 break;
 case "HTTP":
 int status;
 if(int.TryParse(r.Code,out status)){
 reason="Сайт или промежуточный сервер ответил кодом "+status+". ";
 if(status>=500)reason+="Проверьте состояние приложения, шлюза и его связь с внутренним сервером.";
 else if(status==401||status==403)reason+="Сервер ограничил доступ. Проверка выполняется без авторизации браузера.";
 else if(status==404)reason+="Проверьте путь к странице.";
 else if(status==429)reason+="Сервер ограничил частоту запросов. Увеличьте интервал наблюдения.";
 else if(status<400)reason+="Заголовки получены, чтение содержимого прервалось.";
 else reason+="Проверьте адрес страницы и требования к запросу.";
 }else reason="Заголовки ответа не получены. HTTP использует отдельное соединение и может идти через системный прокси. Проверьте журнал веб-сервера и настройки прокси.";
 break;
 case "Содержимое":reason="Ответ получен, но ожидаемый текст отсутствует в первых 64 КиБ. Проверьте страницу входа, перенаправления и загрузку текста через JavaScript.";break;
 }
 if(o.Web && (r.Stage=="DNS"||r.Stage=="TCP"||r.Stage=="TLS"))reason+="\r\nHTTP-запрос не отправлялся. Состояние страницы неизвестно.";
 return reason;
 }
 public static string Report(Result r,bool includeFindings=true){
 return "NetReview    "+r.Date+"    "+r.Target+"\r\n"+r.State+"   ·   "+r.Stage+"   "+r.Code+"    "+r.Ms+" мс"+
 Section("Событие",r.Event)+Section("Комментарий",r.Comment)+Section("Вывод",r.Conclusion)+Section(Review.Title,r.Analysis==null?"":r.Analysis.Text())+(includeFindings?Section("Оценка причин",Assessment.Text(r)):"")+"\r\n\r\n"+Parts(r.Details)+Section("Подробности DNS",r.DnsSummary)+Section("Контрольные сайты",r.ControlSummary)+Section("Изменения маршрута",r.RouteEvents)+Section("Инцидент",r.Card==null?"":r.Card.Text())+Section("Маршрут и потери",r.Route)+Section("Внешняя сеть",r.External)+Section("Шлюзы",r.Gateway)+Section("Система и адаптеры",r.Network);
 }
}
