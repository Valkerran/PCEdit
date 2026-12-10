using PCEdit.App.Core.Localization;
using PCEdit.App.Core.Models;
using PCEdit.App.Core.Services;
using PCEdit.App.Core.Tests.Fakes;
using PCEdit.App.Core.Tests.Fixtures;
using PCEdit.App.Core.ViewModels;

namespace PCEdit.App.Core.Tests.ViewModels;

public sealed class SelectInventoryViewModelTests
{
    private const string Path = @"C:\fake\save.txt";

    // Item 200 lives in inventory 10, so the destinations are 11, 20, 21, 30 (container,
    // world object 100) and 99 (unowned).
    private static SelectInventoryViewModel CreateForItem200() => CreateFor([200]).Vm;

    // Alice's inventory (10) holds 200 and 201: as a stack, both of them.
    private static (SelectInventoryViewModel Vm, SaveFileWorkspace Workspace, FakeScreenReaderAnnouncer Announcer) CreateFor(
        int[] stack,
        Action<PCEdit.SaveFileHandler.Models.PlanetCrafterSaveFile>? adjust = null,
        Func<PCEdit.SaveFileHandler.Models.PlanetCrafterSaveFile>? create = null)
    {
        var store = new FakeSaveFileStore();
        var save = (create ?? WorkspaceFixtures.Create)();
        adjust?.Invoke(save);
        store.Seed(Path, save);
        var localizer = new Localizer();
        var workspace = new SaveFileWorkspace(store, new FakeScreenReaderAnnouncer(), localizer, new FakeSaveBackupService());
        workspace.Load(Path);
        var itemCatalog = new ItemCatalog();
        var editor = new InventoryEditor(workspace, itemCatalog, new LogisticsGroupCatalog(itemCatalog), localizer, new PlanetIndex(workspace));
        var announcer = new FakeScreenReaderAnnouncer();
        var vm = new SelectInventoryViewModel(editor, announcer, new FakeNavigationService(), localizer);
        vm.Initialize(stack);
        return (vm, workspace, announcer);
    }

    private static int[] Shown(SelectInventoryViewModel vm) =>
        vm.FilteredOptions.Select(o => o.InventoryId).OrderBy(id => id).ToArray();

    private static SelectInventoryViewModel MultiWorldFor(int item) =>
        CreateFor([item], create: WorkspaceFixtures.CreateMultiWorld).Vm;

    private static void AddBuiltCrate(PCEdit.SaveFileHandler.Models.PlanetCrafterSaveFile save)
    {
        save.WorldObjects.Add(new PCEdit.SaveFileHandler.Models.WorldObject { Id = 205_000_000, GId = "Container1", LinkedInventoryId = 40 });
        save.Inventories.Add(new PCEdit.SaveFileHandler.Models.Inventory { Id = 40, WorldObjectIds = "", Size = 5 });
    }

    [Fact]
    public void ContainersChip_KeepsOnlyContainers()
    {
        var vm = CreateForItem200();
        vm.Filter = InventoryFilter.Containers;
        Assert.Equal([30], Shown(vm));
    }

    [Fact]
    public void PlayersAndEquipmentChips_KeepTheirKind()
    {
        var vm = CreateForItem200();
        vm.Filter = InventoryFilter.Players;
        Assert.Equal([20], Shown(vm));
        vm.Filter = InventoryFilter.Equipment;
        Assert.Equal([11, 21], Shown(vm));
    }

    [Fact]
    public void BuiltChip_KeepsOnlyWhatThePlayerBuilt()
    {
        var vm = CreateFor([200], AddBuiltCrate).Vm;
        vm.Filter = InventoryFilter.BuiltByYou;
        Assert.Equal([40], Shown(vm));
    }

    [Fact]
    public void MultiWorld_OpensOnTheSourcesWorld()
    {
        var vm = MultiWorldFor(200); // Alice's inventory, on Prime

        Assert.True(vm.ShowWorldFilter);
        Assert.Equal("Prime", vm.SelectedWorld!.PlanetId);
        Assert.Equal([11], Shown(vm));
        Assert.False(vm.ShowWorldCaption);
    }

    [Fact]
    public void AllWorlds_ShowsEveryDestination_WithItsPlanet()
    {
        var vm = MultiWorldFor(200);

        vm.SelectedWorld = vm.WorldOptions.Single(o => o.IsAll);

        Assert.Equal([11, 20, 21, 30, 99], Shown(vm));
        Assert.True(vm.ShowWorldCaption);
        Assert.All(vm.FilteredOptions, o => Assert.True(o.ShowPlanet));
    }

    [Fact]
    public void SourceWithNoWorld_OpensOnAllWorlds()
    {
        var vm = CreateFor([200], create: () =>
        {
            var save = WorkspaceFixtures.CreateMultiWorld();
            // Item 200 now sits in the orphan inventory 99, which has no world.
            var alice = save.Inventories.FindIndex(i => i.Id == 10);
            save.Inventories[alice] = save.Inventories[alice] with { WorldObjectIds = "201" };
            var orphan = save.Inventories.FindIndex(i => i.Id == 99);
            save.Inventories[orphan] = save.Inventories[orphan] with { WorldObjectIds = "200", Size = 3 };
            return save;
        }).Vm;

        Assert.True(vm.SelectedWorld!.IsAll);
    }

    [Fact]
    public void SingleWorldSave_HidesTheWorldFilter_AndShowsEverything()
    {
        var vm = CreateForItem200();

        Assert.False(vm.ShowWorldFilter);
        Assert.False(vm.ShowWorldCaption);
        Assert.Equal([11, 20, 21, 30, 99], Shown(vm));
    }

    [Fact]
    public void FiltersHidingEverything_SayNoMatch_NotNoDestinations()
    {
        var vm = CreateForItem200();

        vm.Filter = InventoryFilter.BuiltByYou; // the fixture has nothing built

        Assert.Empty(vm.FilteredOptions);
        Assert.True(vm.IsFilteredEmpty);
        Assert.False(vm.HasNoDestinations);
    }

    [Fact]
    public void FiltersCombineWithSearch()
    {
        var vm = CreateForItem200();
        vm.Filter = InventoryFilter.Equipment;
        vm.Query = "bob";
        Assert.Equal([21], Shown(vm));
    }

    [Fact]
    public void Quantity_StillDisablesRows_UnderAFilter()
    {
        var (vm, _, _) = CreateFor([200, 201]);
        vm.Filter = InventoryFilter.Equipment; // 11 and 21, two free slots each

        vm.Quantity = 2;
        Assert.All(vm.FilteredOptions, o => Assert.True(o.HasRoom));

        vm.Filter = InventoryFilter.All;
        Assert.False(vm.FilteredOptions.Single(o => o.InventoryId == 99).HasRoom); // one slot
    }

    [Fact]
    public void RowName_NamesThePlanet_WhenEveryWorldIsListed()
    {
        var vm = MultiWorldFor(200);
        vm.SelectedWorld = vm.WorldOptions.Single(o => o.IsAll);

        var bob = vm.FilteredOptions.Single(o => o.InventoryId == 20);

        Assert.Equal("Bob's Inventory, 0/1, Aqualis", bob.AccessibleName);
    }

    [Fact]
    public void RowName_NamesTheOrigin_AndTheRoomLeft_WhenTooSmall()
    {
        var (vm, _, _) = CreateFor([200, 201], save =>
        {
            AddBuiltCrate(save);
            var crate = save.Inventories.FindIndex(i => i.Id == 40);
            save.Inventories[crate] = save.Inventories[crate] with { Size = 1 };
        });
        vm.Quantity = 2;

        var crate = vm.FilteredOptions.Single(o => o.InventoryId == 40);

        Assert.EndsWith(", room for 1, 0/1, Built by you", crate.AccessibleName);
    }

    [Fact]
    public void EmptyQuery_ShowsEveryDestination()
    {
        Assert.Equal([11, 20, 21, 30, 99], Shown(CreateForItem200()));
    }

    [Fact]
    public void TextQuery_MatchesTheLabel()
    {
        var vm = CreateForItem200();

        vm.Query = "alice"; // Alice owns 10 (the source, excluded) and 11

        Assert.Equal([11], Shown(vm));
    }

    [Fact]
    public void IdQuery_MatchesInventoryIdsByPrefix()
    {
        var vm = CreateForItem200();

        vm.Query = "2";

        Assert.Equal([20, 21], Shown(vm));
    }

    [Fact]
    public void IdQuery_MatchesTheOwningContainersObjectId()
    {
        var vm = CreateForItem200();

        // 11 by its own id; 30 through its container, world object 100.
        vm.Query = "#1";

        Assert.Equal([11, 30], Shown(vm));
    }

    [Fact]
    public void IdQuery_DoesNotFallBackToTheLabelText()
    {
        var vm = CreateForItem200();

        // Container 30's label ends "(Object #100)", so "00" is in its label text - but it is not
        // the prefix of any id, and an id search does not fall back to the label.
        vm.Query = "00";

        Assert.Empty(vm.FilteredOptions);
    }

    [Fact]
    public void AStack_StartsAtOne_AndAllowsUpToTheWholeStack()
    {
        var (vm, _, _) = CreateFor([200, 201]);

        Assert.True(vm.IsStack);
        Assert.Equal(1, vm.Quantity);
        Assert.Equal(2, vm.MaxQuantity);
    }

    [Fact]
    public void ASingleItem_HasNoQuantityToChoose()
    {
        Assert.False(CreateForItem200().IsStack);
    }

    [Theory]
    [InlineData(5, 2)]
    [InlineData(0, 1)]
    [InlineData(-3, 1)]
    public void Quantity_StaysWithinTheStack(int typed, int kept)
    {
        var (vm, _, _) = CreateFor([200, 201]);

        vm.Quantity = typed;

        Assert.Equal(kept, vm.Quantity);
    }

    [Fact]
    public void AllCommand_TakesTheWholeStack()
    {
        var (vm, _, _) = CreateFor([200, 201]);

        vm.AllCommand.Execute(null);

        Assert.Equal(2, vm.Quantity);
    }

    [Fact]
    public void ADestinationWithoutRoomForTheQuantity_IsDisabled()
    {
        var (vm, _, _) = CreateFor([200, 201]);

        vm.Quantity = 2;

        var room = vm.FilteredOptions.ToDictionary(o => o.InventoryId, o => o.HasRoom);
        Assert.False(room[20]); // Bob's one-slot inventory
        Assert.True(room[30]);  // holds 1 of 3
        Assert.True(room[11]);  // 2 empty slots
    }

    [Fact]
    public async Task Select_MovesTheLastItemsOfTheStack()
    {
        var (vm, workspace, _) = CreateFor([200, 201]);

        await vm.SelectCommand.ExecuteAsync(vm.FilteredOptions.Single(o => o.InventoryId == 30));

        Assert.Equal("200", workspace.Current!.Inventories.Single(i => i.Id == 10).WorldObjectIds);
        Assert.Equal("202,201", workspace.Current!.Inventories.Single(i => i.Id == 30).WorldObjectIds);
    }

    [Fact]
    public async Task Select_OfSeveralItems_AnnouncesHowMany()
    {
        var (vm, _, announcer) = CreateFor([200, 201]);
        vm.Quantity = 2;

        await vm.SelectCommand.ExecuteAsync(vm.FilteredOptions.Single(o => o.InventoryId == 30));

        var said = Assert.Single(announcer.Announcements);
        Assert.Contains("2", said);
    }

    private static void SetIdList(PCEdit.SaveFileHandler.Models.PlanetCrafterSaveFile save, int inventoryId, string csv)
    {
        var index = save.Inventories.FindIndex(i => i.Id == inventoryId);
        save.Inventories[index] = save.Inventories[index] with { WorldObjectIds = csv };
    }

    [Fact]
    public void FullAndOverFullDestinations_AreNotOffered()
    {
        var (vm, _, _) = CreateFor([200], save =>
        {
            save.WorldObjects.Add(new PCEdit.SaveFileHandler.Models.WorldObject { Id = 300, GId = "Iron" });
            save.WorldObjects.Add(new PCEdit.SaveFileHandler.Models.WorldObject { Id = 301, GId = "Iron" });
            save.WorldObjects.Add(new PCEdit.SaveFileHandler.Models.WorldObject { Id = 302, GId = "Iron" });
            SetIdList(save, 99, "300");         // 1/1: at capacity
            SetIdList(save, 21, "301,302,202"); // 3/2: over capacity, as a stacking mod leaves it
            SetIdList(save, 30, "");
        });

        Assert.Equal([11, 20, 30], Shown(vm));
        Assert.False(vm.HasNoDestinations);
    }

    [Fact]
    public void WhenEveryOtherInventoryIsFull_SaysThereIsNowhereToMove()
    {
        var (vm, _, _) = CreateFor([200], save =>
        {
            foreach (var inventory in save.Inventories.Where(i => i.Id != 10).ToList())
            {
                var index = save.Inventories.IndexOf(inventory);
                save.Inventories[index] = inventory with { Size = 0 };
            }
        });

        Assert.Empty(vm.FilteredOptions);
        Assert.True(vm.HasNoDestinations);
    }

    [Fact]
    public async Task AFailedMove_IsReportedInTheDialogItself_NotInASecondOne()
    {
        // The player fixes it right there by picking another destination. A second dialog on
        // top of this one used to say the same sentence again; the view model no longer has a
        // dialog service to open one with.
        var store = new FakeSaveFileStore();
        store.Seed(Path, WorkspaceFixtures.Create());
        var localizer = new Localizer();
        var workspace = new SaveFileWorkspace(store, new FakeScreenReaderAnnouncer(), localizer, new FakeSaveBackupService());
        workspace.Load(Path);
        var itemCatalog = new ItemCatalog();
        var editor = new InventoryEditor(workspace, itemCatalog, new LogisticsGroupCatalog(itemCatalog), localizer, new PlanetIndex(workspace));
        var announcer = new FakeScreenReaderAnnouncer();
        var vm = new SelectInventoryViewModel(editor, announcer, new FakeNavigationService(), localizer);
        vm.Initialize([200, 201]);
        vm.Quantity = 2;
        var bobsOneSlot = vm.FilteredOptions.Single(option => option.InventoryId == 20);

        await vm.SelectCommand.ExecuteAsync(bobsOneSlot);

        Assert.Equal(StatusKind.Error, vm.StatusKind);
        Assert.StartsWith("Error: ", Assert.Single(announcer.Announcements));
        Assert.Equal("200,201", workspace.Current!.Inventories.Single(i => i.Id == 10).WorldObjectIds);
    }

    [Fact]
    public async Task TheSameFailedMoveTwice_IsReportedTwice()
    {
        // With one status line and no dialog, a second identical failure would otherwise change
        // nothing on screen and give assistive technology nothing new to read.
        var (vm, _, announcer) = CreateFor([200, 201]);
        vm.Quantity = 2;
        var bobsOneSlot = vm.FilteredOptions.Single(option => option.InventoryId == 20);
        var statusChanges = 0;
        vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(vm.StatusMessage) && vm.StatusMessage is not null)
            {
                statusChanges++;
            }
        };

        await vm.SelectCommand.ExecuteAsync(bobsOneSlot);
        await vm.SelectCommand.ExecuteAsync(bobsOneSlot);

        Assert.Equal(2, statusChanges);
        Assert.Equal(2, announcer.Announcements.Count);
    }
}
