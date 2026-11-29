using System.Diagnostics;
using System.Net.Sockets;
using System.Text;

namespace keyupMusic4
{
    /// <summary>
    /// 规则配置网页的 HTTP 接口，复用 Socket 的 TCP 监听（默认 127.0.0.1:13000）。
    /// 浏览器打开 http://127.0.0.1:13000/rules 即可拖拽配置；其他请求原样交回 Socket.handle。
    /// </summary>
    public static class RulesHttp
    {
        public static bool TryRoute(string request, NetworkStream stream)
        {
            try
            {
                var first = FirstLine(request);
                var parts = first.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length < 2) return false;

                var method = parts[0].ToUpperInvariant();
                var path = parts[1].Split('?')[0].TrimEnd('/');
                if (path == "") path = "/";

                if (method == "OPTIONS") return false; // 预检交给原 resp

                switch (path)
                {
                    case "/":
                        Write(stream, 302, "text/plain", "");
                        return true;
                    case "/rules":
                    case "/rules.html":
                        if (method == "GET") { Write(stream, 200, "text/html; charset=utf-8", RulesWebPage.Html); return true; }
                        return false;

                    case "/api/rules":
                        if (method == "GET")
                        {
                            Write(stream, 200, "application/json; charset=utf-8", RuleStore.GetJson());
                            return true;
                        }
                        if (method == "POST")
                        {
                            var body = Body(request);
                            var r = RuleStore.SaveJson(body);
                            Write(stream, 200, "application/json; charset=utf-8",
                                  $"{{\"ok\":{(r.ok ? "true" : "false")},\"message\":\"{Escape(r.message)}\"}}");
                            return true;
                        }
                        return false;

                    case "/api/reload":
                        if (method == "GET" || method == "POST")
                        {
                            var r = RuleStore.Reload();
                            Write(stream, 200, "application/json; charset=utf-8",
                                  $"{{\"ok\":{(r.ok ? "true" : "false")},\"message\":\"{Escape(r.message)}\"}}");
                            return true;
                        }
                        return false;

                    case "/api/status":
                        if (method == "GET")
                        {
                            var rules = RuleStore.Current.Rules;
                            Write(stream, 200, "application/json; charset=utf-8",
                                  $"{{\"ok\":true,\"path\":\"{Escape(RuleStore.FilePath)}\",\"count\":{rules.Count},\"enabled\":{rules.Count(x => x.Enabled)},\"process\":\"{Escape(Common.ProcessName)}\"}}");
                            return true;
                        }
                        return false;

                    case "/api/processes":
                        if (method == "GET")
                        {
                            var names = Process.GetProcesses()
                                .Select(p => { try { return p.ProcessName; } catch { return ""; } })
                                .Where(n => !string.IsNullOrWhiteSpace(n))
                                .Distinct(StringComparer.OrdinalIgnoreCase)
                                .OrderBy(n => n)
                                .Select(n => "\"" + Escape(n) + "\"");
                            Write(stream, 200, "application/json; charset=utf-8", "[" + string.Join(",", names) + "]");
                            return true;
                        }
                        return false;

                    case "/api/test":
                        if (method == "POST")
                        {
                            var body = Body(request);
                            try
                            {
                                var rule = RuleJson.Read("{\"Rules\":[" + body + "]}").Rules.FirstOrDefault();
                                if (rule == null) { Write(stream, 200, "application/json", "{\"ok\":false,\"message\":\"空规则\"}"); return true; }
                                RuleActions.Execute(rule);
                                Write(stream, 200, "application/json; charset=utf-8", "{\"ok\":true,\"message\":\"已执行一次\"}");
                            }
                            catch (Exception ex)
                            {
                                Write(stream, 200, "application/json; charset=utf-8", $"{{\"ok\":false,\"message\":\"{Escape(ex.Message)}\"}}");
                            }
                            return true;
                        }
                        return false;
                }
                return false;
            }
            catch (Exception ex)
            {
                Log.log("RulesHttp: " + ex.Message);
                return false;
            }
        }

        private static string FirstLine(string request)
        {
            var idx = request.IndexOf("\r\n", StringComparison.Ordinal);
            return idx > 0 ? request.Substring(0, idx) : request;
        }

        private static string Body(string request)
        {
            var idx = request.IndexOf("\r\n\r\n", StringComparison.Ordinal);
            return idx >= 0 ? request.Substring(idx + 4) : "";
        }

        private static string Escape(string s) =>
            (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "").Replace("\n", "\\n");

        private static void Write(NetworkStream stream, int code, string contentType, string body)
        {
            var bytes = Encoding.UTF8.GetBytes(body ?? "");
            var reason = code switch { 200 => "OK", 302 => "Found", 204 => "No Content", _ => "OK" };
            var head =
                $"HTTP/1.1 {code} {reason}\r\n" +
                "Access-Control-Allow-Origin: *\r\n" +
                "Access-Control-Allow-Methods: GET, POST, OPTIONS\r\n" +
                "Access-Control-Allow-Headers: Content-Type\r\n" +
                "Cache-Control: no-store\r\n" +
                (code == 302 ? "Location: /rules\r\n" : "") +
                $"Content-Type: {contentType}\r\n" +
                $"Content-Length: {bytes.Length}\r\n" +
                "\r\n";
            var headBytes = Encoding.UTF8.GetBytes(head);
            stream.Write(headBytes, 0, headBytes.Length);
            if (bytes.Length > 0) stream.Write(bytes, 0, bytes.Length);
        }
    }
}
