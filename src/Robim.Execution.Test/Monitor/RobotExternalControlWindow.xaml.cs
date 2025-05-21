using Org.BouncyCastle.Asn1.X509;
using Robim.Data.Device;
using Robim.Execution.ProfileCutting.JingHang;
using RP.Log;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using static Robim.Execution.Test.Monitor.RobotExternalControlWindow;
using Application = System.Windows.Application;
using Color = System.Windows.Media.Color;
using ILogger = RP.Log.ILogger;

namespace Robim.Execution.Test.Monitor
{
	/// <summary>
	/// RobotExternalControl1.xaml 的交互逻辑
	/// </summary>
	public partial class RobotExternalControlWindow : Window, RP.Log.ILoggerHost
	{
		private static volatile RobotExternalControlWindow _RobotExternalControlWindowInstance;
		public ILogger Logger { get; set; }

		RequestRobotDto requestRobotDto = new RequestRobotDto();

		private DispatcherTimer 长按2秒程序启动timer;
		private bool isPressedStartProgram = false; // 按钮是否被按下
		private bool isPressedTerminationProgram = false; // 按钮是否被按下
		private DispatcherTimer 长按2秒中止程序timer;
		private System.Timers.Timer 更新机器人状态timer;

        ConcurrentDictionary<string, Object> subscribeDict_ = new ConcurrentDictionary<string, Object>();
		// 定义状态映射配置
		public Dictionary<string, (string Register, Dictionary<string, Dictionary<string, Color>> 映射, string? 默认颜色)> 状态映射配置 = new Dictionary<string, (string Register, Dictionary<string, Dictionary<string, Color>> 映射, string? 默认颜色)>
        {
            // T1T2AUTO 特殊处理（多元素）
            ["T1T2AUTO"] = ("R[432]", new Dictionary<string, Dictionary<string, Color>>
            {
                ["10"] = new Dictionary<string, Color> { ["T1"] = Colors.Green, ["T2"] = Colors.White, ["自动"] = Colors.White },
                ["20"] = new Dictionary<string, Color> { ["T1"] = Colors.White, ["T2"] = Colors.Green, ["自动"] = Colors.White },
                ["30"] = new Dictionary<string, Color> { ["T1"] = Colors.White, ["T2"] = Colors.White, ["自动"] = Colors.Green }
            }, "Red"),

            // 通用三态状态（10/20/其他）
            ["故障中"] = ("R[433]", new Dictionary<string, Dictionary<string, Color>>
            {
                ["10"] = new Dictionary<string, Color> { ["故障中"] = Colors.Red },
                ["20"] = new Dictionary<string, Color> { ["故障中"] = Colors.White }
            }, "Orange"),

            ["运行中"] = ("R[434]", new Dictionary<string, Dictionary<string, Color>>
            {
                ["10"] = new Dictionary<string, Color> { ["运行中"] = Colors.Green },
                ["20"] = new Dictionary<string, Color> { ["运行中"] = Colors.White }
            }, "Red"),

            ["暂停中"] = ("R[435]", new Dictionary<string, Dictionary<string, Color>>
            {
                ["10"] = new Dictionary<string, Color> { ["暂停中"] = Colors.Green },
                ["20"] = new Dictionary<string, Color> { ["暂停中"] = Colors.White }
            }, "Red"),

            ["机器人电池电量低"] = ("R[440]", new Dictionary<string, Dictionary<string, Color>>
            {
                ["10"] = new Dictionary<string, Color> { ["机器人电池电量低"] = Colors.Red },
                ["20"] = new Dictionary<string, Color> { ["机器人电池电量低"] = Colors.Green }
            }, "Orange"),

            ["原点"] = ("R[441]", new Dictionary<string, Dictionary<string, Color>>
            {
                ["10"] = new Dictionary<string, Color> { ["原点"] = Colors.Green },
                ["20"] = new Dictionary<string, Color> { ["原点"] = Colors.White }
            }, "Red"),

            ["使能中"] = ("R[443]", new Dictionary<string, Dictionary<string, Color>>
            {
                ["10"] = new Dictionary<string, Color> { ["使能中"] = Colors.Green },
                ["20"] = new Dictionary<string, Color> { ["使能中"] = Colors.White }
            }, "Red")
        };

        public static RobotExternalControlWindow RobotExternalControlInstance
		{
			get
			{
				if (_RobotExternalControlWindowInstance == null)
				{
					_RobotExternalControlWindowInstance = new RobotExternalControlWindow();
				}
				return _RobotExternalControlWindowInstance;
			}
		}

		public RobotExternalControlWindow()
		{
			InitializeComponent();

			// 初始化计时器，设置为每500毫秒触发一次
			长按2秒程序启动timer = new DispatcherTimer
			{
				Interval = TimeSpan.FromMilliseconds(500)
			};
			长按2秒程序启动timer.Tick += 长按2秒程序启动Timer_Tick;

			长按2秒中止程序timer = new DispatcherTimer
			{
				Interval = TimeSpan.FromMilliseconds(500)
			};
			长按2秒中止程序timer.Tick += 长按2秒中止程序Timer_Tick;

			更新机器人状态timer = new System.Timers.Timer(500);
			更新机器人状态timer.Elapsed += 更新机器人状态timer_Tick;
			更新机器人状态timer.AutoReset = true;
			更新机器人状态timer.Enabled = true;
		}

        #region 定时器更新机器人状态显示
        private async void 更新机器人状态timer_Tick(object? sender, EventArgs e)
		{
			var devMng = Robim.Execution.ProfileCutting.NestWorkflow.Instance.DeviceManager;
			var status = await devMng.GetDeviceStateAsync(Robim.Data.Device.DeviceName.CuttingRobot);

			if (status == DeviceStatus.Normal)
			{
                SetElementProperty("连接状态", Colors.Green);

				var cut_robot = NestWorkflow.Instance.DeviceManager.GetDevice<Robim.Device.Robot.Robot>("robot");

				

				SetElementProperty("运行倍率", cut_robot.RpRobotInterface.ReadVar("R[437]", 1));


                // 执行状态更新
                foreach (var config in 状态映射配置)
				{
					var register = config.Value.Register;
					var mappings = config.Value.映射;
					var defaultColor = config.Value.默认颜色;

					var value = cut_robot.RpRobotInterface.ReadVar(register, 1);

					if (mappings.TryGetValue(value, out var elementColors))
					{
						foreach (var (elementName, color) in elementColors)
						{
                            SetElementProperty(elementName, color);
						}
					}
					else
					{
                        var defaultBrush = new SolidColorBrush((Color)System.Windows.Media.ColorConverter.ConvertFromString(defaultColor));
                        if (register == "T1T2AUTO")
						{
                            SetElementProperty("T1", defaultBrush.Color);
                            SetElementProperty("T2", defaultBrush.Color);
                            SetElementProperty("自动", defaultBrush.Color);
                        }
						else
						{                            
                            SetElementProperty(config.Key, defaultBrush.Color);
                        }
					}
				}
			}
			else
			{
                SetElementProperty("连接状态", Colors.Red);
			}
		}

        /// <summary>
        /// 设置状态元素显示
        /// </summary>
        /// <param name="elementName"></param>
        /// <param name="color"></param>
        private void SetElementProperty(string elementName, object value)
        {
            if (subscribeDict_.TryGetValue(elementName, out var oldValueObj) && Equals(oldValueObj, value))
            {
                return; 
            }

            subscribeDict_[elementName] = value;

            if (!Application.Current.Dispatcher.CheckAccess())
            {
                Application.Current.Dispatcher.BeginInvoke(() =>
                {
                    var element = FindName(elementName) as FrameworkElement;
                    if (element == null) return;
                    UpdateElementProperty(element, value);
                });
            }
            else
            {
                var element = FindName(elementName) as FrameworkElement;
                if (element == null) return;
                UpdateElementProperty(element, value);
            }
        }

        private void UpdateElementProperty(FrameworkElement element, object value)
        {
            if (element is System.Windows.Shapes.Rectangle rectangle && value is Color color)
            {
                rectangle.Fill = new SolidColorBrush(color);
            }
            else if (element is System.Windows.Controls.TextBox textBox && value is string text)
            {
                textBox.Text = text;
            }
        }
        #endregion

        #region 长按2秒按钮
        // 当鼠标按下按钮时触发
        private void 长按2秒程序启动_MouseDown(object sender, MouseButtonEventArgs e)
        {
			长按2秒程序启动timer.Tag = null;
            isPressedStartProgram = true; // 标记按钮被按下
            长按2秒程序启动timer.Start(); // 启动计时器
        }

        // 当鼠标松开按钮时触发
        private void 长按2秒程序启动_MouseUp(object sender, MouseButtonEventArgs e)
        {
            isPressedStartProgram = false; // 标记按钮未被按下
            长按2秒程序启动timer.Stop();
        }

        // 计时器触发事件
        private void 长按2秒程序启动Timer_Tick(object sender, EventArgs e)
        {
            if (isPressedStartProgram && 长按2秒程序启动timer != null && 长按2秒程序启动timer.IsEnabled)
            {
                // 如果按钮被按下超过2秒
                if (长按2秒程序启动timer.Tag == null)
                {
                    长按2秒程序启动timer.Tag = DateTime.Now; // 记录按下时间
                }
                else
                {
                    var pressTime = (DateTime.Now - (DateTime)长按2秒程序启动timer.Tag).TotalSeconds;
                    if (pressTime >= 2)
                    {
						长按2秒程序启动.Background = new SolidColorBrush(Colors.Blue);
                        长按2秒程序启动timer.Stop(); 
                        长按2秒程序启动1(); 
                    }
                }
            }
        }
	
		private async void 长按2秒程序启动1()
		{			
			string url = "http://localhost:8081/web-cam/api/xn/ManualExceptionHandling/sendRequestControlRobot";
			requestRobotDto.Request_Address = "R[420]";
			requestRobotDto.Write_Value = "10";
			int? ResultCode= await HTTPPOST(url,requestRobotDto);
			if (ResultCode == 0)
			{
				长按2秒程序启动.Background = new SolidColorBrush(Colors.Green);
			}
			else
			{
				长按2秒程序启动.Background = new SolidColorBrush(Colors.Red);
			}
		}

		// 当鼠标按下按钮时触发
		private void 长按2秒中止程序_MouseDown(object sender, MouseButtonEventArgs e)
        {
			长按2秒中止程序timer.Tag = null;
            isPressedTerminationProgram = true; // 标记按钮被按下
            长按2秒中止程序timer.Start(); // 启动计时器
        }

        // 当鼠标松开按钮时触发
        private void 长按2秒中止程序_MouseUp(object sender, MouseButtonEventArgs e)
        {
            isPressedTerminationProgram = false; // 标记按钮未被按下
            长按2秒中止程序timer.Stop();
        }

		// 计时器触发事件
        private void 长按2秒中止程序Timer_Tick(object sender, EventArgs e)
        {
            if (isPressedTerminationProgram && 长按2秒中止程序timer != null && 长按2秒中止程序timer.IsEnabled)
            {
                // 如果按钮被按下超过2秒
                if (长按2秒中止程序timer.Tag == null)
                {
                    长按2秒中止程序timer.Tag = DateTime.Now; // 记录按下时间
                }
                else
                {
                    var pressTime = (DateTime.Now - (DateTime)长按2秒中止程序timer.Tag).TotalSeconds;
                    if (pressTime >= 2)
                    {
						长按2秒中止程序.Background = new SolidColorBrush(Colors.Blue);
                        长按2秒中止程序timer.Stop(); 
                        长按2秒中止程序1(); 
                    }
                }
            }
        }

		private async void 长按2秒中止程序1()
		{			
			string url = "http://localhost:8081/web-cam/api/xn/ManualExceptionHandling/sendRequestControlRobot";
			requestRobotDto.Request_Address = "R[422]";
			requestRobotDto.Write_Value = "10";
			int? ResultCode= await HTTPPOST(url,requestRobotDto);
			if (ResultCode == 0)
			{
				长按2秒中止程序.Background = new SolidColorBrush(Colors.Green);
			}
			else
			{
				长按2秒中止程序.Background = new SolidColorBrush(Colors.Red);
			}
		}
        #endregion

        #region http
        /// <summary>
        /// HTTPPOST请求
        /// </summary>
        /// <param name="url"></param>
        /// <param name="requestRobotDto"></param>
        /// <returns></returns>
        public async Task<int?> HTTPPOST<T>(string url, T requestDto)
		{
			// 创建 HttpClient 实例
			using (HttpClient client = new HttpClient())
			{
				WebResponse webResponse = new WebResponse();
				try
				{
					// 将 DTO 对象序列化为 JSON
					string jsonContent = JsonSerializer.Serialize(requestDto);
					HttpContent httpContent = new StringContent(jsonContent, Encoding.UTF8, "application/json");

					// 发送 POST 请求
					HttpResponseMessage response = await client.PostAsync(url, httpContent);

					// 检查响应状态码
					if (response.IsSuccessStatusCode)
					{
						// 读取并反序列化响应内容
						string responseBody = await response.Content.ReadAsStringAsync();
						var options = new JsonSerializerOptions
						{
							PropertyNameCaseInsensitive = true,
						};
						webResponse = JsonSerializer.Deserialize<WebResponse>(responseBody, options);
						if (webResponse.Code == 0)
						{
							this.LogInfo($"响应Code: {webResponse.Code} Message: {webResponse.Message}");
						}
						else
						{
							this.LogError($"响应Code: {webResponse.Code} Message: {webResponse.Message}");
						}
					}
					else
					{
						this.LogError($"响应Error: {response.StatusCode} Reason: {await response.Content.ReadAsStringAsync()}");
					}
				}
				catch (Exception ex)
				{
					// 处理异常
					this.LogError($"An error occurred: {ex.Message}");
				}
				return webResponse.Code;
			}
		}

		public async Task<int?> HTTPGET(string url)
		{
			// 创建 HttpClient 实例
			using (HttpClient client = new HttpClient())
			{
				WebResponse webResponse = new WebResponse();
				try
				{
					// 发送 GET 请求
					HttpResponseMessage response = await client.GetAsync(url);

					if (response.IsSuccessStatusCode)
					{
						// 确保请求成功
						response.EnsureSuccessStatusCode();

						// 读取响应内容
						string responseBody = await response.Content.ReadAsStringAsync();

						var options = new JsonSerializerOptions
						{
							PropertyNameCaseInsensitive = true,
						};
						webResponse = JsonSerializer.Deserialize<WebResponse>(responseBody, options);

						if (webResponse.Code == 0)
						{
							this.LogInfo($"响应Code: {webResponse.Code} Message: {webResponse.Message}");
						}
						else
						{
							this.LogError($"响应Code: {webResponse.Code} Message: {webResponse.Message}");
						}
					}
					else
					{
						this.LogError($"响应Error: {response.StatusCode} Reason: {await response.Content.ReadAsStringAsync()}");
					}
					
				}
				catch (HttpRequestException e)
				{
					this.LogError($"Exception Caught! Message :{e.Message}");
				}
				return webResponse.Code;
			}
		}
        #endregion

        #region DTO
        public class RequestRobotDto
		{
			/// <summary>
			/// 请求地址
			/// </summary>
			public string Request_Address { get; set; }

			/// <summary>
			/// 写入值
			/// </summary>
			public string Write_Value { get; set; }

		}

		public class WebResponse
		{
			public int? Code { set; get; }

			public string? Message { set; get; }

			public object? Data { set; get; }
		}
		#endregion

		#region 按钮
		private async void 暂停_Click(object sender, RoutedEventArgs e)
		{
			暂停.Background = new SolidColorBrush(Colors.Blue);
			string url = "http://localhost:8081/web-cam/api/xn/ManualExceptionHandling/sendRequestControlRobot";
			requestRobotDto.Request_Address = "R[421]";
			requestRobotDto.Write_Value = "10";
			int? ResultCode= await HTTPPOST(url,requestRobotDto);
			if (ResultCode == 0)
			{
				暂停.Background = new SolidColorBrush(Colors.Green);
			}
			else
			{
				暂停.Background = new SolidColorBrush(Colors.Red);
			}
		}

		private async void 再启动_Click(object sender, RoutedEventArgs e)
		{
			再启动.Background = new SolidColorBrush(Colors.Blue);
			string url = "http://localhost:8081/web-cam/api/xn/ManualExceptionHandling/sendRequestControlRobot";
			requestRobotDto.Request_Address = "R[423]";
			requestRobotDto.Write_Value = "10";
			int? ResultCode= await HTTPPOST(url,requestRobotDto);
			if (ResultCode == 0)
			{
				再启动.Background = new SolidColorBrush(Colors.Green);
			}
			else
			{
				再启动.Background = new SolidColorBrush(Colors.Red);
			}
		}

		private async void 复位_Click(object sender, RoutedEventArgs e)
		{
			复位.Background = new SolidColorBrush(Colors.Blue);
			string url = "http://localhost:8081/web-cam/api/xn/ManualExceptionHandling/sendRequestControlRobot";
			requestRobotDto.Request_Address = "R[419]";
			requestRobotDto.Write_Value = "10";
			int? ResultCode= await HTTPPOST(url,requestRobotDto);
			if (ResultCode == 0)
			{
				复位.Background = new SolidColorBrush(Colors.Green);
			}
			else
			{
				复位.Background = new SolidColorBrush(Colors.Red);
			}
		}

		private async void 异常回HOME_Click(object sender, RoutedEventArgs e)
		{
            异常回HOME.Background = new SolidColorBrush(Colors.Blue);
			string url = "http://localhost:8081/web-cam/api/xn/ManualExceptionHandling/robotMoveToHomePosition";
			int? ResultCode = await HTTPPOST(url,new object());
			if (ResultCode == 0)
			{
				异常回HOME.Background = new SolidColorBrush(Colors.Green);
			}
			else
			{
				异常回HOME.Background = new SolidColorBrush(Colors.Red);
			}
		}

        #endregion

        private void Window_Closed(object sender, EventArgs e)
        {
            长按2秒程序启动timer.Stop();
			长按2秒中止程序timer.Stop();
            更新机器人状态timer.AutoReset = false;
            更新机器人状态timer.Enabled = false;
            _RobotExternalControlWindowInstance = null;
        }
    }
}
