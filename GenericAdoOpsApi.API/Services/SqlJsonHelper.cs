using System.IO.Compression;
using System.Text;

namespace GenericAdoOpsApi.API.Services;

public static class SqlJsonHelper
{
    public static string DecompressGzipToString(byte[] gzipBytes)
    {
        using var input = new MemoryStream(gzipBytes);
        using var gzip = new GZipStream(input, CompressionMode.Decompress);
        using var output = new MemoryStream();
        gzip.CopyTo(output);

        // SQL COMPRESS(@nvarchar) => UTF-16LE bytes
        return Encoding.Unicode.GetString(output.ToArray());
    }

    public static bool LooksLikeJson(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return false;
        s = s.Trim();
        return (s.StartsWith("{") && s.EndsWith("}")) || (s.StartsWith("[") && s.EndsWith("]"));
    }
}
