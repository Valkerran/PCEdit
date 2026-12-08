using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using PCEdit.SaveFileHandler.Models;

namespace PCEdit.SaveFileHandler;

public sealed class JsonRecordSerializer : IJsonRecordSerializer
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = MinimalJsonEncoder.Instance,
        // A null in a non-nullable property is malformed input, not a value to drop on the next
        // save (issue #76).
        RespectNullableAnnotations = true,
        // A key written twice is malformed input, not a case for "last one wins": the save would
        // lose the first value on the next write (issue #126).
        AllowDuplicateProperties = false,
        TypeInfoResolver = SaveFileJsonContext.Default,
        Converters = { new GameNumberConverter() }
    };

    public T Deserialize<T>(string content, int sectionIndex, int? recordIndex = null)
    {
        var section = SectionLabel(sectionIndex);
        var where = recordIndex is null ? section : $"{section}, record {recordIndex + 1}";
        try
        {
            var json = content.Trim();
            var typeInfo = TypeInfo<T>();
            if (FirstNullInANullableKey(json, typeInfo) is { } key)
            {
                throw new JsonException($"The key \"{key}\" is null.");
            }

            return JsonSerializer.Deserialize(json, typeInfo)
                ?? throw new InvalidDataException($"Save-file {where} is empty.");
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"Save-file {where} is not valid: {WithoutPosition(exception.Message)}", exception);
        }
    }

    // Order mirrors the section order in PlanetCrafterSaveFileSerializer.
    private static readonly string[] SectionNames =
    [
        "unlocks", "terraformation", "players", "world objects", "inventories",
        "statistics", "read messages", "story events", "metadata", "procedural instances"
    ];

    private static string SectionLabel(int index) =>
        (uint)index < (uint)SectionNames.Length ? $"section {index} ({SectionNames[index]})" : $"section {index}";

    // The reader's line and byte offsets count from the start of this one record, not the file, so
    // in a large save they would read as a file position and mislead; section, record and path say where.
    private static string WithoutPosition(string message)
    {
        var cut = message.IndexOf(" | LineNumber:", StringComparison.Ordinal);
        return cut < 0 ? message : message[..cut] + ".";
    }

    public string Serialize<T>(T value)
    {
        return JsonSerializer.Serialize(value, TypeInfo<T>());
    }

    private static JsonTypeInfo<T> TypeInfo<T>() => (JsonTypeInfo<T>)Options.GetTypeInfo(typeof(T));

    // System.Text.Json treats a null in a nullable property like an absent key, and
    // WhenWritingNull then leaves the key out: the save loses it (issue #125). Refuse it on the
    // way in. Only keys a model names are checked, so an unknown key holding null is still
    // preserved; a null in a non-nullable key is left to RespectNullableAnnotations (issue #76).
    // The records are flat, so their top-level keys are all there is to check. This reads the
    // record before deserializing it, not in a setter: generated metadata fills init-only
    // properties through the constructor, where there is no setter to intercept (issue #182).
    private static string? FirstNullInANullableKey(string json, JsonTypeInfo typeInfo)
    {
        if (typeInfo.Kind != JsonTypeInfoKind.Object)
        {
            return null;
        }

        var keys = NullableKeysByType.GetOrAdd(typeInfo.Type, _ => NullableKeys(typeInfo));
        return FirstTopLevelNullIn(json, keys);
    }

    private static string? FirstTopLevelNullIn(string json, FrozenSet<string> keys)
    {
        try
        {
            var reader = new Utf8JsonReader(Encoding.UTF8.GetBytes(json));
            if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject)
            {
                return null;
            }

            while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
            {
                var key = reader.GetString()!;
                reader.Read();
                if (reader.TokenType == JsonTokenType.Null && keys.Contains(key))
                {
                    return key;
                }

                reader.Skip();
            }
        }
        catch (JsonException)
        {
            // Malformed JSON: the deserializer reports it, with its own message.
        }

        return null;
    }

    private static readonly ConcurrentDictionary<Type, FrozenSet<string>> NullableKeysByType = new();

    private static FrozenSet<string> NullableKeys(JsonTypeInfo typeInfo) =>
        typeInfo.Properties
            .Where(property => !property.IsExtensionData && property.IsSetNullable
                && (property.Set is not null || property.AssociatedParameter is not null))
            .Select(property => property.Name)
            .ToFrozenSet(StringComparer.Ordinal);

    /// <summary>Reads a <see cref="GameNumber"/> keeping its exact text, and writes that text back
    /// untouched; a number set in code is formatted by <see cref="GameNumber.ToString"/>.</summary>
    private sealed class GameNumberConverter : JsonConverter<GameNumber>
    {
        public override GameNumber Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType != JsonTokenType.Number || !reader.TryGetDouble(out var value) || !double.IsFinite(value))
            {
                // No message on purpose: System.Text.Json appends "Path: $.key" only to a message-less JsonException.
                throw new JsonException();
            }

            var raw = reader.HasValueSequence ? Encoding.UTF8.GetString(reader.ValueSequence) : Encoding.UTF8.GetString(reader.ValueSpan);
            return new GameNumber(value) { RawText = raw };
        }

        public override void Write(Utf8JsonWriter writer, GameNumber value, JsonSerializerOptions options)
            => writer.WriteRawValue(value.ToString());
    }
}
