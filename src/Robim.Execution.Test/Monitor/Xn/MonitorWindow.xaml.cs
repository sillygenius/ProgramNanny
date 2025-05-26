using Robim.Execution.ProfileCutting;
using System;
using System.Collections.Generic;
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
using Colors = System.Windows.Media.Colors;
namespace Robim.Execution.Monitor
{
    /// <summary>
    /// Interaction logic for MonitorWindow.xaml
    /// </summary>
    public partial class MonitorWindow : Window
    {
        public MonitorWindow()
        {
            InitializeComponent();
            NestWorkflow.Instance.SingalChanged += NestWorkflow_SingalChanged;
        }

        private void NestWorkflow_SingalChanged(object? sender, NestWorkflow.Singal e)
        {
            switch (e.State)
            {
                case NestWorkflow.SignalState.Disable:
                    signal1.LightColor = Colors.Gray;
                    break;
                case NestWorkflow.SignalState.On:
                    signal1.LightColor = Colors.Green;
                    break;
                case NestWorkflow.SignalState.Off:
                    signal1.LightColor = Colors.Red;
                    break;
            }
            signal1.LightText.Text = e.Message;
            signal1.LastUpdatedTime = e.LastUpdateTime.ToString("t");
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            Hide();
        }

        private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            this.DragMove();
        }
    }
}
