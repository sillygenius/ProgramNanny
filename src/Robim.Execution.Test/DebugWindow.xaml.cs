using log4net;
using Microsoft.Extensions.Logging;
using Microsoft.Win32;
using Robim.Data;
using Robim.Data.Process.Cutting;
using Robim.Device;
using Robim.Execution.ProfileCutting;
using Robim.Execution.Workflow;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms.Integration;
using System.Windows.Interop;
using Button = System.Windows.Controls.Button;
using MessageBox = System.Windows.MessageBox;
using OpenFileDialog = Microsoft.Win32.OpenFileDialog;
using RDP = Robim.Data.Process;
using SaveFileDialog = Microsoft.Win32.SaveFileDialog;
using TextBox = System.Windows.Controls.TextBox;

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
    /// Interaction logic for DebugWindow.xaml
    /// </summary>
    public partial class DebugWindow : Window
    {
        [DllImport("kernel32.dll")]
        private static extern bool AllocConsole();

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr GetConsoleWindow();

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SetParent(IntPtr hWndChild, IntPtr hWndNewParent);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool MoveWindow(IntPtr hWnd, int X, int Y, int nWidth, int nHeight, bool bRepaint);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr GetParent(IntPtr hWnd);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll")]
        private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll", SetLastError = true)]
        static extern bool EnumWindows(EnumWindowsProc enumFunc, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)]
        static extern uint GetWindowThreadProcessId(IntPtr hWnd, out int processId);

        // 定义GetConsoleTitle函数
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern uint GetConsoleTitle(StringBuilder lpConsoleTitle, uint nSize);

        // 定义SetConsoleTitle函数
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern bool SetConsoleTitle(string lpConsoleTitle);

        [DllImport("user32.dll")]
        private static extern IntPtr FindWindow(string lpClassName, string lpWindowName);
        
        [DllImport("kernel32.dll")]
        public static extern uint GetLastError();

        // Delegate to define the callback function for EnumWindows
        delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        // ShowWindow function declaration
        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        // Constants for ShowWindow
        public const int SW_HIDE = 0;
        public const int SW_SHOWNORMAL = 1;
        public const int SW_SHOWMINIMIZED = 2;
        public const int SW_SHOWMAXIMIZED = 3;
        public const int SW_SHOWNOACTIVATE = 4;
        public const int SW_RESTORE = 9;
        public const int SW_SHOWDEFAULT = 10;


        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_WINDOWEDGE = 0x00000100;
        private const int WS_CAPTION = 0x00C00000;
        private const int WS_THICKFRAME = 0x00040000;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOZORDER = 0x0004;
        private const uint SWP_NOREDRAW = 0x0008;
        private const uint SWP_NOACTIVATE = 0x0010;
        private const uint SWP_FRAMECHANGED = 0x0020;

        Robim.Service.CommonServer commonServer_ = new Service.CommonServer();
        Robim.Execution.ProfileCutting.CuttingProcessTestService cuttingProcessTestService_ = new ProfileCutting.CuttingProcessTestService();

        NestWorkflow NestWorkflow = NestWorkflow.Instance;
        public ILog Logger { get; set; }

        public DebugWindow()
        {
            InitializeComponent();
            //SetConsole();


            log4net.Config.XmlConfigurator.Configure(File.OpenRead("log4net.config"));
            Logger = log4net.LogManager.GetLogger("Test");
            //Logger = log4net.LogManager.GetLogger("");

            Logger.Info("Execution Test ....");
            //Console.WriteLine("Execution Test ...");

            NestWorkflow.Logger = new Log4NetLoggerAdapter(Logger);
            NestWorkflow.Logger.LogInformation("NestWorkflow.Logger.LogInformation");

            NestWorkflow.CurPartChanged += (object? sender, EventArgs e) =>
            {
                txtCurPartIndex.Text = $"{(NestWorkflow.CurPartIndex + 1).ToString()}/{NestWorkflow.PartCount}";
            };
            NestWorkflow.CurMacroChanged += (object? sender, EventArgs e) =>
            {
                txtCurMacroIndex.Text = $"{(NestWorkflow.CurMacroIndex + 1).ToString()}/{NestWorkflow.CurPartMacroCount}";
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

        static IntPtr FindConsoleWnd(int targetProcessId)
        {
            // 要查询的进程ID
            //int targetProcessId = System.Diagnostics.Process.GetCurrentProcess().Id;

            // 存储找到的Windows Terminal窗口
            List<IntPtr> terminalWindows = new List<IntPtr>();

            // 枚举所有顶层窗口
            EnumWindows((hWnd, _) =>
            {
                // 获取窗口的进程ID
                GetWindowThreadProcessId(hWnd, out int processId);

                // 检查进程ID是否匹配
                if (processId == (uint)targetProcessId)
                {
                    // 检查窗口是否是Windows Terminal
                    if (IsTerminalWindow(hWnd))
                    {
                        terminalWindows.Add(hWnd);
                    }
                }
                return true; // 继续枚举
            }, IntPtr.Zero);

            // 输出找到的Windows Terminal窗口
            foreach (var windowHandle in terminalWindows)
            {
                Console.WriteLine($"找到Windows Terminal窗口的句柄: {windowHandle}");
            }

            if (terminalWindows.Count > 0)
                return terminalWindows[0];

            return 0;
        }


        // 辅助函数，用于检查窗口是否是Windows Terminal
        static bool IsTerminalWindow(IntPtr hWnd)
        {
            // 获取窗口的类名
            const int classNameSize = 256;
            StringBuilder className = new StringBuilder(classNameSize);

            // P/Invoke declaration for GetClassName function
            [DllImport("user32.dll", SetLastError = true)]
            static extern int GetClassName(IntPtr hWnd, StringBuilder className, int classNameSize);

            GetClassName(hWnd, className, classNameSize);

            Console.WriteLine($"className= {className}");
            // 检查类名是否匹配"WindowsTerminal"
            return className.ToString().Equals("PseudoConsoleWindow", StringComparison.OrdinalIgnoreCase);
        }


        void SetConsole()
        {
            // 注册 GB2312 编码提供程序
            //Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            // 将控制台输出重定向到文本框
            //Console.SetOut(new ControlWriter(ConsoleTextBox));
            //AllocConsole();
            //Console.SetOut(TextWriter.Synchronized(new StreamWriter(Console.OpenStandardOutput(), Encoding.UTF8) { AutoFlush = true }));
            //Console.SetError(TextWriter.Synchronized(new StreamWriter(Console.OpenStandardError(), Encoding.UTF8) { AutoFlush = true }));
            // 获取当前控制台窗口句柄
            IntPtr consoleHandle = GetConsoleWindow();
            uint errorCode = 0;
            bool bret = ShowWindow(consoleHandle, SW_SHOWNORMAL);
            //if (!bret)
            {
                errorCode = GetLastError();
                Console.WriteLine($"ShowWindow ErrorCode = {errorCode}");


                StringBuilder buffer = new StringBuilder(256);
                GetConsoleTitle(buffer, 256);
                string consoleTitle = @"Robim Debug Toooools";
                SetConsoleTitle(consoleTitle);

                IntPtr consoleHandle2 = FindWindow(null, consoleTitle);
                if (consoleHandle2 != IntPtr.Zero)
                    consoleHandle = consoleHandle2;
            }

            //IntPtr consoleParentHandle = GetParent(consoleHandle);

                //GetWindowThreadProcessId(consoleHandle, out int processId);
                //int targetProcessId = System.Diagnostics.Process.GetCurrentProcess().Id;
                //targetProcessId = processId;
                //consoleParentHandle = FindConsoleWnd(targetProcessId);
                //if(consoleParentHandle != null)
                //    consoleHandle = consoleParentHandle;
            if (consoleHandle != IntPtr.Zero)
            {
                System.Windows.Forms.Panel panel = (System.Windows.Forms.Panel)consoleForm.Child;
                if (panel  == null)
                {
                    // 创建一个Panel作为容器
                    panel = new System.Windows.Forms.Panel
                    {
                        Dock = System.Windows.Forms.DockStyle.Fill
                    };
                    consoleForm.Child = panel;
                }

                // 将控制台窗口嵌入到Panel中
                IntPtr panelHandle = panel.Handle;
                nint nrer = SetParent(consoleHandle, panelHandle);
                errorCode = GetLastError();
                Console.WriteLine($"SetParent ErrorCode = {errorCode}"); 

                // 调整控制台窗口的大小和位置
                bool brer = MoveWindow(consoleHandle, 0, 0, panel.Width, panel.Height, false);

                // 如果Panel大小改变，同步调整控制台窗口的大小和位置
                panel.SizeChanged += (s, args) =>
                {
                    MoveWindow(consoleHandle, 0, 0, panel.Width, panel.Height, false);
                };

                // 获取当前窗口的扩展样式
                int exStyle = GetWindowLong(consoleHandle, GWL_EXSTYLE);

                // 移除WS_EX_WINDOWEDGE样式，使窗口不可移动
                exStyle &= ~(WS_EX_WINDOWEDGE | WS_CAPTION | WS_THICKFRAME);

                // 设置新的扩展样式
                //SetWindowLong(consoleHandle, GWL_EXSTYLE, exStyle);

                // 刷新窗口以应用新的样式（可选）
                //SetWindowPos(consoleHandle, IntPtr.Zero, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_NOREDRAW | SWP_NOACTIVATE | SWP_FRAMECHANGED);


            }
            else
            {
                MessageBox.Show("控制台窗口句柄未找到。");
            }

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
            this.Dispatcher.Invoke(new Action(() =>
            {
                TextValue.Text = newValue.ToString();
            }));

        }

        private void OnButtonTest_Click(object sender, RoutedEventArgs e)
        {
            //this.MouseEnter
            string cfgFile = @"cfg\DeviceManager.json";
            DeviceManager.SaveExampleConfigFile(cfgFile);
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
                case "整个宏切割":
                    activityResult = await MacroWorkflow.RunAsync(ProfileCutting.Actions.FullMacroCut);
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
                Filter = "Nest文件(*.nest;*.json)|*.nest;*.json|JSON文件(*.json)|*.json|所有文件(*.*)|*.*",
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
            NestWorkflow.Executor.CutRobot.ReloadPlannerParam();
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
            NestWorkflow.CurPartIndex -= 1;
        }

        private void OnButtonNextPart(object sender, RoutedEventArgs e)
        {
            NestWorkflow.CurPartIndex += 1;
        }

        private void OnButtonAssymbleNest_Click(object sender, RoutedEventArgs e)
        {
            if (null == NestWorkflow.Nest)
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
            nestFileName = System.IO.Path.GetFileNameWithoutExtension(nestFileName) + "_2.json";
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

        private void OnButtonExecuteTest(object sender, RoutedEventArgs e)
        {
            var robot = NestWorkflow.Executor.CutRobot;



            //RDP.JointState jointState = robot.RpRobotInterface.GetJointState();
            //jointState.Position[1] = jointState.Position[1] + 10;
            ////robot.MoveJoint(jointState);

            //// 69.86, -80.69, 83.32, -67.68, 98.07, -137.05, -1200
            //jointState.Position.Clear();
            //jointState.Position.AddRange(new double[] { 69.86, -80.69, 83.32, -67.68, 98.07, -137.05, -1200 });
            ////robot.MoveJoint(jointState);

            string arm_move_line_json = """
                {
                  "type": "line",
                  "target_point": [
                    {
                      "positions": [],
                      "pose": {
                        "position": {
                          "x": 1454.999999901762,
                          "y": -318.74171285251066,
                          "z": 1007.8469755775272
                        },
                        "orientation": {
                          "x": 0.5436020274491189,
                          "y": 0.5436020271285068,
                          "z": 0.4522132639011212,
                          "w": -0.4522132636344065
                        }
                      },
                      "velocity": 100,
                      "external_axis": [
                        -3123.2289856079574
                      ],
                      "external_velocity": []
                    },
                    {
                      "positions": [],
                      "pose": {
                        "position": {
                          "x": 1454.9999999017623,
                          "y": -318.74171285251197,
                          "z": 917.8469755775272
                        },
                        "orientation": {
                          "x": 0.5436020274491188,
                          "y": 0.5436020271285068,
                          "z": 0.4522132639011211,
                          "w": -0.45221326363440656
                        }
                      },
                      "velocity": 100,
                      "external_axis": [
                        -3123.2289856079574
                      ],
                      "external_velocity": []
                    }
                  ],
                  "angle": 0,
                  "velocity": 0,
                  "tools": {
                    "position": {
                      "x": -41,
                      "y": -1,
                      "z": 411.00000000000006
                    },
                    "orientation": {
                      "x": -0.37062901526765435,
                      "y": -0.019491591663191355,
                      "z": 0.9285758705059184,
                      "w": -0.0010313148599262903
                    }
                  },
                  "refSys": {
                    "position": {
                      "x": 1690.0008631917985,
                      "y": 70,
                      "z": -684.9937922817896
                    },
                    "orientation": {
                      "x": 0,
                      "y": -0.7071080798594739,
                      "z": 0,
                      "w": 0.7071054825112362
                    }
                  },
                  "tool_sys": 0,
                  "execute": false
                }
                
                """;

            RDP.ArmExecutionData armExecutionData = Robim.Data.Utility.FromJson<RDP.ArmExecutionData>(arm_move_line_json);
            robot.RpRobotInterface.Move(armExecutionData);

            //var procMoveLine = new RDP.Proc

        }

        private void OnButtonArmHome(object sender, RoutedEventArgs e)
        {
            var robot = NestWorkflow.Executor.CutRobot;

            robot.RunScript("RP_HOME");
            return;


            //NestWorkflow.FeedNestRequest = () =>
            //{

            //    return new Nest();
            //}; ;

        }

        private async void OnButtonWritePlcNestInfo(object sender, RoutedEventArgs e)
        {
            await NestWorkflow.WritePlcNestInfoAsync(null);
        }

        private void OnButtonEmbedConsole(object sender, RoutedEventArgs e)
        {
            SetConsole();
        }
    }
}