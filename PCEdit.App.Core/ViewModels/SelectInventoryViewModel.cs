using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PCEdit.App.Core.Localization;
using PCEdit.App.Core.Models;
using PCEdit.App.Core.Services;

namespace PCEdit.App.Core.ViewModels;

public sealed partial class SelectInventoryViewModel(
    IInventoryEditor inventoryEditor,
    IScreenReaderAnnouncer announcer,
    INavigationService navigation,
    ILocalizer localizer) : ObservableObject
{
    private readonly IInventoryEditor _inventoryEditor = inventoryEditor;
    private readonly IScreenReaderAnnouncer _announcer = announcer;
    private readonly INavigationService _navigation = navigation;
    private readonly ILocalizer _localizer = localizer;

    // The stack to move from, in the save's order; a single item is a stack of one.
    private IReadOnlyList<int> _stack = [];

    [ObservableProperty]
    private string? _statusMessage;

    [ObservableProperty]
    private StatusKind _statusKind;

    [ObservableProperty]
    private string _query = string.Empty;

    public ObservableCollection<InventoryOptionView> Options { get; } = [];

    /// <summary>The type chip (as on the Inventories page). <see cref="InventoryFilter.NeedsAttention"/>
    /// is never offered here - full destinations are not listed - and would act as All.</summary>
    [ObservableProperty]
    private InventoryFilter _filter = InventoryFilter.All;

    public ObservableCollection<WorldFilterOption> WorldOptions { get; } = [];

    [ObservableProperty]
    private WorldFilterOption? _selectedWorld;

    /// <summary>Only on a save with more than one world, as on the Inventories page.</summary>
    public bool ShowWorldFilter => WorldOptions.Count(o => o.PlanetId is not null) > 1;

    /// <summary>Rows name their planet while every world is listed.</summary>
    public bool ShowWorldCaption => ShowWorldFilter && SelectedWorld is { IsAll: true };

    /// <summary>Some destination has room, but the search and filters hide them all.</summary>
    public bool IsFilteredEmpty => Offered.Any() && FilteredOptions.Count == 0;

    /// <summary>Options narrowed by <see cref="Query"/> (a real save has hundreds of destinations):
    /// by name, or by id with the same rule as the Inventories page, then by type and world. Each
    /// carries the room the chosen <see cref="Quantity"/> needs, which decides whether it can be picked.</summary>
    public IReadOnlyList<InventoryOptionView> FilteredOptions => Offered
        .Where(o => o.Matches(Query) && PassesType(o) && (SelectedWorld?.Accepts(o.PlanetId) ?? true))
        .Select(o => o with { RequiredRoom = Quantity, ShowPlanet = ShowWorldCaption })
        .Select(o => o with { AccessibleName = NameOf(o) })
        .ToList();

    /// <summary>True when no other inventory has a free slot - not merely when a search hides them.</summary>
    public bool HasNoDestinations => !Offered.Any();

    // Inventories at or over capacity are never offered: they can take nothing, and a stacking-mod
    // save is full of them (issue #64). One with some room, but less than the quantity, stays -
    // lowering the quantity makes it usable.
    private IEnumerable<InventoryOptionView> Offered => Options.Where(o => !o.IsFull);

    private bool PassesType(InventoryOptionView option) => Filter switch
    {
        InventoryFilter.Players => option.Kind == InventoryKind.PlayerInventory,
        InventoryFilter.Equipment => option.Kind == InventoryKind.Equipment,
        InventoryFilter.Containers => option.Kind == InventoryKind.Container,
        InventoryFilter.BuiltByYou => option.IsBuilt,
        _ => true,
    };

    /// <summary>The destination button's accessible name: label and capacity (with the room left
    /// when too small), then its origin and its planet when the row shows them.</summary>
    private string NameOf(InventoryOptionView option)
    {
        var name = option.HasRoom
            ? _localizer.Format(LocKeys.SelectInv_OptionA11y, option.Label, option.CapacityLabel)
            : _localizer.Format(LocKeys.SelectInv_OptionNoRoomA11y, option.Label, option.Free, option.CapacityLabel);
        if (OriginWord(option.Origin) is { } origin)
        {
            name = _localizer.Format(LocKeys.SelectInv_OptionTagA11y, name, origin);
        }

        if (option.ShowPlanet && option.PlanetId is not null)
        {
            name = _localizer.Format(LocKeys.SelectInv_OptionTagA11y, name, option.PlanetId);
        }

        return name;
    }

    private string? OriginWord(ContainerOrigin origin) => origin switch
    {
        ContainerOrigin.Built => _localizer[LocKeys.Inventories_OriginBuilt],
        ContainerOrigin.Map => _localizer[LocKeys.Inventories_OriginMap],
        ContainerOrigin.Wreck => _localizer[LocKeys.Inventories_OriginWreck],
        _ => null,
    };

    private void RefreshList()
    {
        OnPropertyChanged(nameof(FilteredOptions));
        OnPropertyChanged(nameof(IsFilteredEmpty));
        OnPropertyChanged(nameof(ShowWorldCaption));
    }

    partial void OnQueryChanged(string value) => RefreshList();

    partial void OnFilterChanged(InventoryFilter value) => RefreshList();

    partial void OnSelectedWorldChanged(WorldFilterOption? value) => RefreshList();

    /// <summary>Whether there is a quantity to choose: a lone item just moves.</summary>
    public bool IsStack => MaxQuantity > 1;

    public int MaxQuantity => _stack.Count;

    /// <summary>How many of the stack to move: kept between 1 and the whole stack.</summary>
    [ObservableProperty]
    private int _quantity = 1;

    partial void OnQuantityChanged(int value)
    {
        var kept = Math.Clamp(value, 1, Math.Max(1, MaxQuantity));
        if (kept != value)
        {
            Quantity = kept;
            return;
        }

        RefreshList();
    }

    [RelayCommand]
    private void All() => Quantity = MaxQuantity;

    /// <summary>Supplied by the navigation layer with the stack to move from.</summary>
    public void Initialize(IReadOnlyList<int> worldObjectIds)
    {
        _stack = worldObjectIds.ToList();
        OnPropertyChanged(nameof(IsStack));
        OnPropertyChanged(nameof(MaxQuantity));
        Quantity = 1;
        Load();
    }

    private void Load()
    {
        Options.Clear();
        foreach (var option in _inventoryEditor.GetDestinationOptions(_stack[0]))
        {
            Options.Add(option);
        }

        LoadWorlds();
        OnPropertyChanged(nameof(HasNoDestinations));
        RefreshList();
    }

    /// <summary>The worlds of the offered destinations, opening on the source's own world - most
    /// moves stay on one planet - or on all of them when it has none or the save has one world.</summary>
    private void LoadWorlds()
    {
        WorldOptions.Clear();
        foreach (var option in WorldFilterOption.ListFor(
                     Offered.Select(o => o.PlanetId),
                     _localizer[LocKeys.Inventories_WorldAll],
                     _localizer[LocKeys.Inventories_WorldUnknown]))
        {
            WorldOptions.Add(option);
        }

        var source = _inventoryEditor.GetSourcePlanetId(_stack[0]);
        SelectedWorld = (ShowWorldFilter && source is not null
            ? WorldOptions.FirstOrDefault(o => o.PlanetId is not null && o.Accepts(source))
            : null) ?? WorldOptions[0];
        OnPropertyChanged(nameof(ShowWorldFilter));
    }

    [RelayCommand]
    private async Task SelectAsync(InventoryOptionView destination)
    {
        // Cleared first, so a second failure with the same reason is still a change: on screen,
        // and for the live region that reads this line out.
        StatusMessage = null;

        // The last of the stack, as the game takes overflow from the end.
        var result = _inventoryEditor.TryMoveItems(_stack.TakeLast(Quantity).ToList(), destination.InventoryId);
        if (!result.Success)
        {
            var message = result.ErrorMessage ?? _localizer[LocKeys.SelectInv_MoveIncomplete];
            StatusKind = StatusKind.Error;
            StatusMessage = message;
            _announcer.Announce(_localizer, StatusKind.Error, message);
            return;
        }

        _announcer.Announce(Quantity == 1
            ? _localizer.Format(LocKeys.SelectInv_Moved, destination.Label)
            : _localizer.Format(LocKeys.SelectInv_MovedMany, Quantity, destination.Label));
        await _navigation.CloseModalAsync();
    }

    [RelayCommand]
    private async Task CancelAsync()
    {
        await _navigation.CloseModalAsync();
    }
}
