using PrinterManager;
using System;
using System.Linq;
using System.Windows;

namespace Printers
{
    public partial class Window2 : Window
    {
        // Ссылка на главное окно для доступа к коллекции принтеров
        private MainWindow mainWindow;

        public Window2()
        {
            InitializeComponent();

            // Получаем ссылку на главное окно
            mainWindow = Application.Current.Windows.OfType<MainWindow>().FirstOrDefault();
        }

        private void BtnAddPrinter_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string ip = txtIpAddress.Text.Trim();
                string community = txtCommunity.Text.Trim();

                // Проверка ввода
                if (string.IsNullOrWhiteSpace(ip))
                {
                    MessageBox.Show("Введите IP адрес");
                    return;
                }

                if (string.IsNullOrWhiteSpace(community))
                {
                    MessageBox.Show("Введите community string");
                    return;
                }

                // Проверка формата IP (базовая проверка)
                if (!System.Net.IPAddress.TryParse(ip, out _))
                {
                    MessageBox.Show("Введите корректный IP адрес");
                    return;
                }

                // Проверяем, есть ли доступ к главному окну
                if (mainWindow == null)
                {
                    MessageBox.Show("Ошибка: не удалось получить доступ к главному окну");
                    return;
                }

                // Проверяем, не добавлен ли уже принтер с таким IP
                if (mainWindow.Printers.Any(p => p.IpAddress == ip))
                {
                    MessageBox.Show("Принтер с таким IP уже добавлен");
                    return;
                }

                // Получаем данные о принтере
                string model = mainWindow.GetPrinterModel(ip, community);
                if (string.IsNullOrEmpty(model))
                {
                    MessageBox.Show("Не удалось получить данные от принтера. Проверьте IP и community string.");
                    return;
                }

                string name = mainWindow.GetPrinterName(ip, community);
                if (string.IsNullOrEmpty(name)) 
                {
                    MessageBox.Show("Не удалось получить данные от принтера. Проверьте IP и community string.");
                    return;
                }
                // Создаем новый принтер
                var newPrinter = new PrinterManager.PrinterInfo
                {
                    Name = name,
                    IpAddress = ip,
                    Model = model,
                    Community = community,
                    PrinterStatus = "Неизвестно",
                    BlackToner = -1
                };

                // Добавляем принтер в коллекцию главного окна
                mainWindow.Printers.Add(newPrinter);

                // Обновляем данные принтера
                mainWindow.UpdatePrinterData(newPrinter);

                // Сохраняем изменения
                mainWindow.SavePrinters();

                // Обновляем отображение
                mainWindow.printersItemsControl.Items.Refresh();

                // Закрываем окно добавления
                this.Close();

            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка при добавлении принтера: {ex.Message}", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}