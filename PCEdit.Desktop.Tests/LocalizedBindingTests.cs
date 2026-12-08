using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using PCEdit.App.Core.Localization;
using PCEdit.App.Core.Models;
using PCEdit.Desktop.ViewModels;

namespace PCEdit.Desktop.Tests;

/// <summary>
/// The text the XAML markup extensions and the view locator produce. These bindings are built in
/// code, so the XAML compiler cannot check them; a mistake shows as empty text or a missing page,
/// and under Native AOT a reflection binding fails exactly that way (issue #182).
/// </summary>
public sealed class LocalizedBindingTests
{
    [AvaloniaFact]
    public void TheFileFooter_ShowsNoFileLoaded_ThenTheLoadedPath()
    {
        using var ui = new UiHarness();
        var footer = ui.Find<TextBlock>("FileFooter");

        Assert.Equal(Loc.Instance["Shell_NoFileLoaded"], footer.Text);

        var path = ui.LoadSave();

        Assert.Equal(Loc.Instance.Format("Shell_File", path), footer.Text);
    }

    [AvaloniaFact]
    public void LocText_FollowsALanguageChange()
    {
        using var ui = new UiHarness();
        var nav = ui.Find<ListBox>("NavList");
        var start = Loc.Instance.Current.Name;
        try
        {
            Loc.Instance.SetCulture("en-US");
            ui.Pump();
            Assert.Equal("Main navigation", AutomationProperties.GetName(nav));

            Loc.Instance.SetCulture("de");
            ui.Pump();
            Assert.Equal("Hauptnavigation", AutomationProperties.GetName(nav));
        }
        finally
        {
            Loc.Instance.SetCulture(start);
            ui.Pump();
        }
    }

    [AvaloniaFact]
    public void TheViewLocator_BuildsTheRealViewForEveryPage()
    {
        using var ui = new UiHarness();
        var locator = new ViewLocator();
        var views = typeof(ViewLocator).Assembly.GetTypes()
            .Where(t => t.Namespace == "PCEdit.Desktop.Views" && t.Name.EndsWith("View", StringComparison.Ordinal)
                && typeof(UserControl).IsAssignableFrom(t))
            .ToList();
        Assert.NotEmpty(views);

        foreach (var view in views)
        {
            var viewModelType = typeof(Loc).Assembly.GetType($"PCEdit.App.Core.ViewModels.{view.Name}Model");
            Assert.True(viewModelType is not null, $"No view model for {view.Name}.");

            // The locator only looks at the type, so an empty instance is enough.
            var viewModel = System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(viewModelType);

            Assert.True(locator.Match(viewModel), $"{viewModelType.Name} is not matched.");
            Assert.IsType(view, locator.Build(viewModel));
        }
    }

    [AvaloniaFact]
    public void TheMoveButtons_AreNamedForTheirItem()
    {
        using var ui = new UiHarness();
        ui.LoadSave();
        ui.Shell.NavigateTo(NavDestination.Inventories);
        ui.Pump();

        var moveButtons = ui.Window.GetVisualDescendants().OfType<Button>()
            .Where(b => b.IsVisible && b.DataContext is InventoryStackView)
            .ToList();
        Assert.NotEmpty(moveButtons);

        foreach (var button in moveButtons)
        {
            var stack = (InventoryStackView)button.DataContext!;
            var expected = stack.IsSingle
                ? Loc.Instance.Format("Inventories_MoveA11y", stack.DisplayName, stack.FirstWorldObjectId)
                : Loc.Instance.Format("Inventories_MoveStackA11y", stack.DisplayName, stack.Count);
            Assert.Equal(expected, AutomationProperties.GetName(button));
        }
    }
}
