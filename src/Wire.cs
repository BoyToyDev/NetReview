using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

// Only visible TLS record headers and clear handshake messages are interpreted.
public sealed class VisibleTls {
 readonly List<byte> data=new List<byte>();
 bool opaque;
 public string Host="",HandshakeId="";
 static string Alert(int n){
  switch(n){
   case 0:return "close_notify";case 10:return "unexpected_message";case 20:return "bad_record_mac";
   case 40:return "handshake_failure";case 42:return "bad_certificate";case 45:return "certificate_expired";
   case 46:return "certificate_unknown";case 47:return "illegal_parameter";case 48:return "unknown_ca";
   case 50:return "decode_error";case 70:return "protocol_version";case 71:return "insufficient_security";
   case 80:return "internal_error";case 112:return "unrecognized_name";case 120:return "no_application_protocol";
   default:return "код "+n;
  }
 }
 public void Feed(byte[] a,int pos,int count,Action<string> emit){
  while(!opaque&&count>0){
   int want=data.Count<5?5:5+data[3]*256+data[4];
   int take=Math.Min(count,want-data.Count);
   for(int j=0;j<take;j++)data.Add(a[pos++]);count-=take;
   if(data.Count<5)break;
   int kind=data[0],n=data[3]*256+data[4];
   if(kind<20||kind>23||data[1]!=3||data[2]>4||n>18432||n==0){opaque=true;data.Clear();break;}
   if(data.Count<5+n)continue;
   var record=data.ToArray();data.Clear();
   if(kind==20){emit("ChangeCipherSpec");opaque=true;}
   else if(kind==23){emit("TLS • защищённая запись");opaque=true;}
   else if(kind==21){emit(n==2&&(record[5]==1||record[5]==2)?"TLS Alert • "+Alert(record[6]):"TLS Alert • содержимое недоступно");}
   else for(int i=5;i+4<=record.Length;){
    int size=record[i+1]*65536+record[i+2]*256+record[i+3];
    if(size>record.Length-i-4){emit("TLS • часть сообщения");break;}
    if(record[i]==1&&size>=38){
     if(HandshakeId=="")HandshakeId=BitConverter.ToString(record,i+6,32);
     if(i==5)Host=Dump.Name(record,0,record.Length);
     emit("ClientHello");
    }else if(record[i]==2&&size>=38){
     bool retry=BitConverter.ToString(record,i+6,32).Replace("-","")=="CF21AD74E59A6111BE1D8C021E65B891C2A211167ABB8C5E079E09E2C8A8339C";
     emit(retry?"HelloRetryRequest":"ServerHello");
    }else if(record[i]==11)emit("Certificate");
    else if(record[i]==14)emit("ServerHelloDone");
    i+=4+size;
   }
  }
 }
}
public class WireEvent {
 public double Ms;public int Frame,Hop;public bool Right,Warning;public string Text;
 public string Line(){return String.Format("{0,9:0.0} мс   {1}   {2}   {3}   {4}",Ms,Right?"→":"←",Text,Hop>0?"TTL/HL "+Hop:"",Frame>0?"#"+Frame:"");}
}
public class WireFlow {
 public List<WireEvent> Rows=new List<WireEvent>();
 public WireFlow Copy(){
  var result=(WireFlow)MemberwiseClone();result.Rows=Rows.ToList();return result;
 }
 public bool OutReset,ConflictOut;
 public string HandshakeId="";
 public string Label="",Host="",Client="",Source="",Note="";
 public bool Partial,Conflict,Hello,Server,ResetAfter,AlertSeen,Retry,Truncated;
 public int BaseHop,OddHop,OddFrame,FirstConflict,MaxFrame;
 public long Received,Sent;public double Gap;public long BeforeGap;
 public override string ToString(){return Source+"  "+Label+"  "+Host;}
 public void Add(double ms,bool right,string name,int frame=0,int hop=0,bool warn=false){
  if(name.StartsWith("ClientHello")&&right)Hello=true;
  if(name.StartsWith("ServerHello")&&!right)Server=true;
  if(name=="HelloRetryRequest"&&!right)Retry=true;
  if(name.StartsWith("TLS Alert")){AlertSeen=true;warn=true;}
  if(name=="RST"&&right)OutReset=true;
  if(name=="RST"&&!right&&Hello&&!Server&&!Retry)ResetAfter=true;
  var ev=new WireEvent{Ms=ms,Right=right,Text=name,Frame=frame,Hop=hop,Warning=warn};
  if(Rows.Count<100)Rows.Add(ev);
  else{Truncated=true;if(warn&&Rows.Count<112)Rows.Add(ev);}
 }
 public string Summary(){
  var s=new List<string>();
  if(Hello)s.Add(Server?"Видны ClientHello и ServerHello.":Retry?"Сервер запросил повтор ClientHello.":"После ClientHello в записи не виден ServerHello.");
  if(ResetAfter)s.Add("Входящий RST после ClientHello до ServerHello.");
  if(OutReset)s.Add("Виден исходящий RST от клиента.");
  if(AlertSeen)s.Add("Зафиксирован TLS Alert.");
  if(OddFrame>0)s.Add("Кадр #"+OddFrame+" • TTL/HL со стороны сервера "+OddHop+" вместо "+BaseHop+".");
  if(Conflict)s.Add("Кадр #"+FirstConflict+" • разные данные в одном диапазоне TCP "+(ConflictOut?"от клиента.":"со стороны сервера."));
  if(OddFrame>0||Conflict||ResetAfter)s.Add("Источник аномалии и номер узла по этой записи не установлены.");
  if(Partial)s.Add("Начало или часть потока отсутствует. Разбор неполный.");
  if(Truncated)s.Add("Число событий на диаграмме ограничено.");
  if(Note!="")s.Add(Note);
  return String.Join(" ",s);
 }
 public string Report(){
  return ToString()+"\r\n"+Summary()+"\r\n"+String.Join("\r\n",Rows.Select(x=>x.Line()));
 }
}
public partial class Dump {
 // Limit retained data, including when the input contains many unrelated streams.
 const int Budget=16*1024*1024;
 int retained;
 class Direction {
  public uint Start; public bool HasStart;public int Used;public byte[] Prefix;
  public VisibleTls Parser=new VisibleTls();
 }
 void Inspect(Session s,byte[] a,int x,int payload,int end,int hop,double time,string left,string right,int flags,bool cut){
  if(s.Flow==null)return;
  var f=s.Flow;bool syn=(flags&2)!=0,ack=(flags&16)!=0;
  if(f.Client==""){
   f.Client=syn?(ack?right:left):((U(a,x)==443||U(a,x)==80||payload+5<end&&a[payload]==22&&a[payload+5]==2)?right:left);
   if(!syn||ack)f.Partial=true;
  }
  bool outgoing=left==f.Client;
  var d=outgoing?s.Up:s.Down;double ms=(time-s.First)*1000;
  int len=end-payload;f.MaxFrame=frames;
  if(cut)f.Partial=true;
  Action<string,bool> add=(name,warn)=>f.Add(ms,outgoing,name,frames,hop,warn);
  if(!outgoing&&hop>0){
   if(f.BaseHop==0)f.BaseHop=hop;
   else if(f.BaseHop!=hop&&f.OddFrame==0){
    f.OddHop=hop;f.OddFrame=frames;add("Изменение TTL/HL "+f.BaseHop+" → "+hop,true);
   }
  }
  uint seq=V(a,x+4);
  if(syn){
   add(ack?"SYN-ACK":"SYN",false);seq=unchecked(seq+1);
   if(!d.HasStart){d.Start=seq;d.HasStart=true;}
  }
  if(!syn&&ack&&len==0&&(flags&5)==0&&f.Rows.Count==2)add("ACK",false);
  if(len>0){
   if(!outgoing&&time-s.Last>f.Gap){f.Gap=time-s.Last;f.BeforeGap=f.Received;}
   if(cut&&len>=9&&a[payload]==22&&a[payload+1]==3&&U(a,payload+3)+5>len){
    if(outgoing&&a[payload+5]==1)add("ClientHello • усечённый заголовок",false);
    if(!outgoing&&a[payload+5]==2)add("ServerHello • усечённый заголовок",false);
   }
   if(outgoing)f.Sent+=len;else f.Received+=len;
   if(!d.HasStart){d.HasStart=true;d.Start=seq;}
   long offset=unchecked((int)(seq-d.Start));
   if(offset>=32768&&d.Used>=32768){/* Prefix inspected, counters continue. */}
   else if(offset<0||offset>d.Used){f.Partial=true;}
   else if(offset<32768){
    int at=(int)offset;int count=Math.Min(len,32768-at);
    int overlap=Math.Min(d.Used-at,count);
    for(int i=0;i<overlap;i++)if(a[payload+i]!=d.Prefix[at+i]){
     if(!f.Conflict){f.Conflict=true;f.ConflictOut=outgoing;f.FirstConflict=frames;add("Разные данные TCP",true);}break;
    }
    if(overlap==count&&f.Rows.Count<26)add("Повтор TCP • "+len+" Б",false);
    if(at+count>d.Used){
     int need=at+count;
     if(d.Prefix==null||d.Prefix.Length<need){
      int old=d.Prefix==null?0:d.Prefix.Length;
      int cap=Math.Min(32768,Math.Max(need,Math.Max(256,old*2)));
      if(retained+cap-old<=Budget){Array.Resize(ref d.Prefix,cap);retained+=cap-old;}else f.Partial=true;
     }
     if(d.Prefix!=null&&d.Prefix.Length>=need){
      int more=count-overlap;
      Buffer.BlockCopy(a,payload+overlap,d.Prefix,d.Used,more);d.Used+=more;
      int before=f.Rows.Count;
      d.Parser.Feed(a,payload+overlap,more,name=>add(name,false));
      if(outgoing)f.HandshakeId=d.Parser.HandshakeId;
      if(outgoing&&d.Parser.Host!="")s.Host=d.Parser.Host;
      if(before==f.Rows.Count&&f.Rows.Count<16)add("TCP • "+len+" Б",false);
     }
    }
   }
  }
  if((flags&4)!=0)add("RST",true);
  if((flags&1)!=0)add("FIN",false);
  if((flags&7)==0&&U(a,x+14)==0)add("Zero Window",true);
 }
 public List<WireFlow> Flows=new List<WireFlow>();
}
