using System.Text.Json;
using System.Text.Json.Serialization;

namespace LiteMonitor.src.Core;

// A minute has only a few metrics. Keep them contiguous and share metric names.
// Once published, a row is immutable so readers and the writer can safely share it.
[JsonConverter(typeof(MinuteValuesConverter))]
public sealed class MinuteValues
{
    private KeyValuePair<string, HardwareHistoryValue>[] _items;
    public int Count { get; private set; }

    internal MinuteValues(int capacity) => _items = new KeyValuePair<string, HardwareHistoryValue>[capacity];
    internal ReadOnlySpan<KeyValuePair<string, HardwareHistoryValue>> Entries => _items.AsSpan(0,Count);

    internal void Add(string key, HardwareHistoryValue value)
    {
        if (Count == _items.Length) Array.Resize(ref _items, Count + 4);
        _items[Count++] = new(key,value);
    }

    public bool TryGetValue(string key, out HardwareHistoryValue value)
    {
        foreach (var pair in Entries)
        {
            if (!string.Equals(pair.Key,key,StringComparison.OrdinalIgnoreCase)) continue;
            value=pair.Value;
            return true;
        }
        value=default;
        return false;
    }
}

internal sealed class MinuteValuesConverter : JsonConverter<MinuteValues>
{
    private static readonly (string Key, byte[] Bytes)[] Names = HardwareHistoryLogger.SupportedKeys
        .Select(k=>(k,System.Text.Encoding.UTF8.GetBytes(k))).ToArray();

    private static string ReadKey(ref Utf8JsonReader reader)
    {
        foreach (var name in Names)
            if (reader.ValueTextEquals(name.Bytes)) return name.Key;
        return reader.GetString()!;
    }

    public override MinuteValues Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
    {
        if (reader.TokenType!=JsonTokenType.StartObject) throw new JsonException();
        var values=new MinuteValues(Names.Length);
        while (reader.Read())
        {
            if (reader.TokenType==JsonTokenType.EndObject) return values;
            if (reader.TokenType!=JsonTokenType.PropertyName) throw new JsonException();
            string key=ReadKey(ref reader);
            if (!reader.Read()) throw new JsonException();
            values.Add(key,JsonSerializer.Deserialize<HardwareHistoryValue>(ref reader,options));
        }
        throw new JsonException();
    }

    public override void Write(Utf8JsonWriter writer, MinuteValues values, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        foreach (var pair in values.Entries)
        {
            writer.WriteStartObject(pair.Key);
            writer.WriteNumber("Avg"u8,pair.Value.Avg);
            writer.WriteNumber("Max"u8,pair.Value.Max);
            writer.WriteNumber("Min"u8,pair.Value.Min);
            writer.WriteNumber("Count"u8,pair.Value.Count);
            writer.WriteEndObject();
        }
        writer.WriteEndObject();
    }
}
