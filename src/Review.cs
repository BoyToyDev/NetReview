using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Globalization;

public sealed class Review {
 public const string Title="Сетевое вмешательство (ТСПУ)";
 public static readonly string[] Levels={"Недостаточно данных","Признаков не обнаружено","Обнаружены аномалии","Возможное сетевое вмешательство","Выраженные признаки вмешательства"};
 public int Level;
 public string Evidence="",Reason="";
 public string Text(){return Levels[Math.Max(0,Math.Min(Level,4))]+"\r\n"+Reason+"\r\n\r\n"+Evidence.TrimEnd();}
 static string Asn(string s){
  return Regex.Match(s??"",@"\bAS[0-9]+\b",RegexOptions.IgnoreCase).Value.ToUpperInvariant();
 }
 static bool Nearby(Result a,Result b){
  DateTimeOffset x,y;
  return DateTimeOffset.TryParse(a.Date,out x)&&DateTimeOffset.TryParse(b.Date,out y)&&x>=y&&(x-y).TotalMinutes<=30;
 }
 static bool Interrupted(Result r){
  return r.BodyStarted&&!r.BodyComplete&&!r.Ok&&r.Stage=="HTTP";
 }
 static bool SameFailure(Result a,Result b){
  return b.Known&&!b.Ok&&a.Stage==b.Stage&&a.ErrorKind==b.ErrorKind&&a.Code==b.Code&&a.Ip==b.Ip&&
   (!Interrupted(a)||(Interrupted(b)&&Math.Abs(a.BodyBytes-b.BodyBytes)<=512));
 }
 public static Review Evaluate(Result r,Options o,IEnumerable<Result> available){
  if(!o.ReviewOn)return null;
  var result=new Review();var b=new StringBuilder();
  Action<string,string> line=(title,what)=>b.AppendLine(title+"   •   "+what);
  var past=available.Where(v=>v!=r&&v.Target==r.Target&&!v.HasQuery&&!r.HasQuery&&v.Known&&v.WebRequested==r.WebRequested&&v.TlsRequested==r.TlsRequested).ToList();
  var first=past.FirstOrDefault(x=>x.Ok);
  bool alarm=false,checkedAny=false;
  bool dns=o.ReviewDns&&!r.LiteralIp;
  if(dns){
   line("DNS",r.Ip!=""?"Выбран "+r.Ip:r.Stage=="DNS"?"Адрес не получен":"Нет данных");
   if(r.Ip!="")checkedAny=true;
   if(o.ReviewPast&&first!=null&&first.Ip!=""&&r.Ip!=""&&first.Ip!=r.Ip)
    line("Смена IP",first.Ip+" → "+r.Ip+". Возможна балансировка или смена CDN.");
  }
  if(o.ReviewTcp){
   line("TCP",r.TcpConnected?"Подключение установлено":r.Stage=="TCP"?"Не удалось подключиться • "+(r.ErrorKind=="TimedOut"?"тайм-аут":r.ErrorKind):"Нет отдельного измерения");
   checkedAny|=r.TcpConnected;
  }
  bool tlsFail=r.TlsRequested&&!r.Ok&&r.Stage=="TLS"&&r.TcpConnected;
  if(o.ReviewTls){
   string stage=r.TlsConnected?"Согласование завершено":tlsFail?"Согласование прервано • "+(r.ErrorKind=="TimedOut"?"тайм-аут":r.ErrorKind):"Нет данных";
   if(tlsFail&&(r.TlsEvents??"").Contains("→ ClientHello")&&!(r.TlsEvents??"").Contains("← ServerHello"))stage+=". После ClientHello не зарегистрирован ServerHello.";
   if((r.TlsEvents??"").Contains("← TLS Alert"))stage+=" Получен TLS Alert.";
   line("TLS",stage);alarm|=tlsFail;checkedAny|=r.TlsConnected;
  }
  if(o.ReviewCert){
   line("Сертификат",r.CertHash==""?"Нет данных":(r.CertError!=""?r.CertError:"Проверка Windows пройдена")+" • "+r.CertIssuer);
   if(r.CertHash!="")line("SHA-256",r.CertHash);
   if(r.CertError!="")alarm=true;
   if(o.ReviewPast&&first!=null&&first.CertHash!=""&&r.CertHash!=""&&r.CertHash!=first.CertHash){
    line("Смена сертификата","Предыдущий успешный замер "+first.Date+". Возможны перевыпуск или другой узел CDN.");
   }
  }
  int code;bool response=int.TryParse(r.Code,out code)&&code>=100&&code<=599;
  if(o.ReviewHttp){
   line("HTTP",response?"Код "+r.Code+(code>=400?". Проверьте журналы сервиса, права и ограничения частоты.":""):r.WebRequested?(r.Stage=="HTTP"?"Ответ не получен":"Пропущен после ошибки "+r.Stage):"Не проверялся");
   if(r.RedirectHost!="")line("Конечный хост",r.RedirectHost+" • отличается от запрошенного. Проверьте штатные перенаправления.");
   alarm|=code==451||r.Stage=="Содержимое"&&!r.Ok;
   checkedAny|=response&&r.Ok;
  }
  bool interrupted=o.ReviewBody&&Interrupted(r);
  if(o.ReviewBody){
   string length=r.BodyLength>=0?" из "+r.BodyLength:"";
   line("Загрузка",!r.BodyStarted?"Нет данных":r.BodyBytes+length+" Б • "+(interrupted?"чтение прервалось":r.BodyBytes==65536?"достигнут лимит проверки":"чтение завершено"));
   alarm|=interrupted;
  }
  if(o.ReviewSpeed){
   var speed=r.Rate();
   line("Скорость чтения",speed<=0?"Недостаточно данных для оценки":speed.ToString("F1")+" КиБ/с • по прочитанной части ответа");
   if(speed>0&&o.ReviewPast){
    var rates=past.Where(v=>v.Ok&&v.BodyBytes==r.BodyBytes&&v.Rate()>0&&Asn(v.External)==Asn(r.External)).Take(25).Select(v=>v.Rate()).OrderBy(v=>v).ToArray();
    if(rates.Length>=3)line("Для сравнения","Медиана "+((rates[(rates.Length-1)/2]+rates[rates.Length/2])/2).ToString("F1")+" КиБ/с по "+rates.Length+" замерам такого же объёма.");
   }
  }
  bool control=o.ReviewControl&&r.ControlTotal>0&&r.ControlOk==r.ControlTotal;
  if(o.ReviewControl)line("Контрольные сайты",r.ControlTotal>0?"Успешно "+r.ControlOk+" из "+r.ControlTotal:"Не проверялись");
  if(r.HasQuery)line("Параметры URL","Сравнение отключено, поскольку параметры URL не сохраняются.");
  if(o.ReviewPast)line("Последний успех",first==null?"Нет сопоставимого замера":first.Date+"   "+first.Ip);
  string network=Asn(r.External);
  int repeats=0;
  if(o.ReviewRepeat&&!r.Ok&&r.Known&&!r.HasQuery&&((r.Stage=="TLS"&&o.ReviewTls)||(r.Stage=="TCP"&&o.ReviewTcp)||(r.Stage=="DNS"&&dns)||(r.Stage=="HTTP"&&(o.ReviewHttp||interrupted)))){
   repeats=past.TakeWhile(v=>v.Session==r.Session&&r.Session!=""&&Asn(v.External)==network&&SameFailure(r,v)).Count()+1;
   line("Повторяемость",repeats+" подряд в текущем сеансе • "+r.Stage+(interrupted?" • близкий объём чтения (±512 Б)":""));
  }
  bool sameIp=false;int other=0;
  if(o.ReviewNetworks&&!r.HasQuery){
   var external=past.Where(v=>network!=""&&Asn(v.External)!=""&&Asn(v.External)!=network&&Nearby(r,v)).ToList();
   other=external.Count(v=>v.Ok);
   sameIp=external.Any(v=>v.Ok&&v.RedirectHost==""&&v.Ip==r.Ip&&r.Ip!="");
   line("Другие сети",network==""?"Нет ASN текущей сети. Внешний IP запрашивается только по вашему выбору.":external.Count==0?"Нет замеров в других AS за 30 минут":other+" успешных из "+external.Count+" за 30 минут"+(sameIp?" • есть успех с тем же IP назначения":" • совпадение IP не подтверждено"));
  }
  bool relevant=(o.ReviewTls&&tlsFail&&(r.ErrorKind=="TimedOut"||r.ErrorKind=="ConnectionReset"))||interrupted;
  if(repeats>=3&&(r.Stage=="TCP"||r.Stage=="DNS"))alarm=true;
  if(relevant&&repeats>=3)alarm=true;
  result.Level=alarm?2:checkedAny&&r.Ok&&r.Known?1:0;
  if(relevant&&repeats>=3&&control&&sameIp&&r.WebRequested&&r.CertError==""&&r.RedirectHost==""&&!r.HasQuery){
   result.Level=3;
   var corroborated=past.Where(v=>v.Ok&&v.RedirectHost==""&&v.Ip==r.Ip&&Asn(v.External)!=""&&Asn(v.External)!=network&&Nearby(r,v)).Select(v=>Asn(v.External)).Distinct().Count();
   if(corroborated>=2&&repeats>=5&&o.ReviewPast&&past.Any(v=>v.Ok&&v.RedirectHost==""&&v.Ip==r.Ip&&Asn(v.External)==network&&Nearby(r,v)))result.Level=4;
  }
  result.Reason=new[]{
   "Данных недостаточно для оценки. Сбой сервиса или локальной сети не исключён.",
   "В выбранных проверках признаков ограничения не выявлено.",
   "Есть отклонение. Само по себе оно не подтверждает фильтрацию.",
   "Сбой повторяется при доступных контрольных сайтах. В другой сети тот же адрес отвечал. Проверьте также маршрутизацию и правила сервера.",
   "Сбой устойчив в одной сети, а другие сети достигали того же адреса. Возможны также различия маршрутов, CDN и серверных правил."
  }[result.Level];
  if(result.Level>=2)result.Reason+=" Участие ТСПУ не установлено.";
  result.Evidence=b.ToString();return result;
 }
}
public partial class Result {
 public Review Analysis;public bool StandaloneAnalysis;
 public string CertHash="",CertIssuer="",CertError="",RedirectHost="";
 public int BodyBytes,BodyMs,ControlOk,ControlTotal;
 public long BodyLength=-1;
 public bool BodyStarted,BodyComplete,HasQuery;
 public double Rate(){return BodyBytes>=1024&&BodyMs>=10?BodyBytes*1000.0/1024/BodyMs:0;}
}
public partial class Options {
 public bool ReviewOn=true,ReviewDns=true,ReviewTcp=true,ReviewTls=true,ReviewHttp=true,ReviewCert=true,
  ReviewBody=true,ReviewSpeed=true,ReviewRepeat=true,ReviewPast=true,ReviewNetworks=true,ReviewControl=true,
  ReviewPackets=true,ReviewPairs=true,ReviewKeep=true,ReviewNotify=false,ReviewSave=false;
}
