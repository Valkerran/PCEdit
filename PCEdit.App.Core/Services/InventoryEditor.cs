using PCEdit.App.Core.Localization;
using PCEdit.App.Core.Models;
using PCEdit.SaveFileHandler.Models;

namespace PCEdit.App.Core.Services;

public sealed class InventoryEditor(
    ISaveFileWorkspace workspace,
    IItemCatalog itemCatalog,
    ILogisticsGroupCatalog logisticsGroupCatalog,
    ILocalizer localizer,
    IPlanetIndex planetIndex) : IInventoryEditor
{
    private readonly ISaveFileWorkspace _workspace = workspace ?? throw new ArgumentNullException(nameof(workspace));
    private readonly IItemCatalog _itemCatalog = itemCatalog ?? throw new ArgumentNullException(nameof(itemCatalog));
    private readonly ILogisticsGroupCatalog _logisticsGroupCatalog = logisticsGroupCatalog ?? throw new ArgumentNullException(nameof(logisticsGroupCatalog));
    private readonly ILocalizer _localizer = localizer ?? throw new ArgumentNullException(nameof(localizer));
    private readonly IPlanetIndex _planetIndex = planetIndex ?? throw new ArgumentNullException(nameof(planetIndex));

    public List<InventoryGroup> BuildInventoryGroups()
    {
        var save = RequireCurrent();
        var worldObjectsById = IndexWorldObjects(save);
        var containersByInventoryId = BuildContainerLookup(save);
        var wreckIds = ContainerOrigins.WreckIds(save);

        return save.Inventories
            .Select(inventory =>
            {
                var (label, kind, planetId) = DescribeInventory(save, inventory.Id, containersByInventoryId);
                var logistics = ReadLogistics(inventory);
                return new InventoryGroup
                {
                    InventoryId = inventory.Id,
                    Label = label,
                    Kind = kind,
                    PlanetId = planetId,
                    ContainerWorldObjectId = containersByInventoryId.TryGetValue(inventory.Id, out var container)
                        ? container.Id
                        : null,
                    Origin = container is null ? ContainerOrigin.Unknown : ContainerOrigins.Of(container, wreckIds),
                    Size = inventory.Size,
                    Logistics = logistics,
                    LogisticsSummary = logistics is null ? null : FormatLogisticsSummary(logistics),
                    Items = InventoryContents.HeldIds(inventory, worldObjectsById)
                        .Select(id => ToItemView(worldObjectsById[id], inventory.Id))
                        .ToList()
                };
            })
            .ToList();
    }

    /// <summary>
    /// World objects by id, first occurrence winning. ToDictionary threw on a save carrying the
    /// same id twice, which took the Inventories page - and with it the app - down on a file that
    /// had already opened (issue #37). A duplicate id is corrupt data either way; refusing to draw
    /// the page is strictly worse than drawing it from the first of the two.
    /// </summary>
    private static Dictionary<int, WorldObject> IndexWorldObjects(PlanetCrafterSaveFile save)
    {
        var lookup = new Dictionary<int, WorldObject>();
        foreach (var worldObject in save.WorldObjects)
        {
            lookup.TryAdd(worldObject.Id, worldObject);
        }

        return lookup;
    }

    /// <summary>
    /// Index of the storage object that owns each linked inventory. Built once per call so
    /// <see cref="DescribeInventory"/> is O(1) per inventory rather than scanning every world object
    /// (a real save has thousands of world objects and hundreds of inventories).
    /// A machine's second inventory (a farm's or ore breaker's output) is linked through
    /// <c>siIds</c> instead of <c>liId</c>; it is indexed in a second pass so an <c>liId</c> owner
    /// always wins. In every sample save each <c>siIds</c> value is an inventory id (issue #64).
    /// </summary>
    private static Dictionary<int, WorldObject> BuildContainerLookup(PlanetCrafterSaveFile save)
    {
        var lookup = new Dictionary<int, WorldObject>();
        foreach (var worldObject in save.WorldObjects)
        {
            if (worldObject.LinkedInventoryId is { } inventoryId)
            {
                lookup.TryAdd(inventoryId, worldObject);
            }
        }

        foreach (var worldObject in save.WorldObjects)
        {
            foreach (var inventoryId in WorldObjectIdsCodec.Parse(worldObject.SpawnedInstanceIds))
            {
                lookup.TryAdd(inventoryId, worldObject);
            }
        }

        return lookup;
    }

    private InventoryItemView ToItemView(WorldObject worldObject, int inventoryId)
    {
        var info = _itemCatalog.Resolve(worldObject.GId);
        return new InventoryItemView(worldObject.Id, worldObject.GId, inventoryId, info.DisplayName, info.IconFile)
        {
            StackKey = ItemStackKey.Of(worldObject),
        };
    }

    public List<InventoryOptionView> GetDestinationOptions(int worldObjectId)
    {
        var save = RequireCurrent();
        var sourceInventoryId = FindOwningInventory(save, worldObjectId)?.Id;
        var containersByInventoryId = BuildContainerLookup(save);
        var worldObjectsById = IndexWorldObjects(save);
        var wreckIds = ContainerOrigins.WreckIds(save);

        return save.Inventories
            .Where(inventory => inventory.Id != sourceInventoryId)
            .Select(inventory =>
            {
                var (label, kind, planetId) = DescribeInventory(save, inventory.Id, containersByInventoryId);
                var container = containersByInventoryId.GetValueOrDefault(inventory.Id);
                return new InventoryOptionView(
                    inventory.Id,
                    label,
                    InventoryContents.HeldIds(inventory, worldObjectsById).Count,
                    inventory.Size,
                    kind,
                    container?.Id,
                    planetId,
                    container is null ? ContainerOrigin.Unknown : ContainerOrigins.Of(container, wreckIds));
            })
            .ToList();
    }

    public string? GetSourcePlanetId(int worldObjectId)
    {
        var save = RequireCurrent();
        var source = FindOwningInventory(save, worldObjectId);
        return source is null ? null : DescribeInventory(save, source.Id, BuildContainerLookup(save)).PlanetId;
    }

    public MoveItemResult TryMoveItem(int worldObjectId, int destinationInventoryId) =>
        TryMoveItems([worldObjectId], destinationInventoryId);

    public MoveItemResult TryMoveItems(IReadOnlyList<int> worldObjectIds, int destinationInventoryId)
    {
        RequireDistinctIds(worldObjectIds);
        var save = RequireCurrent();
        var source = FindOwningInventory(save, worldObjectIds[0], preferOtherThan: destinationInventoryId);
        if (source is null || !HoldsAll(source, worldObjectIds))
        {
            return MoveItemResult.Fail(_localizer[LocKeys.Inv_NotInInventory]);
        }

        if (source.Id == destinationInventoryId)
        {
            return MoveItemResult.Fail(_localizer[LocKeys.Inv_AlreadyThere]);
        }

        var destination = save.Inventories.FirstOrDefault(i => i.Id == destinationInventoryId);
        if (destination is null)
        {
            return MoveItemResult.Fail(_localizer[LocKeys.Inv_DestNotFound]);
        }

        var arriving = NotListedIn(destination, worldObjectIds).Count;
        if (DescribeLackOfRoom(destination, IndexWorldObjects(save), arriving) is { } noRoom)
        {
            return MoveItemResult.Fail(noRoom);
        }

        MoveAll(source.Id, destination.Id, worldObjectIds);
        return MoveItemResult.Ok();
    }

    private static void RequireDistinctIds(IReadOnlyList<int> worldObjectIds)
    {
        if (worldObjectIds.Count == 0 || worldObjectIds.Distinct().Count() != worldObjectIds.Count)
        {
            throw new ArgumentException("Expected one or more distinct world object ids.", nameof(worldObjectIds));
        }
    }

    private static bool HoldsAll(Inventory inventory, IReadOnlyList<int> worldObjectIds)
    {
        var held = WorldObjectIdsCodec.Parse(inventory.WorldObjectIds).ToHashSet();
        return worldObjectIds.All(held.Contains);
    }

    /// <summary>
    /// Why the destination cannot take <paramref name="count"/> more items, or null when it can.
    /// Its stored size is the limit - the game builds a fresh inventory with one item per slot,
    /// and PCEdit must never be the thing that makes one over-full (issue #64). Items are counted
    /// as the card counts them (<see cref="InventoryContents.HeldIds"/>, issue #90).
    /// </summary>
    private string? DescribeLackOfRoom(
        Inventory destination, IReadOnlyDictionary<int, WorldObject> worldObjectsById, int count)
    {
        if (count == 0)
        {
            return null;
        }

        var held = InventoryContents.HeldIds(destination, worldObjectsById).Count;
        var free = destination.Size - held;
        if (free <= 0)
        {
            return _localizer.Format(LocKeys.Inv_DestFull, held, destination.Size);
        }

        return free < count ? _localizer.Format(LocKeys.Inv_DestNoRoom, free, count) : null;
    }

    /// <summary>Removes the items from the source and appends them, in order, to the destination -
    /// except any it already lists, which would otherwise end up there twice (issue #91).</summary>
    private void MoveAll(int sourceInventoryId, int destinationInventoryId, IReadOnlyList<int> worldObjectIds)
    {
        var moving = worldObjectIds.ToHashSet();
        _workspace.ReplaceInventory(sourceInventoryId, inventory => WithWorldObjectIds(
            inventory,
            WorldObjectIdsCodec.Parse(inventory.WorldObjectIds).Where(id => !moving.Contains(id))));

        _workspace.ReplaceInventory(destinationInventoryId, inventory => WithWorldObjectIds(
            inventory,
            WorldObjectIdsCodec.Parse(inventory.WorldObjectIds).Concat(NotListedIn(inventory, worldObjectIds))));
    }

    /// <summary>The given ids the inventory does not list yet, in their given order.</summary>
    private static List<int> NotListedIn(Inventory inventory, IReadOnlyList<int> worldObjectIds)
    {
        var listed = WorldObjectIdsCodec.Parse(inventory.WorldObjectIds).ToHashSet();
        return worldObjectIds.Where(id => !listed.Contains(id)).ToList();
    }

    public LogisticsContainerView? GetLogisticsContainer(int inventoryId)
    {
        var save = RequireCurrent();
        var inventory = save.Inventories.FirstOrDefault(i => i.Id == inventoryId);
        if (inventory?.Priority is not { } priority)
        {
            return null;
        }

        var containersByInventoryId = BuildContainerLookup(save);
        var (label, _, _) = DescribeInventory(save, inventoryId, containersByInventoryId);
        return new LogisticsContainerView(
            inventoryId,
            label,
            GroupListCodec.Parse(inventory.DemandGroups),
            GroupListCodec.Parse(inventory.SupplyGroups),
            priority);
    }

    public void UpdateLogistics(int inventoryId, IReadOnlyList<string> demandGroupIds, IReadOnlyList<string> supplyGroupIds, int priority)
    {
        ArgumentNullException.ThrowIfNull(demandGroupIds);
        ArgumentNullException.ThrowIfNull(supplyGroupIds);

        var current = RequireCurrent().Inventories.FirstOrDefault(i => i.Id == inventoryId);
        if (current is not null && HasLogistics(current, demandGroupIds, supplyGroupIds, priority))
        {
            return;
        }

        _workspace.ReplaceInventory(inventoryId, inventory =>
        {
            if (inventory.Priority is null)
            {
                throw new InvalidOperationException($"Inventory {inventoryId} is not a logistics container.");
            }

            return inventory with
            {
                DemandGroups = GroupListCodec.Join(demandGroupIds),
                SupplyGroups = GroupListCodec.Join(supplyGroupIds),
                Priority = priority
            };
        });
    }

    /// <summary>Whether the inventory already holds exactly this config, as the editor reads it.
    /// Writing it back anyway would mark the save edited and tidy text nobody changed (issue #96).
    /// A plain inventory has no priority, so it never matches.</summary>
    private static bool HasLogistics(Inventory inventory, IReadOnlyList<string> demandGroupIds,
        IReadOnlyList<string> supplyGroupIds, int priority)
    {
        return inventory.Priority == priority
            && SameGroups(inventory.DemandGroups, demandGroupIds)
            && SameGroups(inventory.SupplyGroups, supplyGroupIds);
    }

    private static bool SameGroups(string? stored, IReadOnlyList<string> groupIds) =>
        GroupListCodec.Join(GroupListCodec.Parse(stored)) == GroupListCodec.Join(groupIds);

    private LogisticsConfig? ReadLogistics(Inventory inventory)
    {
        return inventory.Priority is { } priority
            ? new LogisticsConfig(
                GroupListCodec.Parse(inventory.DemandGroups),
                GroupListCodec.Parse(inventory.SupplyGroups),
                priority)
            : null;
    }

    private string FormatLogisticsSummary(LogisticsConfig logistics)
    {
        return _localizer.Format(
            LocKeys.Inventories_LogisticsSummary,
            DescribeGroupCount(logistics.DemandGroupIds, _logisticsGroupCatalog.DemandGroups),
            DescribeGroupCount(logistics.SupplyGroupIds, _logisticsGroupCatalog.SupplyGroups),
            DescribePriority(logistics.Priority));
    }

    /// <summary>A named level's friendly name, or "Unknown (N)" for a raw value outside -3..3.</summary>
    private string DescribePriority(int raw)
    {
        return LogisticsPriorityLevels.Known(raw) is { } level
            ? _localizer[level.ResourceKey()]
            : _localizer.Format(LocKeys.Logistics_PriorityUnknown, raw);
    }

    /// <summary>A count, or "Everything" when the list holds every known group.</summary>
    private string DescribeGroupCount(
        IReadOnlyCollection<string> groupIds,
        IReadOnlyList<LogisticsGroupInfo> known)
    {
        if (known.Count > 0 && known.All(g => groupIds.Contains(g.Id)))
        {
            return _localizer[LocKeys.Logistics_Everything];
        }

        return groupIds.Count.ToString(System.Globalization.CultureInfo.CurrentCulture);
    }

    /// <summary>Rewrites an inventory's id list, keeping what PCEdit could not read (see
    /// <see cref="WorldObjectIdsCodec.Rewrite"/>).</summary>
    private static Inventory WithWorldObjectIds(Inventory inventory, IEnumerable<int> ids)
    {
        return inventory with { WorldObjectIds = WorldObjectIdsCodec.Rewrite(inventory.WorldObjectIds, ids) };
    }

    /// <summary>The inventory listing the item. A corrupt save can list it in two; a move then
    /// passes its destination as <paramref name="preferOtherThan"/>, so the source found is the
    /// other one rather than wherever the save happens to list first (issue #91).</summary>
    private static Inventory? FindOwningInventory(
        PlanetCrafterSaveFile save, int worldObjectId, int? preferOtherThan = null)
    {
        return save.Inventories
            .Where(i => WorldObjectIdsCodec.Parse(i.WorldObjectIds).Contains(worldObjectId))
            .OrderBy(i => i.Id == preferOtherThan) // stable: otherwise keeps the save's order
            .FirstOrDefault();
    }

    private (string Label, InventoryKind Kind, string? PlanetId) DescribeInventory(
        PlanetCrafterSaveFile save,
        int inventoryId,
        IReadOnlyDictionary<int, WorldObject> containersByInventoryId)
    {
        var owningPlayer = save.Players.FirstOrDefault(p => p.InventoryId == inventoryId);
        if (owningPlayer is not null)
        {
            return (_localizer.Format(LocKeys.Inv_PlayerInventory, owningPlayer.Name), InventoryKind.PlayerInventory, NullIfBlank(owningPlayer.PlanetId));
        }

        var equippingPlayer = save.Players.FirstOrDefault(p => p.EquipmentId == inventoryId);
        if (equippingPlayer is not null)
        {
            return (_localizer.Format(LocKeys.Inv_PlayerEquipment, equippingPlayer.Name), InventoryKind.Equipment, NullIfBlank(equippingPlayer.PlanetId));
        }

        if (containersByInventoryId.TryGetValue(inventoryId, out var container))
        {
            return (
                _localizer.Format(LocKeys.Inv_Container, _itemCatalog.Resolve(container.GId).DisplayName, container.Id),
                InventoryKind.Container,
                _planetIndex.ResolvePlanetId(container.Planet));
        }

        return (_localizer.Format(LocKeys.Inv_Fallback, inventoryId), InventoryKind.Other, null);
    }

    private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

    private PlanetCrafterSaveFile RequireCurrent()
    {
        return _workspace.Current ?? throw new InvalidOperationException("No save file is loaded.");
    }
}
