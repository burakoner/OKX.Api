namespace OKX.Api.Base;

// Require a JSON Boolean unless the field explicitly supports the bill archive's string form.
internal sealed class OkxStrictBooleanConverter(bool allowStrings) : JsonConverter<bool>
{
    public OkxStrictBooleanConverter() : this(false) { }

    public override bool ReadJson(JsonReader reader, Type objectType, bool existingValue, bool hasExistingValue, JsonSerializer serializer)
    {
        if (reader.TokenType == JsonToken.Boolean && reader.Value is bool value) return value;
        if (allowStrings && reader.TokenType == JsonToken.String && reader.Value is "true" or "false")
            return (string)reader.Value == "true";
        throw new JsonSerializationException("Invalid OKX Boolean value.");
    }

    public override void WriteJson(JsonWriter writer, bool value, JsonSerializer serializer) => writer.WriteValue(value);
}
