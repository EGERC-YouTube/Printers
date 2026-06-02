using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace PrinterManager
{
    public class StatusToBackgroundConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is string status && !string.IsNullOrEmpty(status))
            {
                string lowerStatus = status.ToLower();

                // Критические состояния - красный фон
                if (lowerStatus.Contains("зажевало") ||
                    lowerStatus.Contains("jam") ||
                    lowerStatus.Contains("открыта крышка") ||
                    lowerStatus.Contains("cover open") ||
                    lowerStatus.Contains("нет бумаги") ||
                    lowerStatus.Contains("no paper") ||
                    lowerStatus.Contains("проблема с картриджем") ||
                    lowerStatus.Contains("cartridge problem") ||
                    lowerStatus.Contains("требуется очистка бункера") ||
                    lowerStatus.Contains("waste full"))
                {
                    return new SolidColorBrush(Color.FromRgb(139, 0, 0)); // Темно-красный
                }

                // Предупреждения - оранжевый фон
                if (lowerStatus.Contains("низкий уровень") ||
                    lowerStatus.Contains("low toner") ||
                    lowerStatus.Contains("заполнен") ||
                    lowerStatus.Contains("почти заполнен") ||
                    lowerStatus.Contains("требуется замена"))
                {
                    return new SolidColorBrush(Color.FromRgb(255, 140, 0)); // Оранжевый
                }

                // Недоступен - серый фон
                if (lowerStatus.Contains("недоступен") ||
                    lowerStatus.Contains("offline") ||
                    lowerStatus.Contains("ошибка получения статуса"))
                {
                    return new SolidColorBrush(Color.FromRgb(80, 80, 80)); // Серый
                }
            }

            // Нормальное состояние - стандартный фон
            return new SolidColorBrush(Color.FromRgb(45, 45, 48)); // Темно-серый по умолчанию
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}