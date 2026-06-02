using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace PrinterManager
{
    public partial class AddGroupWindow : Window
    {
        public PrinterGroup NewGroup { get; set; }
        private ObservableCollection<PrinterInfo> AvailablePrinters { get; set; }
        private ObservableCollection<PrinterInfo> SelectedPrinters { get; set; }

        public AddGroupWindow(ObservableCollection<PrinterInfo> allPrinters)
        {
            InitializeComponent();
            AvailablePrinters = new ObservableCollection<PrinterInfo>();
            SelectedPrinters = new ObservableCollection<PrinterInfo>();
            NewGroup = new PrinterGroup();

            // Создаем копии принтеров с флагом выбора
            foreach (var printer in allPrinters)
            {
                AvailablePrinters.Add(new PrinterInfoWithSelection
                {
                    Name = printer.Name,
                    IpAddress = printer.IpAddress,
                    Model = printer.Model,
                    PrinterStatus = printer.PrinterStatus,
                    IsSelected = false
                });
            }

            lvAvailablePrinters.ItemsSource = AvailablePrinters;
            UpdateSelectedCount();
        }

        private void TxtGroupName_TextChanged(object sender, TextChangedEventArgs e)
        {
            UpdateOKButtonState();
        }

        private void CheckBox_Checked(object sender, RoutedEventArgs e)
        {
            if (sender is CheckBox checkBox && checkBox.DataContext is PrinterInfoWithSelection printer)
            {
                if (!SelectedPrinters.Any(p => p.IpAddress == printer.IpAddress))
                {
                    SelectedPrinters.Add(printer);
                }
            }
            UpdateSelectedCount();
            UpdateOKButtonState();
        }

        private void CheckBox_Unchecked(object sender, RoutedEventArgs e)
        {
            if (sender is CheckBox checkBox && checkBox.DataContext is PrinterInfoWithSelection printer)
            {
                var printerToRemove = SelectedPrinters.FirstOrDefault(p => p.IpAddress == printer.IpAddress);
                if (printerToRemove != null)
                {
                    SelectedPrinters.Remove(printerToRemove);
                }
            }
            UpdateSelectedCount();
            UpdateOKButtonState();
        }

        private void UpdateSelectedCount()
        {
            int count = SelectedPrinters.Count;
            txtSelectedCount.Text = count == 0 ? "Принтеров не выбрано" : $"Выбрано принтеров: {count}";
        }

        private void UpdateOKButtonState()
        {
            bool hasName = !string.IsNullOrWhiteSpace(txtGroupName.Text);
            bool hasPrinters = SelectedPrinters.Count > 0;
            btnOK.IsEnabled = hasName && hasPrinters;
        }

        private void BtnOK_Click(object sender, RoutedEventArgs e)
        {
            string groupName = txtGroupName.Text.Trim();

            if (string.IsNullOrEmpty(groupName))
            {
                MessageBox.Show("Введите название группы.", "Внимание",
                              MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (SelectedPrinters.Count == 0)
            {
                MessageBox.Show("Выберите хотя бы один принтер для группы.", "Внимание",
                              MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            NewGroup.Name = groupName;
            foreach (var printer in SelectedPrinters)
            {
                NewGroup.Printers.Add(printer);
            }

            DialogResult = true;
            Close();
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }

    // Вспомогательный класс для отображения принтеров с выбором
    public class PrinterInfoWithSelection : PrinterInfo
    {
        public bool IsSelected { get; set; }
    }
}