using System.Buffers.Binary;
using System.Text.Json;
namespace Meridian.Protocol;
public sealed record BrowserRequest(string Type, string Url);
public sealed record BrowserReply(bool Accepted, string Status);
public static class Wire
{
    public const string Host = "org.meridian.downloads";
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    public static async Task<T> ReadAsync<T>(Stream stream, CancellationToken ct)
    {
        var size = new byte[4]; await stream.ReadExactlyAsync(size, ct);
        var count = BinaryPrimitives.ReadInt32LittleEndian(size);
        if (count is <= 0 or > 16384) throw new InvalidDataException("Invalid frame size.");
        var bytes = new byte[count]; await stream.ReadExactlyAsync(bytes, ct);
        return JsonSerializer.Deserialize<T>(bytes, Json) ?? throw new InvalidDataException("Empty message.");
    }
    public static async Task WriteAsync<T>(Stream stream, T value, CancellationToken ct)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(value, Json);
        if (bytes.Length > 16384) throw new InvalidDataException("Message too large.");
        var size = new byte[4]; BinaryPrimitives.WriteInt32LittleEndian(size, bytes.Length);
        await stream.WriteAsync(size, ct); await stream.WriteAsync(bytes, ct); await stream.FlushAsync(ct);
    }
}
