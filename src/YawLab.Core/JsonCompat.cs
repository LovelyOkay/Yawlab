using System;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace YawLab.Core
{
    /// <summary>
    /// System.Text.Json settings that read and write exactly the JSON that v1.x produced with
    /// System.Web.Script.Serialization.JavaScriptSerializer, so settings, samples and custom presets
    /// keep working in both directions (upgrade and downgrade).
    /// <list type="bullet">
    /// <item>Property names: as declared (PascalCase) when writing, case-insensitive when reading
    /// (games.json uses camelCase).</item>
    /// <item>DateTime: written as <c>"\/Date(ms)\/"</c> (UTC milliseconds since the Unix epoch),
    /// read from that form or ISO 8601; read values are UTC, as JavaScriptSerializer returned them.</item>
    /// </list>
    /// </summary>
    public static class JsonCompat
    {
        public static readonly JsonSerializerOptions Options = CreateOptions();

        public static string Serialize<T>(T value)
        {
            return JsonSerializer.Serialize(value, Options);
        }

        public static T Deserialize<T>(string json)
        {
            return JsonSerializer.Deserialize<T>(json, Options);
        }

        private static JsonSerializerOptions CreateOptions()
        {
            var options = new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true,
                PropertyNamingPolicy = null,
                ReadCommentHandling = JsonCommentHandling.Skip,
                AllowTrailingCommas = true,
                NumberHandling = JsonNumberHandling.AllowReadingFromString,
                Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
            };
            options.Converters.Add(new MsDateTimeConverter());
            options.MakeReadOnly(populateMissingResolver: true);
            return options;
        }

        /// <summary>Microsoft "\/Date(ms)\/" date format used by JavaScriptSerializer.</summary>
        public sealed class MsDateTimeConverter : JsonConverter<DateTime>
        {
            private const string Prefix = "/Date(";
            private const string Suffix = ")/";

            public override DateTime Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
            {
                if (reader.TokenType != JsonTokenType.String)
                    throw new JsonException("日期必须是字符串。");
                string text = reader.GetString() ?? string.Empty;
                DateTime value;
                if (TryParseMsDate(text, out value)) return value;
                if (DateTime.TryParse(text, CultureInfo.InvariantCulture,
                        DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out value))
                    return DateTime.SpecifyKind(value, DateTimeKind.Utc);
                throw new JsonException("无法识别的日期：" + text);
            }

            public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options)
            {
                writer.WriteRawValue("\"\\/Date(" + ToUnixMilliseconds(value).ToString(CultureInfo.InvariantCulture) + ")\\/\"",
                    skipInputValidation: true);
            }

            public static long ToUnixMilliseconds(DateTime value)
            {
                // JavaScriptSerializer treats Local and Unspecified values as local time.
                DateTime utc = value.Kind == DateTimeKind.Utc ? value : value.ToUniversalTime();
                return (utc.Ticks - DateTime.UnixEpoch.Ticks) / TimeSpan.TicksPerMillisecond;
            }

            public static bool TryParseMsDate(string text, out DateTime value)
            {
                value = default(DateTime);
                if (text == null || !text.StartsWith(Prefix, StringComparison.Ordinal) ||
                    !text.EndsWith(Suffix, StringComparison.Ordinal))
                    return false;
                string body = text.Substring(Prefix.Length, text.Length - Prefix.Length - Suffix.Length);
                // Tolerate a timezone suffix such as "+0800": JavaScriptSerializer ignores it too.
                int sign = body.IndexOfAny(new[] { '+', '-' }, 1);
                if (sign > 0) body = body.Substring(0, sign);
                long ms;
                if (!long.TryParse(body, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out ms))
                    return false;
                value = new DateTime(DateTime.UnixEpoch.Ticks + ms * TimeSpan.TicksPerMillisecond, DateTimeKind.Utc);
                return true;
            }
        }
    }
}
