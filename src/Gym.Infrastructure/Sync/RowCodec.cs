using System.Buffers;
using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace Gym.Infrastructure.Sync;

/// <summary>
/// A row of a synced table as JSON <c>{ "column": value }</c>, from the model's properties (the same code on the server
/// and on the stations, whatever the database). Values are written in one canonical form, so the same row reads the same
/// on PostgreSQL and on SQLite: decimals without trailing zeros, times as UTC <c>yyyy-MM-ddTHH:mm:ss.fffffff</c>, days as
/// <c>yyyy-MM-dd</c>, times of day as <c>HH:mm:ss.fffffff</c>, bytes in base64, ids in lower case, enums by name. The comparison tests compare rows through it.
/// </summary>
public static class RowCodec
{
    public const string TimeFormat = "yyyy-MM-ddTHH:mm:ss.fffffff";
    public const string DateFormat = "yyyy-MM-dd";
    public const string TimeOfDayFormat = "HH:mm:ss.fffffff";

    /// <summary>The row of a tracked entity as a JSON object (redacted columns are null).</summary>
    public static JsonElement Encode(EntityEntry entry, SyncTable table, IReadOnlyList<SyncColumn> columns)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(columns);
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            foreach (var column in columns)
            {
                writer.WritePropertyName(column.Name);
                var value = SyncTables.Redacted.Contains((table.Name, column.Name)) ? null : entry.Property(column.Property.Name).CurrentValue;
                Write(writer, value);
            }

            writer.WriteEndObject();
        }

        using var document = JsonDocument.Parse(buffer.WrittenMemory);
        return document.RootElement.Clone();
    }

    /// <summary>The canonical text of a row (the JSON object as text), for comparisons.</summary>
    public static string Text(EntityEntry entry, SyncTable table, IReadOnlyList<SyncColumn> columns) =>
        Encode(entry, table, columns).GetRawText();

    public static void Write(Utf8JsonWriter writer, object? value)
    {
        ArgumentNullException.ThrowIfNull(writer);
        switch (value)
        {
            case null:
                writer.WriteNullValue();
                break;
            case string text:
                writer.WriteStringValue(text);
                break;
            case bool flag:
                writer.WriteBooleanValue(flag);
                break;
            case int number:
                writer.WriteNumberValue(number);
                break;
            case long number:
                writer.WriteNumberValue(number);
                break;
            case decimal number:
                writer.WriteNumberValue(Normalize(number));
                break;
            case Guid id:
                writer.WriteStringValue(id.ToString("D"));
                break;
            case DateTime time:
                writer.WriteStringValue(time.ToString(TimeFormat, CultureInfo.InvariantCulture));
                break;
            case DateOnly day:
                writer.WriteStringValue(day.ToString(DateFormat, CultureInfo.InvariantCulture));
                break;
            case TimeOnly timeOfDay:
                writer.WriteStringValue(timeOfDay.ToString(TimeOfDayFormat, CultureInfo.InvariantCulture));
                break;
            case byte[] bytes:
                writer.WriteBase64StringValue(bytes);
                break;
            case Enum named:
                writer.WriteStringValue(named.ToString());
                break;
            default:
                throw new NotSupportedException($"A synced column of type {value.GetType()} is not supported.");
        }
    }

    /// <summary>Reads a value written by <see cref="Write"/> as <paramref name="type"/> (nullable types included).</summary>
    public static object? Read(JsonElement element, Type type)
    {
        ArgumentNullException.ThrowIfNull(type);
        var underlying = Nullable.GetUnderlyingType(type);
        if (element.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return underlying is not null || !type.IsValueType ? null : Activator.CreateInstance(type);
        }

        var target = underlying ?? type;
        if (target == typeof(string))
        {
            return element.GetString();
        }

        if (target == typeof(bool))
        {
            return element.GetBoolean();
        }

        if (target == typeof(int))
        {
            return element.GetInt32();
        }

        if (target == typeof(long))
        {
            return element.GetInt64();
        }

        if (target == typeof(decimal))
        {
            return Normalize(element.GetDecimal());
        }

        if (target == typeof(Guid))
        {
            return Guid.Parse(element.GetString()!);
        }

        if (target == typeof(DateTime))
        {
            return DateTime.SpecifyKind(
                DateTime.ParseExact(element.GetString()!, TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None), DateTimeKind.Utc);
        }

        if (target == typeof(DateOnly))
        {
            return DateOnly.ParseExact(element.GetString()!, DateFormat, CultureInfo.InvariantCulture);
        }

        if (target == typeof(TimeOnly))
        {
            return TimeOnly.ParseExact(element.GetString()!, TimeOfDayFormat, CultureInfo.InvariantCulture);
        }

        if (target == typeof(byte[]))
        {
            return element.GetBytesFromBase64();
        }

        if (target.IsEnum)
        {
            return Enum.Parse(target, element.GetString()!, ignoreCase: false);
        }

        throw new NotSupportedException($"A synced column of type {type} is not supported.");
    }

    /// <summary>12.50 → 12.5: the same value reads the same from PostgreSQL (numeric(14,2)) and SQLite (text).</summary>
    public static decimal Normalize(decimal value) => value / 1.0000000000000000000000000000m;
}
