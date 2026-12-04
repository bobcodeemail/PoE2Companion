using System.Globalization;
using System.Windows.Data;
using PoE2Companion.App.Services;

namespace PoE2Companion.App.Converters;

public sealed class CachedImageConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is string uri ? CaseImageCache.Get(uri) : null;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
