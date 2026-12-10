using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Markup.Xaml;
using Avalonia.VisualTree;
using PCEdit.App.Core.Models;

namespace PCEdit.Desktop.Views;

public partial class SelectInventoryView : UserControl
{
    public SelectInventoryView()
    {
        AvaloniaXamlLoader.Load(this);
        var destinations = this.FindControl<ItemsControl>("Destinations")!;
        destinations.AddHandler(KeyDownEvent, (_, e) => TabToNextDestination(destinations, e));
        // A row Tab lands on from outside the list may be cut off at its edge.
        destinations.AddHandler(GotFocusEvent, (_, e) => (e.Source as Control)?.BringIntoView());
    }

    /// <summary>
    /// Tab and Shift+Tab between destinations. The list is virtualized, so a row outside the
    /// viewport is not built and the default Tab would leave the list at the last row on screen;
    /// scrolling to the next selectable row by index builds it first. Past either end, the
    /// default Tab moves on to the controls around the list.
    /// </summary>
    private static void TabToNextDestination(ItemsControl list, KeyEventArgs e)
    {
        if (e.Key != Key.Tab || e.KeyModifiers is not (KeyModifiers.None or KeyModifiers.Shift)
            || e.Source is not Control { DataContext: InventoryOptionView current })
        {
            return;
        }

        var step = e.KeyModifiers == KeyModifiers.Shift ? -1 : 1;
        var items = list.ItemsView;
        for (var i = items.IndexOf(current) + step; i >= 0 && i < items.Count; i += step)
        {
            // A destination without room is a disabled button, which Tab skips.
            if (items[i] is not InventoryOptionView { HasRoom: true })
            {
                continue;
            }

            list.ScrollIntoView(i);
            var row = list.ContainerFromIndex(i)?.GetVisualDescendants().OfType<Button>().FirstOrDefault();
            e.Handled = row?.Focus(NavigationMethod.Tab) == true;
            return;
        }
    }
}
