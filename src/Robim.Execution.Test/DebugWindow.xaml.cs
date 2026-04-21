using HelixToolkit.Wpf.SharpDX;
using Microsoft.Extensions.Logging;
using Robim.Data;
using Robim.Data.Process;
using Robim.Data.Process.Cutting;
using Robim.Device.Plasma;
using Robim.Device.PLC;
using Robim.Execution.Monitor;
using Robim.Execution.Planner;
using Robim.Execution.ProfileCutting;
using Robim.Execution.Test.Monitor.zhongyuan_a;
using Robim.Execution.Workflow;
using RP.Common.Config;
using RP.Log;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Button = System.Windows.Controls.Button;
using File = System.IO.File;
using ILogger = RP.Log.ILogger;
using ILoggerHost = RP.Log.ILoggerHost;
using MessageBox = System.Windows.MessageBox;
using OpenFileDialog = Microsoft.Win32.OpenFileDialog;
using RDP = Robim.Data.Process;
using SaveFileDialog = Microsoft.Win32.SaveFileDialog;
using TextBox = System.Windows.Controls.TextBox;

namespace Robim.Execution.Test
{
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
    public partial class DebugWindow : Window, ILoggerHost
    {
        private const string StopPlanFlagFileName = "stop_plan.flag";
        private const string UseSprayPlanFileName = "use_spray_plan.flag";

        Robim.Execution.Monitor.MonitorWindow MonitorWindow = new Robim.Execution.Monitor.MonitorWindow();
        public MonitorForm MonitorForm
        {
            get
            {
                return MonitorForm.MonitorFormInstance;
            }
        }

        public MainWindow_zya MainWindow_zya
        {
            get
            {
                return MainWindow_zya.MainWindow_zyaInstance;
            }
        }

        Robim.Service.CommonServer commonServer_ = new Service.CommonServer();
        Robim.Execution.ProfileCutting.CuttingProcessTestService cuttingProcessTestService_ = new ProfileCutting.CuttingProcessTestService();
        Robim.Data.DumpHelper DumpHelper = new Data.DumpHelper(@"Dump/Debug");
        public NestWorkflow NestWorkflow
        {
            get
            {
                return NestWorkflow.Instance;

            }
            //set
            //{

            //}
        }

        public ILogger Logger { get; set; } = RP.Log.LogManager.GetLogger(typeof(DebugWindow));

        // 窗口加载时同步真实状态
        public bool IsPlanAccEnabled => PlanConfigFileHelper.ReadUseNestPlan();
        public bool IsForceComputeEnabled => PlanConfigFileHelper.ReadForceRecalc();

        public DebugWindow(string title)
            : this()
        {
            ConsoleTitle = title;
            //Title = title;
        }
        public DebugWindow()
        {
            InitializeComponent();
            cbStopPlan.IsChecked = File.Exists(GetStopPlanFlagFilePath());
            cbUseSprayPlan.IsChecked = File.Exists(GetUseSprayPlanFilePath());

            //MonitorWindow.IsVisibleChanged += MonitorWindow_IsVisibleChanged;

            // 创建一个Panel作为容器
            var panel = new System.Windows.Forms.Panel
            {
                Dock = System.Windows.Forms.DockStyle.Fill
            };
            consoleForm.Child = panel;

            // 注册 GB2312 编码提供程序
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            string logCfgFile = "log4net.config";
            if (NestWorkflow.GetLogger() == null && File.Exists(logCfgFile))
            {
                var fsCfgFile = File.OpenRead(logCfgFile);
                log4net.Config.XmlConfigurator.Configure(fsCfgFile);
                var logger = log4net.LogManager.GetLogger("Test");
                //Logger = log4net.LogManager.GetLogger("");

                logger.Info("Execution Test ....");
                ////Console.WriteLine("Execution Test ...");
                //((ILoggerHost)this).Logger = new Robim.Logging.Log4NetLoggerAdapter(logger);
                //NestWorkflow.SetLogger(((ILoggerHost)this).Logger);
                ////NestWorkflow.Logger = new Log4NetLoggerAdapter(Logger);
                //NestWorkflow.Logger = Logger;
                //NestWorkflow.Logger.LogInformation("NestWorkflow.Logger.LogInformation");
            }

            txtConfigName.Text = NestWorkflow.ConfigName;
            cmbConfigName.Text = NestWorkflow.ConfigName;

            if(!string.IsNullOrEmpty(NestWorkflow.Config.ProjectName))
            {
                txtConfigName.Text = NestWorkflow.Config.ProjectName;
            }

            UpdateIconForSprayConfig(txtConfigName.Text);

            cbEnableFlyingStart.IsChecked = NestWorkflow.EnableFlyingStart;

            NestWorkflow.NestChanged += (object? sender, EventArgs e) =>
            {
                Dispatcher.Invoke(() =>
                {
                    txtNestName.Text = $"{NestWorkflow.Nest?.SerialNumber}";
                    txtNestName.ToolTip = txtNestName.Text;
                });
            };
            NestWorkflow.CurPartChanged += (object? sender, EventArgs e) =>
            {
                Dispatcher.Invoke(() =>
                {
                    txtCurPartIndex.Text = $"{(NestWorkflow.CurPartIndex + 1).ToString()}/{NestWorkflow.PartCount}";
                });
            };
            NestWorkflow.CurMacroChanged += (object? sender, EventArgs e) =>
            {
                Dispatcher.Invoke(() =>
                {
                    txtCurMacroIndex.Text = $"{(NestWorkflow.CurMacroIndex + 1).ToString()}/{NestWorkflow.CurPartMacroCount}";
                    txtMacroType.Text = $"类型: {NestWorkflow.PartWorkflow.MacroWorkflow.Macro.Position}";

                    //cbLaserNoArmAction.IsChecked = NestWorkflow.IsFirstMacro | NestWorkflow.IsLastMacro;

                });
            };
            NestWorkflow.StateChanged += (object? sender, EventArgs e) =>
            {
                Dispatcher.Invoke(() =>
                {
                    txtState.Text = NestWorkflow.State.ToString();
                });
            };

            NestWorkflow.PartWorkflow.MacroWorkflow.StateChanged += (object? sender, EventArgs e) =>
            {
                Dispatcher.Invoke(() =>
                {
                    btnMacroNextAction.Content = NestWorkflow.PartWorkflow.MacroWorkflow.NextAction == 0 ? "无next" : "Next-> " + NestWorkflow.PartWorkflow.MacroWorkflow.NextAction.ToString();
                });
            };

            MacroWorkflow.StateChanged += (object? sender, EventArgs e) =>
            {
                Dispatcher.Invoke(() =>
                {
                    txtMacroState.Text = MacroWorkflow.State.ToString();
                });
            };
            MacroWorkflow.SubStateChanged += (object? sender, EventArgs e) =>
            {
                Dispatcher.Invoke(() =>
                {
                    txtMacroSubState.Text = MacroWorkflow.SubState.ToString();
                    txtMacroAction.Text = MacroWorkflow.CurrentActivity?.ActionType.ToString();
                });
            };

            NestWorkflow.NestSprayWorkflow.NestChanged += (object? sender, EventArgs e) =>
            {
                Dispatcher.Invoke(() =>
                {
                    txtSprayNestName.Text = $"{NestWorkflow.NestSprayWorkflow.Nest?.SerialNumber}";
                    txtSprayNestName.ToolTip = txtSprayNestName.Text;
                });
            };
            NestWorkflow.NestSprayWorkflow.CurPartChanged += (object? sender, EventArgs e) =>
            {
                Dispatcher.Invoke(() =>
                {
                    txtSprayCurPartIndex.Text = $"{(NestWorkflow.NestSprayWorkflow.CurPartIndex + 1).ToString()}/{NestWorkflow.NestSprayWorkflow.PartCount}";
                });
            };
            NestWorkflow.NestSprayWorkflow.CurMacroChanged += (object? sender, EventArgs e) =>
            {
                Dispatcher.Invoke(() =>
                {
                    txtCurSprayMacroIndex.Text = $"{(NestWorkflow.NestSprayWorkflow.CurMacroIndex + 1).ToString()}/{NestWorkflow.NestSprayWorkflow.CurPartMacroCount}";
                    txtSprayMacroType.Text = $"类型: {NestWorkflow.NestSprayWorkflow.GetPrintLine().lineType}";
                });
            };

            // 在关闭时保存当前状态
            this.Closing += DebugWindow_Closing;

            this.SourceInitialized += DebugWindow_SourceInitialized;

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
        private async void OnButtonOPC_Test_Click(object sender, RoutedEventArgs e)
        {
#if false
            var t = async () =>
            {
                var dm = NestWorkflow.Instance.DeviceManager;
                var plc = dm.GetDevice<Robim.Device.PLC.PLC>();

                await plc.SimTriggerEventAsync("CutStatusChanged", 1);
            };
            await t();
            return;
#endif

            var dm = NestWorkflow.Instance.DeviceManager;
            this.LogInfo($"{dm.Configuration.ProductionLineInfo.ToJson(true)}");

            var plc = dm.GetDevice<Robim.Device.PLC.PLC>();
            var powerConsumption = await plc.ReadNamedValueAsync<float>("能耗");
            this.LogDebug($"能耗={powerConsumption}");
            var airPressure = await plc.ReadNamedValueAsync<float>("气压");
            this.LogDebug($"气压={airPressure}");
            var arcTime = await plc.ReadNamedValueAsync<Int32>("起弧时长");
            this.LogDebug($"起弧时长={TimeSpan.FromMilliseconds(arcTime)}");
            var cuttingTime = await plc.ReadNamedValueAsync<Int32>("切割时长");
            this.LogDebug($"切割时长={TimeSpan.FromMilliseconds(cuttingTime)}");
            var robotPowerOnTime = await plc.ReadNamedValueAsync<Int32>("机器人开机时长");
            this.LogDebug($"机器人开机时长={TimeSpan.FromMilliseconds(robotPowerOnTime)}");
            var arcTimes = await plc.ReadNamedValueAsync<Int16>("开弧次数");
            this.LogDebug($"开弧次数={arcTimes}");
            var printTimes = await plc.ReadNamedValueAsync<UInt64>("喷码次数");
            this.LogDebug($"喷码次数={printTimes}");
            var electrodeTimes = await plc.ReadNamedValueAsync<Int16>("电极次数");
            this.LogDebug($"电极次数={electrodeTimes}");
            var swirlCapTimes = await plc.ReadNamedValueAsync<Int16>("涡流帽次数");
            this.LogDebug($"涡流帽次数={swirlCapTimes}");

            var errorRecordCut = await plc.ReadNamedValueAsync<string>("切割机器人故障记录");
            var errorRecordSprayRobot = await plc.ReadNamedValueAsync<string>("喷码机器人故障记录");
            var errorRecordSprayMachine = await plc.ReadNamedValueAsync<string>("喷码机故障记录");
            var errorRecordPlasmaMachine = await plc.ReadNamedValueAsync<string>("等离子故障记录");
            this.LogDebug($"等离子故障记录={errorRecordPlasmaMachine}");

            bool printState = await plc.ReadValueAsync<bool>(Robim.Device.PLC.ProfilePLC.ZYB_NodeID_喷码机连接状态, true);
            printState = !printState;
            var bret = plc.WriteValue(Robim.Device.PLC.ProfilePLC.ZYB_NodeID_喷码机连接状态, printState, true);
            this.LogDebug($"喷码机连接状态={printState}");

            return;
        }

        private async void OnButtonTestService_Click(object sender, RoutedEventArgs e)
        {
            string orderPartId = "e236264b-6a0f-4294-9776-2d20e1a96ad0";
            // 获取orderPartId的下料上报状态
            bool hasReported = await NestWorkflow.GetPartHasUnloadingReported(orderPartId);
            // 设置orderPartId的下料上报状态为ture
            bool setOk = await NestWorkflow.SetPartHasUnloadingReported(orderPartId, true, true);
            // 设置orderPartId的下料上报状态为false
            setOk = await NestWorkflow.SetPartHasUnloadingReported(orderPartId, false, true);

            return;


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
                return NestWorkflow.PartWorkflow.MacroWorkflow;
            }
        }

        private async void Button_Macro_Test_Click(object sender, RoutedEventArgs e)
        {
            Button btn = (Button)sender;
            string caption = btn.Content as string;

            this.LogInfo($"点击了单步执行按钮[{caption}]");

            if (NestWorkflow == null)
            {
                this.LogError("NestWorkflow == null");
                return;
            }

            ActivityResult activityResult = null;
            ProfileCutting.Actions action = Actions.Unknown;
            ActivityContext context = (ActivityContext)MacroWorkflow.Context.Clone();

            Robim.Execution.ProfileCutting.ZhongYuan_b.NestWorkflow ZYbNestWorkflow = NestWorkflow.Instance as Robim.Execution.ProfileCutting.ZhongYuan_b.NestWorkflow;
            switch (caption)
            {
                case "型材对比":
                    action = ProfileCutting.Actions.ProfileLenMeasure;
                    break;
                case "型材长度补偿":
                    action = ProfileCutting.Actions.ProfileLenOffset;
                    break;
                case "小车抓取工件":
                    if (null == ZYbNestWorkflow)
                    {
                        this.LogError($"这不是中远B的项目！");
                        return;
                    }
                    activityResult = await ZYbNestWorkflow.PickWorkpiece((NestContext)NestWorkflow.Context);
                    break;
                case "小车型材推料":
                    if (null == ZYbNestWorkflow)
                    {
                        this.LogError($"这不是中远B的项目！");
                        return;
                    }
                    activityResult = await ZYbNestWorkflow.PushWorkpiece((NestContext)NestWorkflow.Context);
                    break;
                case "工艺生成":
                    activityResult = await NestWorkflow.ProcessGeneration((NestContext)NestWorkflow.Context);
                    break;
                case "推料前压辊":
                    action = ProfileCutting.Actions.UpPressureRoller;
                    break;
                case "推料":
                    if (null == ZYbNestWorkflow)
                    {
                        this.LogError($"这不是中远B的项目！");
                        return;
                    }
                    activityResult = await ZYbNestWorkflow.WritePlcNestInfoAsync((NestContext)NestWorkflow.Context);
                    action = ProfileCutting.Actions.PushToCuttingPosition;
                    break;
                case "推料后压辊":
                    action = ProfileCutting.Actions.DownPressureRoller;
                    break;
                case "压辊补偿":
                    action = ProfileCutting.Actions.PressureRollerCompensation;
                    break;
                case "自定义补偿":
                    //action = ProfileCutting.Actions.CustomCompensation;
                    if (NestWorkflow.LocalConfig.CustomCompensationPose == null)
                    {
                        NestWorkflow.LocalConfig.CustomCompensationPose = Robim.Data.Process.ProcessExtension.CreatePoseWithEuler(0, 0, 0, 0, 0, 0);
                    }
                    customCompensationPose.PoseData = NestWorkflow.LocalConfig.CustomCompensationPose.Clone();
                    //MacroWorkflow.Context.SetParam("custom_compensation", customCompensationPose.PoseData);
                    popupCustomCompensation.IsOpen = true;
                    break;
                case "点激光测量":
                    action = ProfileCutting.Actions.MeasureLaserPoint;
                    context.SetParam("laser_no_arm_action", cbLaserNoArmAction.IsChecked);
                    context.SetParam("use_test_data", cbLaserUseTestData.IsChecked);
                    context.SetParam("use_AdjustProcess", cbLaserUseAdjustProcess.IsChecked);
                    context.SetParam("use_laser_script", cbLaserIsTeachingMode.IsChecked);
                    context.SetParam("use_plan_mode", !cbLaserIsTeachingMode.IsChecked);
                    break;
                case "靠近":
                    action = ProfileCutting.Actions.ApproachArm;
                    break;
                case "切割":
                    action = ProfileCutting.Actions.Cut;
                    break;
                case "整个宏切割":
                    action = ProfileCutting.Actions.FullMacroCut;
                    break;
                case "零件出料":
                    action = ProfileCutting.Actions.UnloadPart;
                    break;
                case "套料出料":
                    action = ProfileCutting.Actions.UnloadProfile;
                    break;
                case "设置参数补偿":
                    action = ProfileCutting.Actions.ApplyCompensationParam;
                    break;
                default:
                    break;
            }

            if (Actions.Unknown != action)
            {
                if (MacroWorkflow.Macro?.Tags.HasTag(action.ToString())==true)
                {
                    if (MessageBox.Show($"当前宏已经执行过动作【{caption}】[{action}]，需要重执行吗？\n如果是补偿操作则会叠加补偿请慎用！\n也可以通过【复位】按钮复位后再进行重新补偿。",
                        "提示", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
                    {
                        return;
                    }
                }
                this.LogInfo($"执行单步按钮动作【{caption}】[{action}]");
                // 此处不等待，不然停止按钮按不了了
                //activityResult = await MacroWorkflow.RunAsync(action);
                context.SetParam("is_manual_action", true);
                try
                {
                    await MacroWorkflow.RunAsync(action, context);
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"发生异常:{ex.Message}, {ex.InnerException?.Message}");
                }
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
            this.LogInfo($"点击了加载Nest按钮[{txtNestFile.Text}]");

            Nest nest = Robim.Data.Utility.FromJsonFile<Nest>(txtNestFile.Text);
            if(null == nest)
            {
                if (MessageBox.Show($"解析[{txtNestFile.Text}]文件失败。忽略掉未知字段再试一次？", "错误", MessageBoxButton.YesNo) == MessageBoxResult.Yes)
                {
                    nest = Robim.Data.Utility.FromJsonFile<Nest>(txtNestFile.Text, true);
                    nest.ToJsonFile($"{txtNestFile.Text}.json", true);
                    if (null == nest)
                    {
                        this.LogError($"解析文件[{txtNestFile.Text}]还是不行，尽力了！");
                        return;
                    }
                }
                else
                {
                    return;
                }
            }
            NestWorkflow.Nest = nest;
            NestWorkflow.NestSprayWorkflow.Nest = nest;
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
            this.LogInfo($"保存Nest为[{sfd.FileName}]");
        }

        private async void OnButtonDoNext(object sender, RoutedEventArgs e)
        {
            this.LogInfo($"点击[下一步]按钮。");
            await NestWorkflow.NextAsync();
        }

        private async void Button_Macro_Next_Click(object sender, RoutedEventArgs e)
        {
            this.LogInfo($"点击宏[Next:]按钮。");
            await MacroWorkflow.NextAsync();
        }

        private async void OnButtonRun(object sender, RoutedEventArgs e)
        {
            this.LogInfo($"点击[自动执行]按钮。");

            if (NestWorkflow.State == ActivityState.AllCompleted)
            {
                if (MessageBox.Show("当前型材已经切割完成，需要重新切割吗？", "提示", MessageBoxButton.YesNo) == MessageBoxResult.Yes)
                {
                    NestWorkflow.Reset();
                }
                else
                {
                    return;
                }
            }

            if (NestWorkflow.MacroWorkflow.CurrentActivityIndex != NestWorkflow.MacroWorkflow.FirstActivityIndex)
            {
                if (MessageBox.Show($"当前宏已经执行到步骤{NestWorkflow.MacroWorkflow.CurrentActivity.ActionType}，需要重新从头开始切割吗？", "提示", MessageBoxButton.YesNo) == MessageBoxResult.Yes)
                {
                    this.LogInfo($"MacroWorkflow.Reset()");
                    NestWorkflow.MacroWorkflow.Reset();
                }
            }


            // 此处不await等待，不然停止按钮按不了了
            await NestWorkflow.RunAsync();
        }

        private void OnButtonLoadUrdf(object sender, RoutedEventArgs e)
        {
            NestWorkflow.Executor.CutRobot.LoadPlanner();
        }

        private void OnButtonPlan(object sender, RoutedEventArgs e)
        {
            //NestWorkflow.Executor.CutRobot.ReloadPlannerParam();
            //var nest = NestWorkflow.Executor.CutRobot.Planner.Plan(NestWorkflow.Nest);
        }

        private void OnButtonNextMacro(object sender, RoutedEventArgs e)
        {
            this.LogInfo($"点击宏[->]按钮。NestWorkflow.CurMacroIndex={NestWorkflow.CurMacroIndex}");
            NestWorkflow.CurMacroIndex += 1;
            this.LogInfo($"NestWorkflow.CurMacroIndex={NestWorkflow.CurMacroIndex}");
        }

        private void OnButtonPrevMacro(object sender, RoutedEventArgs e)
        {
            this.LogInfo($"点击宏[<-]按钮。NestWorkflow.CurMacroIndex={NestWorkflow.CurMacroIndex}");
            NestWorkflow.CurMacroIndex -= 1;
            this.LogInfo($"NestWorkflow.CurMacroIndex={NestWorkflow.CurMacroIndex}");
        }

        private void OnButtonPrevPart(object sender, RoutedEventArgs e)
        {
            this.LogInfo($"点击零件[<-]按钮。NestWorkflow.CurPartIndex={NestWorkflow.CurPartIndex}");
            NestWorkflow.CurPartIndex -= 1;
            this.LogInfo($"NestWorkflow.CurPartIndex={NestWorkflow.CurPartIndex}");
        }

        private void OnButtonNextPart(object sender, RoutedEventArgs e)
        {
            this.LogInfo($"点击零件[->]按钮。NestWorkflow.CurPartIndex={NestWorkflow.CurPartIndex}");
            NestWorkflow.CurPartIndex += 1;
            this.LogInfo($"NestWorkflow.CurPartIndex={NestWorkflow.CurPartIndex}");
        }


        private void OnButtonPrevSparyPart(object sender, RoutedEventArgs e)
        {
            this.LogInfo($"点击喷码零件[<-]按钮。NestSprayWorkflow.CurPartIndex={NestWorkflow.NestSprayWorkflow.CurPartIndex}");
            NestWorkflow.NestSprayWorkflow.CurPartIndex -= 1;
            this.LogInfo($"NestSprayWorkflow.CurPartIndex={NestWorkflow.NestSprayWorkflow.CurPartIndex}");
        }

        private void OnButtonNextSparyPart(object sender, RoutedEventArgs e)
        {
            this.LogInfo($"点击喷码零件[->]按钮。NestSprayWorkflow.CurPartIndex={NestWorkflow.NestSprayWorkflow.CurPartIndex}");
            NestWorkflow.NestSprayWorkflow.CurPartIndex += 1;
            this.LogInfo($"NestSprayWorkflow.CurPartIndex={NestWorkflow.NestSprayWorkflow.CurPartIndex}");
        }

        private void OnButtonPrevSprayMacro(object sender, RoutedEventArgs e)
        {
            this.LogInfo($"点击喷码宏[<-]按钮。NestWorkflow.NestSprayWorkflow.CurMacroIndex={NestWorkflow.NestSprayWorkflow.CurMacroIndex}");
            NestWorkflow.NestSprayWorkflow.CurMacroIndex -= 1;
            this.LogInfo($"NestWorkflow.NestSprayWorkflow.CurMacroIndex={NestWorkflow.NestSprayWorkflow.CurMacroIndex}");
        }

        private void OnButtonNextSprayMacro(object sender, RoutedEventArgs e)
        {
            this.LogInfo($"点击喷码宏[->]按钮。NestWorkflow.NestSprayWorkflow.CurMacroIndex={NestWorkflow.NestSprayWorkflow.CurMacroIndex}");
            NestWorkflow.NestSprayWorkflow.CurMacroIndex += 1;
            this.LogInfo($"NestWorkflow.NestSprayWorkflow.CurMacroIndex={NestWorkflow.NestSprayWorkflow.CurMacroIndex}");
        }

        private void OnButtonAssymbleNest_Click(object sender, RoutedEventArgs e)
        {
            //RDP.Pose pose = new RDP.Pose
            //{
            //    Orientation = new Data.Math.Quaternion
            //    {
            //        X = -0.5,
            //        Y = 0.5,
            //        Z = 0.5,
            //        W = 0.5
            //        //X = 0.0381346,
            //        //Y = 0.1893079,
            //        //Z = 0.2392983,
            //        //W = 0.9515485
            //    },
            //    Position = new Data.Geometry.Point()
            //};

            //Robim.Data.Math.Euler euler0 = new Euler
            //{
            //    C = 60 * System.Math.PI / 180,   // x
            //    B = 20 * System.Math.PI / 180,   // y
            //    A = -30 * System.Math.PI / 180,   // z
            //};
            //var quat = euler0.ToQuaternion();

            //this.LogDebug($"{quat}");

            //var euler2 = quat.ToEuler3();

            //this.LogDebug($"(x={euler2.C:F2},y={euler2.B:F2},z={euler2.A:F2})");


            //var euler = pose.Orientation.ToEuler3();
            //this.LogDebug($"(x={euler.C:F2},y={euler.B:F2},z={euler.A:F2})");

            //return;

            return;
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

        private async void OnButtonArmHome(object sender, RoutedEventArgs e)
        {
            this.LogInfo($"点击[回Home点]按钮。");

            var robot = NestWorkflow.Executor.CutRobot;

            //robot.RunScript("RP_HOME");
            //robot.RunScript("A_HOME", default);

            //await NestWorkflow.MacroWorkflow.GoArmHome(null);
            // 此处不等待，不然停止按钮按不了了
            await NestWorkflow.MacroWorkflow.RunAsync(Actions.MoveToHomePosition);
            //await NestWorkflow.MacroWorkflow.RunAsync(Actions.MoveToStartPoint);

            return;


            //NestWorkflow.FeedNestRequest = () =>
            //{

            //    return new Nest();
            //}; ;

        }

        private async void OnButtonRobotGoToRepairPosition(object sender, RoutedEventArgs e)
        {
            this.LogInfo($"点击[机器人回维修位]按钮。");

            var nestWorkflow = NestWorkflow.Instance as Robim.Execution.ProfileCutting.ZhongYuan_b.NestWorkflow;
            if (null == nestWorkflow)
            {
                this.LogError($"这不是中远B的项目！");
                return;
            }

            await nestWorkflow.RobotGoToRepairPosition((NestContext)NestWorkflow.Context);
        }

        private async void OnButtonWritePlcNestInfo(object sender, RoutedEventArgs e)
        {
            this.LogInfo($"点击[下发工件信息]按钮。");
            var cbSpray = new System.Windows.Controls.CheckBox { Content = "喷码", IsChecked = true, Margin = new Thickness(0, 0, 0, 6) };
            var cbCut = new System.Windows.Controls.CheckBox { Content = "切割", Margin = new Thickness(0, 0, 0, 6) };

            var btnOk = new Button { Content = "确定", Width = 70, Margin = new Thickness(0, 0, 6, 0) };
            var btnCancel = new Button { Content = "取消", Width = 70 };

            var buttonPanel = new StackPanel
            {
                Orientation = System.Windows.Controls.Orientation.Horizontal,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Right
            };
            buttonPanel.Children.Add(btnOk);
            buttonPanel.Children.Add(btnCancel);

            var contentPanel = new StackPanel { Margin = new Thickness(12) };
            contentPanel.Children.Add(new TextBlock { Text = "请选择下发目标：", Margin = new Thickness(0, 0, 0, 8) });
            contentPanel.Children.Add(cbSpray);
            contentPanel.Children.Add(cbCut);
            contentPanel.Children.Add(buttonPanel);

            var dialog = new Window
            {
                Title = "下发工件信息",
                Owner = this,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                ResizeMode = ResizeMode.NoResize,
                SizeToContent = SizeToContent.WidthAndHeight,
                WindowStyle = WindowStyle.ToolWindow,
                Content = contentPanel
            };

            btnOk.Click += (_, __) =>
            {
                dialog.DialogResult = true;
                dialog.Close();
            };
            btnCancel.Click += (_, __) =>
            {
                dialog.DialogResult = false;
                dialog.Close();
            };

            if (dialog.ShowDialog() != true)
            {
                return;
            }

            bool writeSpray = cbSpray.IsChecked == true;
            bool writeCut = cbCut.IsChecked == true;

            if (!writeSpray && !writeCut)
            {
                this.LogInfo("下发工件信息：未选择目标（喷码/切割）。");
                MessageBox.Show("请至少选择一个下发目标（喷码或切割）。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (writeSpray)
            {
                await NestWorkflow.NestSprayWorkflow.WritePlcNestInfoAsync((NestContext)NestWorkflow.NestSprayWorkflow.Context);
            }

            if (writeCut)
            {
                await NestWorkflow.WritePlcNestInfoAsync((NestContext)NestWorkflow.Context);
            }
        }
        private async void OnButtonWritePlcUnloadPartInfo(object sender, RoutedEventArgs e)
        {
            string devStr = (cbWriteUnloadInfoToVision.IsChecked.Value ? "视觉" : "PLC");
            var isLastNestAndPart = this.NestWorkflow.Nest.IsLastNest && NestWorkflow.IsLastPart;
            var dict = ProfilePLC.BlankPartToDictionary(NestWorkflow.Nest, NestWorkflow.CurPartIndex, isLastNestAndPart);
            string content = string.Join(Environment.NewLine, dict.Select(kvp => kvp.Key + " = " + kvp.Value.ToString()).ToArray());

            if (MessageBox.Show(content, $"确定写零件下料信息给{devStr}吗？", MessageBoxButton.YesNo) != MessageBoxResult.Yes)
                return;

            this.LogInfo($"点击[写零件下料信息]按钮。写给:{devStr}");
            if (cbWriteUnloadInfoToVision.IsChecked.Value)
            {

                NestWorkflow.WriteBlankingPartData(dict);
            }
            else
            {
                await NestWorkflow.MacroWorkflow.RunAsync(Actions.WriteUnloardPartToPlc);
            }
        }
        private async void OnButtonWritePlcUnloadProfileInfo(object sender, RoutedEventArgs e)
        {
            string devStr = (cbWriteUnloadInfoToVision.IsChecked.Value ? "视觉" : "PLC");
            var isLastNestAndPart = this.NestWorkflow.Nest.IsLastNest && NestWorkflow.IsLastPart;
            var dict = ProfilePLC.BlankProfileToDictionary(NestWorkflow.Nest);
            string content = string.Join(Environment.NewLine, dict.Select(kvp => kvp.Key + " = " + kvp.Value.ToString()).ToArray());

            if (MessageBox.Show(content, $"确定写余料下料信息给{devStr}吗？", MessageBoxButton.YesNo) != MessageBoxResult.Yes)
                return;
            this.LogInfo($"点击[写余料下料信息]按钮。");
            if (cbWriteUnloadInfoToVision.IsChecked.Value)
            {
                NestWorkflow.WriteBlankingPartData(dict);
            }
            else
            {
                await NestWorkflow.MacroWorkflow.RunAsync(Actions.WriteUnloadProfileToPlc);
            }
        }

        private void OnButtonEmbedConsole(object sender, RoutedEventArgs e)
        {
            SetConsole();
            //var a = Robim.Execution.Test.Properties.Resources.corrdinates;
            //Uri uri = new("", UriKind.Absolute);
            //System.Windows.Media.Imaging.BitmapImage image = new System.Windows.Media.Imaging.BitmapImage(uri);
            ////System.Drawing.Image image = new System.Drawing.(new Uri("", UriKind.Absolute));
        }
        private void OnButtonDockConsole(object sender, RoutedEventArgs e)
        {
            var t = gridMain.ColumnDefinitions[2].Width;

            DockConsole(!t.IsStar);

        }

        private async void OnButtonSimFeedSpray(object sender, RoutedEventArgs e)
        {
            this.LogInfo($"点击[模拟型材到喷码位信号]按钮。");

            await NestWorkflow.NestSprayWorkflow.OnProfileFeedAsync();
        }
        private async void OnButtonSimFeedCut(object sender, RoutedEventArgs e)
        {
            this.LogInfo($"点击[切割位从Web直接拉取工单]按钮。");

            await NestWorkflow.OnProfileFeedAsync(true);
        }

        private void cbWriteCutInfoChanged(object sender, RoutedEventArgs e)
        {
            NestWorkflow.ShouldWriteCutInfo = cbWriteCutInfo.IsChecked.Value;
            this.LogInfo($"写PLC信息：NestWorkflow.ShouldWriteCutInfo={NestWorkflow.ShouldWriteCutInfo}");
        }

        private void cbCheckPartDuplicateChanged(object sender, RoutedEventArgs e)
        {
            NestWorkflow.IsCheckPartDuplicate = cbCheckPartDuplicate.IsChecked == true;
            this.LogInfo($"是否零件查重：NestWorkflow.IsCheckPartDuplicate={NestWorkflow.IsCheckPartDuplicate}");
        }

        private void cbEnableFlyingStartChanged(object sender, RoutedEventArgs e)
        {
            NestWorkflow.EnableFlyingStart = cbEnableFlyingStart.IsChecked == true;
            this.LogInfo($"是否启用飞行起弧：NestWorkflow.EnableFlyingStart={NestWorkflow.EnableFlyingStart}");
        }

        private void cbDisablePlcOrderIdValidationChanged(object sender, RoutedEventArgs e)
        {
            NestWorkflow.DisablePlcOrderIdValidation = cbDisablePlcOrderIdValidation.IsChecked.Value;
            this.LogInfo($"不校验PLC ID：NestWorkflow.DisablePlcOrderIdValidation={NestWorkflow.DisablePlcOrderIdValidation}");
        }

        private async void OnButtonProcessCurrentMacro(object sender, RoutedEventArgs e)
        {
            if (NestWorkflow.Instance is Robim.Execution.ProfileCutting.ZhongYuan_b.NestWorkflow zybNestWorkflow)
            {
                await zybNestWorkflow.WritePlcNestInfoAsync((NestContext)NestWorkflow.Context);
            }

            this.LogInfo($"点击[切割当前宏]按钮。");

            if (NestWorkflow.MacroWorkflow.State == ActivityState.AllCompleted)
            {
                if (MessageBox.Show("当前宏已经切割完成，需要重新切割吗？", "提示", MessageBoxButton.YesNo) == MessageBoxResult.Yes)
                {
                    NestWorkflow.MacroWorkflow.Reset();
                }
                else
                {
                    return;
                }
            }

            if (NestWorkflow.MacroWorkflow.CurrentActivityIndex != NestWorkflow.MacroWorkflow.FirstActivityIndex)
            {
                if (MessageBox.Show($"当前宏已经执行到步骤{NestWorkflow.MacroWorkflow.CurrentActivity.ActionType}，需要重新从头开始切割吗？", "提示", MessageBoxButton.YesNo) == MessageBoxResult.Yes)
                {
                    this.LogInfo($"MacroWorkflow.Reset()");
                    NestWorkflow.MacroWorkflow.Reset();
                }
            }

            await NestWorkflow.ProcessMacro(NestWorkflow.CurPartIndex, NestWorkflow.CurMacroIndex);
        }

        private async void OnButtonProcessCurrentPart(object sender, RoutedEventArgs e)
        {
            this.LogInfo($"点击[切割当前零件]按钮。");

            if (NestWorkflow.Instance is Robim.Execution.ProfileCutting.ZhongYuan_b.NestWorkflow zybNestWorkflow)
            {
                await zybNestWorkflow.WritePlcNestInfoAsync((NestContext)NestWorkflow.Context);
            }

            if (NestWorkflow.PartWorkflow.State == ActivityState.AllCompleted)
            {
                if (MessageBox.Show("当前零件已经切割完成，需要重新切割吗？", "提示", MessageBoxButton.YesNo) == MessageBoxResult.Yes)
                {
                    NestWorkflow.PartWorkflow.Reset();
                }
                else
                {
                    return;
                }
            }

            if (NestWorkflow.MacroWorkflow.CurrentActivityIndex != NestWorkflow.MacroWorkflow.FirstActivityIndex)
            {
                if (MessageBox.Show($"当前宏已经执行到步骤{NestWorkflow.MacroWorkflow.CurrentActivity.ActionType}，需要重新从头开始切割吗？", "提示", MessageBoxButton.YesNo) == MessageBoxResult.Yes)
                {

                    this.LogInfo($"MacroWorkflow.Reset()");
                    NestWorkflow.MacroWorkflow.Reset();
                }
            }

            await NestWorkflow.ProcessPart(NestWorkflow.CurPartIndex);
        }

        private async void OnButtonStop(object sender, RoutedEventArgs e)
        {
            this.LogInfo($"点击[停止]按钮。");
            await NestWorkflow.StopAsync();
        }

        private void OnButtonGetJointState(object sender, RoutedEventArgs e)
        {
            var cut_robot = NestWorkflow.Instance.DeviceManager.GetDevice<Robim.Device.Robot.Robot>("robot");
            var spray_robot = NestWorkflow.Instance.DeviceManager.GetDevice<Robim.Device.Robot.Robot>("spray_robot");
            if (cut_robot != null)
            {
                var cutJoints = cut_robot.RpRobotInterface.GetJointState();
                this.LogInfo($"切割机器人轴值: {cutJoints.Position}");
            }
            else
            {
                this.LogError($"切割机器人:robot获取失败。");
            }
            if (spray_robot != null)
            {
                if (!spray_robot.RpRobotInterface.Connect())
                {
                    this.LogError($"喷码机器人:spray_robot. {spray_robot.ConnectionInfo.Address}:{spray_robot.ConnectionInfo.Port}连接失败。");
                }
                else
                {
                    var spraJoints = spray_robot.RpRobotInterface.GetJointState();
                    this.LogInfo($"喷码机器人轴值: {spraJoints.Position}");
                }
            }
            else
            {
                this.LogError($"喷码机器人:spray_robot获取失败。");
            }
        }

        private void OnButtonArmNext(object sender, RoutedEventArgs e)
        {
            const string RunFlagReg = "R[170]";
            var cut_robot = NestWorkflow.Instance.DeviceManager.GetDevice<Robim.Device.Robot.Robot>("robot");
            cut_robot.RpRobotInterface.WriteVar($"{RunFlagReg}", "1", (int)Robim.Robot.RpCppRobotInterface.RW_VAL_TYPE.RW_VAL_INT);
            this.LogInfo($"写入{RunFlagReg} = 1");
        }

        /// <summary>
        /// 中远误差测量
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void OnMeasureButtonClick(object sender, RoutedEventArgs e)
        {

            var activityResult = MacroWorkflow.RunAsync(ProfileCutting.Actions.PushMeasurement);
        }

        private void OnButtonArmNext2(object sender, RoutedEventArgs e)
        {
            const string RunFlagReg = "R[170]";
            var cut_robot = NestWorkflow.Instance.DeviceManager.GetDevice<Robim.Device.Robot.Robot>("robot");
            cut_robot.RpRobotInterface.WriteVar($"{RunFlagReg}", "2", (int)Robim.Robot.RpCppRobotInterface.RW_VAL_TYPE.RW_VAL_INT);
            this.LogInfo($"写入{RunFlagReg} = 2");
        }


        private void OnLeftOpenClick(object sender, RoutedEventArgs e)
        {
            string RunFlagReg = "9";
            var cut_robot = NestWorkflow.Instance.DeviceManager.GetDevice<Robim.Device.Robot.Robot>("robot");
            var i = cut_robot.RpRobotInterface.WriteOutput($"{RunFlagReg}", 1);
            this.LogInfo($"写入{RunFlagReg} = 1");
            RunFlagReg = "10";
            i = cut_robot.RpRobotInterface.WriteOutput($"{RunFlagReg}", 0);
            this.LogInfo($"写入{RunFlagReg} = 0");
        }

        private void OnLeftCloseClick(object sender, RoutedEventArgs e)
        {
            string RunFlagReg = "9";
            var cut_robot = NestWorkflow.Instance.DeviceManager.GetDevice<Robim.Device.Robot.Robot>("robot");
            var i = cut_robot.RpRobotInterface.WriteOutput($"{RunFlagReg}", 0);
            this.LogInfo($"写入{RunFlagReg} = 0");
            RunFlagReg = "10";
            i = cut_robot.RpRobotInterface.WriteOutput($"{RunFlagReg}", 1);
            this.LogInfo($"写入{RunFlagReg} = 1");
        }

        private void OnRightOpenClick(object sender, RoutedEventArgs e)
        {
            string RunFlagReg = "23";
            var cut_robot = NestWorkflow.Instance.DeviceManager.GetDevice<Robim.Device.Robot.Robot>("robot");
            var i = cut_robot.RpRobotInterface.WriteOutput($"{RunFlagReg}", 1);
            this.LogInfo($"写入{RunFlagReg} = 1");
            RunFlagReg = "24";
            i = cut_robot.RpRobotInterface.WriteOutput($"{RunFlagReg}", 0);
            this.LogInfo($"写入{RunFlagReg} = 0");
        }

        private void OnRightCloseClick(object sender, RoutedEventArgs e)
        {
            string RunFlagReg = "23";
            var cut_robot = NestWorkflow.Instance.DeviceManager.GetDevice<Robim.Device.Robot.Robot>("robot");
            var i = cut_robot.RpRobotInterface.WriteOutput($"{RunFlagReg}", 0);
            this.LogInfo($"写入{RunFlagReg} = 0");
            RunFlagReg = "24";
            i = cut_robot.RpRobotInterface.WriteOutput($"{RunFlagReg}", 1);
            this.LogInfo($"写入{RunFlagReg} = 1");
        }

        private void OnLeftInClick(object sender, RoutedEventArgs e)
        {
            this.OnLeftOpenClick(sender, e);
            this.OnRightOpenClick(sender, e);
            Thread.Sleep(1000);

            //左滚筒进
            string RunFlagReg = "R[23]";
            var cut_robot = NestWorkflow.Instance.DeviceManager.GetDevice<Robim.Device.Robot.Robot>("robot");
            var i = cut_robot.RpRobotInterface.WriteVar($"{RunFlagReg}", "0", (int)Robim.Robot.RpCppRobotInterface.RW_VAL_TYPE.RW_VAL_INT);
            this.LogInfo($"写入{RunFlagReg} = 0");

            RunFlagReg = "R[37]";
            i = cut_robot.RpRobotInterface.WriteVar($"{RunFlagReg}", "0", (int)Robim.Robot.RpCppRobotInterface.RW_VAL_TYPE.RW_VAL_INT);
            this.LogInfo($"写入{RunFlagReg} = 0");

            RunFlagReg = "R[38]";
            i = cut_robot.RpRobotInterface.WriteVar($"{RunFlagReg}", "1", (int)Robim.Robot.RpCppRobotInterface.RW_VAL_TYPE.RW_VAL_INT);
            this.LogInfo($"写入{RunFlagReg} = 1");
        }

        private void OnLeftOutClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            this.OnLeftOpenClick(sender, e);
            this.OnRightOpenClick(sender, e);
            Thread.Sleep(1000);

            //左滚筒出
            string RunFlagReg = "R[23]";
            var cut_robot = NestWorkflow.Instance.DeviceManager.GetDevice<Robim.Device.Robot.Robot>("robot");
            var i = cut_robot.RpRobotInterface.WriteVar($"{RunFlagReg}", "0", (int)Robim.Robot.RpCppRobotInterface.RW_VAL_TYPE.RW_VAL_INT);
            this.LogInfo($"写入{RunFlagReg} = 0");

            RunFlagReg = "R[37]";
            i = cut_robot.RpRobotInterface.WriteVar($"{RunFlagReg}", "1", (int)Robim.Robot.RpCppRobotInterface.RW_VAL_TYPE.RW_VAL_INT);
            this.LogInfo($"写入{RunFlagReg} = 1");

            RunFlagReg = "R[38]";
            i = cut_robot.RpRobotInterface.WriteVar($"{RunFlagReg}", "0", (int)Robim.Robot.RpCppRobotInterface.RW_VAL_TYPE.RW_VAL_INT);
            this.LogInfo($"写入{RunFlagReg} = 0");
        }

        private void OnRightInClick(object sender, RoutedEventArgs e)
        {
            this.OnLeftOpenClick(sender, e);
            this.OnRightOpenClick(sender, e);
            Thread.Sleep(1000);

            //右滚筒进

            string RunFlagReg = "R[23]";
            var cut_robot = NestWorkflow.Instance.DeviceManager.GetDevice<Robim.Device.Robot.Robot>("robot");
            var i = cut_robot.RpRobotInterface.WriteVar($"{RunFlagReg}", "0", (int)Robim.Robot.RpCppRobotInterface.RW_VAL_TYPE.RW_VAL_INT);
            this.LogInfo($"写入{RunFlagReg} = 0");

            RunFlagReg = "R[39]";
            i = cut_robot.RpRobotInterface.WriteVar($"{RunFlagReg}", "1", (int)Robim.Robot.RpCppRobotInterface.RW_VAL_TYPE.RW_VAL_INT);
            this.LogInfo($"写入{RunFlagReg} = 1");

            RunFlagReg = "R[40]";
            i = cut_robot.RpRobotInterface.WriteVar($"{RunFlagReg}", "0", (int)Robim.Robot.RpCppRobotInterface.RW_VAL_TYPE.RW_VAL_INT);
            this.LogInfo($"写入{RunFlagReg} = 0");
        }

        private void OnRightOutClick(object sender, RoutedEventArgs e)
        {
            this.OnLeftOpenClick(sender, e);
            this.OnRightOpenClick(sender, e);
            Thread.Sleep(1000);

            //右滚筒出
            string RunFlagReg = "R[23]";
            var cut_robot = NestWorkflow.Instance.DeviceManager.GetDevice<Robim.Device.Robot.Robot>("robot");
            var i = cut_robot.RpRobotInterface.WriteVar($"{RunFlagReg}", "0", (int)Robim.Robot.RpCppRobotInterface.RW_VAL_TYPE.RW_VAL_INT);
            this.LogInfo($"写入{RunFlagReg} = 0");

            RunFlagReg = "R[39]";
            i = cut_robot.RpRobotInterface.WriteVar($"{RunFlagReg}", "0", (int)Robim.Robot.RpCppRobotInterface.RW_VAL_TYPE.RW_VAL_INT);
            this.LogInfo($"写入{RunFlagReg} = 1");

            RunFlagReg = "R[40]";
            i = cut_robot.RpRobotInterface.WriteVar($"{RunFlagReg}", "1", (int)Robim.Robot.RpCppRobotInterface.RW_VAL_TYPE.RW_VAL_INT);
            this.LogInfo($"写入{RunFlagReg} = 0");
        }

        private void Button_MouseUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            string RunFlagReg = "R[37]";
            var cut_robot = NestWorkflow.Instance.DeviceManager.GetDevice<Robim.Device.Robot.Robot>("robot");
            cut_robot.RpRobotInterface.WriteVar($"{RunFlagReg}", "0", (int)Robim.Robot.RpCppRobotInterface.RW_VAL_TYPE.RW_VAL_INT);
            this.LogInfo($"写入{RunFlagReg} = 0");

            RunFlagReg = "R[38]";
            cut_robot.RpRobotInterface.WriteVar($"{RunFlagReg}", "0", (int)Robim.Robot.RpCppRobotInterface.RW_VAL_TYPE.RW_VAL_INT);
            this.LogInfo($"写入{RunFlagReg} = 0");

            RunFlagReg = "R[39]";
            cut_robot.RpRobotInterface.WriteVar($"{RunFlagReg}", "0", (int)Robim.Robot.RpCppRobotInterface.RW_VAL_TYPE.RW_VAL_INT);
            this.LogInfo($"写入{RunFlagReg} = 0");

            RunFlagReg = "R[40]";
            cut_robot.RpRobotInterface.WriteVar($"{RunFlagReg}", "0", (int)Robim.Robot.RpCppRobotInterface.RW_VAL_TYPE.RW_VAL_INT);
            this.LogInfo($"写入{RunFlagReg} = 0");
        }

        private void OnButtonOpenDir(object sender, RoutedEventArgs e)
        {
            try
            {
                string currentPath = AppDomain.CurrentDomain.BaseDirectory;
                var DumpDir = Path.Combine(currentPath, "Dump");
                //var cfgDir = Path.Combine(currentPath, "cfg");
                var cfgDir = RP.Common.Config.CfgRoot.GetInstance("xn_b_sim").ConfigDir;

                var ResourceDir = Path.Combine(currentPath, "Resources");
                var logsDir = Path.Combine(currentPath, "Logs");
                string techDumpDir = "";
                var techServiceProcArray = System.Diagnostics.Process.GetProcessesByName("Robim.Phd.Main.Console");
                var techServiceProc = techServiceProcArray.FirstOrDefault();
                if (!string.IsNullOrEmpty(techServiceProc?.MainModule?.FileName))
                {
                    techDumpDir = System.IO.Path.GetDirectoryName(techServiceProc.MainModule.FileName);
                    techDumpDir = Path.Combine(techDumpDir, "Dump");
                }

                Button btn = (Button)sender;
                string caption = btn.Content as string;

                switch (caption)
                {
                    case "cfg":
                        System.Diagnostics.Process.Start("explorer.exe", cfgDir);
                        break;
                    case "Dump":
                        System.Diagnostics.Process.Start("explorer.exe", DumpDir);
                        break;
                    case "Resources":
                        System.Diagnostics.Process.Start("explorer.exe", ResourceDir);
                        break;
                    case "Logs":
                        System.Diagnostics.Process.Start("explorer.exe", logsDir);
                        break;
                    case "工艺Dump":
                        System.Diagnostics.Process.Start("explorer.exe", techDumpDir);
                        break;
                }
            }
            catch (Exception ex)
            {
                this.LogError($"打开文件夹错误：{ex.Message}");
            }
        }

        private void OnButtonGetRobotTCP(object sender, RoutedEventArgs e)
        {
            var cut_robot = NestWorkflow.Instance.DeviceManager.GetDevice<Robim.Device.Robot.Robot>("robot");
            if (cut_robot == null) return;
            var curJoints = cut_robot.RpRobotInterface.GetJointState();
            DumpHelper.DumpMsg(curJoints, "GetJointState.json");
            return;

#if false
            var tool = cut_robot.Planner.RobotSystem.Arms[0].Tool.TCP;
            // R[112]是中远点激光值
            //cut_robot.DeviceData.LaserTcp
            //var curPose = Robim.Data.Utility.FromJsonFile<RDP.Pose>(@"D:\Code\robim_zy\robim_phd_main\bin\Debug\net48\Dump\PointLaserAdjustment\左翼板_上_tcp_pose.json");
            var curPose = cut_robot.RpRobotInterface.GetTcpCurPose();
            var euler = curPose.Orientation.ToEuler();
            var pos = curPose.Position;
            this.LogInfo($"机器人TCP:XYZ({pos.X:F2},{pos.Y:F2},{pos.Z:F2})WPR({euler.C:F2},{euler.B:F2},{euler.A:F2})");
            System.Numerics.Matrix4x4.Invert(tool.ToMatrix4x4(), out var toolTcpInvMatrix);
            var flangePose = curPose.Multiply(toolTcpInvMatrix);
            euler = flangePose.Orientation.ToEuler();
            pos = flangePose.Position;
            this.LogInfo($"法兰:XYZ({pos.X:F2},{pos.Y:F2},{pos.Z:F2})WPR({euler.C:F2},{euler.B:F2},{euler.A:F2})");

            var laserTCP = flangePose.Multiply(cut_robot.DeviceData.LaserTcp);
            //laserTCP = Robim.Data.Utility.FromJsonFile<RDP.Pose>(@"D:\Code\robim_zy\robim_phd_main\bin\Debug\net48\Dump\PointLaserAdjustment\左翼板_上_tcp_pose.json");
            euler = laserTCP.Orientation.ToEuler();
            pos = laserTCP.Position;
            float laserData = cut_robot.RpRobotInterface.ReadVarFloat(cut_robot.DeviceData.LaserDataRegister);
            //float laserData = 231.1f;
            this.LogInfo($"点激光:XYZ({pos.X:F2},{pos.Y:F2},{pos.Z:F2})WPR({euler.C:F2},{euler.B:F2},{euler.A:F2}),测量值={laserData:F2}mm");
            var laserSpot = laserTCP.MoveZ(laserData);
            euler = laserSpot.Orientation.ToEuler();
            pos = laserSpot.Position;
            this.LogInfo($"点激光射中点:XYZ({pos.X:F2},{pos.Y:F2},{pos.Z:F2})WPR({euler.C:F2},{euler.B:F2},{euler.A:F2})");
#endif
            //curPose
        }


        RDP.Pose poseTcpTarget = null;
        private void btnSetRobotTCP_Click(object sender, RoutedEventArgs e)
        {
            popupRobotTCP.IsOpen = true;
        }

        private void btnConfirmSetRobotTCP_Click(object sender, RoutedEventArgs e)
        {
            // 这里可以处理输入框中的数据
            //MessageBox.Show("你输入的是: " + txtTcpStr.Text);
            try
            {
                poseTcpTarget.Position.X = float.Parse(txtTcpX.Text);
                poseTcpTarget.Position.Y = float.Parse(txtTcpY.Text);
                poseTcpTarget.Position.Z = float.Parse(txtTcpZ.Text);
                poseTcpTarget.Euler.C = float.Parse(txtTcpW.Text);
                poseTcpTarget.Euler.B = float.Parse(txtTcpP.Text);
                poseTcpTarget.Euler.A = float.Parse(txtTcpR.Text);

                popupRobotTCP.IsOpen = false;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"输入错误：{ex.ToString()}");
                return;
            }

            var cut_robot = NestWorkflow.Instance.DeviceManager.GetDevice<Robim.Device.Robot.Robot>("robot");
            if (cut_robot == null) return;
            //cut_robot.RpRobotInterface.Mov
        }

        private void btnParseSetRobotTCP_Click(object sender, RoutedEventArgs e)
        {
            string s = txtTcpStr.Text;
            poseTcpTarget = Robim.Data.Process.ProcessExtension.ParsePose(s);

            if (poseTcpTarget == null)
            {
                MessageBox.Show("字符串不合法，请输入下面格式或json：XYZ(-100.00,-608.93,405.53)WPR(-43.39,-88.80,-46.60)");
                return;
            }
            Console.WriteLine(poseTcpTarget.ToStr());

            txtTcpX.Text = poseTcpTarget.Position.X.ToString("F2");
            txtTcpY.Text = poseTcpTarget.Position.Y.ToString("F2");
            txtTcpZ.Text = poseTcpTarget.Position.Z.ToString("F2");
            txtTcpW.Text = poseTcpTarget.Euler.C.ToString("F2");
            txtTcpP.Text = poseTcpTarget.Euler.B.ToString("F2");
            txtTcpR.Text = poseTcpTarget.Euler.A.ToString("F2");
        }

        private void btnSaveWorkpieceOriginPose_Click(object sender, RoutedEventArgs e)
        {
            NestWorkflow?.MacroWorkflow?.GetWorkpieceOriginPose();
        }

        private async void btnConfirmCustomCompensation_Click(object sender, RoutedEventArgs e)
        {
            this.LogInfo($"点击自定义补偿【确认】按钮");
            popupCustomCompensation.IsOpen = false;
            var action = ProfileCutting.Actions.CustomCompensation;
            var caption = "自定义补偿";
            if (MacroWorkflow.Macro?.Tags.HasTag(action.ToString()) == true)
            {
                if (MessageBox.Show($"当前宏已经执行过动作【{caption}】[{action}]，需要重执行吗？\n补偿操作会叠加补偿请慎用！\n也可以通过【复位】按钮复位后再进行重新补偿。",
                        "提示", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
                {
                    return;
                }
            }

            MacroWorkflow.Context.SetParam("custom_compensation", customCompensationPose.PoseData);
            var activityResult = await MacroWorkflow.RunAsync(ProfileCutting.Actions.CustomCompensation);

        }

        private void On_cbDisablePlcBlankingSignal_Click(object sender, RoutedEventArgs e)
        {
            NestWorkflow.DisablePlcBlankingSignal = cbDisablePlcBlankingSignal.IsChecked.Value;
            if (NestWorkflow.DisablePlcBlankingSignal)
            {
                this.LogInfo($"写切割信息功能【开】（屏蔽PLC信号）。\n选中后，切割每个零件前，会把型材和零件信息写入PLC的切割信息部分。\n正常这个功能是由plc完成，手工调试的时候不从头走流程时选这个代替PLC写入机械臂执行必要的信息。");
            }
            else
            {
                this.LogInfo($"写切割信息功能【关】（不屏蔽PLC信号）。\n选中后，切割每个零件前，会把型材和零件信息写入PLC的切割信息部分。\n正常这个功能是由plc完成，手工调试的时候不从头走流程时选这个代替PLC写入机械臂执行必要的信息。");
            }
        }

        private void On_cbSimulationMode(object sender, RoutedEventArgs e)
        {
            NestWorkflow.IsSimulationMode = cbSimulationMode.IsChecked.Value;
            //this.Background = NestWorkflow.IsSimulationMode ? 
            //    new System.Windows.Media.SolidColorBrush(Colors.Orange)
            //    : new System.Windows.Media.SolidColorBrush(Colors.White);
        }
        private void On_ShowMonitorWindow(object sender, RoutedEventArgs e)
        {
            if (cbShowMonitorWindow.IsChecked == true)
            {
                if(NestWorkflow.Instance.ConfigName.Contains("xn"))
                {
                    //MonitorWindow.Show();
                    MonitorForm.Show();
                }
                else if(NestWorkflow.Instance.ConfigName == "ZhongYuan" || NestWorkflow.Instance.ConfigName == "ZhongYuan_sim")
                {
                    MainWindow_zya.Show();
                }
                else
                {
                    MonitorForm.Show();
                }
            }
            else
            {
                if (NestWorkflow.Instance.ConfigName.Contains("xn"))
                {
                    //MonitorWindow.Hide();
                    MonitorForm.Hide();
                }
                else if(NestWorkflow.Instance.ConfigName == "ZhongYuan" || NestWorkflow.Instance.ConfigName == "ZhongYuan_sim")
                {
                    MainWindow_zya.Hide();
                }
                else
                {
                     MonitorForm.Hide();
                }
            }
        }

        private void MonitorWindow_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            cbShowMonitorWindow.IsChecked = MonitorWindow.IsVisible;
        }

        private void Button_Macro_Reset_Click(object sender, RoutedEventArgs e)
        {
            if (MessageBox.Show($"所有补偿包括[型材长度补偿]将和状态全部清零。", "确定复位吗？",
                MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No)
                != MessageBoxResult.Yes)
                return;
            this.LogInfo($"点击了按钮【宏数据和状态复位】");
            MacroWorkflow.Reset();
        }

        private async void OnButtonMoveToStartPoint(object sender, RoutedEventArgs e)
        {
            this.LogInfo($"点击[走到宏起始点]按钮。");
            var robot = NestWorkflow.Executor.CutRobot;
            await NestWorkflow.MacroWorkflow.RunAsync(Actions.MoveToStartPoint);
            return;
        }

        Robim.Robot.Simulation.SimulationWindow SimulationWindow = null;
        private void OnButtonSimulation(object sender, RoutedEventArgs e)
        {
            if (null == SimulationWindow)
            {
                SimulationWindow = new Robot.Simulation.SimulationWindow();
                //SimulationWindow.SimulationControl.LoadRobotSystem(NestWorkflow.Executor.CutRobot.Planner.RobotSystem);

            }
            SimulationWindow.Show();
        }

        private void OnLaserEnable_Checked(object sender, RoutedEventArgs e)
        {
            NestWorkflow.IsLaserEnable = cbLaserEnable.IsChecked == true;
            this.LogInfo($"设置点激光使能:NestWorkflow.IsLaserEnable = {NestWorkflow.IsLaserEnable}。");
        }

        private void txtConfigName_MouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            string[] cfgList = new string[]
            {
                "xn_a",
                "xn_b",
                "ZhongYuan",
                "ZhongYuan_b",
                "xn_b_sim",
            };

            if (e.ClickCount > 1)
            {
                cmbConfigName.Visibility = System.Windows.Visibility.Visible;
                txtConfigName.Visibility = System.Windows.Visibility.Collapsed;
            }
            else
            {
            }
        }

        private void ComboBox_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            ComboBoxItem item = e.AddedItems[0] as ComboBoxItem;
            string configName = item.Content as string;
            this.LogInfo($"配置变为：{configName}");
            NestWorkflow.Cfg.ConfigName = configName;

            txtConfigName.Text = configName;
            cmbConfigName.Visibility = System.Windows.Visibility.Collapsed;
            txtConfigName.Visibility = System.Windows.Visibility.Visible;

            UpdateIconForSprayConfig(configName);
        }

        private async void btnInkjetPrintTest_Click(object sender, RoutedEventArgs e)
        {
            Button btn = (Button)sender;
            string caption = btn.Content as string;
            this.LogInfo($"点击喷码测试按钮：{caption}");

            Robim.Execution.ProfileCutting.ZhongYuan_b.NestWorkflow nestWorkflow = NestWorkflow.Instance as Robim.Execution.ProfileCutting.ZhongYuan_b.NestWorkflow;
            Robim.Execution.ProfileCutting.ZhongYuan_b.NestSprayWorkflow nestSprayWorkflow = nestWorkflow.NestSprayWorkflow as Robim.Execution.ProfileCutting.ZhongYuan_b.NestSprayWorkflow;
            Robim.Execution.ProfileCutting.WaiGaoQiao.NestSprayWorkflow nestSprayWorkflowWGQ = nestWorkflow.NestSprayWorkflow as Robim.Execution.ProfileCutting.WaiGaoQiao.NestSprayWorkflow;
            if (null == nestWorkflow || null == nestSprayWorkflow)
            {
                this.LogError($"这不是中远B的项目！");
                return;
            }
            var printer = NestWorkflow.Instance.DeviceManager.GetDevice<Robim.Device.InkjetPrinter.XinShanLianPUV>();
            if (null == printer)
            {
                this.LogError($"获取喷码机设备失败！");
                return;
            }

            switch (caption)
            {
                case "型材对比":
                    await nestSprayWorkflow.MeasurePrintProfileSize();
                    break;
                case "端面测量":
                    await nestSprayWorkflow.FindProfilePosition();
                    break;
                case "零件喷码":
                    await nestSprayWorkflow.PrintQRCode();
                    break;
                case "小车回Home":
                    await nestSprayWorkflow.RobotGoHome();
                    break;
                case "设备回Home":
                    await nestSprayWorkflow.RobotGoHomeAll();
                    break;
                case "型材喷码":
                    await nestSprayWorkflow.NestPrintQRCode();
                    break;
                case "型材画线":
                    await nestSprayWorkflow.NestPrintLine();
                    break;
                case "启动打印":
                    printer.StartPrint();
                    break;
                case "停止打印":
                    printer.StopPrint();
                    break;
                case "喷码内容发送":
                    await nestSprayWorkflow.WritePrinterContent(nestWorkflow.NestSprayWorkflow.CurPartIndex);
                    break;
                case "画线内容发送":
                    await nestSprayWorkflow.WritePrinterCurveContent();
                    break;
                case "状态获取":
                    printer.GetStatus();
                    break;
                case "清空缓存":
                    printer.ClearBuffer();
                    break;
                case "画逆直线":
                    await nestSprayWorkflow.PrintBendingLine(nestWorkflow.NestSprayWorkflow.CurPartIndex);
                    break;
                case "画装配线":
                    await nestSprayWorkflow.PrintAssemblyLine(nestWorkflow.NestSprayWorkflow.CurPartIndex);
                    break;
                case "按索引画直线":
                    await nestSprayWorkflow.PrintLine();
                    break;
                case "点激光测量":
                    if(nestSprayWorkflowWGQ is null)
                    {
                        this.LogError($"这不是外高桥的项目！");
                        return;
                    }
                    //nestSprayWorkflow.ReadAdjustProcessParam();
                    await nestSprayWorkflowWGQ.LaserMeasurement();
                    break;
                case "删除激光参数文件":
                    if(MessageBox.Show("确定删除激光参数文件吗？", "您确定？", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes)
                    nestSprayWorkflow.RemoveLaserMeasurementParam();
                    break;
                case "板卡连续打印":
                    //printer.StopPrint();
                    //printer.PrintMethodContinuous();
                    await printer.PrintMethodContinuousAsync();
                    //printer.StartPrint();
                    break;
                case "板卡分页打印":
                    //printer.StopPrint();
                    //printer.PrintMethodPaging();
                    await printer.PrintMethodPagingAsync();
                    //printer.StartPrint();
                    break;
            }
        }
        
        #region 重连
        private async void btnReconn_click(object obj, RoutedEventArgs e)
        {
            this.LogInfo("设备重连");
            var device = NestWorkflow.DeviceManager.GetDevice<Robim.Device.InkjetPrinter.XinShanLianPUV>();
            var device_robot = NestWorkflow.DeviceManager.GetDevice<Robim.Device.Robot.Robot>();
            var res = await device_robot.ConnectAsync();
            this.LogInfo("机器人重连：" + res);
            res = await device.reconnect();
            this.LogInfo("喷码机重连：" + res);
        }

        //跳点切割
        private async void OnbtnCutting_click(object obj, RoutedEventArgs e) 
        {
            var ret = await MacroWorkflow.RunAsync(Actions.NextPointArc);
            //ret = await ProcessMacro(partIdx - 1, macroIdx - 1);
            var bret = await NestWorkflow.WaitForRobotFinish(ret, false);
            if (bret != true)
                Logger.Error("跳点切割执行失败");
        }

        private async void TriggerException(object o, RoutedEventArgs e) 
        {
            int selectResult = ExceptionType.SelectedIndex;
            var devicePLC = NestWorkflow.DeviceManager.GetDevice<Robim.Device.PLC.PLC>();
            bool res = false;
            switch (selectResult)
            {
                case 0:
                    Logger.Warn("手动触发切割异常");
                    res = devicePLC.WriteValue(Robim.Device.PLC.ProfilePLC.NodeID_上位机切割状态字节, (byte)201, true);                  
                    break;
                case 1:
                    Logger.Warn("手动触发零件出料异常");
                    res = devicePLC.WriteValue(Robim.Device.PLC.ProfilePLC.NodeID_型材出料上位机状态字节, (byte)206, true);
                    break;
                case 2:
                    Logger.Warn("手动触发喷码异常");
                    res = devicePLC.WriteValue(Robim.Device.PLC.ProfilePLC.NodeID_上位机喷码状态字节, (byte)100, true);
                    break;
                case 3:
                    Logger.Warn("手动触发型材出料异常");
                    res = devicePLC.WriteValue(Robim.Device.PLC.ProfilePLC.NodeID_型材出料上位机状态字节, (byte)207, true);
                    break;
                case 4:
                    Logger.Warn("手动触发小车推料异常");
                    res = devicePLC.WriteValue(Robim.Device.PLC.ProfilePLC.NodeID_上位机切割状态字节, (byte)215, true);
                    break;
                case 5:
                    Logger.Warn("手动触发寻料夹料异常");
                    res = devicePLC.WriteValue(Robim.Device.PLC.ProfilePLC.NodeID_上位机切割状态字节, (byte)214, true);
                    break;
                case 6:
                    Logger.Warn("手动触发机器人回Home异常");
                    res = devicePLC.WriteValue(Robim.Device.PLC.ProfilePLC.NodeID_上位机切割状态字节, (byte)205, true);
                    break;
                case 7:
                    Logger.Warn("手动触发型材对比异常");
                    res = devicePLC.WriteValue(Robim.Device.PLC.ProfilePLC.NodeID_上位机切割状态字节, (byte)216, true);
                    break;
            }
            if (res != true) 
                Logger.Error("触发异常失败：" + res);
        }
        #endregion

        private void On_cbLaserIsTeachingMode(object sender, RoutedEventArgs e)
        {
            NestWorkflow.LocalConfig.LaserExeMode = cbLaserIsTeachingMode.IsChecked.Value ? ExecutionMode.TeachingMode : ExecutionMode.PlanningMode;

        }

        private void btnPowerTest_Click(object sender, RoutedEventArgs e)
        {
            var power = NestWorkflow.DeviceManager.GetDevice<HPR400XD>();
            if(power is null)
            {
                this.LogError($"获取【HPR400XD】电源设备失败！");
                return;
            }

            var gas = power.ReadGasPressure();
            this.LogInfo($"CutGasPresure1={gas.CutGasPresure1:F2} psi, CutGasPresure2={gas.CutGasPresure2:F2} psi");

            // 开弧次数存在机器人R[172]里
            var robot = NestWorkflow.Executor.CutRobot;
            var arcTimes = robot.RpRobotInterface.ReadVarInt("R[172]");
            this.LogInfo($"开弧次数R[172]={arcTimes}");
        }


        private async void OnButtonTest_Click(object sender, RoutedEventArgs e)
        {
            Logger.Info($"点击了按钮【{((Button)sender).Content}】");
            var ret = await NestWorkflow.MacroWorkflow.RunAsync(Actions.NextPointArc);
            return;

            // 读取移位值
            float shiftVal = 100;
            this.LogInfo($"移位切割距离={shiftVal:F2}。");
            var ac = MacroWorkflow.Context.Clone();
            ac.SetParam("SHIFT_VAL", shiftVal);
            await NestWorkflow.MacroWorkflow.RunAsync(Actions.ShiftCutting, ac);
            return;

            Logger.InfoWithContext("点击了按钮。22", ("id", 100), ("name", "foo"));
            Logger.Info($"点击了按钮【{((Button)sender).Content}】33");

            //foreach (var item in Robim.Device.PLC.ProfilePLC.nameValueDict_)
            //{
            //    //this.LogDebug($"{item.Key}: {item.Value}");
            //    Console.WriteLine($"{item.Key, -15}: {item.Value}");
            //}

            var t = async () =>
            {
                var dm = NestWorkflow.Instance.DeviceManager;
                var plc = dm.GetDevice<Robim.Device.PLC.PLC>();

                //await plc.SimTriggerEventAsync("CutStatusChanged", 3);
                if (plc is SimProfilePLC simPlc)
                {
                    simPlc.keyValuePairs[Robim.Device.PLC.ProfilePLC.NodeID_切割控制字节] = "6";
                }
                await Task.Run(() =>
                {
                    plc.SimTriggerEventAsync("CutControlByteChanged", 6);
                });
                await Task.Run(() => {
                    Thread.Sleep(1000);
                });
                if (plc is SimProfilePLC simPlc2)
                {
                    simPlc2.keyValuePairs[Robim.Device.PLC.ProfilePLC.NodeID_切割控制字节] = "0";
                }
                //await plc.SimTriggerEventAsync("CutControlByteChanged", 0);
            };
            await t();
            return;


            this.LogInfo($"点击了按钮【{((Button)sender).Content}】");

            SaveFileDialog sfd = new SaveFileDialog()
            {
                Title = "选择文件",
                FileName = "DeviceManager.json",
                FilterIndex = 1,
                RestoreDirectory = true,
                DefaultExt = "",
                Filter = "JSON文件(*.json)|*.json|所有文件(*.*)|*.*",
                OverwritePrompt = true,
            };
            if (sfd.ShowDialog() != true)
            {
                return;
            }
            string cfgFile = sfd.FileName;
            Robim.Device.DeviceManager.SaveExampleConfigFile(cfgFile);
            //NestWorkflow.Config.LocalConfig ??= new WorkflowLocalConfig();
            //NestWorkflow.Config.LocalConfig.LaserMaxError = 123456;
            //NestWorkflow.Config.LocalConfig.LaserEnableMacroPosition = WorkflowConfig.Types.MacroPosition.Left | WorkflowConfig.Types.MacroPosition.Right;
            //NestWorkflow.SaveCfgToFile(NestWorkflow.Config, cfgFile);

            MessageBox.Show($"{cfgFile} saved.");
            return;


            await NestWorkflow.SimPlcFullWorkflow();
            return;


            var signal = NestWorkflow.Instance.GetSignal(1);
            if (null == signal || signal.State == NestWorkflow.SignalState.Off)
            {
                NestWorkflow.Instance.SetSignal(1, NestWorkflow.SignalState.On, "桁架开");
            }
            else
            {
                NestWorkflow.Instance.SetSignal(1, NestWorkflow.SignalState.Off, "关了");
            }

            return;

            NestWorkflow.test();
            return;

            //this.MouseEnter


            var dm = NestWorkflow.Instance.DeviceManager;
            var plc = dm.GetDevice<Robim.Device.PLC.PLC>();
            var powerConsumption = plc.ReadNamedValueAsync<double>("能耗");
            var airPressure = plc.ReadNamedValueAsync<double>("气压");
            this.LogInfo($"能耗={powerConsumption:F2}W");
            this.LogInfo($"气压={airPressure:F2}MPA");
        }

        private void OnButtonGenPostScript(object sender, RoutedEventArgs e)
        {
            OpenFileDialog ofd = new OpenFileDialog()
            {
                Title = "选择文件",
                FileName = string.Empty,
                FilterIndex = 1,
                RestoreDirectory = true,
                DefaultExt = "",
                Filter = "JSON文件(*.json)|*.json|所有文件(*.*)|*.*",
            };
            if (ofd.ShowDialog() != true)
            {
                return;
            }

            RDP.Process proc = Robim.Data.Utility.FromJsonFile<RDP.Process>(ofd.FileName);
            if(null == proc)
            {
                MessageBox.Show($"读取文件：{ofd.FileName}，错误！");
                return;
            }
            var printRobot = NestWorkflow.DeviceManager.GetDevice<Robim.Device.Robot.Robot>("spray_robot");
            var src = printRobot.GenerateRobotProgram(proc);
            string srcFileName = Path.Combine(Path.GetDirectoryName(ofd.FileName), src.Name);
            System.IO.File.WriteAllText(srcFileName, src.Content);
            this.LogDebug($"生成{srcFileName}");
        }

        //private async void OnButtonPlanAcc(object sender, RoutedEventArgs e)
        //{
        //    // 读取当前状态 → 取反 → 写入文件
        //    var currentState = Robim.Execution.Planner.PlanConfigFileHelper.ReadUseNestPlan();
        //    var newState = !currentState;
        //    Robim.Execution.Planner.PlanConfigFileHelper.WriteUseNestPlan(newState);

        //    // 更新按钮UI
        //    var button = sender as Button;
        //    button.Content = newState ? "规划加速：开启" : "规划加速：关闭";
        //    button.Background = newState ? System.Windows.Media.Brushes.Green : System.Windows.Media.Brushes.Gray;
        //    Console.WriteLine($"规划加速状态已切换：{newState}");
        //}

        //private async void OnButtonForceCompute(object sender, RoutedEventArgs e)
        //{
        //    // 读取当前强制重算状态 → 取反 → 写入文件
        //    var currentState = Robim.Execution.Planner.PlanConfigFileHelper.ReadForceRecalc();
        //    var newState = !currentState;
        //    Robim.Execution.Planner.PlanConfigFileHelper.WriteForceRecalc(newState);

        //    // 更新按钮UI（和规划加速按钮风格一致）
        //    var button = sender as Button;
        //    button.Content = newState ? "强制重算：开启" : "强制重算：关闭";
        //    button.Background = newState ? System.Windows.Media.Brushes.OrangeRed : System.Windows.Media.Brushes.Gray; // 用不同颜色区分功能
        //    Console.WriteLine($"强制重算状态已切换：{newState}");
        //}

        private void cbPlanAccChanged(object sender, RoutedEventArgs e)
        {
            var currentState = cbPlanAcc.IsChecked.Value;
            Robim.Execution.Planner.PlanConfigFileHelper.WriteUseNestPlan(currentState);
        }

        private void cbForceComputeChanged(object sender, RoutedEventArgs e)
        {
            var currentState = cbForceCompute.IsChecked.Value;
            Robim.Execution.Planner.PlanConfigFileHelper.WriteForceRecalc(currentState);
        }

        private void cbStopPlanChanged(object sender, RoutedEventArgs e)
        {
            var stopPlanFlagFilePath = GetStopPlanFlagFilePath();

            try
            {
                if (cbStopPlan.IsChecked == true)
                {
                    if (!File.Exists(stopPlanFlagFilePath))
                    {
                        using (File.Create(stopPlanFlagFilePath))
                        {
                        }
                    }
                }
                else if (File.Exists(stopPlanFlagFilePath))
                {
                    File.Delete(stopPlanFlagFilePath);
                }
            }
            catch (Exception ex)
            {
                this.LogError($"设置停止规划标记文件失败：{ex.Message}");
            }
        }

        private static string GetStopPlanFlagFilePath()
        {
            return Path.Combine(AppContext.BaseDirectory, StopPlanFlagFileName);
        }

        private void cbUseSprayPlanChanged(object sender, RoutedEventArgs e)
        {
            var useSprayPlanFlagFilePath = GetUseSprayPlanFilePath();

            try
            {
                if (cbUseSprayPlan.IsChecked == true)
                {
                    if (!File.Exists(useSprayPlanFlagFilePath))
                    {
                        using (File.Create(useSprayPlanFlagFilePath))
                        {
                        }
                    }
                }
                else if (File.Exists(useSprayPlanFlagFilePath))
                {
                    File.Delete(useSprayPlanFlagFilePath);
                }
            }
            catch (Exception ex)
            {
                this.LogError($"设置使用喷码站规划标记文件失败：{ex.Message}");
            }
        }

        private static string GetUseSprayPlanFilePath()
        {
            return Path.Combine(AppContext.BaseDirectory, UseSprayPlanFileName);
        }

        private async void OnWgqDebugFunction(object sender, RoutedEventArgs e)
        {
            Button btn = (Button)sender;
            string caption = btn.Content as string;

            this.LogInfo($"点击了外高桥调试按钮[{caption}]");

            //if (NestWorkflow == null)
            //{
            //    this.LogError("NestWorkflow == null");
            //    return;
            //}

            ActivityResult activityResult = null;
            ProfileCutting.Actions action = Actions.Unknown;
            ActivityContext context = (ActivityContext)MacroWorkflow.Context.Clone();

            Robim.Execution.ProfileCutting.WaiGaoQiao.NestWorkflow? WgqNestWorkflow = NestWorkflow.Instance as Robim.Execution.ProfileCutting.WaiGaoQiao.NestWorkflow;
            Robim.Execution.ProfileCutting.WaiGaoQiao.NestSprayWorkflow? sparyNestWorkflow = WgqNestWorkflow?.NestSprayWorkflow as Robim.Execution.ProfileCutting.WaiGaoQiao.NestSprayWorkflow;
            if ( null == WgqNestWorkflow)
            {
                this.LogError("这不是外高桥的项目！");
                return;
            }
            switch (caption)
            {
                case "去底漆补偿编辑":
                    var editWindow = new PrimerRemovalCompensationEditWindow();
                    editWindow.ShowDialog();
                    break;
                case "分料到A线":
                case "分料到B线":
                    if (WgqNestWorkflow.NestSprayWorkflow?.Nest?.Id == null)
                    {
                        this.LogError("无当前喷码型材信息，无法进行分料操作。");
                        MessageBox.Show("无当前喷码型材信息，无法进行分料操作。");
                        return;
                    }
                    activityResult = await sparyNestWorkflow?.SetCuttingOrder(WgqNestWorkflow.NestSprayWorkflow?.Nest?.Id, "分料到A线" == caption ?
                        ProfileCutting.WaiGaoQiao.NestSprayWorkflow.分料位置_Value.A线 :
                        ProfileCutting.WaiGaoQiao.NestSprayWorkflow.分料位置_Value.B线);
                    break;

                default:
                    break;
            }
        }
            /// <summary>
            /// 当配置名包含"喷码"时，在原始图标上叠加一个二维码/喷码标识，使其一眼可辨。
            /// </summary>
            private void UpdateIconForSprayConfig(string configName)
            {
                try
                {
                    var baseImage = new BitmapImage(new Uri("pack://application:,,,/Robim.Execution.Test;component/Image/LOGO_1.png"));

                    if (configName == null || !configName.Contains("喷码"))
                    {
                        Icon = baseImage;
                        return;
                    }

                    int size = Math.Max(baseImage.PixelWidth, baseImage.PixelHeight);
                    if (size <= 0) size = 64;

                    var dv = new DrawingVisual();
                    using (var dc = dv.RenderOpen())
                    {
                        // 绘制原始图标
                        dc.DrawImage(baseImage, new Rect(0, 0, size, size));

                        // 在右下角绘制一个简化的二维码（QR code）图案作为喷码标识
                        double qrSize = size * 0.45;
                        double qrX = size - qrSize - size * 0.02;
                        double qrY = size - qrSize - size * 0.02;

                        // 白色背景 + 边框
                        dc.DrawRoundedRectangle(System.Windows.Media.Brushes.White, new System.Windows.Media.Pen(System.Windows.Media.Brushes.Black, size * 0.015),
                            new Rect(qrX - size * 0.02, qrY - size * 0.02, qrSize + size * 0.04, qrSize + size * 0.04),
                            size * 0.02, size * 0.02);

                        double cell = qrSize / 7.0;
                        var darkBrush = System.Windows.Media.Brushes.Black;

                        // 辅助方法：画一个 QR 定位角标（3x3 回字形）
                        void DrawFinder(double fx, double fy)
                        {
                            // 外框 3x3
                            dc.DrawRectangle(darkBrush, null, new Rect(fx, fy, cell * 3, cell * 3));
                            // 内白 1x1
                            dc.DrawRectangle(System.Windows.Media.Brushes.White, null, new Rect(fx + cell * 0.6, fy + cell * 0.6, cell * 1.8, cell * 1.8));
                            // 中心点
                            dc.DrawRectangle(darkBrush, null, new Rect(fx + cell * 1.1, fy + cell * 1.1, cell * 0.8, cell * 0.8));
                        }

                        // 三个定位角标
                        DrawFinder(qrX, qrY);                                 // 左上
                        DrawFinder(qrX + cell * 4, qrY);                      // 右上
                        DrawFinder(qrX, qrY + cell * 4);                      // 左下

                        // 数据区域的一些随机小方块，模拟 QR 数据
                        int[][] dataCells = new[]
                        {
                            new[] {4, 4}, new[] {5, 4}, new[] {4, 5}, new[] {6, 5},
                            new[] {5, 5}, new[] {4, 6}, new[] {6, 6}, new[] {5, 6},
                            new[] {3, 3}, new[] {6, 4}, new[] {3, 5}, new[] {3, 6},
                        };
                        foreach (var p in dataCells)
                        {
                            dc.DrawRectangle(darkBrush, null,
                                new Rect(qrX + p[0] * cell, qrY + p[1] * cell, cell * 0.85, cell * 0.85));
                        }
                    }

                    var rtb = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
                    rtb.Render(dv);
                    Icon = rtb;
                }
                catch
                {
                    // 如果图标叠加失败，不影响程序正常运行
                }
            }
        }
    }