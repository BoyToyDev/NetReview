using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Net;
using System.Collections.Generic;
public partial class Dump {
 public System.Threading.CancellationToken Cancellation;
 static int U(byte[] a,int p){return a[p]*256+a[p+1];}
 static uint V(byte[] a,int p){return ((uint)U(a,p)<<16)+(uint)U(a,p+2);}
 static uint N(byte[] a,int p,bool le){return le?BitConverter.ToUInt32(a,p):V(a,p);}
 class Session {
 public WireFlow Flow;public Direction Up,Down;
 public string A,B,Label,Host="";public int Num,Frames,Resets,Zero,Repeats,FirstReset,FirstRepeat;public bool Fin,Syn,Ack;public long Bytes;public double First,Last,Gap;
 public HashSet<long> Seen=new HashSet<long>();
 }
 int frames,skipped,otherBlocks;public int FrameCount{get{return frames;}}List<Session> all=new List<Session>();Dictionary<string,Session> current=new Dictionary<string,Session>();
 internal static string Name(byte[] a,int p,int end){
 try{
 if(p+48<end&&a[p]==22&&a[p+5]==1){
 int q=p+43;q+=1+a[q];q+=2+U(a,q);q+=1+a[q];int last=Math.Min(end,q+2+U(a,q));q+=2;
 while(q+9<=last){int size=U(a,q+2);if(U(a,q)==0&&a[q+6]==0){int l=U(a,q+7);if(l>0&&l<=253&&q+9+l<=last)return Encoding.ASCII.GetString(a,q+9,l).ToLowerInvariant();}q+=4+size;}
 }else if(p+10<end && (a[p]==71||a[p]==80||a[p]==72)){
 string h=Encoding.ASCII.GetString(a,p,Math.Min(4096,end-p));int i=h.IndexOf("\r\nHost: ",StringComparison.OrdinalIgnoreCase);if(i>=0)return h.Substring(i+8).Split('\r',':')[0].Trim().ToLowerInvariant();}
 }catch(IndexOutOfRangeException){}return "";
 }
 void Packet(byte[] a,int p,int len,int link,double time){
 frames++;int end=p+len;if(end>a.Length||len<20)return;
 if(link==1){int proto=U(a,p+12);p+=14;while((proto==0x8100||proto==0x88a8)&&p+4<end){proto=U(a,p+2);p+=4;}if(proto!=2048&&proto!=34525)return;}
 else if(link==0)p+=4;else if(link==113)p+=16;else if(link!=101&&link!=228&&link!=229){skipped++;return;}
 if(p+20>end)return;int size=0,offset=0,x=0;
 bool cut=false;int hop=0;if(a[p]>>4==4){if((a[p]&15)<5)return;hop=a[p+8];cut=p+U(a,p+2)>end;if(a[p+9]!=6||(U(a,p+6)&16383)!=0)return;size=4;offset=p+12;x=p+4*(a[p]&15);if(U(a,p+2)!=0)end=Math.Min(end,p+U(a,p+2));}
 else if(a[p]>>4==6&&p+40<=end){if(a[p+6]!=6)return;hop=a[p+7];cut=p+40+U(a,p+4)>end;size=16;offset=p+8;x=p+40;end=Math.Min(end,p+40+U(a,p+4));}else return;
 if(x+20>end)return;int payload=x+(a[x+12]>>4)*4;if(payload<x+20||payload>end)return;
 string src=new IPAddress(new ArraySegment<byte>(a,offset,size).ToArray()).ToString(),dst=new IPAddress(new ArraySegment<byte>(a,offset+size,size).ToArray()).ToString();
 var left="["+src+"]:"+U(a,x);var right="["+dst+"]:"+U(a,x+2);bool dir=String.CompareOrdinal(left,right)<0;var key=dir?left+" ↔ "+right:right+" ↔ "+left;
 int f=a[x+13];bool syn=(f&2)!=0,ack=(f&16)!=0;Session s;
 if(!current.TryGetValue(key,out s)||(syn&&!ack&&(s.Fin||s.Ack))){s=new Session{A=src,B=dst,Label=key,First=time,Last=time,Num=all.Count+1};if(tracked<1500&&(ipFilter==null||ipFilter==src||ipFilter==dst)){
 s.Flow=new WireFlow{Label="#"+s.Num+"   "+key};s.Up=new Direction();s.Down=new Direction();tracked++;}
 all.Add(s);current[key]=s;}
 Inspect(s,a,x,payload,end,hop,time,left,right,f,cut);
 s.Frames++;s.Gap=Math.Max(s.Gap,time-s.Last);s.Last=time;s.Syn|=syn&&!ack;s.Ack|=syn&&ack;s.Fin|=(f&5)!=0;
 if((f&4)!=0&&s.Resets++==0)s.FirstReset=frames;
 if((f&7)==0&&U(a,x+14)==0)s.Zero++;
 if(payload<end){s.Bytes+=end-payload;long seq=((long)V(a,x+4)<<17)+((end-payload)<<1)+(dir?1:0);if(!s.Seen.Add(seq)&&s.Repeats++==0)s.FirstRepeat=frames;
 if(s.Host=="")s.Host=Name(a,payload,end);}
 }
 int tracked;string ipFilter;
 List<int> links=new List<int>();List<double> res=new List<double>();bool le=true;
 long next;
 void SelectFlows(IEnumerable<Session> list){
  Flows.Clear();
  foreach(var s in list)if(s.Flow!=null){
   s.Flow.Host=s.Host;Flows.Add(s.Flow);
  }
 }
 public void Follow(string path,string ip){
  ipFilter=ip;
  using(var br=new BinaryReader(new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))){
   br.BaseStream.Position=next;ReadBlocks(br,true);
  }
  SelectFlows(all.Where(v=>v.A==ip||v.B==ip));
 }
 void ReadBlocks(BinaryReader br,bool live){
 var st=br.BaseStream;
 while(st.Position<st.Length){Cancellation.ThrowIfCancellationRequested();
 if(live&&st.Length-st.Position<12)break;byte[] h=br.ReadBytes(12);if(h.Length<12)throw new InvalidDataException("Неполный блок");
 if(BitConverter.ToUInt32(h,0)==0x0A0D0D0A){le=h[8]==0x4d;links.Clear();res.Clear();}
 uint type=N(h,0,le);int block=(int)N(h,4,le);if(live&&block>=16&&block<=16777216&&block-12>st.Length-st.Position)break;if(block<16||block>16777216||block-12>st.Length-st.Position)throw new InvalidDataException("Некорректный размер блока PCAPNG");
 byte[] a=br.ReadBytes(block-12);if(N(a,a.Length-4,le)!=block)throw new InvalidDataException("Повреждён блок PCAPNG");
 if(type==1){links.Add(le?BitConverter.ToUInt16(h,8):U(h,8));double unit=1e-6;
 for(int j=4;j+4<a.Length-4;){int k=le?BitConverter.ToUInt16(a,j):U(a,j),n=le?BitConverter.ToUInt16(a,j+2):U(a,j+2);if(k==0)break;if(k==9&&n==1)unit=Math.Pow(a[j+4]<128?10:2,-(a[j+4]&127));j+=4+((n+3)&~3);}res.Add(unit);}
 if(type==2||type==3)otherBlocks++;if(type==6&&a.Length>=20){var i=(int)N(h,8,le);int len=(int)N(a,8,le);if(i>=0&&i<links.Count&&len>=0&&len<=a.Length-20)Packet(a,16,len,links[i],(N(a,0,le)*4294967296.0+N(a,4,le))*res[i]);}
 next=st.Position;
 }
 }
 public string Read(string file,string filter,bool subs){
 string host=String.IsNullOrWhiteSpace(filter)?"":Probe.Parse(filter).DnsSafeHost.TrimEnd('.').ToLowerInvariant();
 IPAddress parsed;ipFilter=IPAddress.TryParse(host,out parsed)?parsed.ToString():null;if(ipFilter!=null)host=ipFilter;
 using(var br=new BinaryReader(File.OpenRead(file))){
 var st=br.BaseStream;uint magic=br.ReadUInt32();st.Position=0;
 if(magic==0x0A0D0D0A){
 ReadBlocks(br,false);
 }
 else{
 bool le=magic==0xa1b2c3d4||magic==0xa1b23c4d;
 if(!le&&magic!=0xd4c3b2a1&&magic!=0x4d3cb2a1)throw new InvalidDataException("Ожидается PCAP или PCAPNG.");
 var h=br.ReadBytes(24);if(h.Length<24)throw new InvalidDataException("Неполный заголовок PCAP");int link=(int)N(h,20,le)&65535;
 while(st.Position<st.Length){Cancellation.ThrowIfCancellationRequested();var rec=br.ReadBytes(16);if(rec.Length<16)throw new InvalidDataException("Неполный кадр PCAP");int n=(int)N(rec,8,le);if(n<0||n>16777216||n>st.Length-st.Position)throw new InvalidDataException("Повреждён кадр");Packet(br.ReadBytes(n),0,n,link,N(rec,0,le)+N(rec,4,le)*(magic==0xa1b23c4d||magic==0x4d3cb2a1?1e-9:1e-6));}
 }}
 var matches=all.Where(s=>host==""||s.Host==host||s.A==host||s.B==host||(subs&&s.Host.EndsWith("."+host,StringComparison.Ordinal))).ToList();
 SelectFlows(matches);
 var b=new StringBuilder(Path.GetFileName(file)+"   •   кадров "+frames+"   •   TCP "+matches.Count+" из "+all.Count+"   •   фильтр "+(host==""?"все":host)+"\r\n");
 if(otherBlocks>0)b.AppendLine("Есть неподдерживаемые блоки пакетов PCAPNG: "+otherBlocks+". Сводка неполная.");
 if(frames==0){b.AppendLine(otherBlocks==0?"Пустая запись. В файле нет кадров. Смена фильтра анализа не поможет.":"Нет поддерживаемых кадров. Пересохраните файл как PCAPNG с блоками Enhanced Packet.");
 b.AppendLine("Для новой записи проверьте адаптер и IP, затем откройте сайт во время записи или включите контроль TLS. Браузер мог использовать другой адрес, прокси, кеш или QUIC (UDP).");return b.ToString();}
 if(all.Count==0){b.AppendLine("Кадры есть, но TCP-соединений не распознано. UDP и QUIC в сводку не входят. Неизвестных типов канала: "+skipped);return b.ToString();}
 if(matches.Count==0){b.AppendLine("В файле есть TCP-соединения, но фильтр не совпал. Очистите его для обзора всех адресов. Имя может быть скрыто или отсутствовать в записи.");return b.ToString();}
 b.AppendLine("RST "+matches.Sum(x=>x.Resets)+"   нулевое окно "+matches.Sum(x=>x.Zero)+"   возможные повторы "+matches.Sum(x=>x.Repeats)+"   SYN без SYN-ACK "+matches.Count(x=>x.Syn&&!x.Ack));
 b.AppendLine("Диаграммы   "+Flows.Count+"   •   ClientHello "+Flows.Count(f=>f.Hello)+"   •   ServerHello "+Flows.Count(f=>f.Server)+"   •   Alert "+Flows.Count(f=>f.AlertSeen)+"   •   входящих RST после ClientHello "+Flows.Count(f=>f.ResetAfter));
 if(Flows.Count<matches.Count)b.AppendLine("Подробный анализ ограничен первыми 1500 подходящими TCP-сеансами. Уточните IP.");
 var detailed=Flows.Where(v=>v.Hello||v.Conflict||v.OddFrame>0||v.AlertSeen).ToList();
 if(detailed.Count>50)b.AppendLine("В отчёте приведены первые 50 хронологий. Остальные доступны через «Диаграмма».");
 foreach(var flow in detailed.Take(50))
 b.AppendLine("\r\n"+flow.Report()+"\r\nВходящий TCP • "+flow.Received+" Б с повторами. Наибольшая пауза перед данными "+flow.Gap.ToString("F3")+" с, до неё получено "+flow.BeforeGap+" Б.");
 if(skipped>0)b.AppendLine("Неизвестный тип канала, пропущено кадров: "+skipped);
 foreach(var g in matches.GroupBy(s=>s.Host).OrderByDescending(g=>g.Count()))b.AppendLine((g.Key==""?"Без видимого имени":g.Key)+"    "+g.Count()+" соед.    "+g.Sum(x=>x.Bytes)+" байт TCP");
 b.AppendLine("\r\nИмя — из видимого SNI или HTTP Host. Повтор — совпадение номера и длины сегмента. Не доказывает потерю. UDP/QUIC не входят.");
 foreach(var s in matches.Take(1500))b.AppendFormat("\r\n#{0}   {1}   {2}\r\nКадров {3}   байт {4}   макс. пауза {5:F3} с   RST {6} {7}   Zero Window {8}   повторы {9} {10} {11}\r\n",s.Num,s.Label,s.Host,s.Frames,s.Bytes,s.Gap,s.Resets,s.FirstReset>0?"(кадр "+s.FirstReset+")":"",s.Zero,s.Repeats,s.FirstRepeat>0?"(кадр "+s.FirstRepeat+")":"",s.Syn&&!s.Ack?"SYN без SYN-ACK":"");
 if(matches.Count>1500)b.AppendLine("Подробности ограничены 1500 соединениями.");
 if(matches.Count==0)b.AppendLine("Совпадений нет. Имя может быть скрыто, разбито на сегменты или отсутствовать в захвате.");
 return b.ToString();
 }
}

