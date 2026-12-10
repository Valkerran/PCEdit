using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;
using PCEdit.App.Core.Models;
using PCEdit.App.Core.Services;
using PCEdit.App.Core.ViewModels;

namespace PCEdit.Desktop.Tests;

/// <summary>The Move dialog's type chips and World filter (#208).</summary>
public sealed class MoveDialogFilterTests
{
    private static async Task WithMoveDialog(string fixture, Action<Window, SelectInventoryViewModel, UiHarness> act)
    {
        using var ui = new UiHarness();
        ui.LoadSave(fixture);
        var save = ui.Workspace.Current!;
        var item = save.Inventories.SelectMany(i => WorldObjectIdsCodec.Parse(i.WorldObjectIds))
            .First(id => save.WorldObjects.Any(w => w.Id == id));
        var closed = ui.Services.GetRequiredService<INavigationService>().OpenSelectInventoryAsync([item]);
        ui.Pump();
        var window = Assert.Single(ui.Window.OwnedWindows);

        act(window, (SelectInventoryViewModel)window.DataContext!, ui);

        window.Close();
        await closed;
    }

    private static ComboBox WorldFilter(Window window) =>
        window.GetVisualDescendants().OfType<ComboBox>().Single(c => c.Name == "WorldFilter");

    [AvaloniaFact]
    public Task TheChips_AreANamedGroup_AndNarrowTheList() =>
        WithMoveDialog("mini-save.json", (window, vm, ui) =>
        {
            var chips = window.GetVisualDescendants().OfType<RadioButton>().ToList();
            Assert.Equal(5, chips.Count);
            var group = (Control)chips[0].GetVisualParent()!;
            Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(group)));

            chips[3].IsChecked = true; // Containers
            ui.Pump();

            Assert.Equal(InventoryFilter.Containers, vm.Filter);
            Assert.All(vm.FilteredOptions, o => Assert.Equal(InventoryKind.Container, o.Kind));
        });

    [AvaloniaFact]
    public Task TheWorldFilter_IsHidden_OnASingleWorldSave() =>
        WithMoveDialog("mini-save.json", (window, _, _) => Assert.False(WorldFilter(window).IsVisible));

    [AvaloniaFact]
    public Task TheWorldFilter_IsShownAndNamed_OnAMultiWorldSave() =>
        WithMoveDialog("Interplanetary-2.102.json", (window, _, _) =>
        {
            var world = WorldFilter(window);
            Assert.True(world.IsVisible);
            Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(world)));
        });

    private static List<Button> DestinationButtons(Window window) =>
        window.GetVisualDescendants().OfType<Button>().Where(b => b.Classes.Contains("link")).ToList();

    [AvaloniaFact]
    public Task AllWorlds_BuildsOnlyTheVisibleRows() =>
        WithMoveDialog("Interplanetary-2.102.json", (window, vm, ui) =>
        {
            vm.SelectedWorld = vm.WorldOptions[0]; // All worlds: 800+ destinations on this save
            ui.Pump();
            window.UpdateLayout();

            Assert.True(vm.FilteredOptions.Count > 500);
            // Building a button per destination froze the dialog for seconds.
            Assert.InRange(DestinationButtons(window).Count, 1, 100);
        });

    [AvaloniaFact]
    public Task TabAndShiftTab_WalkPastTheRowsOnScreen() =>
        WithMoveDialog("Interplanetary-2.102.json", (window, vm, ui) =>
        {
            vm.SelectedWorld = vm.WorldOptions[0];
            ui.Pump();
            window.UpdateLayout();
            var built = DestinationButtons(window);
            var order = vm.FilteredOptions.Select(o => o.InventoryId).ToList();
            var lastBuilt = order.IndexOf(((InventoryOptionView)built[^1].DataContext!).InventoryId);
            built.First(b => b.IsEnabled).Focus();

            int FocusedRow() => window.FocusManager?.GetFocusedElement() is Button { DataContext: InventoryOptionView o }
                ? order.IndexOf(o.InventoryId)
                : -1;
            void Press(RawInputModifiers modifiers)
            {
                window.KeyPress(Key.Tab, modifiers, PhysicalKey.Tab, null);
                ui.Pump();
                window.UpdateLayout();
            }

            for (var i = 0; i < 150; i++)
            {
                Press(RawInputModifiers.None);
            }

            var down = FocusedRow();
            // The default Tab left the list at the last row built, back to the search box.
            Assert.True(down > lastBuilt + 100, $"Tab reached row {down}; row {lastBuilt} was the last built at first.");

            Press(RawInputModifiers.Shift);
            var up = FocusedRow();
            Assert.InRange(up, 0, down - 1);
        });
}
