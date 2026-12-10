using System.Globalization;
using System.Windows.Data;

namespace Apteka.Desktop;

/// <summary>Localizes stored role identifiers and boolean flags for read-only lists.</summary>
public sealed class DisplayValueConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value switch
    {
        bool active => active ? "Да" : "Нет",
        "Administrator" => "Администратор",
        "Sotrudnik" => "Сотрудник",
        "Pokupatel" => "Покупатель",
        _ => value
    };

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}
