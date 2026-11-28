using System.Text.Json;
using System.Text.Json.Serialization;
using Och.Application.Models;

namespace Och.Application.Templates;

/// <summary>
/// Source-generated JSON context for templates and project state (AOT/trim-safe; no
/// reflection serialization). Unknown members are ignored for forward compatibility.
/// </summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    ReadCommentHandling = JsonCommentHandling.Skip,
    AllowTrailingCommas = true,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Skip,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(Template))]
[JsonSerializable(typeof(ProjectState))]
[JsonSerializable(typeof(ProjectLayout))]
[JsonSerializable(typeof(List<ExternalMount>))]
public sealed partial class OchJsonContext : JsonSerializerContext
{
}
