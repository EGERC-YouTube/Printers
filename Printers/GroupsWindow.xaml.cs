using System.Collections.ObjectModel;
using System.Windows;

namespace PrinterManager
{
    public partial class GroupsWindow : Window
    {
        public GroupsWindow(ObservableCollection<PrinterGroup> groups)
        {
            InitializeComponent();
            lvGroups.ItemsSource = groups;
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}