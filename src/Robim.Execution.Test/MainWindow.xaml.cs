using RDPC = Robim.Data.Process.Cutting;
using System.Diagnostics;
using System.Reflection.Emit;
using System.Reflection;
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
using Microsoft.Extensions.DependencyInjection;
using Robim.Data;
using Robim.Data.Device;
using System.Windows.Threading;
using Robim.Execution.Workflow;
using Microsoft.Win32;
using Robim.Execution.ProfileCutting;
using Robim.Data.Process.Cutting;
using Opc.Ua.Bindings;
using System.IO;
using log4net;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using log4net.DateFormatter;

namespace Robim.Execution.Test
{

    public class 工单解析
    {
        public string 工单号;
        public float 型材宽度;
        public float 型材宽度误差范围;
        public float 型材高度;
        public float 型材高度误差范围;
        public float 型材长度;
        public float 型材长度误差范围;
        public int 零件数量;
    }

    // 自定义 TextWriter 以将控制台输出重定向到文本框
    public class ControlWriter : TextWriter
    {
        private TextBox _output;

        public ControlWriter(TextBox output)
        {
            _output = output;
        }

        public override void Write(char value)
        {
            base.Write(value);
            _output.Dispatcher.Invoke(() => _output.AppendText(value.ToString()));
        }

        public override Encoding Encoding
        {
            get { return Encoding.ASCII; }
        }
    }

    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        [DllImport("kernel32.dll")]
        private static extern bool AllocConsole();

        Robim.Service.CommonServer commonServer_ = new Service.CommonServer();
        Robim.Execution.ProfileCutting.CuttingProcessTestService cuttingProcessTestService_ = new ProfileCutting.CuttingProcessTestService();

        NestWorkflow NestWorkflow = new NestWorkflow();
        public ILog Logger { get; set; }

        public MainWindow()
        {
            InitializeComponent();
            // 注册 GB2312 编码提供程序
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            // 将控制台输出重定向到文本框
            //Console.SetOut(new ControlWriter(ConsoleTextBox));
            AllocConsole();

            log4net.Config.XmlConfigurator.Configure(File.OpenRead("log4net.config"));
            Logger = log4net.LogManager.GetLogger("Test");
            //Logger = log4net.LogManager.GetLogger("");

            Logger.Info("Execution Test ....");
            //Console.WriteLine("Execution Test ...");

            NestWorkflow.Logger = new Log4NetLoggerAdapter(Logger);
            NestWorkflow.Logger.LogInformation("NestWorkflow.Logger.LogInformation");

            NestWorkflow.CurPartChanged += (object? sender, EventArgs e) =>
            {
                txtCurPartIndex.Text = $"{(NestWorkflow.CurPartIndex+1).ToString()}/{NestWorkflow.PartCount}";
            };
            NestWorkflow.CurMacroChanged += (object? sender, EventArgs e) =>
            {
                txtCurMacroIndex.Text = $"{(NestWorkflow.CurMacroIndex+1).ToString()}/{NestWorkflow.CurPartMacroCount}";
            };
            NestWorkflow.StateChanged += (object? sender, EventArgs e) => { txtState.Text = NestWorkflow.State.ToString(); };

            NestWorkflow.MacroWorkflow.StateChanged += (object? sender, EventArgs e) =>
            {
                btnMacroNextAction.Content = NestWorkflow.MacroWorkflow.NextAction == 0 ? "无next" : "Next-> " + NestWorkflow.MacroWorkflow.NextAction.ToString();
            };

            MacroWorkflow.StateChanged += (object? sender, EventArgs e) =>
            {
                txtMacroState.Text = MacroWorkflow.State.ToString();
            };
            MacroWorkflow.SubStateChanged += (object? sender, EventArgs e) =>
            {
                txtMacroSubState.Text = MacroWorkflow.SubState.ToString();
                txtMacroAction.Text = MacroWorkflow.CurrentActivity?.ActionType.ToString();
            };

            //bool i1 = typeof(Robim.Data.Process.Process).IsAssignableTo(typeof(Google.Protobuf.IMessage));
            //bool i2 = typeof(Robim.Data.Process.Process).IsAssignableFrom(typeof(Google.Protobuf.IMessage));
            //bool i3 = typeof(Robim.Data.Process.Process).IsAssignableTo(typeof(Robim.Device.IDevice));
            //int a = 0;

            ////Robim.Service.CommonServer commonServer = new Service.CommonServer();
            ////Robim.Execution.ProfileCutting.CuttingProcessClient cuttingProcessClient = new ProfileCutting.CuttingProcessClient();
            ////commonServer.AdvertiseInterface<Process.Cutting.ICuttingService, Robim.Execution.ProfileCutting.CuttingProcessClient>(cuttingProcessClient);

            //commonServer_.AdvertiseInterface<Process.Cutting.ICuttingService> (cuttingProcessTestService_);

            //commonServer_.Start(9527);
        }



        Robim.Device.PLC.PLC plc = null;
        private void OnButtonOPC_Test_Click(object sender, RoutedEventArgs e)
        {
            var s = new 工单解析()
            {
                工单号 = "abc123XXX",
                型材宽度 = 100,
                型材宽度误差范围 = 10,
                型材高度 = 10,
                型材高度误差范围 = 1,
                型材长度 = 1000,
                型材长度误差范围 = 10,
                零件数量 = 5
            };

            plc = new Device.PLC.PLC()
            {
                Address = "opc.tcp://192.168.5.10:4840",
            };

            bool success = plc.Connect();
            success = plc.WriteStruct("ns=3;s=\"RobimCut_Communication\".\"PC-PLC\".\"工单信息\"[0]", s);
            plc.Subscribe("ns=3;s=\"RobimCut_Communication\".\"PC-PLC\".\"工单信息\"[0].\"工单号\"");
            plc.OnSubscription += Plc_OnSubscription;
        }

        private void Plc_OnSubscription(string key, string nodeId, object newValue)
        {
            //Dispatcher.CurrentDispatcher()
            this.Dispatcher.Invoke(new Action(() => {
                TextValue.Text = newValue.ToString();
            }));
            
        }

        private void OnButtonTest_Click(object sender, RoutedEventArgs e)
        {
            //this.MouseEnter
            Robim.Device.DeviceManager deviceManager = new Device.DeviceManager();
            //Robim.Device.Robot.Robot robot = new Device.Robot.SimRobot();
            Robim.Device.Robot.Robot robot = new Device.Robot.ProfileCuttingRobot();
            robot.DeviceCommonData.ConnectionInfo = new Data.Device.ConnectionInfo
            {
                //Address = "172.32.1.147",
                //Address = "127.0.0.1",
                Address = "192.168.5.16",
                Port = 7000,
                Account = "anonymous",
                Password = "",
            };
            robot.Name = "robot";
            robot.ID = 1;
            var dd = robot.DeviceData;
            //dd.Brand = "kuka";
            dd.Brand = "fanuc";
            dd.Model = "kr210";
            dd.ExAxisCount = 1;
            dd.JointCount = 6;
            dd.UrdfFile = "cfg/JingHang.urdf";
            dd.ToolFile = "cfg/tool.json";
            dd.PlanParamFile = "cfg/PlanParam.json";
            dd.StartJointState = new Data.Process.JointState
            {
                Position =
                {
                    10.611,
                    -53.5276,
                    -55.2949,
                    -19.6341,
                    49.034,
                    28.0392,
                    -7000
                }
            };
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
            //dd.ControlMode = Data.Device.Robot.Types.ControlMode.OfflineProgramming;
            dd.ControlMode = Data.Device.Robot.Types.ControlMode.DirectControl;
            // 规划相关参数
            dd.UToolNum = "1";
            dd.UFrameNum = "1";
            dd.ToolPRAddr = 1;
            dd.FramePRAddr = 1;
            dd.UploadProtocal = "FTP";
            dd.UploadDir = "md:\\";
            dd.JointGroups.AddRange(new Data.Device.Robot.Types.JointGroup[]
            {
                new Data.Device.Robot.Types.JointGroup
                {
                    GroupId = 1,
                    Unit = "deg",
                    Joints = {
                        new Data.Device.Robot.Types.Joint{ Name="J1", Type=0, Index=0 },
                        new Data.Device.Robot.Types.Joint{ Name="J2", Type=0, Index=1 },
                        new Data.Device.Robot.Types.Joint{ Name="J3", Type=0, Index=2 },
                        new Data.Device.Robot.Types.Joint{ Name="J4", Type=0, Index=3 },
                        new Data.Device.Robot.Types.Joint{ Name="J5", Type=0, Index=4 },
                        new Data.Device.Robot.Types.Joint{ Name="J6", Type=0, Index=5 },
                    },
                },
                new Data.Device.Robot.Types.JointGroup
                {
                    GroupId = 2,
                    Unit = "mm",
                    Joints = {
                        new Data.Device.Robot.Types.Joint{ Name="J1", Type=1, Index=0 },
                    }
                }
            });



            Robim.Device.PLC.PLC plc = new Device.PLC.PLC();
            plc.ID = 2;
            plc.Name = "plc";
            plc.DeviceCommonData.ConnectionInfo = new Data.Device.ConnectionInfo
            {
                Address = "opc.tcp://192.168.2.117:53530/OPCUA/SimulationServer",
            };

            //this.MouseDown
            deviceManager.AddDevice(robot);
            deviceManager.AddDevice(plc);

            //deviceManager.SaveConfigFile(@"f:\device_cfg.json");
            string cfgFile = @"cfg\DeviceManager.json";
            deviceManager.SaveConfigFile(cfgFile);
            MessageBox.Show($"{cfgFile} saved");
        }



        private async void OnButtonTestService_Click(object sender, RoutedEventArgs e)
        {
            var client = new Robim.Execution.ProfileCutting.CuttingProcessClient("localhost", 7979);
            string nestFile = @"F:\src\robim\web_cam\src\Robim.WebCam.Web\Dump\CuttingProcessClient\GetNestGeomeryAsync_in_240403_120117.json";
            Robim.Data.Process.Cutting.Nest nest = Robim.Data.Utility.FromJsonFile<Robim.Data.Process.Cutting.Nest>(nestFile);
            var retNest = await client.GetNestGeomeryAsync(nest);

            retNest.ToJsonFile("GetNestGeomeryAsyncRet.json");


            //var client = Robim.Service.InterfaceClient<Process.Cutting.ICuttingService>.CreateClient(
            //    "127.0.0.1", 9527);
            //bool isConnected = client.IsConnected();

            //var client = Robim.Service.InterfaceClient<Process.Cutting.ICuttingService>.CreateClient();
            ////bool isConnected = client.IsConnected();


            //Process.Cutting.ICuttingService iClient = client as Process.Cutting.ICuttingService;
            ////Process.Cutting.ICuttingService iClient = GetInterface<Process.Cutting.ICuttingService>();
            //RDPC.Nest nest = new RDPC.Nest();

            //try
            //{
            //    RDPC.Nest retNest = iClient.GenerateCuttingProcess(nest);
            //    string jsonStr = retNest.ToString();
            //}
            //catch (Exception ex)
            //{
            //    //Debug.WriteLine($"{isConnected}_{ex.ToString()}");
            //    Debug.WriteLine($"{ex.ToString()}");
            //}


        }

        Robim.Execution.ProfileCutting.MacroWorkflow MacroWorkflow
        {
            get
            {
                return NestWorkflow.MacroWorkflow;
            }
        }
        private async void Button_Macro_Test_Click(object sender, RoutedEventArgs e)
        {
            Button btn = (Button)sender;
            string caption = btn.Content as string;

            if (NestWorkflow == null)
                return;

            //MacroWorkflow.

            ActivityResult activityResult = null;
            switch (caption)
            {
                case "工艺生成":
                    activityResult = await NestWorkflow.ProcessGeneration((NestContext)NestWorkflow.Context);
                    break;
                case "抬起压辊":
                    activityResult = await MacroWorkflow.RunAsync(ProfileCutting.Actions.UpPressureRoller);
                    break;
                case "推料":
                    activityResult = await MacroWorkflow.RunAsync(ProfileCutting.Actions.PushToCuttingPosition);
                    break;
                case "压辊下压":
                    activityResult = await MacroWorkflow.RunAsync(ProfileCutting.Actions.DownPressureRoller);
                    break;
                case "压辊补偿":
                    activityResult = await MacroWorkflow.RunAsync(ProfileCutting.Actions.PressureRollerCompensation);
                    break;
                case "点激光测量":
                    activityResult = await MacroWorkflow.RunAsync(ProfileCutting.Actions.MeasureLaserPoint);
                    break;
                case "靠近":
                    activityResult = await MacroWorkflow.RunAsync(ProfileCutting.Actions.ApproachArm);
                    break;
                case "切割":
                    activityResult = await MacroWorkflow.RunAsync(ProfileCutting.Actions.Cut);
                    break;
                default:
                    break;
            }
        }

        private void OnButtonSelectNestFile(object sender, RoutedEventArgs e)
        {
            OpenFileDialog ofd = new OpenFileDialog()
            {
                Title = "选择文件",
                FileName = string.Empty,
                FilterIndex = 1,
                RestoreDirectory = true,
                DefaultExt = "",
                Filter = "Nest文件(*.nest)|*.nest|JSON文件(*.json)|*.json|所有文件(*.*)|*.*",
            };
            if (ofd.ShowDialog() == true)
            {
                txtNestFile.Text = ofd.FileName;
                OnButtonLoadNest(sender, e);
            }
        }
        private void OnButtonLoadNest(object sender, RoutedEventArgs e)
        {
            Nest nest = Robim.Data.Utility.FromJsonFile<Nest>(txtNestFile.Text);
            NestWorkflow.Nest = nest;
            //Robim.Data.Process.Process proc1 = Robim.Data.Utility.FromJsonFile<Robim.Data.Process.Process>(@"D:\Download\macroL.json");
            //Robim.Data.Process.Process proc2 = Robim.Data.Utility.FromJsonFile<Robim.Data.Process.Process>(@"D:\Download\macroR.json");
            //nest.Parts[0].LeftMacro.PlannedProcess = proc2;
            //nest.Parts[0].RightMacro.PlannedProcess = proc1;
            //nest.ToJsonFile("nest_planned.json", true);
        }

        private void OnButtonSaveNest(object sender, RoutedEventArgs e)
        {
            SaveFileDialog sfd = new SaveFileDialog()
            {
                Title = "选择文件",
                FileName = txtNestFile.Text,
                FilterIndex = 1,
                RestoreDirectory = true,
                DefaultExt = "",
                Filter = "Nest文件(*.nest)|*.nest|JSON文件(*.json)|*.json|所有文件(*.*)|*.*",
                OverwritePrompt = true,
            };
            if (sfd.ShowDialog() != true)
            {
                return;
            }

            NestWorkflow.Nest.ToJsonFile(sfd.FileName, true);
        }

        private async void OnButtonDoNext(object sender, RoutedEventArgs e)
        {
            await NestWorkflow.NextAsync();
        }

        private async void Button_Macro_Next_Click(object sender, RoutedEventArgs e)
        {
            await MacroWorkflow.NextAsync();
        }

        private async void OnButtonRun(object sender, RoutedEventArgs e)
        {
            await NestWorkflow.RunAsync();
        }

        private void OnButtonLoadUrdf(object sender, RoutedEventArgs e)
        {
            NestWorkflow.Executor.CutRobot.LoadPlanner();
        }

        private void OnButtonPlan(object sender, RoutedEventArgs e)
        {
            var nest = NestWorkflow.Executor.CutRobot.Planner.Plan(NestWorkflow.Nest);
        }

        private void OnButtonNextMacro(object sender, RoutedEventArgs e)
        {
            NestWorkflow.CurMacroIndex += 1;
        }

        private void OnButtonPrevMacro(object sender, RoutedEventArgs e)
        {
            NestWorkflow.CurMacroIndex -= 1;
        }

        private void OnButtonPrevPart(object sender, RoutedEventArgs e)
        {
            NestWorkflow.CurPartIndex += 1;
        }

        private void OnButtonNextPart(object sender, RoutedEventArgs e)
        {
            NestWorkflow.CurPartIndex -= 1;
        }

        private void OnButtonAssymbleNest_Click(object sender, RoutedEventArgs e)
        {
            if(null == NestWorkflow.Nest)
            {
                MessageBox.Show("先加载Nest");
                return;
            }

            OpenFileDialog ofd = new OpenFileDialog()
            {
                Title = "(1)选择左端宏的Process文件",
                FileName = string.Empty,
                FilterIndex = 1,
                RestoreDirectory = true,
                DefaultExt = "",
                Filter = "JSON文件(*.json)|*.json|所有文件(*.*)|*.*",
            };
            if (ofd.ShowDialog() != true)
            {
                //txtNestFile.Text = ofd.FileName;
                //OnButtonLoadNest(sender, e);
                return;
            }
            Robim.Data.Process.Process proc1 = Robim.Data.Utility.FromJsonFile<Robim.Data.Process.Process>(ofd.FileName);

            ofd.FileName = "";
            ofd.Title = Title = "(2)选择右端宏的Process文件";
            if (ofd.ShowDialog() != true)
            {
                return;
            }
            Robim.Data.Process.Process proc2 = Robim.Data.Utility.FromJsonFile<Robim.Data.Process.Process>(ofd.FileName);

            SaveFileDialog sfd = new SaveFileDialog()
            {
                Title = "(3)选择保存的Nest文件",
                FileName = string.Empty,
                FilterIndex = 1,
                RestoreDirectory = true,
                DefaultExt = "",
                Filter = "JSON文件(*.json)|*.json|所有文件(*.*)|*.*",
            };
            string nestFileName = System.IO.Path.GetFileName(txtNestFile.Text);
            nestFileName = System.IO.Path.GetFileNameWithoutExtension(nestFileName)+ "_2.json";
            var filePath = System.IO.Path.GetDirectoryName(txtNestFile.Text);
            sfd.FileName = System.IO.Path.Combine(filePath, nestFileName);
            if (sfd.ShowDialog() != true)
            {
                return;
            }
            Nest nest = NestWorkflow.Nest;
            nest.Parts[0].LeftMacro.PlannedProcess = proc2;
            nest.Parts[0].RightMacro.PlannedProcess = proc1;
            nest.ToJsonFile(sfd.FileName, true);

            //Nest nest = Robim.Data.Utility.FromJsonFile<Nest>(ofd.FileName);
            //NestWorkflow.Nest = nest;
            ////Robim.Data.Process.Process proc1 = Robim.Data.Utility.FromJsonFile<Robim.Data.Process.Process>(@"D:\Download\macroL.json");
            //Robim.Data.Process.Process proc2 = Robim.Data.Utility.FromJsonFile<Robim.Data.Process.Process>(@"D:\Download\macroR.json");
            //nest.Parts[0].LeftMacro.PlannedProcess = proc2;
            //nest.Parts[0].RightMacro.PlannedProcess = proc1;
            //nest.ToJsonFile("nest_planned.json", true);
        }


    }
}