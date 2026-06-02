using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Text.Json.Serialization;

namespace PrinterManager
{
    public class PrinterGroup : INotifyPropertyChanged
    {
        private string _name;
        private ObservableCollection<PrinterInfo> _printers;

        public string Name
        {
            get => _name;
            set
            {
                _name = value;
                OnPropertyChanged(nameof(Name));
            }
        }

        // Добавляем атрибут для игнорирования циклических ссылок при сериализации
        [JsonIgnore]
        public ObservableCollection<PrinterInfo> Printers
        {
            get => _printers;
            set
            {
                _printers = value;
                OnPropertyChanged(nameof(Printers));
                OnPropertyChanged(nameof(PrinterCount));
                OnPropertyChanged(nameof(PrintersString));
            }
        }

        // Свойство для сериализации только необходимых данных принтеров
        public List<PrinterInfo> PrintersForSerialization
        {
            get => Printers?.ToList() ?? new List<PrinterInfo>();
            set
            {
                if (value != null)
                {
                    Printers = new ObservableCollection<PrinterInfo>(value);
                }
            }
        }

        [JsonIgnore]
        public int PrinterCount => Printers?.Count ?? 0;

        [JsonIgnore]
        public string PrintersString
        {
            get
            {
                if (Printers == null || Printers.Count == 0)
                    return "Нет принтеров";

                var printerNames = Printers.Select(p => $"{p.Name} ({p.IpAddress})").ToList();
                return string.Join(", ", printerNames);
            }
        }

        public PrinterGroup()
        {
            Printers = new ObservableCollection<PrinterInfo>();
        }

        public event PropertyChangedEventHandler PropertyChanged;

        protected virtual void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}