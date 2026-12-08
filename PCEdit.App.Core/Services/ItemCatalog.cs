using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using PCEdit.App.Core.Models;

namespace PCEdit.App.Core.Services;

/// <summary>
/// <see cref="IItemCatalog"/> backed by the embedded <c>Data/ItemCatalog.json</c>
/// dataset. The file is read once at construction (it is a few KB) and held in
/// memory. Regenerate the JSON with <c>tools/item-catalog/gen_catalog.py</c>.
/// </summary>
public sealed partial class ItemCatalog : IItemCatalog
{
    private const string ResourceSuffix = "Data.ItemCatalog.json";

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        TypeInfoResolver = CatalogJsonContext.Default
    };

    private readonly IReadOnlyDictionary<string, ItemEntry> _items;
    private readonly IReadOnlyDictionary<string, CategoryEntry> _categories;
    private readonly string _fallbackIcon;

    /// <summary>Loads the catalog from the embedded dataset.</summary>
    public ItemCatalog()
        : this(OpenEmbeddedResource())
    {
    }

    /// <summary>Loads the catalog from an arbitrary JSON stream (used by tests).</summary>
    internal ItemCatalog(Stream json)
    {
        ArgumentNullException.ThrowIfNull(json);

        var document = JsonSerializer.Deserialize(json, (JsonTypeInfo<CatalogDocument>)SerializerOptions.GetTypeInfo(typeof(CatalogDocument)))
            ?? throw new InvalidDataException("The item catalog stream is empty or invalid.");

        _categories = document.Categories;
        _items = document.Items;
        _fallbackIcon = document.Categories.TryGetValue(document.FallbackCategory, out var fallback)
            ? fallback.Icon
            : "cat_misc.png";
        All = document.Items.Select(pair => CreateInfo(pair.Key, pair.Value)).ToList();
    }

    public IReadOnlyList<ItemCatalogInfo> All { get; }

    public ItemDisplayInfo Resolve(string gId)
    {
        var info = ResolveInfo(gId);
        return new ItemDisplayInfo(info.GId, info.DisplayName, info.IconFile);
    }

    public ItemCatalogInfo ResolveInfo(string gId)
    {
        ArgumentNullException.ThrowIfNull(gId);

        return _items.TryGetValue(gId, out var item)
            ? CreateInfo(gId, item)
            : new ItemCatalogInfo(
                gId,
                gId,
                _fallbackIcon,
                CanDemand: false,
                CanSupply: false,
                IsDeprecated: false,
                AddedIn: null,
                DeprecatedIn: null,
                IsKnown: false);
    }

    private ItemCatalogInfo CreateInfo(string gId, ItemEntry item)
    {
        var icon = item.Icon;
        if (string.IsNullOrEmpty(icon) && _categories.TryGetValue(item.Category, out var category))
        {
            icon = category.Icon;
        }

        return new ItemCatalogInfo(
            gId,
            string.IsNullOrEmpty(item.DisplayName) ? gId : item.DisplayName,
            string.IsNullOrEmpty(icon) ? _fallbackIcon : icon,
            item.CanDemand,
            item.CanSupply,
            item.Deprecated,
            item.AddedIn,
            item.DeprecatedIn,
            IsKnown: true);
    }

    private static Stream OpenEmbeddedResource()
    {
        var assembly = typeof(ItemCatalog).Assembly;
        var resourceName = Array.Find(
            assembly.GetManifestResourceNames(),
            name => name.EndsWith(ResourceSuffix, StringComparison.Ordinal))
            ?? throw new InvalidOperationException(
                $"Embedded item catalog resource ('*{ResourceSuffix}') was not found.");

        return assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException(
                $"Embedded item catalog resource '{resourceName}' could not be opened.");
    }

    // Generated at build time: Native AOT has no reflection-based serializer (issue #182).
    [JsonSerializable(typeof(CatalogDocument))]
    private sealed partial class CatalogJsonContext : JsonSerializerContext;

    // Settable, not init: generated metadata fills init properties through the constructor and
    // would pass null for a key the file leaves out, losing the defaults declared here.
    private sealed class CatalogDocument
    {
        [JsonPropertyName("fallbackCategory")]
        public string FallbackCategory { get; set; } = "misc";

        [JsonPropertyName("categories")]
        public Dictionary<string, CategoryEntry> Categories { get; set; } = new();

        [JsonPropertyName("items")]
        public Dictionary<string, ItemEntry> Items { get; set; } = new();
    }

    private sealed class CategoryEntry
    {
        [JsonPropertyName("displayName")]
        public string DisplayName { get; set; } = string.Empty;

        [JsonPropertyName("icon")]
        public string Icon { get; set; } = string.Empty;
    }

    private sealed class ItemEntry
    {
        [JsonPropertyName("displayName")]
        public string DisplayName { get; set; } = string.Empty;

        [JsonPropertyName("category")]
        public string Category { get; set; } = string.Empty;

        [JsonPropertyName("icon")]
        public string? Icon { get; set; }

        [JsonPropertyName("canDemand")]
        public bool CanDemand { get; set; }

        [JsonPropertyName("canSupply")]
        public bool CanSupply { get; set; }

        [JsonPropertyName("deprecated")]
        public bool Deprecated { get; set; }

        [JsonPropertyName("addedIn")]
        public string? AddedIn { get; set; }

        [JsonPropertyName("deprecatedIn")]
        public string? DeprecatedIn { get; set; }
    }
}
