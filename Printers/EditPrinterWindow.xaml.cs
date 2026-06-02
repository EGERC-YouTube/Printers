using System.Windows;

namespace PrinterManager
{
    public partial class EditPrinterWindow : Window
    {
        public PrinterInfo Printer { get; private set; }

        public EditPrinterWindow(PrinterInfo printer)
        {
            InitializeComponent();
            Printer = printer;
            DataContext = Printer;
        }

        private void SaveButton_Click(object sender, RoutedEventArgs e)
        {
            // Валидация данных
            if (string.IsNullOrWhiteSpace(Printer.Name))
            {
                MessageBox.Show("Введите название принтера", "Ошибка",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (string.IsNullOrWhiteSpace(Printer.IpAddress) || !IsValidIp(Printer.IpAddress))
            {
                MessageBox.Show("Введите корректный IP-адрес", "Ошибка",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            DialogResult = true;
            Close();
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        private bool IsValidIp(string ip)
        {
            return System.Net.IPAddress.TryParse(ip, out _);
        }
    }
}