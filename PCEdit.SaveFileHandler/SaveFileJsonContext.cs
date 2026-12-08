using System.Text.Json.Serialization;
using PCEdit.SaveFileHandler.Models;

namespace PCEdit.SaveFileHandler;

/// <summary>
/// Serialization metadata for the save-file records, generated at build time. Native AOT has no
/// reflection-based serializer to fall back on (issue #182). The options stay in
/// <see cref="JsonRecordSerializer"/>; this only says what the records look like, so a model
/// added to the save file needs a line here.
/// </summary>
[JsonSerializable(typeof(SaveFileUnlocks))]
[JsonSerializable(typeof(PlanetTerraformation))]
[JsonSerializable(typeof(PlayerData))]
[JsonSerializable(typeof(WorldObject))]
[JsonSerializable(typeof(Inventory))]
[JsonSerializable(typeof(SaveFileStatistics))]
[JsonSerializable(typeof(ReadMessage))]
[JsonSerializable(typeof(StoryEvent))]
[JsonSerializable(typeof(SaveFileMetadata))]
[JsonSerializable(typeof(ProceduralInstance))]
internal sealed partial class SaveFileJsonContext : JsonSerializerContext;
