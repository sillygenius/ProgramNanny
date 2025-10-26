using Robim.Execution.Monitor;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Forms.Integration;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace Robim.Execution.Test.Monitor.zhongyuan_a
{
    /// <summary>
    /// MainWindow_zya.xaml 的交互逻辑
    /// </summary>
    public partial class MainWindow_zya : Window
    {
        private static volatile MainWindow_zya _MainWindow_zyaInstance;
		 public static MainWindow_zya MainWindow_zyaInstance
		{
			get
			{
				if (_MainWindow_zyaInstance == null)
				{
					_MainWindow_zyaInstance = new MainWindow_zya();
				}
				return _MainWindow_zyaInstance;
			}
		}
        public MainWindow_zya()
        {
            InitializeComponent();
			var userControl = new DebuggingWindowUserControl_zya();
			MainContentArea.Content = userControl;
        }
		private void Window_Closed(object sender, EventArgs e)
		{
			_MainWindow_zyaInstance = null;
			if (robotExternalControlUserControl != null)
			{
				robotExternalControlUserControl.更新机器人状态timer.Enabled = false;
			}
			robotExternalControlUserControl = null;
			debuggingWindowUserControl_zya = null;
            transformationCoordinatesUserControl = null;

        }

		#region 菜单栏
		private void RobimExecutionLog查询_Click(object sender, RoutedEventArgs e)
		{
			// 实例化 WinForm 窗体
			RobimExecutionLogQueryForm winForm = new RobimExecutionLogQueryForm();

            // 提取窗体中的某个控件（例如 Panel）
            System.Windows.Forms.Control winFormControl = winForm.Controls["panel1"];;

			// 将 WinForm 控件添加到容器
			winFormsHost.Child = winFormControl;
			MainContentArea.Content = null;	
        }

		private void RobimLog查询_Click(object sender, RoutedEventArgs e)
		{
			RobimLogQueryForm robimLogQueryForm = new RobimLogQueryForm();
            robimLogQueryForm.Show();
			
		}

        RobotExternalControlUserControl robotExternalControlUserControl;
        private void 机器人外部控制_Click(object sender, RoutedEventArgs e)
		{
			debuggingWindowUserControl_zya = null;
			transformationCoordinatesUserControl = null;
            winFormsHost.Child = null;
			robotExternalControlUserControl = RobotExternalControlUserControl.RobotExternalControlUserControlInstance;
            robotExternalControlUserControl.更新机器人状态timer.Enabled = false;
            MainContentArea.Content = robotExternalControlUserControl;
		}

        DebuggingWindowUserControl_zya debuggingWindowUserControl_zya;
        private void 调试窗口_Click(object sender, RoutedEventArgs e)
		{
			if (robotExternalControlUserControl != null)
			{
				robotExternalControlUserControl.更新机器人状态timer.Enabled = false;
			}
			robotExternalControlUserControl = null;
			transformationCoordinatesUserControl = null;
            winFormsHost.Child = null;
			debuggingWindowUserControl_zya = new DebuggingWindowUserControl_zya();
			MainContentArea.Content = debuggingWindowUserControl_zya;
			
		}

        private void 加载nest文件_Click(object sender, RoutedEventArgs e)
        {
            // 实例化 WinForm 窗体
            LoadNestForm_zya winForm = new LoadNestForm_zya();

            // 提取窗体中的某个控件（例如 Panel）
            System.Windows.Forms.Control winFormControl = winForm.Controls["panel1"]; ;

            // 将 WinForm 控件添加到容器
            winFormsHost.Child = winFormControl;
            MainContentArea.Content = null;
        }

		TransformationCoordinatesUserControl transformationCoordinatesUserControl;
        private void 坐标转换_Click(object sender, RoutedEventArgs e)
        {
            debuggingWindowUserControl_zya = null;
			robotExternalControlUserControl = null;
            winFormsHost.Child = null;
            transformationCoordinatesUserControl = TransformationCoordinatesUserControl.TransformationCoordinatesUserControlInstance;
            MainContentArea.Content = transformationCoordinatesUserControl;
        }

        #endregion

        private void MainContentChanged(object sender, DependencyPropertyChangedEventArgs e)
		{
			winFormsHost.Child = null;
		}

		private void winFormsHostChanged(object sender, ChildChangedEventArgs e)
		{
			MainContentArea.Content = null;	
		}
    }
}
