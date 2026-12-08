using System.Runtime.CompilerServices;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using PCEdit.App.Core.ViewModels;
using PCEdit.Desktop.Views;

namespace PCEdit.Desktop;

/// <summary>
/// Maps a shared <c>PCEdit.App.Core.ViewModels.XxxViewModel</c> to
/// <c>PCEdit.Desktop.Views.XxxView</c> so a <c>ContentControl</c> can render page view models.
/// </summary>
/// <remarks>
/// Views are cached per view-model instance. The page view-models are DI singletons, so navigating
/// back to a page reuses its existing control instead of rebuilding the visual tree and re-running
/// the theme's style pass over it.
/// </remarks>
public sealed class ViewLocator : IDataTemplate
{
    private readonly ConditionalWeakTable<object, Control> _viewCache = new();

    public Control Build(object? data) =>
        data is null
            ? new TextBlock { Text = "null view model" }
            : _viewCache.GetValue(data, static key => CreateView(key));

    // An explicit map rather than a type looked up by name: Native AOT keeps no type it cannot see
    // used, so Type.GetType("...View") finds nothing there (issue #182). A page added without a
    // line here fails TheViewLocator_BuildsTheRealViewForEveryPage.
    private static Control CreateView(object data) => data switch
    {
        AboutViewModel => new AboutView(),
        InventoriesViewModel => new InventoriesView(),
        LogisticsEditorViewModel => new LogisticsEditorView(),
        OpenFileViewModel => new OpenFileView(),
        OverviewViewModel => new OverviewView(),
        RepairViewModel => new RepairView(),
        SelectInventoryViewModel => new SelectInventoryView(),
        TeleportViewModel => new TeleportView(),
        TerraTokensViewModel => new TerraTokensView(),
        _ => new TextBlock { Text = $"View not found for {data.GetType().Name}" }
    };

    public bool Match(object? data) =>
        data?.GetType().Namespace == "PCEdit.App.Core.ViewModels";
}
