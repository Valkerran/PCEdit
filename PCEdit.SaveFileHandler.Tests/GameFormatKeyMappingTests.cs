using PCEdit.SaveFileHandler.Models;

namespace PCEdit.SaveFileHandler.Tests;

/// <summary>
/// Pins the model property ↔ JSON key mapping against the abbreviated key spellings the game
/// actually writes. A model-to-model round trip can't catch a wrong <c>[JsonPropertyName]</c>
/// (it reads back whatever it wrote); these tests start from a literal game-format string.
/// </summary>
public sealed class GameFormatKeyMappingTests
{
    private readonly JsonRecordSerializer _serializer = new();

    [Fact]
    public void Inventory_LogisticsKeys_AreDemandGrpsAndSupplyGrps()
    {
        const string json =
            """{"id":372,"woIds":"1,2,3","size":35,"demandGrps":"Magnesium","supplyGrps":"Iron,Cobalt","priority":1}""";

        var inventory = _serializer.Deserialize<Inventory>(json, sectionIndex: 4);

        Assert.Equal("Magnesium", inventory.DemandGroups);
        Assert.Equal("Iron,Cobalt", inventory.SupplyGroups);
        Assert.Equal(1, inventory.Priority);

        var reserialized = _serializer.Serialize(inventory);
        Assert.Contains("\"demandGrps\":\"Magnesium\"", reserialized);
        Assert.Contains("\"supplyGrps\":\"Iron,Cobalt\"", reserialized);
        Assert.DoesNotContain("demandGroups", reserialized);
        Assert.DoesNotContain("supplyGroups", reserialized);
    }

    [Fact]
    public void WorldObject_VeinCollectorAndLabelKeys_MapToTheirProperties()
    {
        const string vein = """{"id":106942627,"gId":"GenerationGroupVein","grwth":99,"count":"124,125"}""";
        const string collector = """{"id":208516079,"gId":"ToxicWaterCollector1","liId":116,"linkedWo":101183694}""";
        const string labelled = """{"id":203021211,"gId":"Container1","liId":43,"text":"w"}""";

        var veinObject = _serializer.Deserialize<WorldObject>(vein, sectionIndex: 3);
        var collectorObject = _serializer.Deserialize<WorldObject>(collector, sectionIndex: 3);
        var labelledObject = _serializer.Deserialize<WorldObject>(labelled, sectionIndex: 3);

        Assert.Equal("124,125", veinObject.MineableCount);
        Assert.Equal(101183694, collectorObject.LinkedWorldObjectId);
        Assert.Equal("w", labelledObject.Text);

        Assert.Contains("\"count\":\"124,125\"", _serializer.Serialize(veinObject));
        Assert.Contains("\"linkedWo\":101183694", _serializer.Serialize(collectorObject));
        Assert.Contains("\"text\":\"w\"", _serializer.Serialize(labelledObject));
    }

    /// <summary>
    /// Game version 2.102 added <c>logisticsPaused</c> to the unlocks section. The property is
    /// nullable on purpose: a pre-2.102 save must not gain the key on save, or every untouched
    /// old save stops round-tripping byte-for-byte.
    /// </summary>
    [Fact]
    public void Unlocks_LogisticsPaused_IsReadWrittenOnlyWhenTheSaveHasIt()
    {
        const string before2102 =
            """{"terraTokens":10,"allTimeTerraTokens":20,"unlockedGroups":"A,B","openedInstanceSeed":0,"openedInstanceTimeLeft":0}""";
        const string from2102 =
            """{"terraTokens":10,"allTimeTerraTokens":20,"unlockedGroups":"A,B","openedInstanceSeed":0,"openedInstanceTimeLeft":0,"logisticsPaused":true}""";

        var old = _serializer.Deserialize<SaveFileUnlocks>(before2102, sectionIndex: 0);
        var current = _serializer.Deserialize<SaveFileUnlocks>(from2102, sectionIndex: 0);

        Assert.Null(old.LogisticsPaused);
        Assert.True(current.LogisticsPaused);
        Assert.True(current.ExtensionData is null || !current.ExtensionData.ContainsKey("logisticsPaused"));

        Assert.Equal(before2102, _serializer.Serialize(old));
        Assert.Equal(from2102, _serializer.Serialize(current));
    }

    /// <summary>
    /// Game 2.206 (the Magnetaris update) renamed <c>playerGaugeToxic</c> to
    /// <c>playerGaugeDamages</c>. Each save keeps exactly the key it was written with, in place,
    /// and an edit such as a teleport adds neither.
    /// </summary>
    [Theory]
    [InlineData("playerGaugeToxic")]
    [InlineData("playerGaugeDamages")]
    public void Player_DamageGauge_KeepsTheKeyTheSaveWasWrittenWith(string key)
    {
        var json =
            $$"""{"id":1,"name":"a","inventoryId":1,"equipmentId":2,"playerPosition":"0,0,0","playerRotation":"0,0,0,1","playerGaugeOxygen":1.0,"playerGaugeThirst":1.0,"playerGaugeHealth":1.0,"{{key}}":12.5,"host":true,"planetId":"Prime","totalCraftedObjects":0,"totalTerraTokenEarned":0,"cameraView":0}""";

        var player = _serializer.Deserialize<PlayerData>(json, sectionIndex: 2);
        var teleported = _serializer.Serialize(player with { PlanetId = "Toxicity" });

        Assert.Equal(12.5, (player.PlayerGaugeDamages ?? player.PlayerGaugeToxic)!.Value.Value);
        Assert.True(player.ExtensionData is null || player.ExtensionData.Count == 0);
        Assert.Equal(json, _serializer.Serialize(player));
        Assert.Equal(json.Replace("\"Prime\"", "\"Toxicity\""), teleported);
    }

    /// <summary>
    /// Game 2.206 added <c>unitMagneticStabilizationLevel</c> (and <c>specificUnlocks</c>, left
    /// to ExtensionData) to every terraformation record. The level is nullable so a pre-2.206
    /// record does not gain it, and both keys keep their place on write.
    /// </summary>
    [Fact]
    public void Terraformation_MagneticStabilization_IsReadWrittenOnlyWhenTheSaveHasIt()
    {
        const string before2206 =
            """{"planetId":"Prime","unitOxygenLevel":1.0,"unitHeatLevel":2.0,"unitPressureLevel":3.0,"unitPlantsLevel":4.0,"unitInsectsLevel":5.0,"unitAnimalsLevel":6.0,"unitPurificationLevel":-1.0}""";
        const string from2206 =
            """{"planetId":"Magnetaris","unitOxygenLevel":1.0,"unitHeatLevel":2.0,"unitPressureLevel":3.0,"unitPlantsLevel":4.0,"unitInsectsLevel":5.0,"unitAnimalsLevel":6.0,"unitPurificationLevel":-3.4028234663852887e38,"unitMagneticStabilizationLevel":114.29051971435547,"specificUnlocks":false}""";

        var old = _serializer.Deserialize<PlanetTerraformation>(before2206, sectionIndex: 1);
        var current = _serializer.Deserialize<PlanetTerraformation>(from2206, sectionIndex: 1);

        Assert.Null(old.UnitMagneticStabilizationLevel);
        Assert.Equal(114.29051971435547, current.UnitMagneticStabilizationLevel!.Value.Value);
        Assert.False(current.ExtensionData!.ContainsKey("unitMagneticStabilizationLevel"));

        Assert.Equal(before2206, _serializer.Serialize(old));
        Assert.Equal(from2206, _serializer.Serialize(current));
    }

    [Fact]
    public void UnknownKey_IsPreservedThroughExtensionData()
    {
        const string json =
            """{"id":1,"woIds":"","size":8,"somethingTheGameAddedLater":"keep me","priority":0}""";

        var inventory = _serializer.Deserialize<Inventory>(json, sectionIndex: 4);

        Assert.NotNull(inventory.ExtensionData);
        Assert.True(inventory.ExtensionData!.ContainsKey("somethingTheGameAddedLater"));

        var reserialized = _serializer.Serialize(inventory);
        Assert.Contains("\"somethingTheGameAddedLater\":\"keep me\"", reserialized);
    }
}
