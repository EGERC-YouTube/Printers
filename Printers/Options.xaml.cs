using System;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace ChekPrinters
{
    public partial class Options : Window
    {
        private const string REGISTRY_PATH = @"SOFTWARE\PrinterManager";
        private const string STARTUP_REGISTRY_PATH = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
        private const string APP_NAME = "PrinterManager";

        // Флаг для игнорирования событий при загрузке
        private bool _isLoading = true;

        // Флаг, показывающий, что настройки были изменены
        private bool _hasChanges = false;

        public Options()
        {
            InitializeComponent();

            // Загружаем сохранённые настройки
            LoadSettings();

            // Снимаем флаг загрузки
            _isLoading = false;

            // Сбрасываем флаг изменений
            _hasChanges = false;
        }

        
        private void LoadSettings()
        {
            try
            {
                // Загружаем состояние автозагрузки
                bool isStartupEnabled = GetRegistryValue("RunOnStartup", false);
                ToggleStartup.IsChecked = isStartupEnabled;

                // Загружаем режим выхода
                string exitMode = GetRegistryValue("ExitMode", "Спрашивать перед выходом");

                // Выбираем нужный элемент в ComboBox
                foreach (ComboBoxItem item in List_Vi.Items)
                {
                    if (item.Content.ToString() == exitMode)
                    {
                        List_Vi.SelectedItem = item;
                        break;
                    }
                }

                // Загружаем значение слайдера (интервал обновления в минутах)
                int updateInterval = GetRegistryValue("UpdateInterval", 30);
                AutoUpdateSlider.Value = updateInterval;

                // Обновляем текст с текущим значением
                UpdateSliderText(updateInterval);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Ошибка загрузки настроек: {ex.Message}");
                ToggleStartup.IsChecked = false;
                AutoUpdateSlider.Value = 30;
            }
        }

        /// <summary>
        /// Кнопка сохранения настроек
        /// </summary>
        private void Button_Click(object sender, RoutedEventArgs e)
        {
            if (SaveSettings())
            {
                _hasChanges = false;
            }
        }

        /// <summary>
        /// Сохраняет все настройки в реестр
        /// </summary>
        private bool SaveSettings()
        {
            try
            {
                // Сохраняем состояние переключателя автозагрузки
                bool isStartupEnabled = ToggleStartup.IsChecked == true;
                SetRegistryValue("RunOnStartup", isStartupEnabled);

                // Сохраняем режим выхода
                if (List_Vi.SelectedItem is ComboBoxItem selectedItem)
                {
                    string exitMode = selectedItem.Content.ToString();
                    SetRegistryValue("ExitMode", exitMode);
                }

                // Сохраняем значение слайдера (интервал обновления)
                int updateInterval = (int)AutoUpdateSlider.Value;
                SetRegistryValue("UpdateInterval", updateInterval);

                // Управляем автозагрузкой Windows
                if (isStartupEnabled)
                {
                    AddToStartup();
                }
                else
                {
                    RemoveFromStartup();
                }

                System.Diagnostics.Debug.WriteLine("Настройки успешно сохранены");
                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка сохранения настроек:\n{ex.Message}",
                              "Ошибка",
                              MessageBoxButton.OK,
                              MessageBoxImage.Error);
                return false;
            }
        }

        /// <summary>
        /// Изменение значения слайдера
        /// </summary>
        private void Slider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            // Игнорируем событие при загрузке
            if (_isLoading)
                return;

            int minutes = (int)e.NewValue;
            UpdateSliderText(minutes);

            // Отмечаем, что настройки были изменены
            _hasChanges = true;

            System.Diagnostics.Debug.WriteLine($"Интервал обновления изменён: {minutes} мин. (не сохранено)");
        }

        /// <summary>
        /// Обновляет текст рядом со слайдером
        /// </summary>
        private void UpdateSliderText(int minutes)
        {
            if (minutes == 1)
            {
                SliderValueText.Text = "1 минута";
            }
            else if (minutes >= 2 && minutes <= 4)
            {
                SliderValueText.Text = $"{minutes} минуты";
            }
            else
            {
                SliderValueText.Text = $"{minutes} минут";
            }
        }

        /// <summary>
        /// Изменение переключателя автозагрузки
        /// </summary>
        private void ToggleStartup_Checked(object sender, RoutedEventArgs e)
        {
            if (_isLoading)
                return;

            _hasChanges = true;
            System.Diagnostics.Debug.WriteLine("Переключатель включен (не сохранено)");
        }

        private void ToggleStartup_Unchecked(object sender, RoutedEventArgs e)
        {
            if (_isLoading)
                return;

            _hasChanges = true;
            System.Diagnostics.Debug.WriteLine("Переключатель выключен (не сохранено)");
        }

       
        private void List_Vibora_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isLoading || !IsLoaded)
                return;

            if (List_Vi.SelectedItem is ComboBoxItem selectedItem)
            {
                string selectedMode = selectedItem.Content.ToString();
                _hasChanges = true;
                System.Diagnostics.Debug.WriteLine($"Выбран режим выхода: {selectedMode} (не сохранено)");
            }
        }

        private T GetRegistryValue<T>(string valueName, T defaultValue)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(REGISTRY_PATH))
                {
                    if (key != null)
                    {
                        object value = key.GetValue(valueName);
                        if (value != null)
                        {
                            return (T)Convert.ChangeType(value, typeof(T));
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Ошибка чтения реестра: {ex.Message}");
            }

            return defaultValue;
        }

        /// <summary>
        /// Записывает значение в реестр
        /// </summary>
        private void SetRegistryValue(string valueName, object value)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(REGISTRY_PATH))
                {
                    if (key != null)
                    {
                        key.SetValue(valueName, value);
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Ошибка записи в реестр: {ex.Message}");
                throw;
            }
        }

        /// <summary>
        /// Добавляет программу в автозагрузку
        /// </summary>
        private void AddToStartup()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(STARTUP_REGISTRY_PATH, true))
                {
                    if (key != null)
                    {
                        string appPath = System.Reflection.Assembly.GetExecutingAssembly().Location;

                        // Если запускается из Visual Studio, используем путь к .exe
                        if (appPath.EndsWith(".dll"))
                        {
                            appPath = appPath.Replace(".dll", ".exe");
                        }

                        key.SetValue(APP_NAME, $"\"{appPath}\"");
                        System.Diagnostics.Debug.WriteLine("Программа добавлена в автозагрузку");
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Не удалось добавить в автозагрузку: {ex.Message}\n\n" +
                              "Возможно, требуются права администратора.",
                              "Ошибка",
                              MessageBoxButton.OK,
                              MessageBoxImage.Error);

                // Возвращаем переключатель в исходное состояние
                _isLoading = true;
                ToggleStartup.IsChecked = false;
                _isLoading = false;
                throw;
            }
        }

        /// <summary>
        /// Убирает программу из автозагрузки
        /// </summary>
        private void RemoveFromStartup()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(STARTUP_REGISTRY_PATH, true))
                {
                    if (key != null)
                    {
                        key.DeleteValue(APP_NAME, false);
                        System.Diagnostics.Debug.WriteLine("Программа удалена из автозагрузки");
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Ошибка удаления из автозагрузки: {ex.Message}");
            }
        }

        /// <summary>
        /// Проверяет, добавлена ли программа в автозагрузку
        /// </summary>
        public bool CheckIfInStartup()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(STARTUP_REGISTRY_PATH))
                {
                    if (key != null)
                    {
                        object value = key.GetValue(APP_NAME);
                        return value != null;
                    }
                }
            }
            catch { }

            return false;
        }

        
        public int GetUpdateInterval()
        {
            return (int)AutoUpdateSlider.Value;
        }

        
        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            base.OnClosing(e);

            // Если есть несохранённые изменения, спрашиваем пользователя
            if (_hasChanges)
            {
                MessageBoxResult result = MessageBox.Show(
                    "У вас есть несохранённые изменения. Сохранить перед выходом?",
                    "Несохранённые изменения",
                    MessageBoxButton.YesNoCancel,
                    MessageBoxImage.Question);

                if (result == MessageBoxResult.Yes)
                {
                    // Сохраняем и закрываем
                    if (!SaveSettings())
                    {
                        // Если сохранение не удалось, отменяем закрытие
                        e.Cancel = true;
                    }
                }
                else if (result == MessageBoxResult.Cancel)
                {
                    // Отменяем закрытие
                    e.Cancel = true;
                }
                // Если No - просто закрываем без сохранения
            }
        }
    }
}