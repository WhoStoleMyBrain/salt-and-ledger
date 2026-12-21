using System;
using System.IO;
using System.IO.Compression;
using System.Text;

internal static class DailyEvidence
{
    private static Stream Open(string path, bool write)
    {
        Stream file = write ? File.Create(path) : File.OpenRead(path);
        if (!path.EndsWith(".gz", StringComparison.Ordinal)) return file;
        return new GZipStream(file, write ? CompressionMode.Compress : CompressionMode.Decompress);
    }

    internal static void Write(string path, string json)
    {
        using var output = new StreamWriter(Open(path, true), new UTF8Encoding(false));
        output.Write(json);
    }

    internal static string Read(string path)
    {
        using var input = new StreamReader(Open(path, false));
        return input.ReadToEnd().Replace("\r\n", "\n");
    }
}
