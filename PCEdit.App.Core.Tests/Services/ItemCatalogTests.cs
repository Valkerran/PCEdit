using System.Text;
using System.Text.Json;
using PCEdit.App.Core.Services;

namespace PCEdit.App.Core.Tests.Services;

public sealed class ItemCatalogTests
{
    private static readonly ItemCatalog EmbeddedCatalog = new();

    [Fact]
    public void Resolve_KnownItem_ReturnsFriendlyNameAndCategoryIcon()
    {
        var info = EmbeddedCatalog.Resolve("Uranim");

        Assert.Equal("Uranim", info.GId);
        Assert.Equal("Uranium", info.DisplayName);
        Assert.Equal("cat_ore.png", info.IconFile);
    }

    [Fact]
    public void Resolve_UnknownItem_FallsBackToRawIdAndFallbackIcon()
    {
        var info = EmbeddedCatalog.Resolve("TotallyMadeUpGId");

        Assert.Equal("TotallyMadeUpGId", info.GId);
        Assert.Equal("TotallyMadeUpGId", info.DisplayName);
        Assert.Equal("cat_misc.png", info.IconFile);
    }

    [Fact]
    public void ResolveInfo_KnownLogisticsItem_ReturnsCapabilitiesAndLifecycleMetadata()
    {
        var info = EmbeddedCatalog.ResolveInfo("Iron");

        Assert.True(info.IsKnown);
        Assert.True(info.CanDemand);
        Assert.True(info.CanSupply);
        Assert.False(info.IsDeprecated);
        Assert.Null(info.AddedIn);
        Assert.Null(info.DeprecatedIn);
    }

    [Fact]
    public void ResolveInfo_UnknownItem_HasDisabledCapabilities()
    {
        var info = EmbeddedCatalog.ResolveInfo("TotallyMadeUpGId");

        Assert.False(info.IsKnown);
        Assert.False(info.CanDemand);
        Assert.False(info.CanSupply);
        Assert.False(info.IsDeprecated);
        Assert.Null(info.AddedIn);
        Assert.Null(info.DeprecatedIn);
    }

    [Fact]
    public void Resolve_ItemWithoutIconOverride_UsesCategoryIcon()
    {
        var catalog = CatalogFrom("""
        {
          "fallbackCategory": "misc",
          "categories": {
            "misc": { "displayName": "Miscellaneous", "icon": "cat_misc.png" },
            "ore":  { "displayName": "Ore", "icon": "cat_ore.png" }
          },
          "items": {
            "Rock": { "displayName": "Rock", "category": "ore" }
          }
        }
        """);

        Assert.Equal("cat_ore.png", catalog.Resolve("Rock").IconFile);
    }

    [Fact]
    public void Resolve_ItemIconOverride_WinsOverCategoryIcon()
    {
        var catalog = CatalogFrom("""
        {
          "fallbackCategory": "misc",
          "categories": {
            "misc": { "displayName": "Miscellaneous", "icon": "cat_misc.png" },
            "ore":  { "displayName": "Ore", "icon": "cat_ore.png" }
          },
          "items": {
            "Shiny": { "displayName": "Shiny Thing", "category": "ore", "icon": "item_shiny.png" }
          }
        }
        """);

        Assert.Equal("item_shiny.png", catalog.Resolve("Shiny").IconFile);
    }

    /// <summary>
    /// The catalog was originally seeded from one single-planet Prime save, so it missed most of
    /// the Humble / Toxicity / Aqualis / Selenea content. These ids span the categories that gap
    /// touched -- a regression guard that curation stays ahead of the sample saves.
    /// </summary>
    [Theory]
    [InlineData("ToxicGoo", "Toxic Goo", "cat_ore.png")]
    [InlineData("Minable-Tungsten", "Tungsten", "cat_ore.png")]
    [InlineData("QuasarQuartz", "Quasar Quartz", "cat_gem.png")]
    [InlineData("Rod-osmium", "Osmium Rod", "cat_component.png")]
    [InlineData("TrashElectronics1", "Electronics Scraps", "cat_component.png")]
    [InlineData("Seed9Humble", "Seleus Seed", "cat_seed.png")]
    [InlineData("PristineMushroom", "Pristine Mushroom", "cat_plant.png")]
    [InlineData("PurifiedWater", "Purified Water", "cat_food.png")]
    [InlineData("Frog1Eggs", "Generic Frog Eggs", "cat_larva.png")]
    [InlineData("AnimalFood1", "T1 Animal Food", "cat_consumable.png")]
    [InlineData("RocketTravel1", "Interplanetary Travel Rocket", "cat_rocket.png")]
    [InlineData("BlueprintSolarQuartz", "Solar Quartz Blueprint", "cat_chip.png")]
    [InlineData("ContainerAqualis", "Clam", "cat_container.png")]
    [InlineData("Jetpack1", "T1 Jetpack", "cat_equipment.png")]
    [InlineData("Drone2", "T2 Drone", "cat_vehicle.png")]
    [InlineData("EscapePodInterplanetary", "Interplanetary Escape Pod", "cat_structure.png")]
    [InlineData("ToxicityDiorama1", "Terraforming Diorama A", "cat_furniture.png")]
    public void Resolve_ContentFromTheOtherPlanets_IsCurated(string gId, string displayName, string icon)
    {
        var info = EmbeddedCatalog.Resolve(gId);

        Assert.Equal(displayName, info.DisplayName);
        Assert.Equal(icon, info.IconFile);
    }
    [Fact]
    public void EmbeddedCatalog_ParsesAndEveryItemCategoryIsDefined()
    {
        using var stream = OpenEmbeddedCatalog();
        using var document = JsonDocument.Parse(stream);
        var root = document.RootElement;

        var categoryNames = root.GetProperty("categories")
            .EnumerateObject()
            .Select(p => p.Name)
            .ToHashSet(StringComparer.Ordinal);

        Assert.NotEmpty(categoryNames);
        Assert.Contains(root.GetProperty("fallbackCategory").GetString() ?? "", categoryNames);

        foreach (var item in root.GetProperty("items").EnumerateObject())
        {
            var category = item.Value.GetProperty("category").GetString() ?? "";
            Assert.True(
                categoryNames.Contains(category),
                $"Item '{item.Name}' references undefined category '{category}'.");
            Assert.False(
                string.IsNullOrWhiteSpace(item.Value.GetProperty("displayName").GetString()),
                $"Item '{item.Name}' has a blank displayName.");
            Assert.True(item.Value.GetProperty("canDemand").ValueKind is JsonValueKind.True or JsonValueKind.False);
            Assert.True(item.Value.GetProperty("canSupply").ValueKind is JsonValueKind.True or JsonValueKind.False);
            Assert.True(item.Value.GetProperty("deprecated").ValueKind is JsonValueKind.True or JsonValueKind.False);
            Assert.True(item.Value.GetProperty("addedIn").ValueKind is JsonValueKind.String or JsonValueKind.Null);
            Assert.True(item.Value.GetProperty("deprecatedIn").ValueKind is JsonValueKind.String or JsonValueKind.Null);

            var deprecated = item.Value.GetProperty("deprecated").GetBoolean();
            var deprecatedIn = item.Value.GetProperty("deprecatedIn");
            Assert.True(
                deprecated || deprecatedIn.ValueKind is JsonValueKind.Null,
                $"Item '{item.Name}' has deprecatedIn set but is not deprecated.");
        }
    }

    // Keys a catalog entry leaves out keep the defaults the document classes declare - "misc" as
    // the fallback category, empty names - however the JSON is read (issue #182).
    [Fact]
    public void KeysLeftOut_KeepTheirDeclaredDefaults()
    {
        var catalog = CatalogFrom("""{"categories":{"misc":{"icon":"cat_misc.png"}},"items":{"Rod":{},"Ore":{"icon":"ore.png"}}}""");

        var rod = catalog.ResolveInfo("Rod");
        Assert.Equal("Rod", rod.DisplayName);
        Assert.Equal("cat_misc.png", rod.IconFile);
        Assert.False(rod.CanDemand);
        Assert.Null(rod.AddedIn);
        Assert.Equal("cat_misc.png", catalog.ResolveInfo("Unknown").IconFile);
        Assert.Equal("ore.png", catalog.Resolve("Ore").IconFile);
    }

    private static ItemCatalog CatalogFrom(string json)
        => new(new MemoryStream(Encoding.UTF8.GetBytes(json)));

    private static Stream OpenEmbeddedCatalog()
    {
        var assembly = typeof(ItemCatalog).Assembly;
        var resourceName = Array.Find(
            assembly.GetManifestResourceNames(),
            n => n.EndsWith("Data.ItemCatalog.json", StringComparison.Ordinal))!;
        return assembly.GetManifestResourceStream(resourceName)!;
    }
}
