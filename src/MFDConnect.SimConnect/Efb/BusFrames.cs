using System.Text;
using System.Text.Json;

namespace MFDConnect.SimConnect.Efb;

// Offsets and enum values emitted by the SDK header probe when building the optional package.
internal sealed record Abi(int Bus, int EventId, int Index, int Total, int Data, int Facility, int End, int Payload, int Conflict)
{
    internal static Abi Load()
    {
        var file = Path.Combine(AppContext.BaseDirectory, "EfbBridge", "abi.json");
        var a = JsonSerializer.Deserialize<Abi>(File.ReadAllText(file));
        if (a == null || a.Bus <= 0 || a.Facility <= 0 || a.End <= 0 || a.Payload is <16 or >128 ||
            a.Data is <24 or >128 || new[]{a.Index,a.Total,a.EventId}.Any(i=>i<12 || i>a.Data-4))
            throw new InvalidDataException("Invalid EFB ABI");
        return a;
    }
}

internal sealed class BusFrames
{
    private readonly StringBuilder _text = new();
    private int _next, _count;
    public string? Push(int index, int total, ReadOnlySpan<byte> bytes)
    {
        if (index == 0) { _text.Clear(); _next = 0; _count = total; }
        if (bytes.Length>1024) { _count=0; return null; }
        int end = bytes.IndexOf((byte)0);
        if (end >= 0) bytes = bytes[..end];
        if (total is <1 or >16 || _count != total || index != _next || _text.Length+bytes.Length>1024 ||
            bytes.ContainsAnyExceptInRange((byte)32,(byte)126))
        { _count = 0; return null; }
        _text.Append(Encoding.ASCII.GetString(bytes));
        if (++_next != total) return null;
        _count = 0;
        return _text.ToString();
    }
}
