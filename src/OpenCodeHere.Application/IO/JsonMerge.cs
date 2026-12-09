using System.Text.Json.Nodes;

namespace OpenCodeHere.Application.IO;

/// <summary>
/// Object-deep JSON merge used to layer a template's <c>opencode.json</c> underneath och's
/// baseline. Nested objects merge key by key; any other value (arrays included) from the
/// overlay replaces the base, matching how opencode layers config files.
/// </summary>
public static class JsonMerge
{
    public static void DeepMerge(JsonObject target, JsonObject overlay)
    {
        foreach (var (key, value) in overlay.ToList())
        {
            if (value is JsonObject overlayObject
                && target[key] is JsonObject targetObject)
            {
                DeepMerge(targetObject, overlayObject);
                continue;
            }

            target[key] = value?.DeepClone();
        }
    }
}
