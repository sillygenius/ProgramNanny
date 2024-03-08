using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;

namespace Robim.Execution.Test
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();
        }

        private void OnButtonTest_Click(object sender, RoutedEventArgs e)
        {
            
            Robim.Device.DeviceManager deviceManager = new Device.DeviceManager();
            Robim.Device.Robot.Robot robot = new Device.Robot.Robot();
            robot.DeviceCommonData.ConnectionInfo = new Data.Device.ConnectionInfo
            {
                Address = "172.32.1.147",
                Port = 7000,
            };
            robot.Name = "robot";
            robot.ID = 1;
            var dd = robot.DeviceData;
            dd.Brand = "kuka";
            dd.Model = "kr210";
            dd.ExAxisCount = 1;
            dd.JointCount = 6;
            dd.UrdfFile = "JingHang.urdf";
            dd.OriginPosition.AddRange(new double[] { -42.16, -137, 134.56, 88.85, 55.92, -83.66, -4504.34 });
            dd.StartPosition.AddRange(new double[] { -42.16, -137, 134.56, 88.85, 55.92, -83.66, -4504.34 });
            dd.BaseNum = 15;
            dd.ToolNum = 15;
            dd.SignalTable.AddRange(new Robim.Data.Device.NamePair[]
            {
                new Data.Device.NamePair{ Name = "cut_status", Value="DI15"},
                new Data.Device.NamePair{ Name = "cut_power", Value="DO16"},
                new Data.Device.NamePair{ Name = "cut_status", Value="DI15"},
                new Data.Device.NamePair{ Name = "laser_dis", Value="laser_data_real"},
                new Data.Device.NamePair{ Name = "laser_start_vision", Value="DO6"},
                new Data.Device.NamePair{ Name = "laser_end_vision", Value="DO7"},
            });


            Robim.Device.PLC.PLC plc = new Device.PLC.PLC();
            plc.ID = 2;
            plc.Name = "plc";
            plc.DeviceCommonData.ConnectionInfo = new Data.Device.ConnectionInfo
            {
                Address = "opc.tcp://192.168.2.117:53530/OPCUA/SimulationServer",
            };


            deviceManager.AddDevice(robot);
            deviceManager.AddDevice(plc);

            deviceManager.SaveConfigFile(@"f:\device_cfg.json");
        }
    }
}