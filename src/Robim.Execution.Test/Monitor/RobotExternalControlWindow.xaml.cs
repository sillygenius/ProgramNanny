using Org.BouncyCastle.Asn1.X509;
using Robim.Execution.ProfileCutting.JingHang;
using RP.Log;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using static Robim.Execution.Test.Monitor.RobotExternalControlWindow;
using ILogger = RP.Log.ILogger;

namespace Robim.Execution.Test.Monitor
{
	/// <summary>
	/// RobotExternalControl1.xaml 的交互逻辑
	/// </summary>
	public partial class RobotExternalControlWindow : Window, RP.Log.ILoggerHost
	{
		private static volatile RobotExternalControlWindow _RobotExternalControlWindowInstance; // 使用volatile确保多线程下的可见性
		private static object syncRoot = new Object();
		public ILogger Logger { get; set; }

		RequestRobotDto requestRobotDto = new RequestRobotDto();

		private DispatcherTimer 长按2秒程序启动timer;
        private bool isPressedStartProgram = false; // 按钮是否被按下
		private bool isPressedTerminationProgram = false; // 按钮是否被按下
		private DispatcherTimer 长按2秒中止程序timer;

		public RobotExternalControlWindow()
		{
			InitializeComponent();

			// 初始化计时器，设置为每100毫秒触发一次
            长按2秒程序启动timer = new DispatcherTimer();
            长按2秒程序启动timer.Interval = TimeSpan.FromMilliseconds(500);
            长按2秒程序启动timer.Tick += 长按2秒程序启动Timer_Tick;

			长按2秒中止程序timer = new DispatcherTimer();
            长按2秒中止程序timer.Interval = TimeSpan.FromMilliseconds(500);
            长按2秒中止程序timer.Tick += 长按2秒中止程序Timer_Tick;
		}

		public static RobotExternalControlWindow RobotExternalControlInstance
		{
			get
			{
				if (_RobotExternalControlWindowInstance == null)
				{
					lock (syncRoot)
					{
						if (_RobotExternalControlWindowInstance == null)
						{
							_RobotExternalControlWindowInstance = new RobotExternalControlWindow();
						}
					}
				}
				return _RobotExternalControlWindowInstance;
			}
		}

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

		
	}
}
