using System.Text.Json;
using System.Text.Json.Serialization;

namespace SmartSchool.API.Contracts.Common;

/// <summary>
/// Configures shared JSON serialization rules so wire enums always use
/// <c>SCREAMING_SNAKE_CASE</c> string tokens and reject numeric enum values.
/// </summary>
public static class JsonSerializationDefaults
{
    public static void Configure(JsonSerializerOptions options)
    {
        options.Converters.Add(
            new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseUpper, allowIntegerValues: false));
    }
}
