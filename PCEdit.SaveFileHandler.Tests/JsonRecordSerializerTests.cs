namespace PCEdit.SaveFileHandler.Tests;

public sealed class JsonRecordSerializerTests
{
    private readonly JsonRecordSerializer _serializer = new();

    // The serializer reads only the save's own records (source-generated metadata, issue #182), so
    // its general behaviour is shown on one of them: Inventory has required keys and optional ones.
    private const string ValidInventory = """{"id":1,"woIds":"7","size":3,"demandGrps":"world"}""";

    [Fact]
    public void Deserialize_ValidJson_PopulatesObject()
    {
        var result = _serializer.Deserialize<Models.Inventory>(ValidInventory, sectionIndex: 0);

        Assert.Equal("7", result.WorldObjectIds);
        Assert.Equal("world", result.DemandGroups);
    }

    [Fact]
    public void Deserialize_UsesCamelCaseNamingPolicy()
    {
        // PascalCase keys don't match the camelCase policy, so the required Id stays unset -> JSON
        // exception because the property is `required`.
        var exception = Assert.Throws<InvalidDataException>(() =>
            _serializer.Deserialize<Models.Inventory>("""{"Id":1,"woIds":"7","size":3}""", sectionIndex: 4));

        Assert.Contains("section 4", exception.Message);
    }

    [Fact]
    public void Deserialize_TrimsSurroundingWhitespace()
    {
        var result = _serializer.Deserialize<Models.Inventory>("  \r\n" + ValidInventory + "\r\n  ", sectionIndex: 0);

        Assert.Equal("7", result.WorldObjectIds);
    }

    [Fact]
    public void Deserialize_NullLiteral_ThrowsInvalidDataException_MentioningSectionIndex()
    {
        var exception = Assert.Throws<InvalidDataException>(() =>
            _serializer.Deserialize<Models.Inventory>("null", sectionIndex: 7));

        Assert.Contains("section 7", exception.Message);
        Assert.Contains("empty", exception.Message);
    }

    [Theory]
    [InlineData(4, 1, "section 4 (inventories), record 2 is not valid")]
    [InlineData(8, null, "section 8 (metadata) is not valid")]
    public void Deserialize_Malformed_NamesTheSection(int section, int? record, string expected)
    {
        var exception = Assert.Throws<InvalidDataException>(() =>
            _serializer.Deserialize<Models.Inventory>("{not valid json", section, record));

        Assert.Contains(expected, exception.Message);
    }

    [Fact]
    public void Deserialize_UnknownSectionIndex_FallsBackToBareNumber()
    {
        var exception = Assert.Throws<InvalidDataException>(() =>
            _serializer.Deserialize<Models.Inventory>("{not valid json", sectionIndex: 42));

        Assert.Contains("section 42 is not valid", exception.Message);
    }

    [Fact]
    public void Deserialize_MalformedJson_ThrowsInvalidDataException_WrappingJsonException()
    {
        var exception = Assert.Throws<InvalidDataException>(() =>
            _serializer.Deserialize<Models.Inventory>("{not valid json", sectionIndex: 3));

        Assert.Contains("section 3", exception.Message);
        Assert.Contains("is not valid", exception.Message);
        Assert.IsType<System.Text.Json.JsonException>(exception.InnerException);
    }

    [Fact]
    public void Serialize_UsesCamelCaseNamingPolicy()
    {
        var json = _serializer.Serialize(new Models.Inventory { Id = 1, WorldObjectIds = "7", Size = 3, Priority = 2 });

        Assert.Contains("\"id\":1", json);
        Assert.Contains("\"priority\":2", json);
        Assert.DoesNotContain("Priority", json);
    }

    [Fact]
    public void Serialize_OmitsNullProperties()
    {
        var json = _serializer.Serialize(new Models.Inventory { Id = 1, WorldObjectIds = "7", Size = 3, DemandGroups = null });

        Assert.Contains("\"woIds\":\"7\"", json);
        Assert.DoesNotContain("demandGrps", json);
    }

    // A null in a key the game always writes used to load, then vanish on save (issue #76).
    [Theory]
    [InlineData("""{"id":1,"woIds":null,"size":3}""")]
    public void Deserialize_NullInARequiredStringKey_IsRejected(string json)
    {
        var exception = Assert.Throws<InvalidDataException>(() =>
            _serializer.Deserialize<Models.Inventory>(json, sectionIndex: 4));

        Assert.IsType<System.Text.Json.JsonException>(exception.InnerException);
    }

    // A missing id used to become 0 and be written back as "id":0 (issue #86).
    [Theory]
    [InlineData("""{"woIds":"","size":3}""")]
    public void Deserialize_InventoryWithoutAnId_IsRejected(string json)
    {
        Assert.Throws<InvalidDataException>(() => _serializer.Deserialize<Models.Inventory>(json, sectionIndex: 4));
    }

    [Fact]
    public void Deserialize_PlayerWithoutAnId_IsRejected()
    {
        const string json =
            """{"name":"a","inventoryId":1,"equipmentId":2,"playerPosition":"0,0,0","playerRotation":"0,0,0,1","playerGaugeOxygen":1.0,"playerGaugeThirst":1.0,"playerGaugeHealth":1.0,"playerGaugeToxic":0.0,"host":true,"planetId":"Prime","totalCraftedObjects":0,"totalTerraTokenEarned":0,"cameraView":0}""";

        var exception = Assert.Throws<InvalidDataException>(() =>
            _serializer.Deserialize<Models.PlayerData>(json, sectionIndex: 2));

        Assert.Contains("'id'", exception.Message);
    }

    // A key written twice used to load with the last value winning, so the save lost the first
    // one without a word (issue #126). Equal values are refused too: the record is still not
    // what the game writes.
    [Theory]
    [InlineData("""{"id":1,"woIds":"","size":3,"size":9}""", "'size'")]
    [InlineData("""{"id":1,"woIds":"","size":3,"size":3}""", "'size'")]
    [InlineData("""{"id":1,"id":2,"woIds":"","size":3}""", "'id'")]
    public void Deserialize_DuplicateKey_IsRejectedNamingTheKey(string json, string quotedKey)
    {
        var exception = Assert.Throws<InvalidDataException>(() =>
            _serializer.Deserialize<Models.Inventory>(json, sectionIndex: 4, recordIndex: 0));

        Assert.Contains("Duplicate property", exception.Message);
        Assert.Contains(quotedKey, exception.Message);
    }

    [Fact]
    public void Deserialize_DuplicateUnknownKey_IsRejected()
    {
        const string json = """{"id":1,"woIds":"","size":3,"futureKey":1,"futureKey":2}""";

        var exception = Assert.Throws<InvalidDataException>(() =>
            _serializer.Deserialize<Models.Inventory>(json, sectionIndex: 4, recordIndex: 0));

        Assert.Contains("Duplicate property", exception.Message);
    }

    // A null in an optional key used to load like an absent key and vanish on save (issue #125).
    [Theory]
    [InlineData("""{"id":1,"woIds":"","size":3,"priority":null}""", "priority")]
    [InlineData("""{"id":1,"woIds":"","size":3,"demandGrps":null}""", "demandGrps")]
    public void Deserialize_NullInAnOptionalKey_IsRejectedNamingTheKey(string json, string key)
    {
        var exception = Assert.Throws<InvalidDataException>(() =>
            _serializer.Deserialize<Models.Inventory>(json, sectionIndex: 4, recordIndex: 0));

        Assert.Contains($"\"{key}\" is null", exception.Message);
    }

    // A key no model names is carried through untouched, whatever it holds: a future game build
    // may write one, and PCEdit has no business judging it.
    [Fact]
    public void RoundTrip_NullInAnUnknownKey_IsPreserved()
    {
        const string json = """{"id":1,"woIds":"","size":3,"futureKey":null}""";

        Assert.Equal(json, _serializer.Serialize(_serializer.Deserialize<Models.Inventory>(json, sectionIndex: 4)));
    }

    // The check is on reading only: clearing an optional value in code must still serialize.
    [Fact]
    public void Serialize_OptionalKeySetToNullInCode_IsOmitted()
    {
        var read = _serializer.Deserialize<Models.Inventory>(
            """{"id":1,"woIds":"","size":3,"priority":2}""", sectionIndex: 4);

        Assert.Equal("""{"id":1,"woIds":"","size":3}""", _serializer.Serialize(read with { Priority = null }));
    }

    // A key the game always writes used to default to 0 when absent and be written back, so the
    // save gained a value it never had; for purification that 0 claims a stage the planet may
    // not have, since -1 is what marks "not applicable" (issue #127).
    [Theory]
    [InlineData("""{"id":1,"woIds":""}""", "'size'")]
    [InlineData("""{"id":1,"woIds":"","demandGrps":"A","supplyGrps":"B","priority":1}""", "'size'")]
    public void Deserialize_InventoryWithoutASize_IsRejectedNamingTheKey(string json, string quotedKey)
    {
        var exception = Assert.Throws<InvalidDataException>(() =>
            _serializer.Deserialize<Models.Inventory>(json, sectionIndex: 4, recordIndex: 0));

        Assert.Contains("missing required properties", exception.Message);
        Assert.Contains(quotedKey, exception.Message);
    }

    [Fact]
    public void Deserialize_TerraformationWithoutAPurificationLevel_IsRejectedNamingTheKey()
    {
        const string json =
            """{"planetId":"Prime","unitOxygenLevel":1.0,"unitHeatLevel":1.0,"unitPressureLevel":1.0,"unitPlantsLevel":1.0,"unitInsectsLevel":1.0,"unitAnimalsLevel":1.0}""";

        var exception = Assert.Throws<InvalidDataException>(() =>
            _serializer.Deserialize<Models.PlanetTerraformation>(json, sectionIndex: 1, recordIndex: 0));

        Assert.Contains("'unitPurificationLevel'", exception.Message);
    }

    // The optional keys stay optional: a pre-2.102 save has no logisticsPaused, and most
    // inventories have no logistics keys.
    [Fact]
    public void Deserialize_RecordsWithoutTheirOptionalKeys_StillLoad()
    {
        var unlocks = _serializer.Deserialize<Models.SaveFileUnlocks>(
            """{"terraTokens":10,"allTimeTerraTokens":20,"unlockedGroups":"A","openedInstanceSeed":0,"openedInstanceTimeLeft":0}""",
            sectionIndex: 0);
        var inventory = _serializer.Deserialize<Models.Inventory>("""{"id":1,"woIds":"","size":3}""", sectionIndex: 4);

        Assert.Null(unlocks.LogisticsPaused);
        Assert.Null(inventory.Priority);
    }
}
