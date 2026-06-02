using ChekPrinters;
using Lextm.SharpSnmpLib;
using Lextm.SharpSnmpLib.Messaging;
using Printers;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using Microsoft.Win32;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using static System.Windows.Forms.VisualStyles.VisualStyleElement.Window;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;
using Win32 = Microsoft.Win32;
using WpfControls = System.Windows.Controls;
using WpfInput = System.Windows.Input;
using WpfMedia = System.Windows.Media;

namespace PrinterManager
{
    public partial class MainWindow : Window
    {
        private System.Windows.Threading.DispatcherTimer _autoUpdateTimer;
        private DateTime _lastAutoUpdateTime;
        private Forms.NotifyIcon _notifyIcon;
        private bool _isInBackgroundMode = false;
        private const string PrintersFilePath = "printers.json";
        private bool _isNotifyIconInitialized = false;
        public ObservableCollection<PrinterInfo> Printers { get; set; } = new ObservableCollection<PrinterInfo>();
        private bool _isCatalogExpanded = false;
        private bool _isFilterExpanded = false;
        private bool _isColorFilterActive = false;
        private bool _isMonochromeFilterActive = false;
        private const string GroupsFilePath = "printerGroups.json";
        private bool _isButtonsHidden = false;
        private bool _isEditMode = false;
        private string _originalStatusText = "";
        public ObservableCollection<PrinterGroup> PrinterGroups { get; set; } = new ObservableCollection<PrinterGroup>();

        // НОВОЕ: Добавляем таймер
        //private System.Windows.Threading.DispatcherTimer _autoUpdateTimer;
        private bool _isAutoUpdateEnabled = true; // Флаг для включения/отключения автообновления
       // private DateTime _lastAutoUpdateTime;

        public MainWindow()
        {
            InitializeComponent();

            try
            {
                InitializeNotifyIconSimple();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Предупреждение: Не удалось инициализировать иконку трея: {ex.Message}");
                // Не останавливаем программу, продолжаем без иконки
            }

            printersItemsControl.Loaded += PrintersItemsControl_Loaded;
            printersItemsControl.ItemsSource = Printers;
            LoadPrinters();
            LoadPrinterGroups();

            if (tbStatus != null)
            {
                _originalStatusText = tbStatus.Text ?? string.Empty;
            }
            else
            {
                _originalStatusText = string.Empty;
            }

            // Инициализируем таймер автообновления
            InitializeAutoUpdateTimer();
            // Проверяем статус автозагрузки при запуске
            this.Loaded += (s, e) => UpdateStartupStatus();
        }
        //Инициализация таймера автообновления
        private void InitializeAutoUpdateTimer()
        {
            _autoUpdateTimer = new System.Windows.Threading.DispatcherTimer();

            // Получаем сохранённый интервал
            int intervalMinutes = GetUpdateInterval();

            _autoUpdateTimer.Interval = TimeSpan.FromMinutes(intervalMinutes);
            _autoUpdateTimer.Tick += AutoUpdateTimer_Tick;
            _autoUpdateTimer.Start();

            _lastAutoUpdateTime = DateTime.Now;

            UpdateStatusBar();
        }

        private int GetUpdateInterval()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\PrinterManager"))
                {
                    if (key != null)
                    {
                        object value = key.GetValue("UpdateInterval");
                        if (value != null && int.TryParse(value.ToString(), out int interval))
                        {
                            return Math.Max(1, Math.Min(120, interval)); // Ограничиваем диапазон 1-120
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Ошибка чтения интервала: {ex.Message}");
            }

            return 10; // Значение по умолчанию
        }
        //Обновление автозагрузки
        public void RefreshAutoUpdateTimer()
        {
            if (_autoUpdateTimer == null)
                return;

            // Получаем новый интервал
            int newInterval = GetUpdateInterval();

            // Обновляем интервал таймера
            _autoUpdateTimer.Interval = TimeSpan.FromMinutes(newInterval);

            // Перезапускаем таймер с новым интервалом
            _autoUpdateTimer.Stop();
            _autoUpdateTimer.Start();

            _lastAutoUpdateTime = DateTime.Now;

            UpdateStatusBar();
        }

        private void UpdateStatusBar()
        {
            if (tbStatus != null)
            {
                int interval = (int)_autoUpdateTimer.Interval.TotalMinutes;
                tbStatus.Text = $"Автообновление: каждые {interval} мин. " +
                               $"| Последнее: {_lastAutoUpdateTime:HH:mm:ss} " +
                               $"| Следующее: {_lastAutoUpdateTime.AddMinutes(interval):HH:mm:ss}";
            }
        }



        //Обработчик тика таймера
        private void AutoUpdateTimer_Tick(object sender, EventArgs e)
        {
            _lastAutoUpdateTime = DateTime.Now;

            // Здесь ваш код обновления принтеров
            UpdateAllPrinters();

            UpdateStatusBar();
        }

        private void UpdateAllPrinters()
        {
            try
            {
                System.Diagnostics.Debug.WriteLine($"Автообновление в {DateTime.Now:HH:mm:ss}");

                // Например, вызываем метод из вашего кода:
                // CheckPrinter_Click(null, null);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Ошибка автообновления: {ex.Message}");
            }
        }

        private void OpenOptions_Click(object sender, RoutedEventArgs e)
        {
            Options optionsWindow = new Options();
            optionsWindow.Owner = this; // Устанавливаем владельца
            optionsWindow.ShowDialog();

            // После закрытия окна настроек обновляем таймер
            RefreshAutoUpdateTimer();
        }

        //Асинхронное обновление всех принтеров
        
        

        private void InitializeNotifyIconSimple()
        {
            try
            {
                // Всегда создаем новую иконку, даже если уже существует
                if (_notifyIcon != null)
                {
                    try
                    {
                        _notifyIcon.Dispose();
                    }
                    catch { /* Игнорируем */ }
                }

                // Создаем простую иконку со стандартной иконкой Windows
                _notifyIcon = new Forms.NotifyIcon
                {
                    Icon = System.Drawing.SystemIcons.Application, // Гарантированно работает
                    Text = "Менеджер принтеров",
                    Visible = false
                };

                // Минимальное контекстное меню
                var contextMenu = new Forms.ContextMenuStrip();

                var showItem = new Forms.ToolStripMenuItem("Показать");
                showItem.Click += (s, e) => ShowWindowFromTray();
                contextMenu.Items.Add(showItem);

                contextMenu.Items.Add(new Forms.ToolStripSeparator());

                var exitItem = new Forms.ToolStripMenuItem("Выход");
                exitItem.Click += (s, e) => ExitApplication();
                contextMenu.Items.Add(exitItem);

                _notifyIcon.ContextMenuStrip = contextMenu;

                // Обработчик двойного клика
                _notifyIcon.DoubleClick += (s, e) => ShowWindowFromTray();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Ошибка создания иконки трея: {ex.Message}");
                _notifyIcon = null;
            }
        }
        
        private void PrintersItemsControl_Loaded(object sender, RoutedEventArgs e)
        {
            // При загрузке обновляем обработчики событий
            if (_isEditMode)
            {
                UpdateEditModeHandlers();
            }
        }

        private void ShowWindowFromTray()
        {
            try
            {
                if (_isInBackgroundMode)
                {
                    // Скрываем иконку в трее
                    if (_notifyIcon != null)
                    {
                        _notifyIcon.Visible = false;
                    }

                    // Показываем и активируем окно
                    this.Show();
                    this.WindowState = WindowState.Normal;
                    this.Activate();

                    // Сбрасываем флаг
                    _isInBackgroundMode = false;

                    // Восстанавливаем текст статуса
                    if (tbStatus != null)
                    {
                        tbStatus.Text = _originalStatusText;
                    }
                   
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Ошибка при восстановлении окна: {ex.Message}");

                // Пробуем хотя бы показать окно
                try
                {
                    this.Show();
                    this.WindowState = WindowState.Normal;
                    _isInBackgroundMode = false;
                }
                catch { }
            }
        }

        private void MinimizeToTray()
        {
            try
            {
                // Логируем начало операции
                Console.WriteLine("Начало сворачивания в трей...");

                // Проверяем, создана ли иконка
                if (_notifyIcon == null)
                {
                    Console.WriteLine("Иконка не создана, пытаемся создать...");
                    InitializeNotifyIconSimple();
                }
                // Проверяем снова
                if (_notifyIcon == null)
                {
                    Console.WriteLine("Не удалось создать иконку даже после повторной попытки");
                    // Просто скрываем окно без иконки
                    this.Hide();
                    _isInBackgroundMode = true;

                    MessageBox.Show("Программа скрыта. Для восстановления перезапустите программу.",
                                  "Информация",
                                  MessageBoxButton.OK,
                                  MessageBoxImage.Information);
                    return;
                }

                // Если иконка создана успешно
                Console.WriteLine("Иконка создана, показываем в трее...");

                // Делаем окно невидимым
                this.Hide();

                // Показываем иконку в трее
                _notifyIcon.Visible = true;

                // Пробуем показать всплывающее уведомление (может не работать в некоторых системах)
                try
                {
                    _notifyIcon.ShowBalloonTip(
                        1000,
                        "Менеджер принтеров",
                        "Программа работает в фоновом режиме",
                        Forms.ToolTipIcon.Info
                    );
                }
                catch (Exception ballonEx)
                {
                    Console.WriteLine($"Не удалось показать уведомление: {ballonEx.Message}");
                    // Игнорируем эту ошибку - не критично
                }

                // Устанавливаем флаг фонового режима
                _isInBackgroundMode = true;

                Console.WriteLine("Успешно свернуто в трей");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Критическая ошибка при сворачивании: {ex.Message}");

                // Пробуем хотя бы скрыть окно
                try
                {
                    this.Hide();
                    _isInBackgroundMode = true;
                }
                catch { }

                MessageBox.Show($"Не удалось перевести программу в фоновый режим: {ex.Message}\n\nПрограмма будет закрыта.",
                               "Ошибка",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            }
        }
        private void ExitApplication()
        {
            try
            {
                // Сохраняем данные
                SavePrinters();
                SavePrinterGroups();

                // Очищаем иконку трея
                if (_notifyIcon != null)
                {
                    try
                    {
                        _notifyIcon.Visible = false;
                        _notifyIcon.Dispose();
                        _notifyIcon = null;
                    }
                    catch { /* Игнорируем ошибки при очистке */ }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Ошибка при выходе: {ex.Message}");
            }
            finally
            {
                // Всегда завершаем приложение
                System.Windows.Application.Current.Shutdown();
            }
        }

        // В классе MainWindow
        public string GetPrinterName(string ip, string community)
        {
            var resolver = new PrinterNameResolver();
            return resolver.GetPrinterName(ip, community);
        }

        private void UpdateEditModeHandlers()
        {
            foreach (var item in printersItemsControl.Items)
            {
                var container = printersItemsControl.ItemContainerGenerator.ContainerFromItem(item) as FrameworkElement;
                if (container != null)
                {
                    var border = FindVisualChild<Border>(container);
                    if (border != null)
                    {
                        if (_isEditMode)
                        {
                            border.Cursor = WpfInput.Cursors.Hand;
                            border.MouseLeftButtonDown += PrinterCard_MouseLeftButtonDown;
                        }
                        else
                        {
                            border.Cursor = WpfInput.Cursors.Arrow;
                            border.MouseLeftButtonDown -= PrinterCard_MouseLeftButtonDown;
                        }
                    }
                }
            }
        }

        public class Printer : INotifyPropertyChanged
        {
            public string Name { get; set; }
            public string IpAddress { get; set; }
            public string Model { get; set; }
            public int BlackToner { get; set; }
            public string PrinterStatus { get; set; }
            public string WasteTonerLevelDisplay { get; set; }
            public string WasteTonerStatus { get; set; }

            // Новое свойство для цвета индикатора
            public WpfMedia.Brush StatusColor
            {
                get
                {
                    if (PrinterStatus?.ToLower() == "В сети")
                        return WpfMedia.Brushes.Green;
                    else
                        return WpfMedia.Brushes.Red;
                }
            }

            private double cyanToner;
            private double magentaToner;
            private double yellowToner;
            private double wasteTonerLevel;

            public double CyanToner
            {
                get => cyanToner;
                set { cyanToner = value; OnPropertyChanged(); }
            }

            public double MagentaToner
            {
                get => magentaToner;
                set { magentaToner = value; OnPropertyChanged(); }
            }

            public double YellowToner
            {
                get => yellowToner;
                set { yellowToner = value; OnPropertyChanged(); }
            }

            public double WasteTonerLevel
            {
                get => wasteTonerLevel;
                set { wasteTonerLevel = value; OnPropertyChanged(); }
            }

            // Свойство только для чтения, определяющее цветной принтер
            public bool IsColorPrinter =>
                CyanToner >= 0 || MagentaToner >= 0 || YellowToner >= 0;

            public event PropertyChangedEventHandler PropertyChanged;

            protected virtual void OnPropertyChanged([CallerMemberName] string propertyName = null)
            {
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
            }
        }
        private void HideButton_Click(object sender, RoutedEventArgs e)
        {
            ToggleButtonsVisibility();
        }

        // Метод для переключения видимости кнопок
        private void ToggleButtonsVisibility()
        {
            if (_isButtonsHidden)
            {
                // Показываем кнопки

                // Восстанавливаем размер ScrollViewer
                PrintersScrollViewer.Margin = new Thickness(4, 95, -208, 10);
                printersItemsControl.Width = 1460;

                _isButtonsHidden = false;
            }
            else
            {
                // Расширяем ScrollViewer
                PrintersScrollViewer.Margin = new Thickness(-140, 95, -208, 10);
                printersItemsControl.Width = 1598; // Увеличиваем ширину

                _isButtonsHidden = true;
            }
        }

        private void LoadPrinters()
        {
            try
            {
                if (File.Exists(PrintersFilePath))
                {
                    string json = File.ReadAllText(PrintersFilePath);
                    var printers = JsonSerializer.Deserialize<List<PrinterInfo>>(json);
                    if (printers != null)
                    {
                        Printers.Clear();
                        foreach (var printer in printers)
                        {
                            Printers.Add(printer);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка загрузки списка принтеров: {ex.Message}");
            }
        }

        // Сохранение списка принтеров в файл
        public void SavePrinters()
        {
            try
            {
                string json = JsonSerializer.Serialize(Printers.ToList());
                File.WriteAllText(PrintersFilePath, json);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка сохранения списка принтеров: {ex.Message}");
            }
        }

        // Метод для загрузки групп принтеров
        private void LoadPrinterGroups()
        {
            try
            {
                if (File.Exists(GroupsFilePath))
                {
                    string json = File.ReadAllText(GroupsFilePath);
                    var options = new JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true
                    };
                    var groups = JsonSerializer.Deserialize<ObservableCollection<PrinterGroup>>(json, options);
                    if (groups != null)
                    {
                        PrinterGroups.Clear();
                        foreach (var group in groups)
                        {
                            PrinterGroups.Add(group);
                        }

                        // Обновляем кнопки каталога после загрузки
                        UpdateCatalogButtons();
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка загрузки групп принтеров: {ex.Message}");
            }
        }

        public void SavePrinterGroups()
        {
            try
            {
                var options = new JsonSerializerOptions
                {
                    WriteIndented = true
                };
                string json = JsonSerializer.Serialize(PrinterGroups.ToList(), options);
                File.WriteAllText(GroupsFilePath, json);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка сохранения групп принтеров: {ex.Message}");
            }
        }

        private void DeleteGroup(PrinterGroup group)
        {
            var result = MessageBox.Show(
                $"Вы уверены, что хотите удалить группу '{group.Name}'?",
                "Подтверждение удаления",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (result == MessageBoxResult.Yes)
            {
                PrinterGroups.Remove(group);
                SavePrinterGroups();
                UpdateCatalogButtons();
                tbStatus.Text = $"Группа '{group.Name}' удалена";
            }
        }

        // Обновите метод UpdateCatalogButtons для добавления контекстного меню
        private void UpdateCatalogButtons()
        {
            // Очищаем существующие кнопки каталога (кроме стандартных)
            var buttonsToRemove = new List<WpfControls.Button>();
            foreach (var child in KatalodButton.Children)
            {
                if (child is WpfControls.Button button && button.Tag?.ToString() == "GroupButton")
                {
                    buttonsToRemove.Add(button);
                }
            }

            foreach (var button in buttonsToRemove)
            {
                KatalodButton.Children.Remove(button);
            }

            // Добавляем кнопки для каждой группы
            foreach (var group in PrinterGroups)
            {
                var groupButton = new WpfControls.Button
                {
                    Content = group.Name,
                    Height = 25,
                    Tag = "GroupButton"
                };

                // Добавляем контекстное меню для удаления группы
                var contextMenu = new System.Windows.Controls.ContextMenu();
                var deleteMenuItem = new System.Windows.Controls.MenuItem
                {
                    Header = "Удалить группу",
                    Tag = group
                };
                deleteMenuItem.Click += (s, e) => DeleteGroup(group);
                contextMenu.Items.Add(deleteMenuItem);
                groupButton.ContextMenu = contextMenu;

                groupButton.Click += (s, e) => ShowGroupPrinters(group);
                KatalodButton.Children.Add(groupButton);
            }
        }

        // Обновите метод DobavitGruppu_Click
        private void DobavitGruppu_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var addGroupWindow = new AddGroupWindow(Printers);
                addGroupWindow.Owner = this;

                if (addGroupWindow.ShowDialog() == true)
                {
                    PrinterGroups.Add(addGroupWindow.NewGroup);
                    SavePrinterGroups();
                    tbStatus.Text = $"Группа '{addGroupWindow.NewGroup.Name}' добавлена";

                    // Обновляем кнопки каталога
                    UpdateCatalogButtons();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка при создании группы: {ex.Message}");
            }
        }

        // Обновите метод CheckKatalog_Click для включения групп
        private void CheckKatalog_Click(object sender, RoutedEventArgs e)
        {
            if (_isCatalogExpanded)
            {
                // Если каталог уже развернут, показываем все принтеры
                ShowAllPrinters();
                KatalodButton.Visibility = Visibility.Collapsed;
                _isCatalogExpanded = false;
                KatalogText.Text = "Каталог";
            }
            else
            {
                // Если каталог свернут, показываем кнопки каталогов
                KatalodButton.Visibility = Visibility.Visible;
                _isCatalogExpanded = true;
                KatalogText.Text = "Скрыть каталог";
            }
        }

        // Добавьте метод для отображения групп
        private void ShowGroups_Click(object sender, RoutedEventArgs e)
        {
            var groupsWindow = new GroupsWindow(PrinterGroups);
            groupsWindow.Owner = this;
            groupsWindow.ShowDialog();
        }

        // Обновите метод OnClosed для сохранения групп при закрытии
        protected override void OnClosed(EventArgs e)
        {
            SavePrinters();
            SavePrinterGroups();
            _notifyIcon?.Dispose(); // Освобождаем ресурсы иконки
            base.OnClosed(e);
        }

        // Метод для обновления данных принтера
        public void UpdatePrinterData(PrinterInfo printer)
        {
            try
            {
                // Обновляем уровни тонера с учетом типа принтера
                UpdatePrinterTonerLevels(printer);

                // Обновляем информацию о бункере отработки
                UpdateWasteTonerInfo(printer);

                // Обновляем статус принтера
                UpdatePrinterStatus(printer);

                // Сохраняем изменения
                SavePrinters();

                tbStatus.Text = $"Данные принтера {printer.Name} обновлены";

            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка при обновлении данных: {ex.Message}");
            }
        }

        // Обновленный метод GetMaxTonerLevel с параметром OID
        private int GetMaxTonerLevel(string ip, string community, string oid)
        {
            try
            {
                var result = GetSNMPValue(ip, community, oid);
                if (result?.Data == null) return 0;

                switch (result.Data)
                {
                    case Integer32 intVal:
                        return intVal.ToInt32();
                    case Gauge32 gaugeVal:
                        return (int)gaugeVal.ToUInt32();
                    case OctetString strVal:
                        if (int.TryParse(strVal.ToString(), out int maxLevel))
                            return maxLevel;
                        break;
                }
            }
            catch { /* Пропускаем ошибку */ }

            return 0;
        }

        // Обработчик кнопки "Подробнее"
        private void ShowDetails_Click(object sender, RoutedEventArgs e)
        {
            if (((FrameworkElement)sender).Tag is string ip)
            {
                var printer = Printers.FirstOrDefault(p => p.IpAddress == ip);
                if (printer != null)
                {
                    try
                    {
                        // Создаем окно с передачей данных принтера
                        var detailsWindow = new PrinterDetailsWindow(printer);
                        detailsWindow.Owner = this;
                        detailsWindow.ShowDialog();
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show($"Ошибка при открытии подробной информации: {ex.Message}");
                    }
                }
            }
        }

        // Проверка состояния принтера
        private void CheckPrinter_Click(object sender, RoutedEventArgs e)
        {
            if (((FrameworkElement)sender).Tag is string ip)
            {
                var printer = Printers.FirstOrDefault(p => p.IpAddress == ip);
                if (printer != null)
                {
                    try
                    {
                        // Используем новый метод для обновления тонеров
                        UpdatePrinterTonerLevels(printer);

                        // Обновляем информацию о бункере отработки
                        UpdateWasteTonerInfo(printer);

                        // Обновляем статус принтера
                        UpdatePrinterStatus(printer);

                        tbStatus.Text = $"Состояние принтера {printer.Name} обновлено";
                        printersItemsControl.Items.Refresh();
                        SavePrinters();
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show($"Ошибка при обновлении данных: {ex.Message}");
                    }
                }
            }
        }

        //Получение имени принтера
        public class PrinterNameResolver
        {
            private Dictionary<string, string> _nameCache = new Dictionary<string, string>();

            public string GetPrinterHostnameOnly(string ip, string community, string name = "public")
            {
                // Проверяем кэш
                if (_nameCache.TryGetValue(ip, out string cachedName))
                {
                    return cachedName;
                }

                string hostname = string.Empty;

                // Метод 1: Пробуем получить через SNMP
                hostname = GetPrinterNameBySNMP(ip, community, name);

                // Если SNMP не дал результата, пробуем другие методы
                if (string.IsNullOrEmpty(hostname) ||
                    hostname.Contains("noSuchInstance") ||
                    hostname.Contains("Неизвестное"))
                {
                    // Метод 2: Пробуем получить через DNS
                    hostname = GetHostnameByDNS(ip);

                    // Метод 3: Если DNS не помог, пробуем через ping
                    if (string.IsNullOrEmpty(hostname))
                    {
                        hostname = GetHostnameByPing(ip);
                    }
                }

                // Извлекаем только имя хоста (без домена)
                if (!string.IsNullOrEmpty(hostname))
                {
                    hostname = ExtractHostnameOnly(hostname);

                    // Проверяем, что это похоже на имя принтера (например, начинается с букв)
                    if (IsValidPrinterHostname(hostname))
                    {
                        _nameCache[ip] = hostname;
                        return hostname;
                    }
                }

                // Если ничего не найдено, возвращаем пустую строку или часть IP
                return string.Empty;
            }

            // Метод 1: Получение имени через SNMP
            private string GetPrinterNameBySNMP(string ip, string community, string name)
            {
                string[] nameOids =
                {
                    ".1.3.6.1.2.1.43.5.1.1.1",    // prtGeneralPrinterName
                    ".1.3.6.1.2.1.1.5.0",         // sysName (системное имя)
                    ".1.3.6.1.2.1.25.3.2.1.3.1",  // hrDeviceDescr (описание устройства)
                };

                foreach (var oid in nameOids)
                {
                    try
                    {
                        var result = GetSNMPValue(ip, community, oid);
                        if (result != null && result.Data != null)
                        {
                            string snmpName = result.Data.ToString();
                            if (!string.IsNullOrEmpty(snmpName) &&
                                !snmpName.Contains("Не обнаружено") &&
                                !snmpName.Contains("НеОбнаружено") &&
                                !snmpName.Contains("НеОбнаружено"))
                            {
                                return snmpName.Trim();
                            }
                        }
                    }
                    catch
                    {
                        // Продолжаем пробовать другие OID
                    }
                }

                return string.Empty;
            }

            // Метод 2: Получение имени хоста через DNS
            private string GetHostnameByDNS(string ipAddress)
            {
                try
                {
                    IPHostEntry hostEntry = Dns.GetHostEntry(ipAddress);
                    if (!string.IsNullOrEmpty(hostEntry.HostName))
                    {
                        return hostEntry.HostName;
                    }
                }
                catch (SocketException)
                {
                   
                }

                return string.Empty;
            }

            // Метод 3: Получение имени хоста через ping -a
            private string GetHostnameByPing(string ipAddress)
            {
                try
                {
                    using (Process process = new Process())
                    {
                        process.StartInfo.FileName = "ping";
                        process.StartInfo.Arguments = $"-a -n 1 -w 1000 {ipAddress}";
                        process.StartInfo.RedirectStandardOutput = true;
                        process.StartInfo.UseShellExecute = false;
                        process.StartInfo.CreateNoWindow = true;
                        process.StartInfo.StandardOutputEncoding = Encoding.GetEncoding(866);

                        process.Start();
                        string output = process.StandardOutput.ReadToEnd();
                        process.WaitForExit(2000);

                        // Ищем строку с Pinging
                        using (StringReader reader = new StringReader(output))
                        {
                            string line;
                            while ((line = reader.ReadLine()) != null)
                            {
                                if (line.StartsWith("Pinging"))
                                {
                                    // Пример: "Pinging KM90BAAF.office.local [192.168.1.100]"
                                    int bracketIndex = line.IndexOf('[');
                                    if (bracketIndex > 0)
                                    {
                                        string hostnamePart = line.Substring(7, bracketIndex - 7).Trim();
                                        return hostnamePart;
                                    }
                                }
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Ошибка ping для {ipAddress}: {ex.Message}");
                }

                return string.Empty;
            }

            // Метод для извлечения только имени хоста (без домена)
            private string ExtractHostnameOnly(string fullHostname)
            {
                if (string.IsNullOrEmpty(fullHostname))
                    return string.Empty;

                // Убираем возможные пробелы
                fullHostname = fullHostname.Trim();

                // Убираем доменную часть (все что после первой точки)
                int dotIndex = fullHostname.IndexOf('.');
                if (dotIndex > 0)
                {
                    return fullHostname.Substring(0, dotIndex);
                }

                return fullHostname;
            }

            // Проверка, что имя похоже на имя принтера
            private bool IsValidPrinterHostname(string hostname)
            {
                if (string.IsNullOrEmpty(hostname))
                    return false;

                // Проверяем длину (обычно от 3 до 15 символов)
                if (hostname.Length < 3 || hostname.Length > 15)
                    return false;

                // Проверяем, что имя не является IP-адресом
                if (Regex.IsMatch(hostname, @"^\d{1,3}\.\d{1,3}\.\d{1,3}\.\d{1,3}$"))
                    return false;

                // Проверяем, что имя содержит хотя бы одну букву
                if (!Regex.IsMatch(hostname, @"[a-zA-Z]"))
                    return false;

                // Дополнительные проверки для конкретных моделей принтеров
                string upperHostname = hostname.ToUpper();

                // Для принтеров Kyocera
                if (upperHostname.StartsWith("KM") || upperHostname.StartsWith("TASK"))
                    return true;

                // Для принтеров HP
                if (upperHostname.StartsWith("HP") || upperHostname.StartsWith("DESKJET") ||
                    upperHostname.StartsWith("LASERJET"))
                    return true;

                // Для принтеров Canon
                if (upperHostname.StartsWith("CANON") || upperHostname.Contains("IR") ||
                    upperHostname.Contains("MF"))
                    return true;

                // Для принтеров Xerox
                if (upperHostname.StartsWith("XEROX") || upperHostname.StartsWith("WC") ||
                    upperHostname.StartsWith("DC"))
                    return true;

                // Если имя начинается с букв и содержит цифры - скорее всего это принтер
                if (Regex.IsMatch(hostname, @"^[a-zA-Z][a-zA-Z0-9\-_]+$"))
                    return true;

                return false;
            }

            // Ваш существующий метод (оставлен для обратной совместимости)
            public string GetPrinterName(string ip, string community)
            {
                return GetPrinterHostnameOnly(ip, community);
            }

            // Метод для отображения информации о принтере
            public void DisplayPrinterInfo(string ip, string community = "public")
            {
                string hostname = GetPrinterHostnameOnly(ip, community);
            }

            // Вспомогательный метод для получения SNMP значения
            private Variable GetSNMPValue(string ip, string community, string oid)
            {
                throw new NotImplementedException("Реализуйте метод GetSNMPValue()");
            }
        }
        // Получение модели принтера
        public string GetPrinterModel(string ip, string community)
        {
            string modelOid = "1.3.6.1.2.1.25.3.2.1.3.1";
            try
            {
                var result = GetSNMPValue(ip, community, modelOid);
                return result?.Data.ToString() ?? "Неизвестная модель";
            }
            catch
            {
                return string.Empty;
            }
        }


        public void UpdatePrinterTonerLevels(PrinterInfo printer)
        {
            try
            {
                // Определяем, является ли принтер цветным (проверяем наличие ВСЕХ цветных тонеров)
                bool isColorPrinter = DetermineIfColorPrinter(printer.IpAddress, printer.Community);

                if (isColorPrinter)
                {
                    Console.WriteLine($"Принтер {printer.Name} определен как ЦВЕТНОЙ");
                    // Для цветных принтеров используем OID для всех цветов
                    printer.BlackToner = GetTonerLevel(printer.IpAddress, printer.Community, ".1.3.6.1.2.1.43.11.1.1.9.1.4");
                    printer.CyanToner = GetTonerLevel(printer.IpAddress, printer.Community, ".1.3.6.1.2.1.43.11.1.1.9.1.1");
                    printer.MagentaToner = GetTonerLevel(printer.IpAddress, printer.Community, ".1.3.6.1.2.1.43.11.1.1.9.1.2");
                    printer.YellowToner = GetTonerLevel(printer.IpAddress, printer.Community, ".1.3.6.1.2.1.43.11.1.1.9.1.3");
                }
                else
                {
                    Console.WriteLine($"Принтер {printer.Name} определен как ЧЁРНО-БЕЛЫЙ");
                    // Для чёрно-белых принтеров используем только OID для чёрного тонера
                    printer.BlackToner = GetTonerLevel(printer.IpAddress, printer.Community, ".1.3.6.1.2.1.43.11.1.1.9.1.1");
                    printer.CyanToner = -1; // Устанавливаем -1 для неиспользуемых тонеров
                    printer.MagentaToner = -1;
                    printer.YellowToner = -1;
                }

            }
            catch
            {
                // Обработка ошибок
            }
        }
        // Метод для определения типа принтера - проверяет наличие ВСЕХ трех цветных тонеров
        private bool DetermineIfColorPrinter(string ip, string community)
        {
            int foundColorTonerCount = 0;
            int requiredColorTonerCount = 3; // Нужны все 3 цветных тонера

            // Метод 1: Проверка ОПИСАНИЙ цветных картриджей
            try
            {
                // Словарь для проверяемых цветных картриджей
                var colorCartridges = new Dictionary<string, string>
                {
                    { ".1.3.6.1.2.1.43.11.1.1.6.1.2", "cyan" },
                    { ".1.3.6.1.2.1.43.11.1.1.6.1.3", "yellow" },
                    { ".1.3.6.1.2.1.43.11.1.1.6.1.4", "magenta" }  
                };

                foreach (var cartridge in colorCartridges)
                {
                    try
                    {
                        var result = GetSNMPValue(ip, community, cartridge.Key);
                        if (result?.Data is OctetString desc && desc.ToString().Length > 0)
                        {
                            string description = desc.ToString().ToLower();
                            Console.WriteLine($"  Картридж {cartridge.Value}: '{description}'");

                            // Проверяем, что это действительно цветной картридж
                            bool isColorCartridge = false;

                            switch (cartridge.Value)
                            {
                                case "cyan":
                                    isColorCartridge = description.Contains("cyan") || description.Contains("голубой");
                                    break;
                                case "yellow":
                                    isColorCartridge = description.Contains("yellow") || description.Contains("жёлтый") || description.Contains("желтый");
                                    break;
                                case "magenta":
                                    isColorCartridge = description.Contains("magenta") || description.Contains("пурпурный");
                                    break;
                            }

                            if (isColorCartridge)
                            {
                                foundColorTonerCount++;
                                Console.WriteLine($"    ✓ Найден {cartridge.Value}");
                            }
                        }
                    }
                    catch
                    {
                        // Пропускаем ошибки
                    }
                }

                // Если нашли все 3 цветных картриджа по описанию
                if (foundColorTonerCount >= requiredColorTonerCount)
                {
                    return true;
                }
            }
            catch
            {
                // Пропускаем ошибки
            }

            // Если по описаниям не нашли все картриджи, проверяем по УРОВНЯМ тонера
            foundColorTonerCount = 0;
            try
            {
                // Проверяем уровни цветных тонеров
                string[] colorTonerOids =
                {
                    ".1.3.6.1.2.1.43.11.1.1.9.1.2", // Cyan тонер (уровень)
                    ".1.3.6.1.2.1.43.11.1.1.9.1.3", // Yellow тонер (уровень)
                    ".1.3.6.1.2.1.43.11.1.1.9.1.4"  // Magenta тонер (уровень)
                };

                string[] colorNames = { "Голубой", "Жёлтый", "Пурпурный" };

                for (int i = 0; i < colorTonerOids.Length; i++)
                {
                    try
                    {
                        int tonerLevel = GetTonerLevel(ip, community, colorTonerOids[i]);

                        // Если уровень тонера валидный (между 0 и 100)
                        if (tonerLevel >= 0 && tonerLevel <= 100)
                        {
                            foundColorTonerCount++;
                        }
                    }
                    catch
                    {
                        // Пропускаем ошибки
                    }
                }

                // Если нашли все 3 цветных тонера по уровням
                if (foundColorTonerCount >= requiredColorTonerCount)
                {
                    return true;
                }
            }
            catch
            {
                // Пропускаем ошибки
            }

            // Метод 3: Проверка максимумов цветных тонеров (если уровень не доступен)
            foundColorTonerCount = 0;

            try
            {
                // Проверяем максимумы цветных тонеров
                string[] colorMaxOids =
                {
                    ".1.3.6.1.2.1.43.11.1.1.8.1.2", // Cyan максимум
                    ".1.3.6.1.2.1.43.11.1.1.8.1.3", // Yellow максимум
                    ".1.3.6.1.2.1.43.11.1.1.8.1.4"  // Magenta максимум
                };

                string[] colorNames = { "Голубой", "Жёлтый", "Пурпурный" };

                for (int i = 0; i < colorMaxOids.Length; i++)
                {
                    try
                    {
                        var result = GetSNMPValue(ip, community, colorMaxOids[i]);
                        if (result?.Data != null)
                        {
                            int maxValue = -1;

                            switch (result.Data)
                            {
                                case Integer32 intVal:
                                    maxValue = intVal.ToInt32();
                                    break;
                                case Gauge32 gaugeVal:
                                    maxValue = (int)gaugeVal.ToUInt32();
                                    break;
                                case OctetString strVal:
                                    if (int.TryParse(strVal.ToString(), out int parsed))
                                        maxValue = parsed;
                                    break;
                            }

                            // Если максимум валидный (обычно > 0)
                            if (maxValue > 0)
                            {
                                foundColorTonerCount++;
                            }
                        }
                    }
                    catch
                    {
                        // Пропускаем ошибки
                    }
                }

                // Если нашли все 3 цветных тонера по максимумам
                if (foundColorTonerCount >= requiredColorTonerCount)
                {
                    return true;
                }
            }
            catch
            {
                // Пропускаем ошибки
            }

            try
            {
                List<string> foundCartridges = new List<string>();

                // Проверяем до 8 картриджей (обычно достаточно)
                for (int i = 1; i <= 8; i++)
                {
                    string oid = $".1.3.6.1.2.1.43.11.1.1.6.1.{i}";
                    try
                    {
                        var result = GetSNMPValue(ip, community, oid);
                        if (result?.Data is OctetString desc && desc.ToString().Length > 0)
                        {
                            string description = desc.ToString().ToLower();
                            foundCartridges.Add(description);
                        }
                    }
                    catch { break; }
                }
            }
            catch
            {
                // Пропускаем ошибки
            }

            // Если не выполнилось ни одно условие - считаем принтер чёрно-белым
            return false;
        }

        // Обновленный метод для получения уровня тонера с обработкой ошибок
        private int GetTonerLevel(string ip, string community, string oid)
        {
            try
            {
                var result = GetSNMPValue(ip, community, oid);
                if (result?.Data == null)
                {
                    return -1;
                }

                int tonerLevel;
                switch (result.Data)
                {
                    case Integer32 intVal:
                        tonerLevel = intVal.ToInt32();
                        break;
                    case Gauge32 gaugeVal:
                        tonerLevel = (int)gaugeVal.ToUInt32();
                        break;
                    case OctetString strVal:
                        if (int.TryParse(strVal.ToString(), out tonerLevel))
                            break;
                        return -1;
                    default:
                        return -1;
                }

                // Получаем максимум для расчета процента
                string maxOid = oid.Replace(".9.", ".8."); // Заменяем OID уровня на OID максимума
                int maxTonerLevel = GetMaxTonerLevel(ip, community, maxOid);

                if (maxTonerLevel > 0)
                {
                    double percentage = (double)tonerLevel / maxTonerLevel * 100;
                    tonerLevel = (int)Math.Round(percentage);
                }
                else
                {
                    // Не удалось получить максимум
                }

                tonerLevel = Math.Max(tonerLevel, 0);
                tonerLevel = Math.Min(tonerLevel, 100);

                return tonerLevel;
            }
            catch
            {
                return -1;
            }
        }
        // Обновление статуса принтера
        public void UpdatePrinterStatus(PrinterInfo printer)
        {
            try
            {
                // Проверяем, доступен ли принтер по сети
                bool isOnline = CheckPrinterOnline(printer.IpAddress);

                if (!isOnline)
                {
                    printer.PrinterStatus = "Недоступен";
                    return;
                }

                // Получаем детальный статус принтера через SNMP
                string detailedStatus = GetDetailedPrinterStatus(printer.IpAddress, printer.Community);

                if (!string.IsNullOrEmpty(detailedStatus))
                {
                    printer.PrinterStatus = detailedStatus;

                    // Если статус "Готов", проверяем дополнительные условия
                    if (detailedStatus == "Готов")
                    {
                        // Проверяем уровни тонера
                        if (printer.BlackToner >= 0 && printer.BlackToner < 10)
                        {
                            printer.PrinterStatus = "Низкий уровень черного тонера";
                        }
                        else if ((printer.CyanToner >= 0 && printer.CyanToner < 10) ||
                                 (printer.MagentaToner >= 0 && printer.MagentaToner < 10) ||
                                 (printer.YellowToner >= 0 && printer.YellowToner < 10))
                        {
                            printer.PrinterStatus = "Низкий уровень цветного тонера";
                        }
                        else if (printer.WasteTonerLevel > 90)
                        {
                            printer.PrinterStatus = "Бункер отработки заполнен";
                        }
                    }
                    return;
                }

                // Если не удалось получить детальный статус, проверяем уровни тонера
                if (printer.BlackToner >= 0 && printer.BlackToner < 10)
                {
                    printer.PrinterStatus = "Низкий уровень черного тонера";
                    return;
                }

                if ((printer.CyanToner >= 0 && printer.CyanToner < 10) ||
                    (printer.MagentaToner >= 0 && printer.MagentaToner < 10) ||
                    (printer.YellowToner >= 0 && printer.YellowToner < 10))
                {
                    printer.PrinterStatus = "Низкий уровень цветного тонера";
                    return;
                }

                // Проверяем бункер отработки
                if (printer.WasteTonerLevel > 90)
                {
                    printer.PrinterStatus = "Бункер отработки заполнен";
                    return;
                }

                printer.PrinterStatus = "Готов";
            }
            catch
            {
                printer.PrinterStatus = "Ошибка получения статуса";
            }
        }

        // Новый метод для получения детального статуса принтера
        // Новый метод для получения детального статуса принтера
        private string GetDetailedPrinterStatus(string ip, string community)
        {
            // Массив OID для проверки статуса
            string[] statusOids = new string[]
            {
        "1.3.6.1.2.1.25.3.5.1.1.1",     // hrPrinterStatus - HOST-RESOURCES-MIB
        "1.3.6.1.2.1.43.16.5.1.2.1.1", // prtChannelStatus - Printer MIB
        "1.3.6.1.2.1.43.18.1.1.8.1",   // prtAlertSeverityLevel
        "1.3.6.1.4.1.11.2.3.9.1.1.3.0" // HP specific status
            };

            try
            {
                // Пробуем получить статус через hrPrinterStatus
                var result = GetSNMPValue(ip, community, statusOids[0]);
                if (result?.Data is Integer32 statusValue)
                {
                    int statusCode = statusValue.ToInt32();
                    string status = GetHrPrinterStatusDescription(statusCode);
                    if (!string.IsNullOrEmpty(status))
                        return status;
                }
            }
            catch { /* Продолжаем */ }

            try
            {
                // Проверяем наличие ошибок через prtAlertTable (проверяем первые 10 записей)
                for (int i = 1; i <= 10; i++)
                {
                    string alertOid = $"1.3.6.1.2.1.43.18.1.1.5.1.{i}"; // prtAlertDescription
                    try
                    {
                        var alertResult = GetSNMPValue(ip, community, alertOid);
                        if (alertResult?.Data is OctetString alertDesc)
                        {
                            string alert = alertDesc.ToString().ToLower();

                            if (alert.Contains("jam") || alert.Contains("зажев") || alert.Contains("застрял"))
                                return "Зажевало бумагу";

                            if (alert.Contains("cover") || alert.Contains("крышк") || alert.Contains("open"))
                                return "Открыта крышка";

                            if (alert.Contains("paper") || alert.Contains("no paper") || alert.Contains("нет бумаги"))
                                return "Нет бумаги";

                            if (alert.Contains("toner") || alert.Contains("cartridge"))
                                return "Проблема с картриджем";

                            if (alert.Contains("waste") || alert.Contains("отработк"))
                                return "Требуется очистка бункера";
                        }
                    }
                    catch { /* Пропускаем ошибки отдельных OID */ }
                }
            }
            catch { /* Продолжаем */ }

            try
            {
                // Проверяем статус принтера через prtGeneralCurrentOperator (HP)
                var operatorResult = GetSNMPValue(ip, community, "1.3.6.1.4.1.11.2.3.9.1.1.3.0");
                if (operatorResult?.Data is OctetString operatorStr)
                {
                    string opStatus = operatorStr.ToString().ToLower();
                    if (opStatus.Contains("printing"))
                        return "Печатает";
                    if (opStatus.Contains("warming") || opStatus.Contains("warming up"))
                        return "Прогрев";
                    if (opStatus.Contains("standby") || opStatus.Contains("ready"))
                        return "Готов";
                    if (opStatus.Contains("idle"))
                        return "Ожидание";
                }
            }
            catch { 
                // Продолжаем
                   }

            return string.Empty;
        }

        // Описание статусов из HOST-RESOURCES-MIB
        private string GetHrPrinterStatusDescription(int statusCode)
        {
            switch (statusCode)
            {
                case 1: return "Другое";
                case 2: return "Неизвестно";
                case 3: return "Готов";
                case 4: return "Печатает";
                case 5: return "Прогрев";
                case 6: return "Остановлен";
                case 7: return "Выключен";
                default: return string.Empty;
            }
        }

        private void UpdateWasteTonerInfo(PrinterInfo printer)
        {
            printer.WasteTonerLevel = GetWasteTonerLevel(printer.IpAddress, printer.Community);
        }
        private void EditButton_Click(object sender, RoutedEventArgs e)
        {
            if (!_isEditMode)
            {
                // Вход в режим редактирования
                _isEditMode = true;
                _originalStatusText = tbStatus.Text ?? string.Empty;
                tbStatus.Text = "Режим редактирования: нажмите на карточку принтера для изменения";
                EditButton.Background = WpfMedia.Brushes.LightBlue;

                // Включаем обработку кликов по карточкам
                foreach (var item in printersItemsControl.Items)
                {
                    var container = printersItemsControl.ItemContainerGenerator.ContainerFromItem(item) as FrameworkElement;
                    if (container != null)
                    {
                        // Находим Border карточки
                        var border = FindVisualChild<Border>(container);
                        if (border != null)
                        {
                            border.Cursor = WpfInput.Cursors.Hand;
                            border.MouseLeftButtonDown += PrinterCard_MouseLeftButtonDown;
                        }
                    }
                }
            }
            else
            {
                // Выход из режима редактирования
                ExitEditMode();
            }
        }

        private void ExitEditMode()
        {
            try
            {
                _isEditMode = false;

                // Проверяем все объекты перед использованием
                if (tbStatus != null && _originalStatusText != null)
                {
                    tbStatus.Text = _originalStatusText;
                }

                if (EditButton != null)
                {
                    EditButton.Background = WpfMedia.Brushes.Transparent;
                }

                // ...
            }
            catch (NullReferenceException ex)
            {
                MessageBox.Show($"Ошибка в ExitEditMode: {ex.Message}\n{ex.StackTrace}");
            }
        }

        private void PrinterCard_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (!_isEditMode) return;

            if (sender is Border border)
            {
                // Получаем данные принтера из контекста карточки
                if (border.DataContext is PrinterInfo printer)
                {
                    // Открываем окно редактирования
                    var editWindow = new EditPrinterWindow(printer);
                    editWindow.Owner = this;

                    if (editWindow.ShowDialog() == true)
                    {
                        // Сохраняем изменения
                        SavePrinters();
                        printersItemsControl.Items.Refresh();
                        tbStatus.Text = $"Принтер '{printer.Name}' обновлен";
                    }

                    // Выходим из режима редактирования после изменения
                    ExitEditMode();
                }
            }
        }

        // Вспомогательный метод для поиска дочерних элементов
        private T FindVisualChild<T>(DependencyObject parent) where T : DependencyObject
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                if (child is T result)
                    return result;

                var descendant = FindVisualChild<T>(child);
                if (descendant != null)
                    return descendant;
            }
            return null;
        }

        // Обработчик кнопки удаления принтера
        private void DeletePrinter_Click(object sender, RoutedEventArgs e)
        {
            if (((FrameworkElement)sender).Tag is string ip)
            {
                var printer = Printers.FirstOrDefault(p => p.IpAddress == ip);
                if (printer != null)
                {
                    // Запрос подтверждения
                    var result = MessageBox.Show(
                        $"Вы уверены, что хотите удалить принтер '{printer.Name}' ({printer.IpAddress})?",
                        "Подтверждение удаления",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Question);
                    if (result == MessageBoxResult.Yes)
                    {
                        try
                        {
                            Printers.Remove(printer);
                            SavePrinters(); // Сохраняем изменения
                            tbStatus.Text = $"Принтер '{printer.Name}' удален";
                        }
                        catch (Exception ex)
                        {
                            MessageBox.Show($"Ошибка при удалении принтера: {ex.Message}");
                        }
                    }
                }
            }
        }

        // Добавьте эти методы в класс MainWindow

        private bool _isTelegramBotRunning = false;

        private async void Click_Button_Connect_Tg(object sender, RoutedEventArgs e)
        {
            if (!_isTelegramBotRunning)
            {
                // Запускаем бота
                TelegramBotService.BotStatusChanged += TelegramBot_StatusChanged;
                await TelegramBotService.StartBot(this);
            }
            else
            {
                // Останавливаем бота
                TelegramBotService.StopBot();
                TelegramBotService.BotStatusChanged -= TelegramBot_StatusChanged;
                _isTelegramBotRunning = false;
                
                // ManageTgBot.IsEnabled = false; // Раскомментируйте, если добавили этот элемент
            }
        }

        private void TelegramBot_StatusChanged(object sender, string status)
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                tbStatus.Text = status;

                if (TelegramBotService.IsBotRunning)
                {
                    _isTelegramBotRunning = true;
                   
                    // ManageTgBot.IsEnabled = true; // Раскомментируйте, если добавили этот элемент
                }
                else
                {
                    _isTelegramBotRunning = false;
                   // ConnectTg.Header = "Подключить телеграмм";
                    // ManageTgBot.IsEnabled = false; // Раскомментируйте, если добавили этот элемент
                }
            });
        }

        // Добавьте этот метод, если вы добавили пункт меню "Управление ботом"
        private void ManageTgBot_Click(object sender, RoutedEventArgs e)
        {
            if (!TelegramBotService.IsBotRunning)
            {
                MessageBox.Show("Бот не запущен. Сначала подключите Telegram.",
                    "Информация", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            int printerCount = Printers?.Count ?? 0;

            var message = $"🤖 *Управление Telegram ботом*\n\n" +
                $"✅ Бот запущен и работает\n" +
                $"📊 Отслеживается {printerCount} принтеров\n" +
                $"👥 Авторизованных пользователей: {GetAuthorizedUsersCount()}\n\n" +
                $"Команды бота:\n" +
                "/printers - Список принтеров\n" +
                "/status - Состояние всех принтеров\n" +
                "/low - Принтеры с низким тонером\n" +
                "/help - Помощь\n\n" +
                $"Для остановки бота нажмите 'Отключить телеграмм'";

            MessageBox.Show(message, "Управление ботом",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private int GetAuthorizedUsersCount()
        {
            // Так как _authorizedUsers приватный, можно добавить публичное свойство в TelegramBotService
            // или использовать рефлексию. Пока вернем 0
            return 0;
        }
        private int GetWasteTonerLevel(string ip, string community)
        {
            string[] wasteOids =
            {
                "1.3.6.1.2.1.43.11.1.1.9.1.5",
                "1.3.6.1.4.1.11.2.3.9.4.2.1.1.6.5.10.0",
                "1.3.6.1.4.1.367.3.2.1.2.24.5.1.5.1",
                "1.3.6.1.4.1.2435.2.3.9.4.2.1.5.5.8.0"
            };

            foreach (var oid in wasteOids)
            {
                try
                {
                    var result = GetSNMPValue(ip, community, oid);
                    if (result?.Data == null) continue;

                    int wasteLevel = result.Data switch
                    {
                        Integer32 intVal => intVal.ToInt32(),
                        Gauge32 gaugeVal => (int)gaugeVal.ToUInt32(),
                        OctetString strVal when int.TryParse(strVal.ToString(), out int level) => level,
                        _ => -1
                    };

                    if (wasteLevel >= 0)
                    {
                        int maxCapacity = GetWasteTonerMaxCapacity(ip, community);
                        if (maxCapacity > 0)
                        {
                            wasteLevel = (int)Math.Round((double)wasteLevel / maxCapacity * 100);
                        }

                        // Исправление: Math.Max принимает только 2 аргумента
                        wasteLevel = Math.Max(wasteLevel, 0);
                        wasteLevel = Math.Min(wasteLevel, 100);

                        return wasteLevel;
                    }
                }
                catch { /* Продолжаем пробовать другие OID */ }
            }

            return -1;
        }

        private int GetWasteTonerMaxCapacity(string ip, string community)
        {
            string[] maxCapacityOids =
            {
                "1.3.6.1.2.1.43.11.1.1.8.1.5",
                "1.3.6.1.4.1.11.2.3.9.4.2.1.1.6.5.11.0"
            };

            foreach (var oid in maxCapacityOids)
            {
                try
                {
                    var result = GetSNMPValue(ip, community, oid);
                    return result?.Data switch
                    {
                        Integer32 intVal => intVal.ToInt32(),
                        Gauge32 gaugeVal => (int)gaugeVal.ToUInt32(),
                        OctetString strVal when int.TryParse(strVal.ToString(), out int level) => level,
                        _ => 0
                    };
                }
                catch { /* Продолжаем пробовать */ }
            }

            return 0;
        }

        // Проверка доступности принтера через TCP порт 9100
        private bool CheckPrinterOnline(string ip)
        {
            try
            {
                using (var tcpClient = new TcpClient())
                {
                    var result = tcpClient.BeginConnect(ip, 9100, null, null);
                    var success = result.AsyncWaitHandle.WaitOne(TimeSpan.FromSeconds(2));
                    if (!success) return false;
                    tcpClient.EndConnect(result);
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }

        // Описание статуса принтера
        private string GetStatusDescription(int statusCode)
        {
            switch (statusCode)
            {
                case 1: return "Другое";
                case 2: return "Неизвестно";
                case 3: return "В сети";
                case 4: return "Печатает";
                case 5: return "Прогрев";
                default: return $"Неизвестный статус ({statusCode})";
            }
        }

        // SNMP-запрос
        private Variable GetSNMPValue(string ip, string community, string oid)
        {
            IPAddress address = IPAddress.Parse(ip);
            return Messenger.Get(
                VersionCode.V2,
                new IPEndPoint(address, 161),
                new OctetString(community),
                new List<Variable> { new Variable(new ObjectIdentifier(oid)) },
                3000
            )[0];
        }

        private void dgPrinters_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            // Обработчик события
        }

        // Метод для отображения первого каталога 
        private void ShowFirstCatalog()
        {
            var firstCatalogPrinters = Printers.Take(2).ToList();
            printersItemsControl.ItemsSource = firstCatalogPrinters;
            tbStatus.Text = "Отображен первый каталог (2 принтера)";
        }

        // Метод для отображения второго каталога 
        private void ShowSecondCatalog()
        {
            var secondCatalogPrinters = Printers.Skip(2).ToList();
            printersItemsControl.ItemsSource = secondCatalogPrinters;
            tbStatus.Text = "Отображен второй каталог";
        }

        private void FirstCatalog_Click(object sender, RoutedEventArgs e)
        {
            ShowFirstCatalog();
        }

        private void SecondCatalog_Click(object sender, RoutedEventArgs e)
        {
            ShowSecondCatalog();
        }

        // Обработчик кнопки "Все принтеры"
        private void ShowAllPrinters_Click(object sender, RoutedEventArgs e)
        {
            ShowAllPrinters();
        }

        private void Exit_Click(object sender, RoutedEventArgs e)
        {
            ExitApplication();
        }
        private void Update_Click(object sender, RoutedEventArgs e)
        {
            Process.Start("https://github.com/EGERC-YouTube/Meneger_Printers");
        }

        // Простой вариант выгрузки
        private void Unload_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Win32.SaveFileDialog saveDialog = new Win32.SaveFileDialog
                {
                    Title = "Сохранить список принтеров",
                    Filter = "JSON файлы (*.json)|*.json",
                    DefaultExt = ".json",
                    FileName = "printers",
                    InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Desktop)
                };

                if (saveDialog.ShowDialog() == true)
                {
                    // Сохраняем текущий список принтеров
                    string json = JsonSerializer.Serialize(Printers.ToList());
                    File.WriteAllText(saveDialog.FileName, json);

                    MessageBox.Show($"Список принтеров сохранен!\n{saveDialog.FileName}",
                                  "Успешно",
                                  MessageBoxButton.OK,
                                  MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка: {ex.Message}", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // Простой вариант загрузки
        private void Dowland_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Win32.OpenFileDialog openDialog = new Win32.OpenFileDialog
                {
                    Title = "Выберите файл со списком принтеров",
                    Filter = "JSON файлы (*.json)|*.json",
                    InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Desktop)
                };

                if (openDialog.ShowDialog() == true)
                {
                    string json = File.ReadAllText(openDialog.FileName);
                    var importedPrinters = JsonSerializer.Deserialize<List<PrinterInfo>>(json);

                    if (importedPrinters != null && importedPrinters.Any())
                    {
                        // Просто заменяем текущий список
                        Printers.Clear();
                        foreach (var printer in importedPrinters)
                        {
                            Printers.Add(printer);
                        }

                        SavePrinters();
                        printersItemsControl.Items.Refresh();

                        MessageBox.Show($"Загружено {importedPrinters.Count} принтеров",
                                      "Успешно",
                                      MessageBoxButton.OK,
                                      MessageBoxImage.Information);
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка: {ex.Message}", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void DobavitYstr_Click(object sender, RoutedEventArgs e)
        {
            Window2 a = new Window2();
            a.Show();
        }

        private void Click_Filtr(object sender, RoutedEventArgs e)
        {
            if (_isFilterExpanded)
            {
                _isFilterExpanded = false;
            }
            else
            {
                _isFilterExpanded = true;
            }
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            // Получаем сохраненный режим выхода
            string exitMode = GetExitMode();

            switch (exitMode)
            {
                case "Сворачивать в трей":
                    e.Cancel = true;
                    MinimizeToTray();
                    break;

                case "Спрашивать перед выходом":
                    var result = MessageBox.Show(
                        "Вы хотите перевести программу в фоновый режим или завершить работу?\n\n" +
                        "Да - свернуть в фон\n" +
                        "Нет - завершить программу\n" +
                        "Отмена - остаться в программе",
                        "Менеджер принтеров",
                        MessageBoxButton.YesNoCancel,
                        MessageBoxImage.Question);

                    if (result == MessageBoxResult.Yes)
                    {
                        e.Cancel = true;
                        MinimizeToTray();
                    }
                    else if (result == MessageBoxResult.No)
                    {
                        ExitApplication();
                    }
                    else
                    {
                        e.Cancel = true;
                    }
                    break;

                case "Завершать работу":
                default:
                    ExitApplication();
                    break;
            }
        }

        // Метод для получения режима выхода из реестра
        private string GetExitMode()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\PrinterManager"))
                {
                    if (key != null)
                    {
                        object value = key.GetValue("ExitMode");
                        if (value != null)
                        {
                            return value.ToString();
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Ошибка чтения режима выхода: {ex.Message}");
            }

            return "Спрашивать перед выходом"; // Значение по умолчанию
        }

        private void Fon_Click(object sender, RoutedEventArgs e)
        {
            //base.OnClosing(e);
            ExitOrNot form = new ExitOrNot();
            form.Show();
        }
        private void Click_Button_Options(object sender, RoutedEventArgs e)
        {
            Options opt = new Options();
            opt.Owner = this; // Устанавливаем главное окно как владельца
            opt.ShowDialog();

            // После закрытия окна настроек обновляем таймер и проверяем автозагрузку
            RefreshAutoUpdateTimer();

            // Обновляем статус автозагрузки в строке состояния
            UpdateStartupStatus();
        }

        private void UpdateStartupStatus()
        {
            try
            {
                bool isInStartup = CheckIfInStartup();
                string startupStatus = isInStartup ? "Автозагрузка: ВКЛ" : "Автозагрузка: ВЫКЛ";

                // Обновляем статусную строку
                if (tbStatus != null && !string.IsNullOrEmpty(tbStatus.Text))
                {
                    // Добавляем информацию об автозагрузке, если её ещё нет
                    if (!tbStatus.Text.Contains("Автозагрузка"))
                    {
                        tbStatus.Text += $" | {startupStatus}";
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Ошибка проверки автозагрузки: {ex.Message}");
            }
        }

        // Проверка, добавлена ли программа в автозагрузку
        private bool CheckIfInStartup()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Run"))
                {
                    if (key != null)
                    {
                        object value = key.GetValue("PrinterManager");
                        return value != null;
                    }
                }
            }
            catch { }

            return false;
        }

        private void ShowAllPrinters()
        {
            _isColorFilterActive = false;
            _isMonochromeFilterActive = false;

            if (printersItemsControl.ItemsSource is ICollectionView view)
            {
                view.Filter = null;
            }

            printersItemsControl.ItemsSource = Printers;
        }

        private Dictionary<string, bool> _printerColorCache = new Dictionary<string, bool>();

        private void ApplyPrinterFilter()
        {
            if (printersItemsControl?.ItemsSource == null) return;

            var collectionView = CollectionViewSource.GetDefaultView(printersItemsControl.ItemsSource);
            if (collectionView != null)
            {
                collectionView.Filter = obj =>
                {
                    if (obj is PrinterInfo printer)
                    {
                        if (!_isColorFilterActive && !_isMonochromeFilterActive)
                            return true;

                        bool isColorPrinter = GetPrinterColorType(printer);

                        if (_isColorFilterActive)
                            return isColorPrinter;
                        else if (_isMonochromeFilterActive)
                            return !isColorPrinter;
                    }
                    return false;
                };
            }
        }

        private bool GetPrinterColorType(PrinterInfo printer)
        {
            string cacheKey = $"{printer.IpAddress}_{printer.Community}";

            if (_printerColorCache.ContainsKey(cacheKey))
                return _printerColorCache[cacheKey];

            bool isColor = DeterminePrinterColorType(printer);
            _printerColorCache[cacheKey] = isColor;

            return isColor;
        }

        private bool DeterminePrinterColorType(PrinterInfo printer)
        {
            // Метод 1: Проверка по уже загруженным тонерам
            bool hasColorTonerData = printer.CyanToner >= 0 || printer.MagentaToner >= 0 || printer.YellowToner >= 0;

            if (hasColorTonerData)
                return true;

            // Метод 2: Проверка по OID цветных картриджей
            return CheckColorCartridgeOids(printer);
        }

        private bool CheckColorCartridgeOids(PrinterInfo printer)
        {
            string[] colorCartridgeOids = {
                "1.3.6.1.2.1.43.11.1.1.6.1.2", // Cyan cartridge
                "1.3.6.1.2.1.43.11.1.1.6.1.3", // Yellow cartridge  
                "1.3.6.1.2.1.43.11.1.1.6.1.4", // Magenta cartridge
            };

            foreach (var oid in colorCartridgeOids)
            {
                try
                {
                    var result = GetSNMPValue(printer.IpAddress, printer.Community, oid);
                    if (result?.Data != null && !(result.Data is OctetString octet && octet.ToBytes().Length == 0))
                    {
                        // Если получили валидные данные по цветному картриджу
                        return true;
                    }
                }
                catch
                {
                    continue;
                }
            }
            return false;
        }

        // Также обновите методы показа групп принтеров
        private void ShowGroupPrinters(PrinterGroup group)
        {
            if (_isEditMode)
            {
                ExitEditMode();
            }
            // Сбрасываем фильтры при переключении на группу
            _isColorFilterActive = false;
            _isMonochromeFilterActive = false;

            var groupPrinters = new ObservableCollection<PrinterInfo>(group.Printers);
            printersItemsControl.ItemsSource = groupPrinters;
            ApplyPrinterFilter(); // Применяем фильтр (который сейчас сброшен)
            tbStatus.Text = $"Отображена группа '{group.Name}' ({group.PrinterCount} принтеров)";

            // Автоматически скрываем панель выбора каталога после выбора
            KatalodButton.Visibility = Visibility.Collapsed;
            _isCatalogExpanded = false;
            KatalogText.Text = "Каталог";
        }

        public void RefreshFilter()
        {
            ApplyPrinterFilter();
        }

        private void Status_Click(object sender, RoutedEventArgs e)
        {
            string status;

            if (System.Net.NetworkInformation.NetworkInterface.GetIsNetworkAvailable())
            {
                // Дополнительная проверка на доступность сервера или принтера
                status = "В сети";
            }
            else
            {
                status = "Нет сети";
            }

            // Проверка принтера, если сеть есть
            if (status == "В сети")
            {
                try
                {
                    bool hasPrinter = System.Drawing.Printing.PrinterSettings.InstalledPrinters.Count > 0;
                    if (hasPrinter)
                    {
                        status += "\nПринтеры настроены";
                    }
                    else
                    {
                        status += "\nПринтеры не найдены";
                    }
                }
                catch
                {
                    status += "\nОшибка проверки принтеров";
                }
            }

            MessageBox.Show(status, "Статус программы", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void Spravka_Click(object sender, RoutedEventArgs e)
        {
            MessageBox.Show("📖 Руководство пользователя\r\n1. Первый запуск\r\nНажмите \"Добавить устройство\"\r\n\r\nВведите IP-адрес принтера\r\n\r\nУкажите community string (по умолчанию \"public\")\r\n\r\nНажмите \"Добавить\"\r\n\r\n2. Работа с карточками\r\n🔄 Обновить: Получить актуальные данные с принтера\r\n\r\n✏️ Редактировать: Изменить параметры принтера (удерживайте Ctrl+клик)\r\n\r\n🗑️ Удалить: Удалить принтер из списка\r\n\r\n📋 Подробнее: Подробная информация о принтере\r\n\r\n3. Режимы работы\r\nОбычный режим: Просмотр состояния принтеров\r\n\r\nРежим редактирования: Для изменения параметров нескольких принтеров\r\n\r\nРежим каталога: Просмотр принтеров по группам\r\n\r\n4. Решение проблем\r\nПроблема: \"Не удается получить данные\"\r\nРешение:\r\n\r\nПроверьте подключение к сети\r\n\r\nУбедитесь, что SNMP включен на принтере\r\n\r\nПроверьте правильность community string\r\n\r\nПроблема: \"Не отображаются цветные тонеры\"\r\nРешение: Некоторые принтеры не поддерживают мониторинг цветных картриджей через SNMP");
        }

        private void Programm_Click(object sender, RoutedEventArgs e)
        {
            MessageBox.Show("Менеджер принтеров v1.0\r\n\r\nПрограмма для централизованного мониторинга и управления сетевыми принтерами.\r\n\r\nВозможности:\r\n• Отображение состояния всех сетевых принтеров\r\n• Мониторинг уровней тонера (черный и цветные)\r\n• Отслеживание заполнения бункера отработанного тонера\r\n• Проверка доступности принтеров\r\n• Экспорт данных о состоянии\r\n\r\nТехнологии:\r\n• WPF для интерфейса пользователя\r\n• SNMP протокол для взаимодействия с принтерами\r\n• JSON для хранения конфигурации\r\n\r\nРазработчик: КОНЦЕРН ГРАНИТ\r\nВерсия: 1.0.0\r\nДата сборки: 12.12.2025");
        }

        // Обновленный метод для обновления всех карточек
        private void Button_Click_Obnova(object sender, RoutedEventArgs e)
        {
            try
            {
                foreach (var printer in Printers)
                {
                    UpdatePrinterData(printer);
                }
                printersItemsControl.Items.Refresh();
                tbStatus.Text = "Все принтеры обновлены";
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка при обновлении всех принтеров: {ex.Message}");
            }
        }

        private void Ostanovka_Click(object sender, RoutedEventArgs e)
        {
            ExitApplication();
        }

        private void MenuItem_Click(object sender, RoutedEventArgs e)
        {

        }
    }

    public class StringToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is string str)
            {
                return string.IsNullOrEmpty(str) ? Visibility.Collapsed : Visibility.Visible;
            }
            return Visibility.Collapsed;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    // Класс PrinterInfo
    public class PrinterInfo : INotifyPropertyChanged
    {
        private int _wasteTonerLevel = 0;
        private int _blackToner;
        private string _printerStatus = "Неизвестно";

        private int _cyanToner = -1;
        private int _magentaToner = -1;
        private int _yellowToner = -1;

        public int CyanToner
        {
            get => _cyanToner;
            set
            {
                _cyanToner = value;
                OnPropertyChanged(nameof(CyanToner));
                OnPropertyChanged(nameof(CyanTonerDisplay));
                OnPropertyChanged(nameof(ShowCyanToner));
            }
        }

        public int MagentaToner
        {
            get => _magentaToner;
            set
            {
                _magentaToner = value;
                OnPropertyChanged(nameof(MagentaToner));
                OnPropertyChanged(nameof(MagentaTonerDisplay));
                OnPropertyChanged(nameof(ShowMagentaToner));
            }
        }

        public int YellowToner
        {
            get => _yellowToner;
            set
            {
                _yellowToner = value;
                OnPropertyChanged(nameof(YellowToner));
                OnPropertyChanged(nameof(YellowTonerDisplay));
                OnPropertyChanged(nameof(ShowYellowToner));
            }
        }

        // свойства для отображения
        public string CyanTonerDisplay => FormatTonerLevel(_cyanToner);
        public string MagentaTonerDisplay => FormatTonerLevel(_magentaToner);
        public string YellowTonerDisplay => FormatTonerLevel(_yellowToner);

        // свойства для видимости
        public bool ShowCyanToner => _cyanToner >= 0;
        public bool ShowMagentaToner => _magentaToner >= 0;
        public bool ShowYellowToner => _yellowToner >= 0;

        // Если нужно скрывать все цветные тонеры как группу
        public bool ShowAnyColorToner => _cyanToner >= 0 || _magentaToner >= 0 || _yellowToner >= 0;

        public string Name { get; set; }
        public string IpAddress { get; set; }
        public string Model { get; set; }
        public string Community { get; set; }

        public int BlackToner
        {
            get => _blackToner;
            set
            {
                _blackToner = value;
                OnPropertyChanged(nameof(BlackToner));
            }
        }

        public int WasteTonerLevel
        {
            get => _wasteTonerLevel;
            set { _wasteTonerLevel = value; OnPropertyChanged(nameof(WasteTonerLevel)); OnPropertyChanged(nameof(WasteTonerLevelDisplay)); }
        }

        public string WasteTonerStatus => FormatBunkerLevel2(_wasteTonerLevel);
        public string WasteTonerLevelDisplay => FormatBunkerLevel(_wasteTonerLevel);

        public string PrinterStatus
        {
            get => _printerStatus;
            set
            {
                _printerStatus = value;
                OnPropertyChanged(nameof(PrinterStatus));
            }
        }


        public event PropertyChangedEventHandler PropertyChanged;

        protected virtual void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        // ИЗМЕНЕННЫЙ МЕТОД FormatTonerLevel
        private string FormatTonerLevel(int level)
        {
            // Если уровень -1 или меньше - возвращаем пустую строку
            if (level < 0) return string.Empty;
            return $"{level}%";
        }

        private string FormatBunkerLevel(int level)
        {
            if (level < 0) return "Нету";
            return $"{level}%";
        }

        private string FormatBunkerLevel2(int level)
        {
            if (level < 100) return "ОК";
            return $"{level}%";
        }
    }
    public class WidthToColumnsConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is double width)
            {
                // Карточка имеет ширину 280px + отступы
                if (width > 1200) return 4;
                if (width > 900) return 3;
                if (width > 600) return 2;
                return 1;
            }
            return 1;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
   

}