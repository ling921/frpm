using System.Text.Json;
using System.Text.Json.Nodes;

namespace Frpm.Infrastructure.Providers;

internal static class ProviderPayloadHelper
{
    internal static bool HasNodeAddress(string? payloadJson) =>
        !string.IsNullOrWhiteSpace(ReadString(payloadJson, "node_address"));

    internal static string WithNodeAddress(string payloadJson, string? nodeAddress)
    {
        if (string.IsNullOrWhiteSpace(nodeAddress) || HasNodeAddress(payloadJson))
        {
            return payloadJson;
        }

        try
        {
            if (JsonNode.Parse(payloadJson) is JsonObject obj)
            {
                obj["node_address"] = nodeAddress.Trim();
                return obj.ToJsonString();
            }
        }
        catch (JsonException)
        {
            // Keep original payload intact if it is not a JSON object.
        }

        return payloadJson;
    }

    internal static string? ReadString(string? payloadJson, string propertyName)
    {
        if (string.IsNullOrWhiteSpace(payloadJson))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(payloadJson);
            if (document.RootElement.ValueKind != JsonValueKind.Object ||
                !document.RootElement.TryGetProperty(propertyName, out var value))
            {
                return null;
            }

            var result = value.ValueKind == JsonValueKind.String ? value.GetString() : value.ToString();
            return string.IsNullOrWhiteSpace(result) ? null : result.Trim();
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
