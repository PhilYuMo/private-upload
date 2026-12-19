using System.Security.Cryptography;
using System.Text;

namespace PrivateUpload;

internal static class CryptoUtil
{
    private const string PasswordAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789";
    public const int PasswordMinLength = 4;
    public const int PasswordMaxLength = 32;

    public static string NewToken() => Base64Url(RandomNumberGenerator.GetBytes(16));

    public static string NewPassword()
    {
        byte[] bytes = RandomNumberGenerator.GetBytes(12);
        var sb = new StringBuilder(12);
        foreach (byte b in bytes) sb.Append(PasswordAlphabet[b % PasswordAlphabet.Length]);
        return sb.ToString();
    }

    public static string NewSessionSalt() => Base64Url(RandomNumberGenerator.GetBytes(32));

    public static void EnsureCredentials(AppConfig config)
    {
        if (string.IsNullOrEmpty(config.Token)) config.Token = NewToken();
        if (string.IsNullOrEmpty(config.Password)) config.Password = NewPassword();
    }

    public static void RegenerateCredentials(AppConfig config)
    {
        config.Token = NewToken();
        config.Password = NewPassword();
        config.SessionSalt = NewSessionSalt();
    }

    public static void ChangePassword(AppConfig config, string newPassword)
    {
        config.Password = newPassword;
        config.SessionSalt = NewSessionSalt();
    }

    public static bool IsValidPassword(string password, out string error)
    {
        error = "";
        if (string.IsNullOrEmpty(password))
        {
            error = "请输入新密码。";
            return false;
        }
        if (password.Length < PasswordMinLength)
        {
            error = "密码至少需要 " + PasswordMinLength + " 位。";
            return false;
        }
        if (password.Length > PasswordMaxLength)
        {
            error = "密码最多 " + PasswordMaxLength + " 位。";
            return false;
        }
        foreach (char c in password)
        {
            if (c < '!' || c > '~')
            {
                error = "密码只能包含字母、数字和英文符号，不能有空格、中文或换行。";
                return false;
            }
        }
        return true;
    }

    public static string SessionCookie(string password, string sessionSalt)
    {
        if (string.IsNullOrEmpty(sessionSalt))
        {
            // 兼容 v1.0 配置：未设置会话盐时沿用旧算法，升级后已登录的手机会话不被打断。
            byte[] legacyKey = Encoding.UTF8.GetBytes(password ?? "");
            byte[] legacyData = Encoding.UTF8.GetBytes("private-upload-session-v1");
            return Base64Url(HMACSHA256.HashData(legacyKey, legacyData));
        }
        byte[] key = Encoding.UTF8.GetBytes(sessionSalt);
        byte[] data = Encoding.UTF8.GetBytes("private-upload-session-v1|" + (password ?? ""));
        return Base64Url(HMACSHA256.HashData(key, data));
    }

    public static bool FixedTimeEquals(string a, string b)
    {
        byte[] ha = SHA256.HashData(Encoding.UTF8.GetBytes(a ?? ""));
        byte[] hb = SHA256.HashData(Encoding.UTF8.GetBytes(b ?? ""));
        return CryptographicOperations.FixedTimeEquals(ha, hb);
    }

    public static string Base64Url(byte[] bytes)
    {
        return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}
