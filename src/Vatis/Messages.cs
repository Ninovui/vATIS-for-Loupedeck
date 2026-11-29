namespace Loupedeck.VatisPlugin.Vatis;

using System.Text.Json;

// Types for the vATIS websocket API, see https://vatis.app/docs/client/websockets.
// Enums are kept as strings so that a value added by a newer vATIS doesn't break parsing.

public static class NetworkStatus
{
    public const String Connected = "Connected";
    public const String Observer = "Observer";
}

public static class AtisTypes
{
    public const String Combined = "Combined";
    public const String Departure = "Departure";
    public const String Arrival = "Arrival";
}

public static class Units
{
    public const String MercuryInch = "MercuryInch";
}

public sealed record Measurement(Double ActualValue, String? ActualUnit);

public sealed record AtisValue
{
    public String? Station { get; init; }
    public String? AtisType { get; init; }
    public String? AtisLetter { get; init; }
    public String? Altimeter { get; init; }
    public String? Metar { get; init; }
    public String? TextAtis { get; init; }
    public Boolean? IsNewAtis { get; init; }
    public String? NetworkConnectionStatus { get; init; }
    public Measurement? Pressure { get; init; }
}

public static class VatisMessage
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    /// <summary>Returns the ATIS held by the message, or null for any other message type.</summary>
    public static AtisValue? ParseAtis(String json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        return root.ValueKind == JsonValueKind.Object
            && root.TryGetProperty("type", out var type)
            && type.ValueKind == JsonValueKind.String
            && type.ValueEquals("atis")
            && root.TryGetProperty("value", out var value)
            ? value.Deserialize<AtisValue>(Options)
            : null;
    }

    public static String GetAllAtis() => JsonSerializer.Serialize(new { type = "getAtis" });

    public static String AcknowledgeAll() => JsonSerializer.Serialize(new { type = "acknowledgeAtisUpdate" });

    public static String Acknowledge(String station, String atisType) =>
        JsonSerializer.Serialize(new { type = "acknowledgeAtisUpdate", value = new { station, atisType } });
}
