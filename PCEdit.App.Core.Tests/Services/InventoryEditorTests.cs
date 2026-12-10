using PCEdit.App.Core.Localization;
using PCEdit.App.Core.Models;
using PCEdit.App.Core.Services;
using PCEdit.App.Core.Tests.Fakes;
using PCEdit.App.Core.Tests.Fixtures;

namespace PCEdit.App.Core.Tests.Services;

public sealed class InventoryEditorTests
{
    private const string Path = @"C:\fake\save.txt";

    private static (InventoryEditor Editor, SaveFileWorkspace Workspace) CreateLoadedEditor()
    {
        var store = new FakeSaveFileStore();
        store.Seed(Path, WorkspaceFixtures.Create());
        var localizer = new Localizer();
        var workspace = new SaveFileWorkspace(store, new FakeScreenReaderAnnouncer(), localizer, new FakeSaveBackupService());
        workspace.Load(Path);
        var itemCatalog = new ItemCatalog();
        return (new InventoryEditor(workspace, itemCatalog, new LogisticsGroupCatalog(itemCatalog), localizer, new PlanetIndex(workspace)), workspace);
    }

    /// <summary>Loads the standard fixture after letting a test damage it first.</summary>
    private static (InventoryEditor Editor, SaveFileWorkspace Workspace) CreateLoadedEditor(
        Action<PCEdit.SaveFileHandler.Models.PlanetCrafterSaveFile> damage)
    {
        var save = WorkspaceFixtures.Create();
        damage(save);
        return CreateLoadedEditor(save);
    }

    private static (InventoryEditor Editor, SaveFileWorkspace Workspace) CreateLoadedEditor(
        PCEdit.SaveFileHandler.Models.PlanetCrafterSaveFile save)
    {
        var store = new FakeSaveFileStore();
        store.Seed(Path, save);
        var localizer = new Localizer();
        var workspace = new SaveFileWorkspace(store, new FakeScreenReaderAnnouncer(), localizer, new FakeSaveBackupService());
        workspace.Load(Path);
        var itemCatalog = new ItemCatalog();
        return (new InventoryEditor(workspace, itemCatalog, new LogisticsGroupCatalog(itemCatalog), localizer, new PlanetIndex(workspace)), workspace);
    }

    private static void SetIdList(PCEdit.SaveFileHandler.Models.PlanetCrafterSaveFile save, int inventoryId, string csv)
    {
        var index = save.Inventories.FindIndex(i => i.Id == inventoryId);
        save.Inventories[index] = save.Inventories[index] with { WorldObjectIds = csv };
    }

    [Fact]
    public void BuildInventoryGroups_WithADuplicateWorldObjectId_StillBuildsThePage()
    {
        // ToDictionary threw on a duplicate key, taking the app down on a save that had already
        // opened. A duplicate id is corrupt either way; refusing to draw the page is worse.
        var (editor, _) = CreateLoadedEditor(save => save.WorldObjects.Add(save.WorldObjects[0]));

        Assert.NotEmpty(editor.BuildInventoryGroups());
    }

    [Fact]
    public void BuildInventoryGroups_WithAnUnreadableEntryInTheIdList_SkipsIt()
    {
        var (editor, _) = CreateLoadedEditor(save => SetIdList(save, 10, "200,not-an-id,201"));

        var groups = editor.BuildInventoryGroups();

        Assert.Equal(2, groups.Single(g => g.InventoryId == 10).Items.Count);
    }

    // Issue #90: the card, the Move dialog and the move's room check count an inventory's items
    // one way - ids naming an existing world object, a repeated id once - as the repair does.

    [Fact]
    public void BuildInventoryGroups_CountsARepeatedIdOnce()
    {
        var (editor, _) = CreateLoadedEditor(save => SetIdList(save, 10, "200,200,201"));

        var alice = editor.BuildInventoryGroups().Single(g => g.InventoryId == 10);

        Assert.Equal([200, 201], alice.Items.Select(i => i.WorldObjectId));
        Assert.Equal("2/5", alice.CapacityLabel);
    }

    [Fact]
    public void GetDestinationOptions_DoesNotCountDanglingOrRepeatedIds()
    {
        var (editor, _) = CreateLoadedEditor(save =>
        {
            SetIdList(save, 20, "999");     // size 1, the id names no world object
            SetIdList(save, 30, "202,202"); // size 3
        });

        var options = editor.GetDestinationOptions(worldObjectId: 200);

        var dangling = options.Single(o => o.InventoryId == 20);
        Assert.Equal(0, dangling.Count);
        Assert.False(dangling.IsFull);
        Assert.Equal(1, options.Single(o => o.InventoryId == 30).Count);
    }

    [Fact]
    public void TryMoveItems_IntoAnInventoryHoldingOnlyADanglingId_HasRoom()
    {
        // The card reads 0/1; refusing the move as full contradicted it.
        var (editor, workspace) = CreateLoadedEditor(save => SetIdList(save, 20, "999"));

        var result = editor.TryMoveItems([200], destinationInventoryId: 20);

        Assert.True(result.Success);
        Assert.Equal("999,200", workspace.Current!.Inventories.Single(i => i.Id == 20).WorldObjectIds);
    }

    // Issue #91: on a corrupt save an item can be listed in the source and the destination both.

    [Fact]
    public void TryMoveItems_OfAnItemTheDestinationAlreadyLists_DoesNotListItTwice()
    {
        // 30 is full (2 of 2) but already lists 200, so the move needs no slot.
        var (editor, workspace) = CreateLoadedEditor(save =>
        {
            SetIdList(save, 30, "202,200");
            var index = save.Inventories.FindIndex(i => i.Id == 30);
            save.Inventories[index] = save.Inventories[index] with { Size = 2 };
        });

        var result = editor.TryMoveItems([200], destinationInventoryId: 30);

        Assert.True(result.Success);
        Assert.Equal("201", workspace.Current!.Inventories.Single(i => i.Id == 10).WorldObjectIds);
        Assert.Equal("202,200", workspace.Current!.Inventories.Single(i => i.Id == 30).WorldObjectIds);
    }

    [Fact]
    public void TryMoveItems_WhenTheDestinationComesFirstInTheSave_FindsTheRealSource()
    {
        // 202 lives in 30 and is also listed in 10, which the save lists first.
        var (editor, workspace) = CreateLoadedEditor(save => SetIdList(save, 10, "200,201,202"));

        var result = editor.TryMoveItems([202], destinationInventoryId: 10);

        Assert.True(result.Success);
        Assert.Equal("", workspace.Current!.Inventories.Single(i => i.Id == 30).WorldObjectIds);
        Assert.Equal("200,201,202", workspace.Current!.Inventories.Single(i => i.Id == 10).WorldObjectIds);
    }

    [Fact]
    public void TryMoveItems_IntoTheOnlyInventoryListingIt_IsRefusedAsAlreadyThere()
    {
        var (editor, workspace) = CreateLoadedEditor();

        var result = editor.TryMoveItems([200], destinationInventoryId: 10);

        Assert.False(result.Success);
        Assert.Equal(new Localizer()[LocKeys.Inv_AlreadyThere], result.ErrorMessage);
        Assert.False(workspace.IsDirty);
    }

    [Fact]
    public void TryMoveItems_MovesEveryGivenItem_KeepingTheirOrder()
    {
        var (editor, workspace) = CreateLoadedEditor();

        var result = editor.TryMoveItems([200, 201], destinationInventoryId: 30); // 30 holds 202, room for 2

        Assert.True(result.Success);
        Assert.Equal("", workspace.Current!.Inventories.Single(i => i.Id == 10).WorldObjectIds);
        Assert.Equal("202,200,201", workspace.Current!.Inventories.Single(i => i.Id == 30).WorldObjectIds);
    }

    [Fact]
    public void TryMoveItems_WithoutRoomForThemAll_MovesNothing()
    {
        // Moving part of a stack is all-or-nothing: a half-done move would leave the player
        // guessing which items went where.
        var (editor, workspace) = CreateLoadedEditor();

        var result = editor.TryMoveItems([200, 201], destinationInventoryId: 20); // one empty slot

        Assert.False(result.Success);
        Assert.Contains("1", result.ErrorMessage); // the free room
        Assert.Equal("200,201", workspace.Current!.Inventories.Single(i => i.Id == 10).WorldObjectIds);
        Assert.Equal("", workspace.Current!.Inventories.Single(i => i.Id == 20).WorldObjectIds);
        Assert.False(workspace.IsDirty);
    }

    [Fact]
    public void TryMoveItems_FromMoreThanOneInventory_MovesNothing()
    {
        var (editor, workspace) = CreateLoadedEditor();

        var result = editor.TryMoveItems([200, 202], destinationInventoryId: 21); // 202 is in 30, not 10

        Assert.False(result.Success);
        Assert.False(workspace.IsDirty);
    }

    [Fact]
    public void TryMoveItems_OutOfAnOverFullInventory_IsAllowed()
    {
        // That is how a player repairs a stacking-mod chest by hand (issue #64).
        var (editor, workspace) = CreateLoadedEditor(WorkspaceFixtures.OverFillBobsInventory);

        var result = editor.TryMoveItems([201], destinationInventoryId: 30);

        Assert.True(result.Success);
        Assert.Equal("200", workspace.Current!.Inventories.Single(i => i.Id == 20).WorldObjectIds);
    }

    [Fact]
    public void TryMoveItem_KeepsEntriesItCouldNotRead()
    {
        // Skipping an unreadable entry for display is fine. Dropping it on write is data loss -
        // and a move rewrites the whole list, so this is where it would happen (issue #37).
        var (editor, workspace) = CreateLoadedEditor(save => SetIdList(save, 10, "200,junk,201"));

        var result = editor.TryMoveItem(200, 30);

        Assert.True(result.Success);
        var source = workspace.Current!.Inventories.Single(i => i.Id == 10);
        Assert.Equal("201,junk", source.WorldObjectIds);
    }

    [Fact]
    public void BuildInventoryGroups_LabelsPlayerInventory()
    {
        var (editor, _) = CreateLoadedEditor();

        var groups = editor.BuildInventoryGroups();

        var aliceInventory = groups.Single(g => g.InventoryId == 10);
        Assert.Equal("Alice's Inventory", aliceInventory.Label);
        Assert.Equal(2, aliceInventory.TotalItemCount);
        Assert.Equal("2/5", aliceInventory.CapacityLabel);
    }

    [Fact]
    public void BuildInventoryGroups_PopulatesLogisticsOnlyForContainersWithAPriorityKey()
    {
        var (editor, _) = CreateLogisticsEditor();

        var groups = editor.BuildInventoryGroups().ToDictionary(g => g.InventoryId);

        Assert.False(groups[10].IsLogisticsContainer);
        Assert.True(groups[30].IsLogisticsContainer);
        Assert.Equal(["Iron", "Cobalt"], groups[30].Logistics!.DemandGroupIds);
        Assert.Equal(["Magnesium"], groups[30].Logistics!.SupplyGroupIds);
        Assert.Equal(2, groups[30].Logistics!.Priority);
        Assert.Equal("Demand 2 · Supply 1 · Priority Very High", groups[30].LogisticsSummary);
    }

    [Fact]
    public void BuildInventoryGroups_SummaryShowsEverything_WhenAListHoldsEveryKnownGroup()
    {
        var store = new FakeSaveFileStore();
        var save = WorkspaceFixtures.Create();
        var itemCatalog = new ItemCatalog();
        var groupCatalog = new LogisticsGroupCatalog(itemCatalog);
        var all = GroupListCodec.Join(groupCatalog.SupplyGroups.Select(g => g.Id));
        var index = save.Inventories.FindIndex(i => i.Id == 30);
        save.Inventories[index] = save.Inventories[index] with { DemandGroups = "Iron", SupplyGroups = all, Priority = 0 };
        store.Seed(Path, save);
        var localizer = new Localizer();
        var workspace = new SaveFileWorkspace(store, new FakeScreenReaderAnnouncer(), localizer, new FakeSaveBackupService());
        workspace.Load(Path);
        var editor = new InventoryEditor(workspace, itemCatalog, groupCatalog, localizer, new PlanetIndex(workspace));

        Assert.Equal(
            "Demand 1 · Supply Everything · Priority Normal",
            editor.BuildInventoryGroups().Single(g => g.InventoryId == 30).LogisticsSummary);
    }

    [Fact]
    public void BuildInventoryGroups_PreservesAnOutOfRangeRawPriority_AndLabelsItUnknown()
    {
        var store = new FakeSaveFileStore();
        var save = WorkspaceFixtures.Create();
        var index = save.Inventories.FindIndex(i => i.Id == 30);
        save.Inventories[index] = save.Inventories[index] with { DemandGroups = "", SupplyGroups = "", Priority = 4 };
        store.Seed(Path, save);
        var localizer = new Localizer();
        var workspace = new SaveFileWorkspace(store, new FakeScreenReaderAnnouncer(), localizer, new FakeSaveBackupService());
        workspace.Load(Path);
        var itemCatalog = new ItemCatalog();
        var editor = new InventoryEditor(workspace, itemCatalog, new LogisticsGroupCatalog(itemCatalog), localizer, new PlanetIndex(workspace));

        var group = editor.BuildInventoryGroups().Single(g => g.InventoryId == 30);
        Assert.Equal(4, group.Logistics!.Priority);
        Assert.Equal("Demand 0 · Supply 0 · Priority Unknown (4)", group.LogisticsSummary);
    }

    [Fact]
    public void UpdateLogistics_ReplacesGroupsAndPriority_AndKeepsOtherInventoryFields()
    {
        var (editor, workspace) = CreateLogisticsEditor();

        editor.UpdateLogistics(30, ["Titanium", "Silicon"], [], priority: -3);

        var inv = workspace.Current!.Inventories.Single(i => i.Id == 30);
        Assert.Equal("Titanium,Silicon", inv.DemandGroups);
        Assert.Equal("", inv.SupplyGroups);
        Assert.Equal(-3, inv.Priority);
        Assert.Equal("202", inv.WorldObjectIds);
        Assert.True(workspace.IsDirty);
    }

    [Fact]
    public void UpdateLogistics_WritesAnOutOfRangePriorityUntouched()
    {
        var (editor, workspace) = CreateLogisticsEditor();

        editor.UpdateLogistics(30, ["Iron"], [], priority: 9);

        Assert.Equal(9, workspace.Current!.Inventories.Single(i => i.Id == 30).Priority);
    }

    // Issue #96: an Apply that changes nothing must not mark the save edited or rewrite its text.

    [Fact]
    public void UpdateLogistics_WithNothingChanged_LeavesTheSaveUntouched()
    {
        var (editor, workspace) = CreateLogisticsEditor(); // Iron,Cobalt / Magnesium / 2

        editor.UpdateLogistics(30, ["Iron", "Cobalt"], ["Magnesium"], priority: 2);

        Assert.False(workspace.IsDirty);
    }

    [Fact]
    public void UpdateLogistics_WithNothingChanged_KeepsTheStoredTextAsItWas()
    {
        // The editor shows "Iron, Iron ,Cobalt" as two groups; writing them back would tidy the text.
        var (editor, workspace) = CreateLogisticsEditor(demandGroups: "Iron, Iron ,Cobalt");

        editor.UpdateLogistics(30, ["Iron", "Cobalt"], ["Magnesium"], priority: 2);

        Assert.Equal("Iron, Iron ,Cobalt", workspace.Current!.Inventories.Single(i => i.Id == 30).DemandGroups);
        Assert.False(workspace.IsDirty);
    }

    [Theory]
    [InlineData(new[] { "Iron", "Cobalt" }, 3)]   // only the priority
    [InlineData(new[] { "Cobalt", "Iron" }, 2)]   // only the order
    public void UpdateLogistics_WithAnyChange_Writes(string[] demand, int priority)
    {
        var (editor, workspace) = CreateLogisticsEditor();

        editor.UpdateLogistics(30, demand, ["Magnesium"], priority);

        var inventory = workspace.Current!.Inventories.Single(i => i.Id == 30);
        Assert.Equal(string.Join(",", demand), inventory.DemandGroups);
        Assert.Equal(priority, inventory.Priority);
        Assert.True(workspace.IsDirty);
    }

    [Fact]
    public void UpdateLogistics_OnAPlainInventory_Throws()
    {
        var (editor, _) = CreateLogisticsEditor();

        Assert.Throws<InvalidOperationException>(() => editor.UpdateLogistics(10, [], [], priority: 0));
    }

    private static (InventoryEditor Editor, SaveFileWorkspace Workspace) CreateLogisticsEditor(
        string demandGroups = "Iron,Cobalt")
    {
        var store = new FakeSaveFileStore();
        var save = WorkspaceFixtures.Create();
        var index = save.Inventories.FindIndex(i => i.Id == 30);
        save.Inventories[index] = save.Inventories[index] with
        {
            DemandGroups = demandGroups,
            SupplyGroups = "Magnesium",
            Priority = 2
        };
        store.Seed(Path, save);
        var localizer = new Localizer();
        var workspace = new SaveFileWorkspace(store, new FakeScreenReaderAnnouncer(), localizer, new FakeSaveBackupService());
        workspace.Load(Path);
        var itemCatalog = new ItemCatalog();
        return (new InventoryEditor(workspace, itemCatalog, new LogisticsGroupCatalog(itemCatalog), localizer, new PlanetIndex(workspace)), workspace);
    }

    [Fact]
    public void BuildInventoryGroups_ResolvesEachInventorysWorld()
    {
        var store = new FakeSaveFileStore();
        store.Seed(Path, WorkspaceFixtures.CreateMultiWorld());
        var localizer = new Localizer();
        var workspace = new SaveFileWorkspace(store, new FakeScreenReaderAnnouncer(), localizer, new FakeSaveBackupService());
        workspace.Load(Path);
        var itemCatalog = new ItemCatalog();
        var editor = new InventoryEditor(workspace, itemCatalog, new LogisticsGroupCatalog(itemCatalog), localizer, new PlanetIndex(workspace));

        var groups = editor.BuildInventoryGroups().ToDictionary(g => g.InventoryId, g => g.PlanetId);

        Assert.Equal("Prime", groups[10]);    // Alice's inventory
        Assert.Equal("Aqualis", groups[20]);  // Bob's inventory
        Assert.Equal("Aqualis", groups[30]);  // container placed on Aqualis
        Assert.Null(groups[99]);              // orphan inventory
    }

    [Fact]
    public void BuildInventoryGroups_ClassifiesKind()
    {
        var (editor, _) = CreateLoadedEditor();

        var groups = editor.BuildInventoryGroups().ToDictionary(g => g.InventoryId, g => g.Kind);

        Assert.Equal(InventoryKind.PlayerInventory, groups[10]);
        Assert.Equal(InventoryKind.Equipment, groups[11]);
        Assert.Equal(InventoryKind.Container, groups[30]);
        Assert.Equal(InventoryKind.Other, groups[99]);
    }

    [Fact]
    public void BuildInventoryGroups_LabelsPlayerEquipment()
    {
        var (editor, _) = CreateLoadedEditor();

        var groups = editor.BuildInventoryGroups();

        var aliceEquipment = groups.Single(g => g.InventoryId == 11);
        Assert.Equal("Alice's Equipment", aliceEquipment.Label);
    }

    [Fact]
    public void BuildInventoryGroups_LabelsContainerByLinkedWorldObject()
    {
        var (editor, _) = CreateLoadedEditor();

        var groups = editor.BuildInventoryGroups();

        var container = groups.Single(g => g.InventoryId == 30);
        Assert.Equal("StorageContainer (Object #100)", container.Label);
    }

    [Fact]
    public void BuildInventoryGroups_FallsBackToInventoryIdWhenUnowned()
    {
        var (editor, _) = CreateLoadedEditor();

        var groups = editor.BuildInventoryGroups();

        var orphan = groups.Single(g => g.InventoryId == 99);
        Assert.Equal("Inventory #99", orphan.Label);
    }

    [Fact]
    public void BuildInventoryGroups_LabelsAMachinesSecondInventoryByItsSiIdsOwner()
    {
        // A farm, ore breaker or algae generator keeps its output in a second inventory, linked
        // through "siIds" rather than "liId". Unread, those showed as "Inventory #N" (issue #64).
        var (editor, _) = CreateLoadedEditor(save => save.WorldObjects.Add(new PCEdit.SaveFileHandler.Models.WorldObject
        {
            Id = 101,
            GId = "MachineX",
            LinkedInventoryId = 11,
            SpawnedInstanceIds = "99",
            Planet = PCEdit.SaveFileHandler.PlanetHash.Of("Prime"),
        }));

        var output = editor.BuildInventoryGroups().Single(g => g.InventoryId == 99);

        Assert.Equal("MachineX (Object #101)", output.Label);
        Assert.Equal(InventoryKind.Container, output.Kind);
        Assert.Equal(101, output.ContainerWorldObjectId);
        Assert.Equal("Prime", output.PlanetId);
    }

    [Fact]
    public void BuildInventoryGroups_PrefersTheLiIdOwnerOverASiIdsReference()
    {
        var (editor, _) = CreateLoadedEditor(save => save.WorldObjects.Add(
            new PCEdit.SaveFileHandler.Models.WorldObject { Id = 101, GId = "MachineX", SpawnedInstanceIds = "30" }));

        var container = editor.BuildInventoryGroups().Single(g => g.InventoryId == 30);

        Assert.Equal("StorageContainer (Object #100)", container.Label);
    }

    [Fact]
    public void BuildInventoryGroups_SkipsAnSiIdsEntryItCannotRead()
    {
        var (editor, _) = CreateLoadedEditor(save => save.WorldObjects.Add(
            new PCEdit.SaveFileHandler.Models.WorldObject { Id = 101, GId = "MachineX", SpawnedInstanceIds = "junk,99" }));

        var output = editor.BuildInventoryGroups().Single(g => g.InventoryId == 99);

        Assert.Equal("MachineX (Object #101)", output.Label);
    }

    [Fact]
    public void BuildInventoryGroups_StacksItemsThatDifferOnlyByTheirId()
    {
        var (editor, _) = CreateLoadedEditor(save =>
        {
            save.WorldObjects.Add(new PCEdit.SaveFileHandler.Models.WorldObject { Id = 300, GId = "GeneticTrait", Color = "1-0-0-0" });
            save.WorldObjects.Add(new PCEdit.SaveFileHandler.Models.WorldObject { Id = 301, GId = "GeneticTrait", Color = "1-0-0-0" });
            save.WorldObjects.Add(new PCEdit.SaveFileHandler.Models.WorldObject { Id = 302, GId = "GeneticTrait", Color = "0-1-0-0" });
            SetIdList(save, 30, "300,301,302");
        });

        var container = editor.BuildInventoryGroups().Single(g => g.InventoryId == 30);

        Assert.Equal([[300, 301], [302]], container.Stacks.Select(s => s.WorldObjectIds.ToArray()).ToArray());
    }

    [Fact]
    public void BuildInventoryGroups_TagsWhereEachContainerCameFrom()
    {
        var (editor, _) = CreateLoadedEditor(save =>
        {
            void Place(int id, string gId, int inventoryId)
            {
                save.WorldObjects.Add(new PCEdit.SaveFileHandler.Models.WorldObject { Id = id, GId = gId, LinkedInventoryId = inventoryId });
                save.Inventories.Add(new PCEdit.SaveFileHandler.Models.Inventory { Id = inventoryId, WorldObjectIds = "", Size = 5 });
            }

            Place(205_000_000, "Container1", 40);                // runtime id, a type only players build
            Place(101_464_942, "Container1", 41);                // a developers' crate from a real save
            Place(204_000_000, "ProceduralWreckContainer1", 42); // a wreck crate
        });

        var origin = editor.BuildInventoryGroups().ToDictionary(g => g.InventoryId, g => g.Origin);

        Assert.Equal(ContainerOrigin.Built, origin[40]);
        Assert.Equal(ContainerOrigin.Map, origin[41]);
        Assert.Equal(ContainerOrigin.Wreck, origin[42]);
        Assert.Equal(ContainerOrigin.Unknown, origin[10]); // a player's backpack has no placed owner
    }

    [Fact]
    public void GetDestinationOptions_CarriesEachDestinationsWorld()
    {
        var (editor, _) = CreateLoadedEditor(WorkspaceFixtures.CreateMultiWorld());

        var world = editor.GetDestinationOptions(200).ToDictionary(o => o.InventoryId, o => o.PlanetId);

        Assert.Equal("Prime", world[11]);   // Alice's equipment
        Assert.Equal("Aqualis", world[20]); // Bob's inventory
        Assert.Equal("Aqualis", world[30]); // the container placed on Aqualis
        Assert.Null(world[99]);             // orphan
    }

    [Fact]
    public void GetDestinationOptions_TagsWhereEachContainerCameFrom()
    {
        var (editor, _) = CreateLoadedEditor(save =>
        {
            save.WorldObjects.Add(new PCEdit.SaveFileHandler.Models.WorldObject { Id = 205_000_000, GId = "Container1", LinkedInventoryId = 40 });
            save.Inventories.Add(new PCEdit.SaveFileHandler.Models.Inventory { Id = 40, WorldObjectIds = "", Size = 5 });
        });

        var origin = editor.GetDestinationOptions(200).ToDictionary(o => o.InventoryId, o => o.Origin);

        Assert.Equal(ContainerOrigin.Built, origin[40]);
        Assert.Equal(ContainerOrigin.Unknown, origin[11]);
    }

    [Fact]
    public void GetSourcePlanetId_IsTheWorldOfTheInventoryHoldingTheItem()
    {
        var (editor, _) = CreateLoadedEditor(WorkspaceFixtures.CreateMultiWorld());

        Assert.Equal("Prime", editor.GetSourcePlanetId(200));   // in Alice's inventory
        Assert.Equal("Aqualis", editor.GetSourcePlanetId(202)); // in the Aqualis container
    }

    [Fact]
    public void BuildInventoryGroups_ItemsContainCorrectWorldObjectIds()
    {
        var (editor, _) = CreateLoadedEditor();

        var groups = editor.BuildInventoryGroups();

        var aliceInventory = groups.Single(g => g.InventoryId == 10);
        Assert.Equal([200, 201], aliceInventory.Items.Select(i => i.WorldObjectId));
    }

    [Fact]
    public void GetDestinationOptions_ExcludesTheItemsOwnInventory()
    {
        var (editor, _) = CreateLoadedEditor();

        var options = editor.GetDestinationOptions(worldObjectId: 200); // lives in inventory 10

        Assert.DoesNotContain(options, o => o.InventoryId == 10);
        Assert.Contains(options, o => o.InventoryId == 30);
    }

    [Fact]
    public void GetDestinationOptions_CarryKindAndOwningContainer()
    {
        var (editor, _) = CreateLoadedEditor();

        var options = editor.GetDestinationOptions(worldObjectId: 200);

        var container = options.Single(o => o.InventoryId == 30);
        Assert.Equal(InventoryKind.Container, container.Kind);
        Assert.Equal(100, container.ContainerWorldObjectId);
        Assert.True(container.ShowInventoryIdCaption);

        var unowned = options.Single(o => o.InventoryId == 99);
        Assert.Equal(InventoryKind.Other, unowned.Kind);
        Assert.Null(unowned.ContainerWorldObjectId);
        Assert.False(unowned.ShowInventoryIdCaption); // its label already reads "Inventory #99"
    }

    [Fact]
    public void GetDestinationOptions_ReportsCountAndSize()
    {
        var (editor, _) = CreateLoadedEditor();

        var options = editor.GetDestinationOptions(worldObjectId: 200);

        var container = options.Single(o => o.InventoryId == 30);
        Assert.Equal(1, container.Count);
        Assert.Equal(3, container.Size);
        Assert.False(container.IsFull);
    }

    [Fact]
    public void TryMoveItem_Success_RemovesFromSourceAndAddsToDestination()
    {
        var (editor, workspace) = CreateLoadedEditor();

        var result = editor.TryMoveItem(worldObjectId: 200, destinationInventoryId: 30);

        Assert.True(result.Success);
        Assert.Null(result.ErrorMessage);
        var save = workspace.Current!;
        Assert.Equal([201], WorldObjectIdsCodec.Parse(save.Inventories.Single(i => i.Id == 10).WorldObjectIds));
        Assert.Equal([202, 200], WorldObjectIdsCodec.Parse(save.Inventories.Single(i => i.Id == 30).WorldObjectIds));
    }

    [Fact]
    public void TryMoveItem_PreservesLogisticsConfigAndUnknownKeysOnTheRebuiltInventory()
    {
        var store = new FakeSaveFileStore();
        var save = WorkspaceFixtures.Create();
        // Turn inventory 10 (Alice's, holds items 200/201) into a logistics container with
        // demand/supply groups plus a key this model doesn't name.
        var index = save.Inventories.FindIndex(i => i.Id == 10);
        save.Inventories[index] = save.Inventories[index] with
        {
            DemandGroups = "Iron,Cobalt",
            SupplyGroups = "Magnesium",
            Priority = 2,
            ExtensionData = new() { ["futureField"] = System.Text.Json.JsonDocument.Parse("\"keep-me\"").RootElement.Clone() }
        };
        store.Seed(Path, save);
        var localizer = new Localizer();
        var workspace = new SaveFileWorkspace(store, new FakeScreenReaderAnnouncer(), localizer, new FakeSaveBackupService());
        workspace.Load(Path);
        var itemCatalog = new ItemCatalog();
        var editor = new InventoryEditor(workspace, itemCatalog, new LogisticsGroupCatalog(itemCatalog), localizer, new PlanetIndex(workspace));

        var result = editor.TryMoveItem(worldObjectId: 200, destinationInventoryId: 30);

        Assert.True(result.Success);
        var moved = workspace.Current!.Inventories.Single(i => i.Id == 10);
        Assert.Equal([201], WorldObjectIdsCodec.Parse(moved.WorldObjectIds));
        Assert.Equal("Iron,Cobalt", moved.DemandGroups);
        Assert.Equal("Magnesium", moved.SupplyGroups);
        Assert.Equal(2, moved.Priority);
        Assert.Equal("keep-me", moved.ExtensionData!["futureField"].GetString());
    }

    [Fact]
    public void TryMoveItem_ItemNotInAnyInventory_Fails()
    {
        var (editor, _) = CreateLoadedEditor();

        var result = editor.TryMoveItem(worldObjectId: 999999, destinationInventoryId: 30);

        Assert.False(result.Success);
        Assert.NotNull(result.ErrorMessage);
    }

    [Fact]
    public void TryMoveItem_SourceEqualsDestination_Fails()
    {
        var (editor, _) = CreateLoadedEditor();

        var result = editor.TryMoveItem(worldObjectId: 200, destinationInventoryId: 10);

        Assert.False(result.Success);
    }

    [Fact]
    public void TryMoveItem_DestinationNotFound_Fails()
    {
        var (editor, _) = CreateLoadedEditor();

        var result = editor.TryMoveItem(worldObjectId: 200, destinationInventoryId: 12345);

        Assert.False(result.Success);
    }

    [Fact]
    public void TryMoveItem_DestinationFull_Fails_AndDoesNotMutateEitherInventory()
    {
        var (editor, workspace) = CreateLoadedEditor();
        // Inventory 20 (Bob's) has Size=1; fill it first so the next move is rejected as full.
        var fillResult = editor.TryMoveItem(worldObjectId: 202, destinationInventoryId: 20);
        Assert.True(fillResult.Success);

        var result = editor.TryMoveItem(worldObjectId: 200, destinationInventoryId: 20);

        Assert.False(result.Success);
        Assert.Contains("full", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
        var save = workspace.Current!;
        Assert.Equal([200, 201], WorldObjectIdsCodec.Parse(save.Inventories.Single(i => i.Id == 10).WorldObjectIds));
        Assert.Equal([202], WorldObjectIdsCodec.Parse(save.Inventories.Single(i => i.Id == 20).WorldObjectIds));
    }
}
