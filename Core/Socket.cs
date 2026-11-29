using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using static keyupMusic4.Common;

namespace keyupMusic4
{
    public class Socket
    {
        private const string Hostname = "127.0.0.1";
        private static readonly int pport = LoadInt("Socket.port", 13000);

        /// <summary>规则配置网页使用的端口。</summary>
        public static int Port => pport;

        private static int LoadInt(string key, int defaultValue)
        {
            try
            {
                var v = GetConfigValue(key);
                return int.TryParse(v, out var r) ? r : defaultValue;
            }
            catch { return defaultValue; }
        }

        public static TcpListener listener;
        public static TcpClient client;
        public static NetworkStream stream;
        public static bool socket_run = true;
        public Socket()
        {
            if (!socket_run) return;
            StartServer();
        }
        public static void StartServer(int port = 0)
        {
            if (port == 0) port = pport;
            Task.Run(() =>
            {
                try
                {
                    using (listener = new TcpListener(IPAddress.Any, port))
                    {
                        listener.Start();
                        while (true)
                        {
                            client = listener.AcceptTcpClient();
                            stream = client.GetStream();

                            // 读取完整请求（POST 规则 JSON 可能超过 1KB，按 Content-Length 补读）
                            string request = ReadFullRequest(stream);

                            // 配置网页与 API 优先路由
                            if (RulesHttp.TryRoute(request, stream))
                            {
                                client.Dispose();
                                stream.Dispose();
                                continue;
                            }

                            resp(request);

                            // 解析请求并获取查询参数
                            var queryParams = ParseQueryParameters(request);
                            if (!string.IsNullOrEmpty(queryParams))
                                request = queryParams;
                            else
                            {
                                int idx = request.IndexOf("\r\n\r\n");
                                if (idx >= 0) request = request.Substring(idx + 4);
                            }

                            handle(request);
                            client.Dispose();
                            stream.Dispose();
                        }
                    }
                }
                catch (Exception)
                {

                }
            });
        }
        /// <summary>读取完整 HTTP 请求：头读完后按 Content-Length 补读请求体（规则 JSON 可能较大）。</summary>
        private static string ReadFullRequest(NetworkStream ns)
        {
            var ms = new MemoryStream();
            var buf = new byte[8192];
            string text = "";
            while (true)
            {
                int n;
                try { n = ns.Read(buf, 0, buf.Length); } catch { break; }
                if (n <= 0) break;
                ms.Write(buf, 0, n);
                text = Encoding.UTF8.GetString(ms.ToArray());

                int headerEnd = text.IndexOf("\r\n\r\n", StringComparison.Ordinal);
                if (headerEnd < 0)
                {
                    if (ms.Length > 65536) break;
                    continue;
                }

                int len = ParseContentLength(text);
                if (ms.Length >= headerEnd + 4 + len) break;
                if (ms.Length > 2_000_000) break;
            }
            return text;
        }

        private static int ParseContentLength(string request)
        {
            foreach (var line in request.Split("\r\n"))
            {
                if (line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
                {
                    if (int.TryParse(line.Substring(15).Trim(), out var n)) return n;
                }
            }
            return 0;
        }

        private static string ParseQueryParameters(string request)
        {
            var parameters = "";

            // 提取请求行（第一行）
            int endOfFirstLine = request.IndexOf("\r\n");
            if (endOfFirstLine <= 0)
                return parameters;

            string firstLine = request.Substring(0, endOfFirstLine);
            string[] parts = firstLine.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2)
                return parameters;

            string url = parts[1];

            // 提取查询字符串（?后面的部分）
            int queryStart = url.IndexOf('?');
            if (queryStart == -1)
                return parameters;

            string queryString = url.Substring(queryStart + 1);

            return queryString;
        }
        private static void resp(string request)
        {
            string[] lines = request.Split(new[] { "\r\n" }, StringSplitOptions.None);
            string methodLine = lines[0];
            string method = methodLine.Split(' ')[0];

            string responseContent = "";
            string httpResponse = "";

            if (method == "OPTIONS")
            {
                // 预检请求响应
                httpResponse =
                    "HTTP/1.1 204 No Content\r\n" +
                    "Access-Control-Allow-Origin: *\r\n" +
                    "Access-Control-Allow-Methods: POST, GET, OPTIONS\r\n" +
                    "Access-Control-Allow-Headers: Content-Type\r\n" +
                    "Access-Control-Max-Age: 86400\r\n" +
                    "\r\n";
            }
            else
            {
                // 实际请求处理
                responseContent = "yo";

                httpResponse =
                    "HTTP/1.1 200 OK\r\n" +
                    "Access-Control-Allow-Origin: *\r\n" +
                    "Content-Type: text/plain\r\n" +
                    $"Content-Length: {Encoding.UTF8.GetByteCount(responseContent)}\r\n" +
                    "\r\n" +
                    responseContent;
            }

            byte[] responseBuffer = Encoding.UTF8.GetBytes(httpResponse);
            stream.Write(responseBuffer, 0, responseBuffer.Length);
        }


        public static void handle(string msg)
        {
            if (!string.IsNullOrEmpty(msg))
            {
                Task.Run(() =>
                {
                    try
                    {
                        if (msg.Contains(Huan.start_check_str) || msg.Contains(Huan.start_check_str2))
                            huan.start_catch(msg);
                        else if (Huan.refAction.Where(a => msg.StartsWith(a.Key)).Count() == 1)
                            Huan.refAction.Where(a => msg.StartsWith(a.Key)).ToList().First().Value();
                        else if (msg.StartsWith(Huan.start_reflection))
                            huan.reflection_catch(msg);
                        else if (msg.StartsWith(Huan.start_next))
                            huan.next_catch(msg);
                        else if (msg.StartsWith(Huan.huan_invoke))
                            huan.Invoke(() => { huan.label1.Text = msg.Substring(11); });
                        //else if (msg.StartsWith(download_image_prix))
                        //    download_image(msg);
                        else if (Band.band_handle(msg))
                            Band.Button1(msg);
                    }
                    catch (Exception ex)
                    {
                        log("Socket handle error: " + ex.Message);
                    }
                });
            }
        }
        public static void socket_write(string msg)
        {
            using (var client = new TcpClient(Hostname, pport))
            using (var stream = client.GetStream())
            {
                byte[] data = Encoding.UTF8.GetBytes(msg);
                stream.Write(data, 0, data.Length);
            }
        }
    }

}