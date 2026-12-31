using System.Text.Json;
using System.Text.Json.Serialization;

namespace Chet.Admin.Api.Converters;

/// <summary>
/// DateTime JSON 转换器：统一把 DateTime 当作 UTC 输出，确保序列化结果带 "Z" 后缀。
/// <para>
/// 背景：SQLite 存储的 DateTime 读回时 Kind=Unspecified，System.Text.Json 默认序列化时不带时区标识，
/// 前端 new Date(str) 会按本地时区解析导致时间显示错误。本转换器把所有 DateTime 视为 UTC，
/// 输出 ISO 8601 带 Z 的格式（如 "2026-07-09T15:03:47Z"），前端可正确转换为本地时区显示。
/// </para>
/// </summary>
public class UtcDateTimeJsonConverter : JsonConverter<DateTime>
{
    /// <summary>
    /// 读取 JSON 中的 DateTime 值并统一转换为 UTC：未携带时区的裸时间按 UTC 处理，带时区偏移的转换为 UTC。
    /// </summary>
    /// <param name="reader">读取 JSON 令牌的读取器。</param>
    /// <param name="typeToConvert">目标类型，此处为 <see cref="DateTime"/>。</param>
    /// <param name="options">当前序列化选项。</param>
    /// <returns>Kind 为 <see cref="DateTimeKind.Utc"/> 的 DateTime 值。</returns>
    public override DateTime Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var value = reader.GetDateTime();
        // 输入带 Z 或时区偏移的按 UTC 解析；裸时间字符串视为 UTC
        return value.Kind == DateTimeKind.Unspecified
            ? DateTime.SpecifyKind(value, DateTimeKind.Utc)
            : value.ToUniversalTime();
    }

    /// <summary>
    /// 将 DateTime 统一转换为 UTC 后写入 JSON，输出带 <c>Z</c> 后缀的 ISO 8601 字符串。
    /// </summary>
    /// <param name="writer">写入 JSON 的写入器。</param>
    /// <param name="value">待序列化的时间值，未指定时区的值视为 UTC。</param>
    /// <param name="options">当前序列化选项。</param>
    public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options)
    {
        // 统一输出为 UTC 带 Z 后缀
        var utc = value.Kind == DateTimeKind.Unspecified
            ? DateTime.SpecifyKind(value, DateTimeKind.Utc)
            : value.ToUniversalTime();
        writer.WriteStringValue(utc);
    }
}
