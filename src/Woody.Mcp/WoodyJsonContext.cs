using System.Text.Json.Serialization;

namespace Woody.Mcp;

// Source-generated serializer metadata: reflection-based Serialize breaks
// under trimming/NativeAOT (IL2026/IL3050), this keeps tool output AOT-safe.
[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(global::Woody.StealthFetchResult))]
[JsonSerializable(typeof(global::Woody.AutomationCheckResult))]
internal sealed partial class WoodyJsonContext : JsonSerializerContext;
