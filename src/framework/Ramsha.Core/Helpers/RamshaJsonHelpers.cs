using System.Text.Json;
using System.Text.Json.Nodes;

namespace Ramsha;

/// <summary>
/// Helpers for shallow-merging JSON object payloads.
/// </summary>
public class RamshaJsonHelpers
{
    /// <summary>Merges properties from <paramref name="updateJson"/> onto <paramref name="originalJson"/>.</summary>
    public static string? MergeJson(string? originalJson, string? updateJson)
    {
        if (string.IsNullOrWhiteSpace(originalJson))
        {
            return updateJson;
        }

        if (string.IsNullOrWhiteSpace(updateJson))
        {
            return originalJson;
        }

        JsonObject originalNode;
        JsonObject updateNode;

        try
        {
            originalNode = JsonNode.Parse(originalJson) as JsonObject ?? new JsonObject();
        }
        catch
        {
            originalNode = new JsonObject();
        }

        try
        {
            updateNode = JsonNode.Parse(updateJson) as JsonObject ?? new JsonObject();
        }
        catch
        {
            return originalJson;
        }

        foreach (var kv in updateNode)
        {
            originalNode[kv.Key] = kv.Value?.DeepClone();
        }

        return originalNode.ToJsonString(new JsonSerializerOptions
        {
            WriteIndented = false
        });
    }
}
