using System.Windows;

namespace PrinterManager
{
    public partial class PrinterDetailsWindow : Window
    {
        private PrinterInfo _printer;

        public PrinterDetailsWindow()
        {
            InitializeComponent();
        }

        public PrinterDetailsWindow(PrinterInfo printer) : this()
        {
            _printer = printer;
            DataContext = printer;
            Title = $"Подробности: {printer.Name}";
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        // Обработчик для кнопки обновления
        private void CheckPrinter_Click2(object sender, RoutedEventArgs e)
        {
            if (_printer != null)
            {
                // Здесь нужно добавить логику обновления данных принтера
                // Например, вызвать методы из MainWindow
                var mainWindow = (MainWindow)Application.Current.MainWindow;
                mainWindow?.UpdatePrinterData(_printer);

                // Обновляем привязку данных
                DataContext = null;
                DataContext = _printer;
            }
        }

        private void Button_Click(object sender, RoutedEventArgs e)
        {
          // EditPrinterWindow a = new EditPrinterWindow();
            //a.Show();
        }
    }
}