using System;
using System.Collections.Generic;
using System.ComponentModel;
using PrinterManager;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace ChekPrinters
{
    /// <summary>
    /// Логика взаимодействия для ExitOrNot.xaml
    /// </summary>
    public partial class ExitOrNot : Window
    {
        public ExitOrNot()
        {
            InitializeComponent();
        }

        private void ButtonYes_Click(object sender, RoutedEventArgs e)
        {
            this.Hide();
            // 3. Показываем иконку в трее
            //MyTrayIcon.Visibility = Visibility.Visible;
        }

        private void ButtonNo_Click(object sender, RoutedEventArgs e)
        {
            Application.Current.Shutdown();
        }

        private void ButtonCancel_Click(object sender, RoutedEventArgs e)
        {
            
            this.Close();
        }

        private void TrayIcon_TrayLeftMouseDown(object sender, RoutedEventArgs e)
        {
            // Показываем окно
            this.Show();
            // Возвращаем ему нормальный размер (на случай, если оно было свернуто)
            this.WindowState = WindowState.Normal;
            // Прячем иконку в трее, так как окно снова активно
            //MyTrayIcon.Visibility = Visibility.Collapsed;
        }
    }
}
