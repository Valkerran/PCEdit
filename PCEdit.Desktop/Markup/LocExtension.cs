using System.Globalization;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Markup.Xaml;
using PCEdit.App.Core.Localization;

namespace PCEdit.Desktop.Markup;

/// <summary>
/// <c>{m:Loc Some_Key}</c> — binds to the active <see cref="ILocalizer"/> so text re-reads when
/// the language changes.
/// </summary>
public sealed class LocExtension : MarkupExtension
{
    public LocExtension()
    {
    }

    public LocExtension(string key) => Key = key;

    public string Key { get; set; } = string.Empty;

    // Bind to Current (a plain property that changes on SetCulture) rather than the string indexer:
    // a binding does not re-read an indexer path on an "Item[]" notification, so a direct [Key]
    // binding would never refresh when the language changes. A compiled binding, not a reflection
    // one, so the text still appears under Native AOT (issue #182).
    public override object ProvideValue(IServiceProvider serviceProvider) =>
        CompiledBinding.Create<ILocalizer, CultureInfo>(
            localizer => localizer.Current,
            source: Loc.Instance,
            converter: new LocConverter(Key),
            mode: BindingMode.OneWay);
}

internal sealed class LocConverter(string key) : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Loc.Instance[key];

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>
/// <c>{m:LocFormat Key=Some_Key, Arg={Binding SomeProperty}}</c> — formats the translated string
/// for <c>Key</c> with one bound argument, plus an optional second from <c>Arg2</c> (<c>{1}</c>).
/// <c>FallbackKey</c> supplies the text when the first argument is null/empty. The arguments are
/// ordinary <c>{Binding}</c>s, so the XAML compiler checks them against the page's x:DataType.
/// </summary>
public sealed class LocFormatExtension : MarkupExtension
{
    public string Key { get; set; } = string.Empty;

    public BindingBase? Arg { get; set; }

    public BindingBase? Arg2 { get; set; }

    public string? FallbackKey { get; set; }

    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        var multi = new MultiBinding
        {
            Mode = BindingMode.OneWay,
            Converter = new LocFormatConverter(Key, FallbackKey),
        };
        multi.Bindings.Add(CompiledBinding.Create<ILocalizer, CultureInfo>(
            localizer => localizer.Current, source: Loc.Instance));
        if (Arg is not null)
        {
            multi.Bindings.Add(Arg);
        }

        if (Arg2 is not null)
        {
            multi.Bindings.Add(Arg2);
        }

        return multi;
    }
}

internal sealed class LocFormatConverter(string key, string? fallbackKey) : IMultiValueConverter
{
    public object Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
    {
        var arg = values.Count > 1 ? values[1] : null;

        if (fallbackKey is not null && (arg is null || (arg is string s && s.Length == 0)))
        {
            return Loc.Instance[fallbackKey];
        }

        return Loc.Instance.Format(key, values.Skip(1).ToArray());
    }
}
