using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

public partial class Route
{
    public class Sample {
        public DateTime At; public string Host; public double Ms;
    }
    readonly object gate=new object();
    readonly List<List<Sample>> history=new List<List<Sample>>();
    readonly List<string> changes=new List<string>();
    public Action<string> Changed;
    public int VisibleHops {get;private set;}
    void Event(string message){
        string line=DateTime.Now.ToString("HH:mm:ss")+"   "+message;
        lock(gate){changes.Add(line);if(changes.Count>300)changes.RemoveAt(0);}
        if(Changed!=null)Changed(message);
    }
    public void Observe(int index,string host,double ms,DateTime at){
        string previous=null;
        lock(gate){
            while(history.Count<=index)history.Add(new List<Sample>());
            var list=history[index];
            var last=list.LastOrDefault(x=>x.Host!=null);
            if(last!=null&&host!=null&&last.Host!=host)previous=last.Host;
            list.Add(new Sample{At=at,Host=host,Ms=ms});
            if(list.Count>3700)list.RemoveRange(0,list.Count-3600);
        }
        if(previous!=null)Event("Узел "+(index+1)+"   "+previous+" → "+host);
    }
    public void SaveRound(int n,DateTime? measuredAt=null){
        if(VisibleHops!=0 && n!=VisibleHops && Rows[n-1].Answered)Event("Длина маршрута   "+VisibleHops+" → "+n);
        VisibleHops=n;
        var at=measuredAt??DateTime.Now;
        for(int i=0;i<n;i++)Observe(i,Rows[i].Answered?Rows[i].Name:null,Rows[i].Last,at);
    }
    public Sample[] Window(int index,int minutes){
        var since=minutes==0?DateTime.MinValue:DateTime.Now.AddMinutes(-minutes);
        lock(gate)return index<0||index>=history.Count?new Sample[0]:history[index].Where(s=>s.At>=since).ToArray();
    }
    public string Changes(){lock(gate)return String.Join("\r\n",changes.AsEnumerable().Reverse());}
}

public partial class App
{
    Route activePath;
    bool updatingRoute;
    void ShowPath(Route value){
        var grid=Get<DataGrid>("HopsGrid");int index=grid.SelectedIndex;
        if(value==null||value.Rows==null)grid.ItemsSource=null;
        else{
            var rows=value.Rows;
            grid.ItemsSource=rows.Take(value.VisibleHops==0?rows.TakeWhile(h=>h.Sent>0).Count():value.VisibleHops).Select((h,n)=>new {
                TTL=n+1,Узел=h.Name,Пропуски=((h.Sent-h.Got)/(double)Math.Max(1,h.Sent)).ToString("P1"),
                Отправлено=h.Sent,Ответов=h.Got,Мин=h.Got>0?h.Min.ToString("F1"):"—",Среднее=h.Got>0?(h.Total/h.Got).ToString("F1"):"—",Макс=h.Got>0?h.Max.ToString("F1"):"—",Последний=h.Answered?h.Last.ToString("F1"):"—"
            }).ToList();
            if(index>=0&&index<grid.Items.Count&&activePath==value)grid.SelectedIndex=index;
        }
        if(activePath!=value){
            activePath=value;Get<ComboBox>("HopIndex").Items.Clear();
        }
        var message=Box("Mtr");
        message.Visibility=grid.Items.Count==0&&value!=null?Visibility.Visible:Visibility.Collapsed;
        DrawRoute();
    }
    void DrawRoute(){
        if(updatingRoute)return;
        var canvas=Get<Canvas>("HopGraph");var picker=Get<ComboBox>("HopIndex");
        canvas.Children.Clear();
        if(activePath==null){Label("HopStats","Запустите MTR для просмотра графика.");Box("Changes").Clear();return;}
        updatingRoute=true;
        try{
            while(picker.Items.Count<activePath.VisibleHops)picker.Items.Add("Узел "+(picker.Items.Count+1));
            while(picker.Items.Count>activePath.VisibleHops)picker.Items.RemoveAt(picker.Items.Count-1);
            if(picker.SelectedIndex<0&&picker.Items.Count>0)picker.SelectedIndex=picker.Items.Count-1;
            int idx=picker.SelectedIndex;
            var data=activePath.Window(idx,new[]{0,1,5,15,60}[Math.Max(0,Get<ComboBox>("Span").SelectedIndex)]);
            var good=data.Where(x=>x.Host!=null).ToArray();
            string changes=activePath.Changes();
            Box("Changes").Text=changes==""?"Смены адресов не зафиксированы.":changes;
            if(data.Length==0){Label("HopStats","Ожидание измерений…");return;}
            double top=Math.Max(1,good.Select(x=>x.Ms).DefaultIfEmpty().Max());
            double width=Math.Max(1,canvas.ActualWidth),height=Math.Max(1,canvas.ActualHeight-22);
            int bins=Math.Max(1,(int)(width/4));
            int step=(int)Math.Ceiling((double)data.Length/bins);
            double dx=Math.Min(10,width/Math.Ceiling((double)data.Length/step));
            for(int i=0;i<data.Length;i+=step){
                var batch=new ArraySegment<Route.Sample>(data,i,Math.Min(step,data.Length-i));
                double peak=batch.Where(x=>x.Host!=null).Select(x=>x.Ms).DefaultIfEmpty().Max();
                int lost=batch.Count(x=>x.Host==null);
                var rect=new Rectangle{Width=Math.Max(1,dx-1),Height=lost==batch.Count?height:Math.Max(4,height*peak/top),
                    Fill=lost==batch.Count?Brushes.IndianRed:lost>0?Brushes.DarkOrange:(Brush)w.FindResource("Strong"),
                    ToolTip=String.Format("{0:HH:mm:ss}   {1}   пик {2:F1} мс   без ответа {3}/{4}",data[i].At,data[i].Host??"—",peak,lost,batch.Count)};
                Canvas.SetLeft(rect,(width-dx)*(data[i].At-data[0].At).TotalMilliseconds/Math.Max(1,(data.Last().At-data[0].At).TotalMilliseconds));Canvas.SetBottom(rect,19);canvas.Children.Add(rect);
            }
            Axis20(canvas,data[0].At,data.Last().At);
            Label("HopStats",String.Format("{0}   •   ответы {1}/{2}   •   без ответа {3:P1}   •   {4}",
                good.Length>0?good.Last().Host:"—",good.Length,data.Length,1-(double)good.Length/data.Length,
                good.Length==0?"нет измерений RTT":String.Format("мин / ср / макс   {0:F1} / {1:F1} / {2:F1} мс",good.Min(x=>x.Ms),good.Average(x=>x.Ms),good.Max(x=>x.Ms))));
        }finally{updatingRoute=false;}
    }
}
