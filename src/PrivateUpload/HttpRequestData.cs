using System.IO;
using System.Net.Sockets;
using System.Text;

namespace PrivateUpload;

internal sealed class HttpRequestData
{
    public string Method { get; private set; } = "";
    public string Path { get; private set; } = "";
    public Dictionary<string, string> Headers { get; } = new(StringComparer.OrdinalIgnoreCase);
    public bool HasContentLength { get; private set; }
    public long ContentLength { get; private set; } = -1;
    public bool IsChunked { get; private set; }

    private byte[] _bodyPrefix = Array.Empty<byte>();
    private int _bodyPrefixPos;
    private NetworkStream _stream;

    public string GetHeader(string name)
    {
        return Headers.TryGetValue(name, out string value) ? value : null;
    }

    public static HttpRequestData Read(NetworkStream stream)
    {
        var request = new HttpRequestData { _stream = stream };
        using var headerBuffer = new MemoryStream();
        byte[] chunk = new byte[8192];
        int headerEnd = -1;

        while (headerEnd < 0)
        {
            int read = stream.Read(chunk, 0, chunk.Length);
            if (read <= 0) throw new IOException("连接已关闭");
            headerBuffer.Write(chunk, 0, read);
            if (headerBuffer.Length > 65536) throw new IOException("请求头过大");
            byte[] all = headerBuffer.GetBuffer();
            headerEnd = FindHeaderEnd(all, (int)headerBuffer.Length);
        }

        byte[] bytes = headerBuffer.ToArray();
        string headerText = Encoding.ASCII.GetString(bytes, 0, headerEnd);
        string[] lines = headerText.Split("\r\n", StringSplitOptions.None);
        if (lines.Length == 0) throw new IOException("请求为空");

        string[] requestLine = lines[0].Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (requestLine.Length < 3) throw new IOException("请求行无效");
        request.Method = requestLine[0].ToUpperInvariant();
        string target = requestLine[1];
        if (target.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            target.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            if (Uri.TryCreate(target, UriKind.Absolute, out Uri uri)) target = uri.PathAndQuery;
        }
        int queryIndex = target.IndexOf('?');
        request.Path = queryIndex >= 0 ? target[..queryIndex] : target;

        for (int i = 1; i < lines.Length; i++)
        {
            string line = lines[i];
            if (string.IsNullOrEmpty(line)) continue;
            int colon = line.IndexOf(':');
            if (colon <= 0) continue;
            string name = line[..colon].Trim();
            string value = line[(colon + 1)..].Trim();
            if (name.Length == 0) continue;
            if (request.Headers.TryGetValue(name, out string existing))
                request.Headers[name] = existing + ", " + value;
            else
                request.Headers[name] = value;
        }

        int bodyStart = headerEnd + 4;
        if (bodyStart < bytes.Length)
        {
            request._bodyPrefix = new byte[bytes.Length - bodyStart];
            Buffer.BlockCopy(bytes, bodyStart, request._bodyPrefix, 0, request._bodyPrefix.Length);
        }

        if (request.Headers.TryGetValue("content-length", out string lengthValue))
        {
            if (!long.TryParse(lengthValue, out long length) || length < 0) throw new IOException("Content-Length 无效");
            request.HasContentLength = true;
            request.ContentLength = length;
        }

        if (request.Headers.TryGetValue("transfer-encoding", out string encoding) &&
            encoding.IndexOf("chunked", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            request.IsChunked = true;
        }

        return request;
    }

    public string ReadBodyText()
    {
        if (IsChunked) throw new IOException("不支持分块传输");
        if (!HasContentLength) return "";
        if (ContentLength > int.MaxValue) throw new IOException("请求体过大");
        int size = (int)ContentLength;
        if (size == 0) return "";
        byte[] body = new byte[size];
        int total = 0;
        if (_bodyPrefixPos < _bodyPrefix.Length)
        {
            int take = Math.Min(_bodyPrefix.Length - _bodyPrefixPos, size);
            Buffer.BlockCopy(_bodyPrefix, _bodyPrefixPos, body, 0, take);
            _bodyPrefixPos += take;
            total += take;
        }
        while (total < size)
        {
            int read = _stream.Read(body, total, size - total);
            if (read <= 0) throw new IOException("请求体不完整");
            total += read;
        }
        return Encoding.UTF8.GetString(body);
    }

    public long CopyBodyTo(Stream destination)
    {
        if (IsChunked) throw new IOException("不支持分块传输");
        if (!HasContentLength) throw new IOException("缺少 Content-Length");
        long remaining = ContentLength;
        long total = 0;
        byte[] buffer = new byte[81920];

        if (_bodyPrefixPos < _bodyPrefix.Length && remaining > 0)
        {
            int take = (int)Math.Min(_bodyPrefix.Length - _bodyPrefixPos, remaining);
            destination.Write(_bodyPrefix, _bodyPrefixPos, take);
            _bodyPrefixPos += take;
            remaining -= take;
            total += take;
        }

        while (remaining > 0)
        {
            int want = (int)Math.Min(buffer.Length, remaining);
            int read = _stream.Read(buffer, 0, want);
            if (read <= 0) throw new IOException("上传中断");
            destination.Write(buffer, 0, read);
            remaining -= read;
            total += read;
        }
        return total;
    }

    private static int FindHeaderEnd(byte[] buffer, int length)
    {
        for (int i = 0; i <= length - 4; i++)
        {
            if (buffer[i] == 13 && buffer[i + 1] == 10 && buffer[i + 2] == 13 && buffer[i + 3] == 10)
                return i;
        }
        return -1;
    }
}
