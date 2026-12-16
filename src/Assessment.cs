using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text;

public class Finding
{
    public string Area, Verdict, Evidence;
    public Finding() {}
    public Finding(string area, string verdict, string evidence)
    {
        Area = area;
        Verdict = verdict;
        Evidence = evidence;
    }
}

public static class Assessment
{
    const string Unknown = "Мало данных";
    const string Unlikely = "Маловероятно";
    const string Failed = "Сбой этапа";

    public static Finding[] Evaluate(Result r)
    {
        var rows = new List<Finding>();
        int code;
        bool http = int.TryParse(r.Code, out code) && code >= 100 && code <= 599;
        bool reached = http || r.TcpConnected;
        bool tcpError = !r.Ok && r.Stage == "TCP";
        bool tlsError = !r.Ok && r.Stage == "TLS";
        bool dnsError = !r.Ok && r.Stage == "DNS";
        string response = "Получен HTTP " + code + ".";
        string connected = "Установлено TCP-соединение с " + r.Ip + ".";
        string measured = r.PingSent > 0 ? " Ответов Ping " + r.PingReceived + " из " + r.PingSent + "." : "";
        string evidence = (http ? response : connected) + measured;

        if (r.ErrorKind == "AccessDenied")
            rows.Add(new Finding("Локальный доступ", "Запрещён", "Windows отклонила сетевую операцию. Проверьте правила для приложения."));
        else
            rows.Add(new Finding("Обрыв локальной сети", reached ? Unlikely : Unknown,
                reached ? evidence : "Нет подтверждения обрыва локальной связи." + measured));

        if (dnsError)
            rows.Add(new Finding("Разрешение имени", Failed, "Системный запрос адреса не завершился успешно. Причина может быть в имени или доступе к DNS."));
        else if (r.LiteralIp)
            rows.Add(new Finding("Разрешение имени", "Не требуется", "Цель задана IP-адресом."));
        else if (!String.IsNullOrEmpty(r.Ip))
            rows.Add(new Finding("Сбой DNS", Unlikely, "Система вернула " + r.Ip + ". Правильность адреса отдельно не проверялась."));

        if (r.TcpConnected)
            rows.Add(new Finding("Подключение TCP", "Успешно", connected));
        else if (tcpError)
            rows.Add(new Finding("Подключение TCP", Failed, r.ErrorKind == "ConnectionRefused" ?
                "Получен явный отказ в соединении." : r.ErrorKind == "TimedOut" ?
                "Не удалось подключиться за отведённое время." : "Соединение не установлено. Код ошибки — " + r.ErrorKind + "."));

        if (tlsError)
            rows.Add(new Finding("Согласование TLS", Failed, r.ErrorKind == "TimedOut" ?
                "Время ожидания TLS 1.2 истекло после подключения TCP." :
                "После подключения TCP защищённый сеанс установить не удалось."));
        else if (r.TlsConnected)
            rows.Add(new Finding("Согласование TLS", "Успешно", "Завершено согласование TLS 1.2 с проверкой сертификата."));
        else if (r.TlsRequested)
            rows.Add(new Finding("Согласование TLS", "Пропущено", "Предыдущий этап не завершился."));

        if (!http)
            rows.Add(new Finding("Веб-приложение", Unknown, !r.WebRequested ? "Запрос страницы не выбран." :
                r.Stage == "HTTP" ? "HTTP-ответ не получен. Состояние приложения неизвестно." :
                "До запроса страницы проверка не дошла."));
        else if (code >= 500)
            rows.Add(new Finding("Сервер или шлюз", "Ошибка HTTP", response + " Ошибку мог вернуть промежуточный сервер."));
        else if (code == 401 || code == 403 || code == 429)
            rows.Add(new Finding("Доступ к странице", "Ограничен", response + (code == 429 ?
                " Сервис ограничил частоту запросов." : "Проверьте права и необходимость входа.")));
        else if (code >= 400)
            rows.Add(new Finding("Запрос страницы", "Ошибка HTTP", response + " Проверьте путь и условия запроса."));
        else if (r.Stage == "Содержимое")
            rows.Add(new Finding("Содержимое", "Расхождение", response + " В начале ответа нет ожидаемого текста."));
        else if (!r.Ok)
            rows.Add(new Finding("Чтение ответа", Failed, response + " Чтение прервалось после заголовков."));
        else
            rows.Add(new Finding("Доступ к странице", "Есть ответ", response + " Доступность остальных функций сайта неизвестна."));

        if (r.PingSent > r.PingReceived)
            rows.Add(new Finding("Потери в сети", Unknown, measured.Trim() + " ICMP может обрабатываться с меньшим приоритетом."));
        rows.Add(new Finding("Сетевая фильтрация", r.Ok && http && code < 400 ? "Нет признаков" : Unknown,
            http ? response + " По коду ответа нельзя определить источник сетевых ограничений." :
            "По одному замеру причину установить нельзя."));
        return rows.ToArray();
    }

    public static string Text(Result r)
    {
        if (r.Findings == null) return "";
        return String.Join("\r\n", r.Findings.Where(x=>x!=null).Select(x =>
            String.Format("{0,-22}  {1,-15}  {2}", x.Area, x.Verdict, x.Evidence)));
    }

    public static string Html(Result r)
    {
        if (r.Findings == null) return "";
        var b = new StringBuilder("<table style='width:100%;text-align:left;border-spacing:0 10px'><tr><th>Проверка</th><th>Оценка</th><th>Основание</th></tr>");
        foreach (var f in r.Findings.Where(x=>x!=null))
            b.AppendFormat("<tr><td style='width:25%'>{0}</td><td style='width:20%'><b>{1}</b></td><td>{2}</td></tr>",
                WebUtility.HtmlEncode(f.Area),WebUtility.HtmlEncode(f.Verdict),WebUtility.HtmlEncode(f.Evidence));
        return b.Append("</table>").ToString();
    }
}


