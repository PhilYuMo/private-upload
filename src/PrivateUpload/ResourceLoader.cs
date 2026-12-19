using System.Drawing;
using System.IO;
using System.Reflection;
using System.Text;

namespace PrivateUpload;

internal static class ResourceLoader
{
    private static Stream Open(string name) => Assembly.GetExecutingAssembly().GetManifestResourceStream(name);

    public static string ReadText(string name)
    {
        using Stream stream = Open(name);
        if (stream == null) return "";
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    public static Icon LoadAppIcon(int width = 32, int height = 32)
    {
        using Stream stream = Open("app.ico");
        if (stream == null) return (Icon)SystemIcons.Application.Clone();
        return new Icon(stream, width, height);
    }
}
