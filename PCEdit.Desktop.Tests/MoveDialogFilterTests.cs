using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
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
}
