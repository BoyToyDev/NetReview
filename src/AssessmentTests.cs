using System;
using System.Linq;

public static class AssessmentTests
{
    static void Check(Result r, string area, string verdict)
    {
        r.Findings=Assessment.Evaluate(r);
        if(!r.Findings.Any(x=>x.Area==area && x.Verdict==verdict))
            throw new Exception("Неверная оценка: "+area);
        var copy=Data.Read<Result>(Data.Export(r,"JSON"));
        if(Assessment.Text(copy)!=Assessment.Text(r) || !Data.Export(r,"HTML").Contains(verdict)
           || !r.Report().Contains(verdict) || !Data.Export(r,"CSV").Contains(verdict))
            throw new Exception("Ошибка экспорта оценки");
    }
    public static void Run()
    {
        var tls = new Result{Ip="192.0.2.1",Stage="TLS",TcpConnected=true,ErrorKind="TimedOut",WebRequested=true};
        Check(tls,"Согласование TLS","Сбой этапа");
        Check(tls,"Веб-приложение","Мало данных");
        if(Review.Evaluate(tls,new Options(),new Result[0]).Level>2)throw new Exception("Single timeout");
        Check(new Result{Stage="DNS"},"Разрешение имени","Сбой этапа");
        Check(new Result{Stage="TCP",ErrorKind="ConnectionRefused"},"Подключение TCP","Сбой этапа");
        Check(new Result{Stage="TCP",ErrorKind="AccessDenied"},"Локальный доступ","Запрещён");
        Check(new Result{Code="503",Stage="HTTP"},"Сервер или шлюз","Ошибка HTTP");
        Check(new Result{Code="403",Stage="HTTP"},"Доступ к странице","Ограничен");
        Check(new Result{Code="200",Stage="Содержимое"},"Содержимое","Расхождение");
        Check(new Result{Code="200",Stage="HTTP",Ok=true,PingSent=3},"Доступ к странице","Есть ответ");
        Check(new Result{Stage="ICMP",LiteralIp=true},"Разрешение имени","Не требуется");
        if(Data.Read<Result>("{\"State\":\"OK\"}").Report().Contains("Оценка причин"))throw new Exception("Старый отчёт");
    }
}
