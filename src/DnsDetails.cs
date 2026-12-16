using System;
using System.Linq;
using System.Net;
using System.IO;
using System.Text;
using System.Diagnostics;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

static class DnsDetails
{
    // DNS_RECORDW in the x64 Windows ABI, including its variable-length data.
    [StructLayout(LayoutKind.Sequential)]
    struct Record {
        public IntPtr Next, Owner;
        public ushort Type, Length;
        public uint Flags, Ttl, Reserved;
    }
    [DllImport("dnsapi.dll", CharSet=CharSet.Unicode, ExactSpelling=true)]
    static extern int DnsQuery_W(string name, ushort type, uint flags, IntPtr extra, out IntPtr first, IntPtr reserved);
    [DllImport("dnsapi.dll")]
    static extern void DnsRecordListFree(IntPtr first, int freeType);
    static readonly Dictionary<ushort,string> Types=new Dictionary<ushort,string>{
        {1,"A"},{28,"AAAA"},{5,"CNAME"},{2,"NS"},{15,"MX"},{16,"TXT"}};
    static readonly SemaphoreSlim slots=new SemaphoreSlim(4);
    static string Text(IntPtr p) { return Marshal.PtrToStringUni(p)??""; }
    static string Decode(Record r, IntPtr data){
        if(r.Type==1||r.Type==28){
            int n=r.Type==1?4:16;if(r.Length<n)return "";
            var raw=new byte[n]; Marshal.Copy(data,raw,0,n);return new IPAddress(raw).ToString();
        }
        if(r.Type==16){
            int n=Math.Min(Marshal.ReadInt32(data),Math.Max(0,(r.Length-8)/8));
            return String.Concat(Enumerable.Range(0,n).Select(i=>Text(Marshal.ReadIntPtr(data,8+i*8))));
        }
        if(r.Length<8)return "";
        return (r.Type==15&&r.Length>=10?((ushort)Marshal.ReadInt16(data,8))+" ":"")+Text(Marshal.ReadIntPtr(data));
    }
    static string Query(string host, ushort type, bool cache){
        var sw=Stopwatch.StartNew();IntPtr first=IntPtr.Zero;
        try{
            int code=DnsQuery_W(host,type,cache?16U:0U,IntPtr.Zero,out first,IntPtr.Zero);
            var output=new List<string>();
            for(var ptr=first;ptr!=IntPtr.Zero;){
                var rec=(Record)Marshal.PtrToStructure(ptr,typeof(Record));
                if(Types.ContainsKey(rec.Type)&&(rec.Flags&3)==1){
                    string value=Decode(rec,IntPtr.Add(ptr,Marshal.SizeOf(typeof(Record))));
                    output.Add(Types[rec.Type]+"   "+Text(rec.Owner)+"   "+value.Replace("\r"," ").Replace("\n"," ")+"   TTL "+rec.Ttl+" с");
                }
                ptr=rec.Next;
            }
            string status=code==9003?"имя не найдено":code==9701||code==9501||code==0?"нет записи":"код DNS "+code;
            return Types[type]+"  ·  "+sw.ElapsedMilliseconds+" мс   "+(output.Count==0?status:"\r\n  "+String.Join("\r\n  ",output.Distinct()));
        }finally{if(first!=IntPtr.Zero)DnsRecordListFree(first,1);}
    }
    static async Task<string> Bounded(string host,ushort type,bool cache,int ms,CancellationToken ct){
        if(!await slots.WaitAsync(ms,ct))return Types[type]+"   очередь DNS занята";
        var task=Task.Run(()=>{try{return Query(host,type,cache);}finally{slots.Release();}});
        try{return await Probe.Limit(task,ms,ct);}catch(TimeoutException){return Types[type]+"   истёк тайм-аут";}
    }
    public static async Task<string> Read(string host,bool full,int ms,CancellationToken token){
        IPAddress a;if(IPAddress.TryParse(host,out a))return "Указан IP. Для просмотра DNS введите имя.";
        host=new System.Globalization.IdnMapping().GetAscii(host).TrimEnd('.');
        var b=new StringBuilder("Системный DNS Windows • "+host+"\r\n");
        if(full){
            try{
                var lines=File.ReadLines(Path.Combine(Environment.SystemDirectory,@"drivers\etc\hosts")).Select(l=>l.Split('#')[0].Split(new[]{' ','\t'},StringSplitOptions.RemoveEmptyEntries)).Where(x=>x.Skip(1).Any(z=>z.TrimEnd('.').Equals(host,StringComparison.OrdinalIgnoreCase))).Select(x=>x[0]).Distinct().ToArray();
                b.AppendLine("hosts   "+(lines.Length==0?"совпадений нет":String.Join(", ",lines)));
            }catch(Exception ex){b.AppendLine("hosts   "+ex.Message);}
            b.AppendLine(Explain.Header("Локальные ответы до проверки"));
            b.AppendLine(String.Join("\r\n",await Task.WhenAll(new ushort[]{1,28}.Select(t=>Bounded(host,t,true,ms,token)))));
        }
        b.AppendLine(Explain.Header("Ответы резолвера и TTL"));
        var types=full?Types.Keys.ToArray():new ushort[]{1,28,5};
        b.AppendLine(String.Join("\r\n",await Task.WhenAll(types.Select(t=>Bounded(host,t,false,ms,token)))));
        return b.Append("Отсутствие AAAA, MX или TXT у отдельного имени допустимо. TTL зависит от кеша.").ToString();
    }
}
