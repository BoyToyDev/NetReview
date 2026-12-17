using System;
using System.IO;
using System.Text;
using System.Globalization;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization.Json;

// Exchange deliberately excludes Options, raw request URLs and the local database.
public sealed class Session20 {
 public string Format,Id;
 public List<Measure20> Samples;
 public List<Break20> Incidents;
 public static Session20 Empty(string key){
  return new Session20{Format="NetReview.session/1",Id=key,Samples=new List<Measure20>(),Incidents=new List<Break20>()};
 }
 static DataContractJsonSerializer Codec(){
  return new DataContractJsonSerializer(typeof(Session20),new DataContractJsonSerializerSettings{MaxItemsInObjectGraph=12000000});
 }
 public void Write(string file){
  string temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{
   using(var output=File.Create(temp)){Codec().WriteObject(output,this);if(output.Length>128L*1024*1024)throw new Exception("Сеанс превышает 128 МБ. Файл не сохранён.");}
   if(File.Exists(file))File.Replace(temp,file,null);else File.Move(temp,file);
  }finally{if(File.Exists(temp))File.Delete(temp);}
 }
 public static DateTime Parse(string text){
  DateTimeOffset value;
  if(!DateTimeOffset.TryParseExact(text,new[]{"yyyy-MM-dd HH:mm:ss zzz","o"},CultureInfo.InvariantCulture,DateTimeStyles.None,out value)||value.Year<1900||value.Year>9998)
   throw new InvalidDataException("Ожидается дата замера с часовым поясом.");
  return value.UtcDateTime;
 }
 public static Session20 Read(string file){
  using(var input=File.OpenRead(file)){
   if(input.Length>128L*1024*1024)throw new InvalidDataException("Ограничение на файл — 128 МБ.");
   var x=(Session20)Codec().ReadObject(input);
   if(x==null||x.Format!="NetReview.session/1"||String.IsNullOrWhiteSpace(x.Id)||x.Samples==null||x.Incidents==null||x.Samples.Count==0)
    throw new InvalidDataException("Нужен JSON из команды «Экспорт сеанса…» в истории NetReview.");
   var sites=new HashSet<string>();
   foreach(var r in x.Samples){
    Uri uri;
    if(r==null||!Uri.TryCreate(r.Site,UriKind.Absolute,out uri)||(uri.Scheme!="http"&&uri.Scheme!="https")||uri.UserInfo!=""||uri.Query!=""||uri.Fragment!=""||r.Period<0||r.Period>86400||r.Ms<0||String.IsNullOrEmpty(r.Stage)||r.Stage.Length>100)throw new InvalidDataException("Некорректный замер.");
    sites.Add(r.Site);r.At=Parse(r.Date);
   }
   if(sites.Count>4)throw new InvalidDataException("Некорректное число целей наблюдения.");
   x.Samples=x.Samples.OrderBy(r=>r.At).ToList();
   var ends=new Dictionary<string,DateTime>();
   var ranges=x.Samples.GroupBy(r=>r.Site).ToDictionary(g=>g.Key,g=>new[]{g.First().At,g.Last().At});
   foreach(var i in x.Incidents){
    if(i==null||!sites.Contains(i.Site))throw new InvalidDataException("Неизвестный ресурс инцидента.");
    DateTime prior;var a=i.Begin;var b=i.Until;var range=ranges[i.Site];
    if(b<a||a<range[0].AddSeconds(-2)||b>range[1].AddSeconds(2)||(ends.TryGetValue(i.Site,out prior)&&a<prior))throw new InvalidDataException("Проверьте границы инцидента.");
    ends[i.Site]=b;if(!String.IsNullOrEmpty(i.Confirmed))Parse(i.Confirmed);
   }
   return x;
  }
 }
}
public sealed class Measure20 {
 public string Date,Site,Ip,External,Stage,Error,Code,Gateway,Controls,Route,Changes,Certificate,Redirects;
 public double[] Totals;
 public int Period,Timeout,Fail,Recover,Ms,Dns,Ping,Tcp,Tls,BodyMs,Bytes;
 public bool Ok,Known,TcpConnected,TlsConnected,HasQuery;
 [System.Runtime.Serialization.IgnoreDataMember] public DateTime At;
 public static Measure20 Take(Result r,Options o){
  return new Measure20{Date=r.Date,At=Session20.Parse(r.Date),Site=r.Target,Ip=r.Ip,External=r.External,Stage=r.Stage,Error=r.ErrorKind,Code=r.Code,Gateway=r.Gateway,Controls=r.ControlSummary,Route=r.Route,Changes=r.RouteEvents,Totals=r.RouteTotals,Period=o==null?0:o.Period,Timeout=o==null?0:o.Timeout,Fail=o==null?0:o.Fail,Recover=o==null?0:o.Recover,Ms=r.Ms,Dns=r.DnsMs,Ping=r.Avg,Tcp=r.TcpMs,Tls=r.TlsMs,Ok=r.Ok,Known=r.Known,TcpConnected=r.TcpConnected,TlsConnected=r.TlsConnected,HasQuery=r.HasQuery,Certificate=r.CertHash,Bytes=r.BodyBytes,BodyMs=r.BodyMs,Redirects=r.Redirects};
 }
 public string Reason(){
  if(Ok)return "успех";
  if(!Known)return "нет данных";
  if(Stage=="HTTP"&&!String.IsNullOrEmpty(Code)&&Code[0]>='4')return "HTTP "+Code;
  if(Stage=="Содержимое")return "ожидаемый текст не найден";
  string why=Error=="TimedOut"?"тайм-аут":Error=="ConnectionReset"?"сброс соединения":Error=="ConnectionRefused"?"отказ в подключении":Error=="AuthenticationException"?"ошибка согласования":Error=="HostNotFound"?"имя не найдено":Error=="Exception"||String.IsNullOrEmpty(Error)?"ошибка":Error;
  return Stage+(Stage=="HTTP"&&Bytes>0?" при чтении тела":"")+" — "+why;
 }
}
public sealed class Break20 {
 public string Site,Start,End,Latest,Confirmed;
 public DateTime Begin{get{return Session20.Parse(Start);}}
 public DateTime Until{get{return Session20.Parse(Closed?End:Latest);}}
 public bool Closed{get{return !String.IsNullOrEmpty(End);}}
 static string Date(DateTime value){return value==default(DateTime)?null:new DateTimeOffset(value.ToUniversalTime()).ToString("o");}
 public static Break20 Take(IncidentCard c){
  bool legacy=c.Confirmed==default(DateTime)&&c.End!=default(DateTime)&&c.Candidate!=null&&c.Attempt>=c.Start&&c.Attempt<c.End;
  return new Break20{Site=c.Site,Start=Date(c.Start),End=Date(legacy?c.Attempt:c.End),Latest=Date(c.Latest),Confirmed=Date(legacy?c.End:c.Confirmed)};
 }
}
public partial class App {
 static Session20 Pack20(string file,SessionRow session){
  if(session==null||!session.Live)throw new Exception("Выберите сеанс наблюдения в истории.");
  var pack=Session20.Empty(session.Key);
  var ids=session.Rows.Select(x=>x.Id).OrderBy(x=>x).ToList();
  string profile=null;Options options=null;
  using(var db=new Store(file)){
   for(int pos=0;pos<ids.Count;pos+=128){
    var part=ids.GetRange(pos,Math.Min(128,ids.Count-pos));
    var rows=db.Run("SELECT id,body FROM netreview WHERE id IN ("+String.Join(",",part)+") ORDER BY id");
    foreach(var r in rows){
     if(Key19(r)!=session.Key)throw new Exception("Сеанс изменился. Обновите историю.");
     if(profile!=r.Profile){profile=r.Profile;options=null;if(!String.IsNullOrEmpty(profile))try{options=Data.Read<Options>(profile);}catch{}}
     pack.Samples.Add(Measure20.Take(r,options));
    }
   }
  }
  if(pack.Samples.Count!=ids.Count||ids.Count==0)throw new Exception("Часть замеров недоступна. Обновите историю.");
  pack.Samples=pack.Samples.OrderBy(r=>r.At).ToList();
  pack.Incidents=Cases19(session.Rows).OrderBy(c=>c.Start).Select(Break20.Take).ToList();
  return pack;
 }
}
