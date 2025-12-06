using Robim.Execution.ProfileCutting;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using Color = System.Windows.Media.Color;

namespace Robim.Execution.Test.Monitor.zhongyuan_a
{
    /// <summary>
    /// DebuggingWindowUserControl_zya.xaml 的交互逻辑
    /// </summary>
    public partial class DebuggingWindowUserControl_zya : System.Windows.Controls.UserControl
    {
		public NestWorkflow NestWorkflow
        {
            get
            {
                return NestWorkflow.Instance;
            }
        }

        private static volatile DebuggingWindowUserControl_zya _DebuggingWindowUserControl_zyaInstance;
		 public static DebuggingWindowUserControl_zya DebuggingWindowUserControl_zyaInstance
		{
			get
			{
				if (_DebuggingWindowUserControl_zyaInstance == null)
				{
					_DebuggingWindowUserControl_zyaInstance = new DebuggingWindowUserControl_zya();
				}
				return _DebuggingWindowUserControl_zyaInstance;
			}
		}
        public DebuggingWindowUserControl_zya()
        {
            InitializeComponent();
			跳过型材定位步骤.IsChecked = ((Robim.Execution.ProfileCutting.ZhongYuan.NestWorkflow)NestWorkflow).SkipProfilePositioningStep;
            跳过点激光测量动作直接读机器人点激光值.IsChecked = ((Robim.Execution.ProfileCutting.ZhongYuan.NestWorkflow)NestWorkflow).SkipPointLaserMeasurementStep;
            跳过推料至切割房前传感器位.IsChecked = ((Robim.Execution.ProfileCutting.ZhongYuan.NestWorkflow)NestWorkflow).SkipPushProfileToCuttinRoomSensorPosition;
			跳过推料至点激光测量粗定位.IsChecked = ((Robim.Execution.ProfileCutting.ZhongYuan.NestWorkflow)NestWorkflow).SkipPushProfileToLaserMeasurementRoughPositioning;
            空跑流程.IsChecked = ((Robim.Execution.ProfileCutting.ZhongYuan.NestWorkflow)NestWorkflow).EmptyRunProcess;
            跳过机器人在home位手动外部轴禁止运动功能.IsChecked = ((Robim.Execution.ProfileCutting.ZhongYuan.NestWorkflow)NestWorkflow).SkipRobotHomeExternalAxisMovement;

            // 获取带描述的枚举项列表
            var workflowTypeItems = Enum.GetValues(typeof(NestWorkflowEventType))
                            .Cast<NestWorkflowEventType>()
                            .Select(e => new
                            {
                                Value = e,
                                Description = GetEnumDescription(e)
                            })
                            .ToList();

            workflowTypeComboBox.ItemsSource = workflowTypeItems;
            workflowTypeComboBox.DisplayMemberPath = "Description";
            workflowTypeComboBox.SelectedValuePath = "Value";

            workflowTypeComboBox.SelectedValue = NestWorkflowEventType.Unknown;

            var activityEventItems = Enum.GetValues(typeof(Workflow.ActivityEvent))
                            .Cast<Workflow.ActivityEvent>()
                            .Select(e => new
                            {
                                Value = e,
                                Description = GetEnumDescription(e)
                            })
                            .ToList();

            activityEventComboBox.ItemsSource = activityEventItems;
            activityEventComboBox.DisplayMemberPath = "Description";
            activityEventComboBox.SelectedValuePath = "Value";

            // 设置默认选中项
            activityEventComboBox.SelectedValue = Workflow.ActivityEvent.Unknown;
        }

        #region 辅助方法
        private string GetEnumDescription<T>(T value) where T : struct, Enum
        {
            var field = typeof(T).GetField(value.ToString());
            if (field != null)
            {
                var attr = field.GetCustomAttribute<DescriptionAttribute>();
                return attr?.Description ?? value.ToString();
            }
            return value.ToString();
        }
        #endregion

        #region 复选框
        private void 跳过推料至切割房前传感器位_Click(object sender, RoutedEventArgs e)
		{
			((Robim.Execution.ProfileCutting.ZhongYuan.NestWorkflow)NestWorkflow).SkipPushProfileToCuttinRoomSensorPosition = (bool)跳过推料至切割房前传感器位.IsChecked;
        }

		private void 跳过推料至点激光测量粗定位_Click(object sender, RoutedEventArgs e)
		{
			((Robim.Execution.ProfileCutting.ZhongYuan.NestWorkflow)NestWorkflow).SkipPushProfileToLaserMeasurementRoughPositioning = (bool)跳过推料至点激光测量粗定位.IsChecked;
		}
		private void 跳过型材定位步骤_Click(object sender, RoutedEventArgs e)
		{
			((Robim.Execution.ProfileCutting.ZhongYuan.NestWorkflow)NestWorkflow).SkipProfilePositioningStep = (bool)跳过型材定位步骤.IsChecked;
		}

		private void 跳过点激光测量动作直接读机器人点激光值_Click(object sender, RoutedEventArgs e)
		{
			((Robim.Execution.ProfileCutting.ZhongYuan.NestWorkflow)NestWorkflow).SkipPointLaserMeasurementStep = (bool)跳过点激光测量动作直接读机器人点激光值.IsChecked;
		}

		private void 空跑流程_Click(object sender, RoutedEventArgs e)
		{
			((Robim.Execution.ProfileCutting.ZhongYuan.NestWorkflow)NestWorkflow).EmptyRunProcess = (bool)空跑流程.IsChecked;
		}

        private void 跳过机器人在home位手动外部轴禁止运动功能_Click(object sender, RoutedEventArgs e)
        {
            ((Robim.Execution.ProfileCutting.ZhongYuan.NestWorkflow)NestWorkflow).SkipRobotHomeExternalAxisMovement = (bool)跳过机器人在home位手动外部轴禁止运动功能.IsChecked;
        }


        #endregion

        #region 按钮
        private void 写入机器人_Click(object sender, RoutedEventArgs e)
        {
            写入机器人.Background = new SolidColorBrush(Colors.Blue);
            var cut_robot = NestWorkflow.Instance.DeviceManager.GetDevice<Robim.Device.Robot.Robot>("robot");
            var intR = cut_robot.RpRobotInterface.WriteVar(R地址.Text.Trim(), R值.Text.Trim(), (int)1);
            if (intR == 0)
            {
                写入机器人.Background = new SolidColorBrush(Colors.LightGray);
            }
            else
            {
                写入机器人.Background = new SolidColorBrush(Colors.LightGray);
            }
        }

        private void 强制零件状态Button_Click(object sender, RoutedEventArgs e)
        {
            if (workflowTypeComboBox.SelectedValue is NestWorkflowEventType workflowTypeEventType && NestWorkflow is Robim.Execution.ProfileCutting.ZhongYuan.NestWorkflow workflow && activityEventComboBox.SelectedValue is Workflow.ActivityEvent activityEventType)
            {
                workflow.OrderPartStatusChange(workflowTypeEventType, activityEventType);
            }
            else
            {
                Console.WriteLine("请选择有效类型且确保 NestWorkflow 已初始化。");
            }
        }
        #endregion


    }
}
