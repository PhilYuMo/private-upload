using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace PrivateUpload;

internal sealed class UploadServer
{
    private const string CookieName = "pu_sid";
    private const int CookieMaxAgeSeconds = 30 * 24 * 60 * 60;
    private const int MaxLoginFailures = 10;
    private static readonly TimeSpan LoginLockDuration = TimeSpan.FromMinutes(5);
    private static readonly JsonSerializerOptions JsonOutputOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private readonly AppConfig _config;
    private readonly SharedFilesStore _sharedFiles;
    private readonly object _sync = new();
    private readonly object _loginSync = new();
    private readonly Dictionary<string, LoginState> _loginAttempts = new();

    private TcpListener _listener;
    private CancellationTokenSource _cts;
    private Task _acceptLoop;

    public UploadServer(AppConfig config, SharedFilesStore sharedFiles)
    {
        _config = config;
        _sharedFiles = sharedFiles;
    }

    public event Action<TextMessage> TextReceived;

    public int Port { get; private set; }

    public bool IsRunning
    {
        get
        {
            lock (_sync)
            {
                return _listener != null;
            }
        }
    }

    public int Start()
    {
        lock (_sync)
        {
            if (_listener != null) return Port;
            (TcpListener listener, int port) = BindAvailable(_config.Port);
            _cts = new CancellationTokenSource();
            _listener = listener;
            Port = port;
            _acceptLoop = Task.Run(() => AcceptLoopAsync(listener, _cts.Token));
            return port;
        }
    }

    public void Stop()
    {
        TcpListener listener;
        CancellationTokenSource cts;
        Task acceptLoop;
        lock (_sync)
        {
            listener = _listener;
            cts = _cts;
            acceptLoop = _acceptLoop;
            _listener = null;
            _cts = null;
            _acceptLoop = null;
        }
        if (listener == null) return;
        try { cts?.Cancel(); } catch { }
        try { listener.Stop(); } catch { }
        try { cts?.Dispose(); } catch { }
        try { acceptLoop?.Wait(1500); } catch { }
    }

    private static (TcpListener Listener, int Port) BindAvailable(int preferredPort)
    {
        var candidates = new List<int>();
        if (preferredPort > 0) candidates.Add(preferredPort);
        for (int p = 18080; p <= 18090; p++)
        {
            if (p != preferredPort) candidates.Add(p);
        }
        for (int i = 0; i < 48; i++)
        {
            candidates.Add(Random.Shared.Next(20000, 60000));
        }
        candidates.Add(0);

        foreach (int candidate in candidates)
        {
            TcpListener listener = null;
            try
            {
                listener = new TcpListener(IPAddress.Any, candidate);
                listener.Start();
                int actualPort = ((IPEndPoint)listener.LocalEndpoint).Port;
                if (actualPort <= 0)
                {
                    listener.Stop();
                    continue;
                }
                return (listener, actualPort);
            }
            catch
            {
                try { listener?.Stop(); } catch { }
            }
        }
        throw new IOException("没有可用端口");
    }

    private async Task AcceptLoopAsync(TcpListener listener, CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await listener.AcceptTcpClientAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }
            catch (SocketException)
            {
                if (cancellationToken.IsCancellationRequested) break;
                continue;
            }
            catch (Exception ex)
            {
                Log.Error("accept", ex);
                break;
            }
            _ = Task.Run(() => HandleClient(client));
        }
    }

    private void HandleClient(TcpClient client)
    {
        try
        {
            using (client)
            {
                client.NoDelay = true;
                using NetworkStream stream = client.GetStream();
                stream.ReadTimeout = 60000;
                stream.WriteTimeout = 15000;
                string remoteIp = (client.Client.RemoteEndPoint as IPEndPoint)?.Address.ToString() ?? "unknown";
                HttpRequestData request;
                try
                {
                    request = HttpRequestData.Read(stream);
                }
                catch (IOException)
                {
                    return;
                }
                catch (Exception ex)
                {
                    Log.Error("read request", ex);
                    return;
                }
                HandleRequest(stream, request, remoteIp);
            }
        }
        catch (IOException)
        {
        }
        catch (Exception ex)
        {
            Log.Error("client", ex);
        }
    }

    private void HandleRequest(NetworkStream stream, HttpRequestData request, string remoteIp)
    {
        string tokenPath = "/" + _config.Token;
        string path = request.Path;

        if (path == tokenPath)
        {
            SendRedirect(stream, 302, tokenPath + "/");
            return;
        }

        if (path == tokenPath + "/")
        {
            if (request.Method != "GET")
            {
                SendJson(stream, 405, new ErrorResponse { Error = "Method Not Allowed" });
                return;
            }
            if (!IsAuthed(request))
                SendHtml(stream, 200, BuildLoginPage(""));
            else
                SendHtml(stream, 200, BuildAppPage());
            return;
        }

        if (path == tokenPath + "/login")
        {
            if (request.Method == "GET")
            {
                SendRedirect(stream, 302, tokenPath + "/");
                return;
            }
            if (request.Method != "POST")
            {
                SendJson(stream, 405, new ErrorResponse { Error = "Method Not Allowed" });
                return;
            }
            HandleLogin(stream, request, remoteIp, tokenPath);
            return;
        }

        if (path == tokenPath + "/upload")
        {
            if (request.Method != "POST")
            {
                SendJson(stream, 405, new ErrorResponse { Error = "Method Not Allowed" });
                return;
            }
            if (!IsAuthed(request))
            {
                SendJson(stream, 401, new ErrorResponse { Error = "未登录或登录已过期，请刷新页面重新输入密码" });
                return;
            }
            HandleUpload(stream, request);
            return;
        }

        if (path == tokenPath + "/text")
        {
            if (request.Method != "POST")
            {
                SendJson(stream, 405, new ErrorResponse { Error = "Method Not Allowed" });
                return;
            }
            if (!IsAuthed(request))
            {
                SendJson(stream, 401, new ErrorResponse { Error = "未登录或登录已过期，请刷新页面重新输入密码" });
                return;
            }
            HandleText(stream, request);
            return;
        }

        if (path == tokenPath + "/files")
        {
            if (request.Method != "GET")
            {
                SendJson(stream, 405, new ErrorResponse { Error = "Method Not Allowed" });
                return;
            }
            if (!IsAuthed(request))
            {
                SendJson(stream, 401, new ErrorResponse { Error = "未登录或登录已过期，请刷新页面重新输入密码" });
                return;
            }
            SendJson(stream, 200, new FilesResponse { Files = _sharedFiles.Snapshot() });
            return;
        }

        string downloadPrefix = tokenPath + "/download/";
        if (path.StartsWith(downloadPrefix, StringComparison.Ordinal))
        {
            if (request.Method != "GET")
            {
                SendJson(stream, 405, new ErrorResponse { Error = "Method Not Allowed" });
                return;
            }
            if (!IsAuthed(request))
            {
                SendRedirect(stream, 302, tokenPath + "/");
                return;
            }
            HandleDownload(stream, path[downloadPrefix.Length..]);
            return;
        }

        SendJson(stream, 404, new ErrorResponse { Error = "Not Found" });
    }

    private bool IsAuthed(HttpRequestData request)
    {
        string cookieHeader = request.GetHeader("cookie");
        if (string.IsNullOrEmpty(cookieHeader)) return false;
        string expected = CryptoUtil.SessionCookie(_config.Password, _config.SessionSalt);
        foreach (string part in cookieHeader.Split(';'))
        {
            int idx = part.IndexOf('=');
            if (idx <= 0) continue;
            string name = part[..idx].Trim();
            if (!name.Equals(CookieName, StringComparison.Ordinal)) continue;
            string value = part[(idx + 1)..].Trim();
            if (CryptoUtil.FixedTimeEquals(value, expected)) return true;
        }
        return false;
    }

    private string BuildLoginPage(string error)
    {
        return ResourceLoader.ReadText("login.html").Replace("__ERROR__", WebUtility.HtmlEncode(error ?? ""));
    }

    private string BuildAppPage()
    {
        return ResourceLoader.ReadText("app.html").Replace("__DEST__", WebUtility.HtmlEncode(_config.Destination ?? ""));
    }

    private void HandleLogin(NetworkStream stream, HttpRequestData request, string remoteIp, string tokenPath)
    {
        lock (_loginSync)
        {
            if (_loginAttempts.TryGetValue(remoteIp, out LoginState existing) && existing.LockedUntil > DateTime.UtcNow)
            {
                SendLoginError(stream, 429, "尝试次数过多，请 5 分钟后再试。");
                return;
            }
        }

        if (request.IsChunked)
        {
            SendLoginError(stream, 400, "请求无效。");
            return;
        }
        if (request.HasContentLength && request.ContentLength > 4096)
        {
            SendLoginError(stream, 413, "请求过大。");
            return;
        }

        string body;
        try
        {
            MaybeSendContinue(stream, request);
            body = request.ReadBodyText();
        }
        catch
        {
            SendLoginError(stream, 400, "请求无效。");
            return;
        }

        string supplied = ParseFormValue(body, "password");
        if (!CryptoUtil.FixedTimeEquals(supplied, _config.Password))
        {
            lock (_loginSync)
            {
                if (!_loginAttempts.TryGetValue(remoteIp, out LoginState state))
                {
                    state = new LoginState();
                    _loginAttempts[remoteIp] = state;
                }
                state.Failures++;
                if (state.Failures >= MaxLoginFailures)
                {
                    state.Failures = 0;
                    state.LockedUntil = DateTime.UtcNow.Add(LoginLockDuration);
                }
            }
            Thread.Sleep(350);
            SendLoginError(stream, 401, "密码不正确，请重试。");
            return;
        }

        lock (_loginSync)
        {
            _loginAttempts.Remove(remoteIp);
        }

        string cookieValue = CryptoUtil.SessionCookie(_config.Password, _config.SessionSalt);
        string setCookie = CookieName + "=" + cookieValue +
                           "; Max-Age=" + CookieMaxAgeSeconds +
                           "; Path=" + tokenPath + "; HttpOnly; SameSite=Strict";
        SendRedirect(stream, 303, tokenPath + "/", setCookie);
    }

    private void SendLoginError(NetworkStream stream, int status, string message)
    {
        SendHtml(stream, status, BuildLoginPage(message));
    }

    private void HandleUpload(NetworkStream stream, HttpRequestData request)
    {
        string rawName = request.GetHeader("x-filename");
        if (string.IsNullOrEmpty(rawName) || request.IsChunked || !request.HasContentLength)
        {
            SendJson(stream, 400, new ErrorResponse { Error = "上传请求无效" });
            return;
        }
        if (request.ContentLength < 0)
        {
            SendJson(stream, 400, new ErrorResponse { Error = "Content-Length 无效" });
            return;
        }

        string decodedName;
        try
        {
            decodedName = Uri.UnescapeDataString(rawName);
        }
        catch
        {
            decodedName = rawName;
        }
        string safeName = FileNameUtil.Sanitize(decodedName);
        string destination = _config.Destination;
        string tempPath = Path.Combine(destination, ".upload-" + Guid.NewGuid().ToString("N") + ".part");

        try
        {
            Directory.CreateDirectory(destination);
            MaybeSendContinue(stream, request);
            long written;
            using (var file = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, FileOptions.SequentialScan))
            {
                written = request.CopyBodyTo(file);
            }
            if (written != request.ContentLength)
            {
                try { File.Delete(tempPath); } catch { }
                SendJson(stream, 400, new ErrorResponse { Error = "上传不完整，请重试" });
                return;
            }

            string lastModified = request.GetHeader("x-last-modified");
            if (long.TryParse(lastModified, out long ms))
            {
                try
                {
                    DateTime utc = DateTimeOffset.FromUnixTimeMilliseconds(ms).UtcDateTime;
                    File.SetLastWriteTimeUtc(tempPath, utc);
                }
                catch
                {
                }
            }

            string savedName = FileNameUtil.MoveUnique(tempPath, destination, safeName);
            SendJson(stream, 200, new UploadResponse { Ok = true, SavedName = savedName, Size = written });
        }
        catch (Exception ex)
        {
            try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
            Log.Error("upload", ex);
            try
            {
                SendJson(stream, 500, new ErrorResponse { Error = "保存失败，请重试" });
            }
            catch
            {
            }
        }
    }

    private void HandleText(NetworkStream stream, HttpRequestData request)
    {
        if (request.IsChunked || !request.HasContentLength)
        {
            SendJson(stream, 400, new ErrorResponse { Error = "请求无效" });
            return;
        }
        // 最多 10000 字；按 URL 编码后最坏约 90000 字节（每个中文字符 %XX%XX%XX），留足余量。
        if (request.ContentLength > 262144)
        {
            SendJson(stream, 413, new ErrorResponse { Error = "文字过长，最多 " + TextInbox.MaxTextLength + " 字" });
            return;
        }
        string body;
        try
        {
            MaybeSendContinue(stream, request);
            body = request.ReadBodyText();
        }
        catch
        {
            SendJson(stream, 400, new ErrorResponse { Error = "请求无效" });
            return;
        }
        string text = ParseFormValue(body, "text");
        if (string.IsNullOrWhiteSpace(text))
        {
            SendJson(stream, 400, new ErrorResponse { Error = "请输入要发送的文字" });
            return;
        }
        if (text.Length > TextInbox.MaxTextLength)
        {
            SendJson(stream, 400, new ErrorResponse { Error = "文字过长，最多 " + TextInbox.MaxTextLength + " 字" });
            return;
        }
        TextMessage message;
        try
        {
            message = TextInbox.Save(_config.Destination, text);
        }
        catch (Exception ex)
        {
            Log.Error("save text", ex);
            SendJson(stream, 500, new ErrorResponse { Error = "保存文字失败，请重试" });
            return;
        }
        try
        {
            TextReceived?.Invoke(message);
        }
        catch (Exception ex)
        {
            Log.Error("text received handler", ex);
        }
        SendJson(stream, 200, new TextResponse
        {
            Ok = true,
            SavedName = message.SavedName,
            ReceivedAt = new DateTimeOffset(message.ReceivedAt).ToUnixTimeMilliseconds(),
        });
    }

    private void HandleDownload(NetworkStream stream, string id)
    {
        if (id.Length == 0 || id.IndexOf('/') >= 0 || id.IndexOf('\\') >= 0 ||
            !_sharedFiles.TryGetDownload(id, out string fullPath, out string name, out _))
        {
            SendHtml(stream, 404, BuildNoticePage("文件不存在，或已从电脑的发送列表中移除。"));
            return;
        }
        try
        {
            using (var file = new FileStream(fullPath, FileMode.Open, FileAccess.Read,
                       FileShare.ReadWrite | FileShare.Delete, 81920, FileOptions.SequentialScan))
            {
                long length = file.Length;
                SendDownloadHeaders(stream, name, length);
                CopyStream(file, stream, length);
            }
        }
        catch (FileNotFoundException)
        {
            SendHtml(stream, 404, BuildNoticePage("文件不存在，或已从电脑的发送列表中移除。"));
        }
        catch (DirectoryNotFoundException)
        {
            SendHtml(stream, 404, BuildNoticePage("文件不存在，或已从电脑的发送列表中移除。"));
        }
        catch (IOException)
        {
            // 客户端中途断开或读取失败：结束本次连接即可。
        }
        catch (Exception ex)
        {
            Log.Error("download", ex);
        }
    }

    private static void SendDownloadHeaders(NetworkStream stream, string name, long length)
    {
        string displayName = string.IsNullOrEmpty(name) ? "download.bin" : name;
        string ascii = AsciiFallbackName(displayName);
        string header =
            "HTTP/1.1 200 OK\r\n" +
            "Connection: close\r\n" +
            "Content-Type: application/octet-stream\r\n" +
            "Content-Length: " + length + "\r\n" +
            "Content-Disposition: attachment; filename=\"" + ascii + "\"; filename*=UTF-8''" + Uri.EscapeDataString(displayName) + "\r\n" +
            "Cache-Control: no-store\r\n" +
            "X-Content-Type-Options: nosniff\r\n\r\n";
        byte[] bytes = Encoding.ASCII.GetBytes(header);
        stream.Write(bytes, 0, bytes.Length);
    }

    private static string AsciiFallbackName(string name)
    {
        var sb = new StringBuilder(name.Length);
        foreach (char c in name)
        {
            if (c >= 0x20 && c <= 0x7e && c != '"' && c != '\\' && c != ';') sb.Append(c);
            else sb.Append('_');
        }
        string result = sb.ToString().Trim();
        if (result.Length == 0) result = "download.bin";
        if (result.Length > 100) result = result[..100];
        return result;
    }

    private static void CopyStream(Stream source, Stream destination, long length)
    {
        byte[] buffer = new byte[81920];
        long remaining = length;
        while (remaining > 0)
        {
            int read = source.Read(buffer, 0, (int)Math.Min(buffer.Length, remaining));
            if (read <= 0) break;
            destination.Write(buffer, 0, read);
            remaining -= read;
        }
    }

    private static string BuildNoticePage(string message)
    {
        return "<!doctype html><html lang=\"zh-CN\"><head><meta charset=\"utf-8\">" +
               "<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">" +
               "<title>私密文件上传</title><style>" +
               "body{margin:0;background:#eef2f7;color:#182433;font-family:-apple-system,BlinkMacSystemFont,\"Segoe UI\",\"PingFang SC\",\"Microsoft YaHei\",sans-serif;min-height:100vh;display:flex;justify-content:center;padding:24px 16px}" +
               ".card{width:100%;max-width:560px;background:#fff;border-radius:18px;padding:24px;box-shadow:0 10px 30px rgba(15,35,60,.10);align-self:center}" +
               "h1{font-size:22px;margin:0 0 12px}p{color:#5a6b7f;font-size:14px;line-height:1.7;margin:0 0 18px}" +
               "a{display:inline-block;background:#0a66ff;color:#fff;text-decoration:none;font-size:15px;font-weight:600;padding:11px 24px;border-radius:10px}" +
               "</style></head><body><main class=\"card\"><h1>私密文件上传</h1><p>" +
               WebUtility.HtmlEncode(message) +
               "</p><a href=\"./\">返回上传页</a></main></body></html>";
    }

    private static void MaybeSendContinue(NetworkStream stream, HttpRequestData request)
    {
        string expect = request.GetHeader("expect");
        if (!string.IsNullOrEmpty(expect) &&
            expect.IndexOf("100-continue", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            byte[] bytes = Encoding.ASCII.GetBytes("HTTP/1.1 100 Continue\r\n\r\n");
            stream.Write(bytes, 0, bytes.Length);
        }
    }

    private static string ParseFormValue(string body, string key)
    {
        if (string.IsNullOrEmpty(body)) return "";
        foreach (string pair in body.Split('&'))
        {
            int idx = pair.IndexOf('=');
            string name = idx >= 0 ? pair[..idx] : pair;
            string value = idx >= 0 ? pair[(idx + 1)..] : "";
            string decodedName;
            string decodedValue;
            try
            {
                decodedName = Uri.UnescapeDataString(name.Replace('+', ' '));
                decodedValue = Uri.UnescapeDataString(value.Replace('+', ' '));
            }
            catch
            {
                continue;
            }
            if (decodedName == key) return decodedValue;
        }
        return "";
    }

    private static void SendHtml(NetworkStream stream, int status, string html)
    {
        SendResponse(stream, status, "text/html; charset=utf-8", Encoding.UTF8.GetBytes(html));
    }

    private static void SendJson(NetworkStream stream, int status, object payload)
    {
        byte[] body = JsonSerializer.SerializeToUtf8Bytes(payload, JsonOutputOptions);
        SendResponse(stream, status, "application/json; charset=utf-8", body);
    }

    private static void SendRedirect(NetworkStream stream, int status, string location, string setCookie = null)
    {
        SendResponse(stream, status, null, Array.Empty<byte>(), location, setCookie);
    }

    private static void SendResponse(NetworkStream stream, int status, string contentType, byte[] body,
        string location = null, string setCookie = null)
    {
        string reason = status switch
        {
            200 => "OK",
            302 => "Found",
            303 => "See Other",
            400 => "Bad Request",
            401 => "Unauthorized",
            404 => "Not Found",
            405 => "Method Not Allowed",
            411 => "Length Required",
            413 => "Payload Too Large",
            429 => "Too Many Requests",
            500 => "Internal Server Error",
            _ => "OK",
        };
        var sb = new StringBuilder();
        sb.Append("HTTP/1.1 ").Append(status).Append(' ').Append(reason).Append("\r\n");
        sb.Append("Connection: close\r\n");
        sb.Append("Cache-Control: no-store\r\n");
        sb.Append("X-Content-Type-Options: nosniff\r\n");
        sb.Append("X-Frame-Options: DENY\r\n");
        sb.Append("Referrer-Policy: no-referrer\r\n");
        if (contentType != null) sb.Append("Content-Type: ").Append(contentType).Append("\r\n");
        if (!string.IsNullOrEmpty(location)) sb.Append("Location: ").Append(location).Append("\r\n");
        if (!string.IsNullOrEmpty(setCookie)) sb.Append("Set-Cookie: ").Append(setCookie).Append("\r\n");
        sb.Append("Content-Length: ").Append(body.Length).Append("\r\n\r\n");
        byte[] headBytes = Encoding.ASCII.GetBytes(sb.ToString());
        stream.Write(headBytes, 0, headBytes.Length);
        if (body.Length > 0) stream.Write(body, 0, body.Length);
    }

    private sealed class LoginState
    {
        public int Failures;
        public DateTime LockedUntil;
    }

    private sealed class ErrorResponse
    {
        public string Error { get; set; } = "";
    }

    private sealed class UploadResponse
    {
        public bool Ok { get; set; }
        public string SavedName { get; set; } = "";
        public long Size { get; set; }
    }

    private sealed class TextResponse
    {
        public bool Ok { get; set; }
        public string SavedName { get; set; } = "";
        public long ReceivedAt { get; set; }
    }

    private sealed class FilesResponse
    {
        public List<SharedFileInfo> Files { get; set; } = new();
    }
}
