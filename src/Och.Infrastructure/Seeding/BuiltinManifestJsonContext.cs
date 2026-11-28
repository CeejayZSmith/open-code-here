using System.Text.Json.Serialization;

namespace Och.Infrastructure.Seeding;

/// <summary>AOT-safe JSON for the built-in manifest (relative resource path -> content hash).</summary>
[JsonSerializable(typeof(Dictionary<string, string>))]
internal sealed partial class BuiltinManifestJsonContext : JsonSerializerContext
{
}
