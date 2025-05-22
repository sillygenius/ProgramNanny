using Microsoft.Extensions.Logging;
using Robim.Data.Process.Cutting;
using Robim.Device.PLC;
using Robim.Execution.ProfileCutting;
using RP.Log;
using System.Data;
using System.Windows;
using OpenFileDialog = Microsoft.Win32.OpenFileDialog;
using ILogger = RP.Log.ILogger;
using Robim.Execution.Test.Monitor;

namespace Robim.Execution.Monitor
{
    public partial class MonitorForm : Form, RP.Log.ILoggerHost
    {
        private static volatile MonitorForm _MonitorFormInstance; // 使用volatile确保多线程下的可见性

        private static object syncRoot = new Object();

        public NestWorkflow NestWorkflow
        {
            get
            {
                return NestWorkflow.Instance;
            }
        }

        public ILogger Logger { get; set; }

        public MonitorForm()
        {
            InitializeComponent();
            //this.ControlBox = false;
            工单下切割任务按顺序排序checkBox.Checked = NestWorkflow.TaskSequenceEnable;
            屏蔽向中控发送数据checkBox.Checked = NestWorkflow.DataSentToCentralControllerIsBlocked;
            屏蔽重复向下料视觉发送下料零件信息PartId校验checkBox.Checked = NestWorkflow.RepeatDataSentToUpLoadCamIsBlocked;
            屏蔽进行零件重复加工的判断checkBox.Checked = !NestWorkflow.IsCheckPartDuplicate;
            跳过型材定位步骤checkBox.Checked = ((Robim.Execution.ProfileCutting.ZhongYuan.NestWorkflow)NestWorkflow).SkipProfilePositioningStep;
            跳过点激光测量动作直接读机器人点激光值checkBox.Checked = ((Robim.Execution.ProfileCutting.ZhongYuan.NestWorkflow)NestWorkflow).SkipPointLaserMeasurementStep;
            跳过推料步骤checkBox.Checked = ((Robim.Execution.ProfileCutting.ZhongYuan.NestWorkflow)NestWorkflow).SkipPushProfile;

            NestWorkflow.NestLoadFileWorkflow.NestChanged += (sender, e) =>
            {
                //假设 nestNameTextBox 是你的 WinForms TextBox 控件。
                // 如果事件处理程序不是在 UI 线程中调用，则需要使用 Invoke 方法。
                if (txtNestNametextBox.InvokeRequired)
                {
                    //使用匿名方法或 lambda 表达式来传递要执行的操作
                    txtNestNametextBox.Invoke((Action)(() =>
                    {
                        string serialNumber = NestWorkflow.NestLoadFileWorkflow.Nest?.SerialNumber ?? "未知序列号";
                        txtNestNametextBox.Text = serialNumber;
                    }));
                }
                else
                {
                    //如果已经在 UI 线程中，直接更新文本框
                    string serialNumber = NestWorkflow.NestLoadFileWorkflow.Nest?.SerialNumber ?? "未知序列号";
                    txtNestNametextBox.Text = serialNumber;
                }
            };

            NestWorkflow.NestLoadFileWorkflow.CurPartChanged += (object? sender, EventArgs e) =>
            {
                if (PartIndexlabel.InvokeRequired)
                {
                    PartIndexlabel.Invoke((Action)(() =>
                    {
                        PartIndexlabel.Text = $"零件索引：{(NestWorkflow.NestLoadFileWorkflow.CurPartIndex + 1).ToString()}/{NestWorkflow.NestLoadFileWorkflow.PartCount}";
                    }));
                }
                else
                {
                    PartIndexlabel.Text = $"零件索引：{(NestWorkflow.NestLoadFileWorkflow.CurPartIndex + 1).ToString()}/{NestWorkflow.NestLoadFileWorkflow.PartCount}";
                }

                if (GenPartNametextBox.InvokeRequired)
                {
                    GenPartNametextBox.Invoke((Action)(() =>
                    {
                        GenPartNametextBox.Text = $"零件编号：{(NestWorkflow.NestLoadFileWorkflow.Nest.Parts[NestWorkflow.NestLoadFileWorkflow.CurPartIndex]?.SerialNumber)?.ToString()}";
                    }));
                }
                else
                {
                    GenPartNametextBox.Text = $"零件编号：{(NestWorkflow.NestLoadFileWorkflow.Nest.Parts[NestWorkflow.NestLoadFileWorkflow.CurPartIndex]?.SerialNumber)?.ToString()}";
                }
            };
        }

        public static MonitorForm MonitorFormInstance
        {
            get
            {
                if (_MonitorFormInstance == null)
                {
                    lock (syncRoot)
                    {
                        if (_MonitorFormInstance == null)
                        {
                            _MonitorFormInstance = new MonitorForm();
                        }
                    }
                }
                return _MonitorFormInstance;
            }
        }

        public RobotExternalControlWindow RobotExternalControlWindow
        {
            get
            {
                return RobotExternalControlWindow.RobotExternalControlInstance;
            }
        }


        private void RobimExecutionLog查询ToolStripMenuItem_Click(object sender, EventArgs e)
        {
            RobimExecutionLogQueryForm robimExecutionLogQueryForm = new RobimExecutionLogQueryForm();
            robimExecutionLogQueryForm.Show();
        }

        private void robimLog查询ToolStripMenuItem_Click(object sender, EventArgs e)
        {
            RobimLogQueryForm robimLogQueryForm = new RobimLogQueryForm();
            robimLogQueryForm.Show();

        }

        private void MonitorForm_FormClosed(object sender, FormClosedEventArgs e)
        {
            _MonitorFormInstance = null;
        }

        private void OrderRecord查询ToolStripMenuItem_Click(object sender, EventArgs e)
        {
            OrderRecordQueryForm orderRecordQueryForm = new OrderRecordQueryForm();
            orderRecordQueryForm.Show();
        }

        private void MonitorForm_Load(object sender, EventArgs e)
        {

        }

        #region 复选框

        private void 工单下切割任务按顺序排序checkBox_CheckedChanged(object sender, EventArgs e)
        {
            NestWorkflow.TaskSequenceEnable = 工单下切割任务按顺序排序checkBox.Checked;
        }

        private void 屏蔽向中控发送数据checkBox_CheckedChanged(object sender, EventArgs e)
        {
            NestWorkflow.DataSentToCentralControllerIsBlocked = 屏蔽向中控发送数据checkBox.Checked;
        }

        private void 屏蔽重复向下料视觉发送下料零件信息PartId校验checkBox_CheckedChanged(object sender, EventArgs e)
        {
            NestWorkflow.RepeatDataSentToUpLoadCamIsBlocked = 屏蔽重复向下料视觉发送下料零件信息PartId校验checkBox.Checked;
        }

        private void 屏蔽进行零件重复加工的判断checkBox_CheckedChanged(object sender, EventArgs e)
        {
            NestWorkflow.IsCheckPartDuplicate = !屏蔽进行零件重复加工的判断checkBox.Checked;
        }

        private void 跳过型材定位步骤checkBox_CheckedChanged(object sender, EventArgs e)
        {
            ((Robim.Execution.ProfileCutting.ZhongYuan.NestWorkflow)NestWorkflow).SkipProfilePositioningStep = 跳过型材定位步骤checkBox.Checked;
        }

        private void 跳过点激光测量动作直接读机器人点激光值checkBox_CheckedChanged(object sender, EventArgs e)
        {
            ((Robim.Execution.ProfileCutting.ZhongYuan.NestWorkflow)NestWorkflow).SkipPointLaserMeasurementStep = 跳过点激光测量动作直接读机器人点激光值checkBox.Checked;
        }

        private void 空跑流程checkBox_CheckedChanged(object sender, EventArgs e)
        {
            ((Robim.Execution.ProfileCutting.ZhongYuan.NestWorkflow)NestWorkflow).EmptyRunProcess = 空跑流程checkBox.Checked;
        }

        private void 跳过推料步骤checkBox_CheckedChanged(object sender, EventArgs e)
        {
            ((Robim.Execution.ProfileCutting.ZhongYuan.NestWorkflow)NestWorkflow).SkipPushProfile = 跳过推料步骤checkBox.Checked;
        }
        #endregion

        #region 按钮
        private void OnButtonSelectNestFilebutton_Click(object sender, EventArgs e)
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
                txtNestFiletextBox.Text = ofd.FileName;
                OnButtonLoadNest(sender, e);
            }
        }

        private void OnButtonLoadNest(object sender, EventArgs e)
        {
            this.LogInfo($"点击了加载Nest按钮[{txtNestFiletextBox.Text}]");

            Nest nest = Robim.Data.Utility.FromJsonFile<Nest>(txtNestFiletextBox.Text);
            NestWorkflow.NestLoadFileWorkflow.Nest = nest;
            NestWorkflow.NestLoadFileWorkflow.CurPartIndex = 0;
            //Robim.Data.Process.Process proc1 = Robim.Data.Utility.FromJsonFile<Robim.Data.Process.Process>(@"D:\Download\macroL.json");
            //Robim.Data.Process.Process proc2 = Robim.Data.Utility.FromJsonFile<Robim.Data.Process.Process>(@"D:\Download\macroR.json");
            //nest.Parts[0].LeftMacro.PlannedProcess = proc2;
            //nest.Parts[0].RightMacro.PlannedProcess = proc1;
            //nest.ToJsonFile("nest_planned.json", true);
        }

        private async void OnButtonWritePlcUnloadPartInfobutton_Click(object sender, EventArgs e)
        {
            string devStr = (cbWriteUnloadInfoToVisioncheckBox.Checked ? "视觉" : "PLC");
            var isLastNestAndPart = this.NestWorkflow.NestLoadFileWorkflow.Nest.IsLastNest && NestWorkflow.NestLoadFileWorkflow.IsLastPart;
            var dict = ProfilePLC.BlankPartToDictionary(NestWorkflow.NestLoadFileWorkflow.Nest, NestWorkflow.NestLoadFileWorkflow.CurPartIndex, isLastNestAndPart);
            string content = string.Join(Environment.NewLine, dict.Select(kvp => kvp.Key + " = " + kvp.Value.ToString()).ToArray());

            if (System.Windows.MessageBox.Show(content, $"确定写零件下料信息给{devStr}吗？", MessageBoxButton.YesNo) != MessageBoxResult.Yes)
                return;

            this.LogInfo($"点击[写零件下料信息]按钮。写给:{devStr}");
            if (cbWriteUnloadInfoToVisioncheckBox.Checked)
            {
                NestWorkflow.WriteBlankingPartData(dict);
            }
            else
            {
                await NestWorkflow.NestLoadFileWorkflow.WriteUnloadPartToPlc();
            }
        }

        private async void OnButtonWritePlcUnloadProfileInfobutton_Click(object sender, EventArgs e)
        {
            string devStr = (cbWriteUnloadInfoToVisioncheckBox.Checked ? "视觉" : "PLC");
            var isLastNestAndPart = this.NestWorkflow.NestLoadFileWorkflow.Nest.IsLastNest && NestWorkflow.NestLoadFileWorkflow.IsLastPart;
            var dict = ProfilePLC.BlankProfileToDictionary(NestWorkflow.NestLoadFileWorkflow.Nest);
            string content = string.Join(Environment.NewLine, dict.Select(kvp => kvp.Key + " = " + kvp.Value.ToString()).ToArray());

            if (System.Windows.MessageBox.Show(content, $"确定写余料下料信息给{devStr}吗？", MessageBoxButton.YesNo) != MessageBoxResult.Yes)
                return;
            this.LogInfo($"点击[写余料下料信息]按钮。");
            if (cbWriteUnloadInfoToVisioncheckBox.Checked)
            {
                NestWorkflow.WriteBlankingPartData(dict);
            }
            else
            {
                await NestWorkflow.NestLoadFileWorkflow.WriteUnloadProfileToPlc();
            }
        }

        private void OnButtonPrevPartbutton_Click(object sender, EventArgs e)
        {
            this.LogInfo($"点击零件[<-]按钮。NestWorkflow.NestLoadFileWorkflow.CurPartIndex={NestWorkflow.NestLoadFileWorkflow.CurPartIndex}");
            NestWorkflow.NestLoadFileWorkflow.CurPartIndex -= 1;
            this.LogInfo($"NestWorkflow.NestLoadFileWorkflow.CurPartIndex={NestWorkflow.NestLoadFileWorkflow.CurPartIndex}");
        }

        private void OnButtonNextPartbutton_Click(object sender, EventArgs e)
        {
            this.LogInfo($"点击零件[<-]按钮。NestWorkflow.NestLoadFileWorkflow.CurPartIndex={NestWorkflow.NestLoadFileWorkflow.CurPartIndex}");
            NestWorkflow.NestLoadFileWorkflow.CurPartIndex += 1;
            this.LogInfo($"NestWorkflow.NestLoadFileWorkflow.CurPartIndex={NestWorkflow.NestLoadFileWorkflow.CurPartIndex}");
        }

        /// <summary>
        /// 机器人外部控件窗口
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void RobotExternalControbutton_Click(object sender, EventArgs e)
        {
            RobotExternalControlWindow.Show();
        }

        private void WriteRValueToRobotButton_Click(object sender, EventArgs e)
        {
            WriteRValueToRobotButton.BackColor = Color.Blue;
            var cut_robot = NestWorkflow.Instance.DeviceManager.GetDevice<Robim.Device.Robot.Robot>("robot");
            var intR = cut_robot.RpRobotInterface.WriteVar(R地址textBox.Text.Trim(), R值textBox.Text.Trim(), (int)1);
            if (intR == 0)
            {
                WriteRValueToRobotButton.BackColor = Color.Green;
            }
            else
            {
                WriteRValueToRobotButton.BackColor = Color.Red;
            }
        }
        #endregion


        
    }
}
