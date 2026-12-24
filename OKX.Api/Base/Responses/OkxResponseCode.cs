namespace OKX.Api.Base;

internal static class OkxResponseCode
{
    // Json.NET would otherwise coerce false and some fractional values to integer zero.
    internal static bool TryRead(JToken? token, out int code)
    {
        code = 0;
        if (token?.Type is not (JTokenType.String or JTokenType.Integer)) return false;
        var text = token.ToString();
        return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out code)
            && text == code.ToString(CultureInfo.InvariantCulture);
    }
}

// Trade can defer early error parsing for partial outcomes. Typed envelopes still
// need the same check, including when a consumer deserializes the DTO directly.
internal sealed class OkxResponseCodeConverter : JsonConverter<int>
{
    public override int ReadJson(JsonReader reader, Type objectType, int existingValue, bool hasExistingValue, JsonSerializer serializer)
        => OkxResponseCode.TryRead(JToken.Load(reader), out var code)
            ? code : throw new JsonSerializationException("Invalid OKX response code.");

    public override void WriteJson(JsonWriter writer, int value, JsonSerializer serializer) => writer.WriteValue(value);
}
