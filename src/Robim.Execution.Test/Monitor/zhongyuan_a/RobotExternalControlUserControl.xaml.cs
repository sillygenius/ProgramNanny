using HtmlAgilityPack;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;
using Robim.Data.Device;
using Robim.Execution.ProfileCutting;
using Robim.Execution.Test.DTO;
using RP.Log;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Mail;
using System.Reflection.Metadata;
using System.Text;
using System.Text.Json;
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
using Application = System.Windows.Application;
using Color = System.Windows.Media.Color;
using ILogger = RP.Log.ILogger;
using SmtpClient = MailKit.Net.Smtp.SmtpClient;
using WebResponse = Robim.Execution.Test.DTO.WebResponse;

namespace Robim.Execution.Test.Monitor.zhongyuan_a
{
    /// <summary>
    /// RobotExternalControlUserControl.xaml 的交互逻辑
    /// </summary>
    public partial class RobotExternalControlUserControl : System.Windows.Controls.UserControl,RP.Log.ILoggerHost
    {
		private static volatile RobotExternalControlUserControl _RobotExternalControlUserControlInstance;
		 public static RobotExternalControlUserControl RobotExternalControlUserControlInstance
		{
			get
			{
				if (_RobotExternalControlUserControlInstance == null)
				{
					_RobotExternalControlUserControlInstance = new RobotExternalControlUserControl();
				}
				return _RobotExternalControlUserControlInstance;
			}
		}
		public ILogger Logger { get; set; }

		RequestRobotDto requestRobotDto = new RequestRobotDto();

		public System.Timers.Timer 更新机器人状态timer;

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
        public RobotExternalControlUserControl()
        {
            InitializeComponent();
			更新机器人状态timer = new System.Timers.Timer(500);
			更新机器人状态timer.Elapsed += 更新机器人状态timer_Tick;
			更新机器人状态timer.AutoReset = true;
			更新机器人状态timer.Enabled = false;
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
		#endregion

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

        #region 按钮
		private async void 程序启动_Click(object sender, RoutedEventArgs e)
		{
            string url = "http://localhost:8081/web-cam/api/zy/ManualExceptionHandling/sendRequestControlRobot";
			requestRobotDto.Request_Address = "R[420]";
			requestRobotDto.Write_Value = "10";
			int? ResultCode= await HTTPPOST(url,requestRobotDto);
			if (ResultCode == 0)
			{
				程序启动.Background = new SolidColorBrush(Colors.LightGray);
			}
			else
			{
				程序启动.Background = new SolidColorBrush(Colors.Red);
			}
		}

		private async void 中止程序_Click(object sender, RoutedEventArgs e)
		{
			string url = "http://localhost:8081/web-cam/api/zy/ManualExceptionHandling/sendRequestControlRobot";
			requestRobotDto.Request_Address = "R[422]";
			requestRobotDto.Write_Value = "10";
			int? ResultCode= await HTTPPOST(url,requestRobotDto);
			if (ResultCode == 0)
			{
				中止程序.Background = new SolidColorBrush(Colors.LightGray);
			}
			else
			{
				中止程序.Background = new SolidColorBrush(Colors.Red);
			}
		}
		private async void 暂停_Click(object sender, RoutedEventArgs e)
		{
			暂停.Background = new SolidColorBrush(Colors.Blue);
			string url = "http://localhost:8081/web-cam/api/zy/ManualExceptionHandling/sendRequestControlRobot";
			requestRobotDto.Request_Address = "R[421]";
			requestRobotDto.Write_Value = "10";
			int? ResultCode= await HTTPPOST(url,requestRobotDto);
			if (ResultCode == 0)
			{
				暂停.Background = new SolidColorBrush(Colors.LightGray);
			}
			else
			{
				暂停.Background = new SolidColorBrush(Colors.Red);
			}
		}

		private async void 再启动_Click(object sender, RoutedEventArgs e)
		{
			再启动.Background = new SolidColorBrush(Colors.Blue);
			string url = "http://localhost:8081/web-cam/api/zy/ManualExceptionHandling/sendRequestControlRobot";
			requestRobotDto.Request_Address = "R[423]";
			requestRobotDto.Write_Value = "10";
			int? ResultCode= await HTTPPOST(url,requestRobotDto);
			if (ResultCode == 0)
			{
				再启动.Background = new SolidColorBrush(Colors.LightGray);
			}
			else
			{
				再启动.Background = new SolidColorBrush(Colors.Red);
			}
		}

		private async void 复位_Click(object sender, RoutedEventArgs e)
		{
            复位.Background = new SolidColorBrush(Colors.Blue);
			string url = "http://localhost:8081/web-cam/api/zy/ManualExceptionHandling/sendRequestControlRobot";
			requestRobotDto.Request_Address = "R[419]";
			requestRobotDto.Write_Value = "10";
			int? ResultCode= await HTTPPOST(url,requestRobotDto);
			if (ResultCode == 0)
			{
				复位.Background = new SolidColorBrush(Colors.LightGray);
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
				异常回HOME.Background = new SolidColorBrush(Colors.LightGray);
			}
			else
			{
				异常回HOME.Background = new SolidColorBrush(Colors.Red);
			}
		}
		private async void 复位_中止_启动_Click(object sender, RoutedEventArgs e)
		{
			复位_中止_启动.Background = new SolidColorBrush(Colors.Blue);
			string url = "http://localhost:8081/web-cam/api/zy/ManualExceptionHandling/sendRequestControlRobot";

			requestRobotDto.Request_Address = "R[419]";
			requestRobotDto.Write_Value = "10";
			int? ResultCode1= await HTTPPOST(url,requestRobotDto);

			requestRobotDto.Request_Address = "R[422]";
			requestRobotDto.Write_Value = "10";
			int? ResultCode2= await HTTPPOST(url,requestRobotDto);

			requestRobotDto.Request_Address = "R[420]";
			requestRobotDto.Write_Value = "10";
			int? ResultCode3= await HTTPPOST(url,requestRobotDto);

			if (ResultCode1 == 0 && ResultCode2 == 0 && ResultCode3 == 0)
			{
				复位_中止_启动.Background = new SolidColorBrush(Colors.LightGray);
			}
			else
			{
				复位_中止_启动.Background = new SolidColorBrush(Colors.Red);
			}
		}

		private async void 复位_中止_启动_HOME_Click(object sender, RoutedEventArgs e)
		{
            复位_中止_启动_HOME.Background = new SolidColorBrush(Colors.Blue);
			string url = "http://localhost:8081/web-cam/api/zy/ManualExceptionHandling/sendRequestControlRobot";

			requestRobotDto.Request_Address = "R[419]";
			requestRobotDto.Write_Value = "10";
			int? ResultCode1= await HTTPPOST(url,requestRobotDto);

			requestRobotDto.Request_Address = "R[422]";
			requestRobotDto.Write_Value = "10";
			int? ResultCode2= await HTTPPOST(url,requestRobotDto);

			requestRobotDto.Request_Address = "R[420]";
			requestRobotDto.Write_Value = "10";
			int? ResultCode3= await HTTPPOST(url,requestRobotDto);

		    url = "http://localhost:8081/web-cam/api/xn/ManualExceptionHandling/robotMoveToHomePosition";
			int? ResultCode4 = await HTTPPOST(url,new object());

			if (ResultCode1 == 0 || ResultCode2 == 0 || ResultCode3 == 0 || ResultCode4 == 0)
			{
                复位_中止_启动_HOME.Background = new SolidColorBrush(Colors.Red);
			}
			else
			{
                复位_中止_启动_HOME.Background = new SolidColorBrush(Colors.LightGray);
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

        #region
        private static readonly HttpClient client = new HttpClient();

		private async void http()
		{

		}

        private async void ReadRobotVariableLoop1(int ThreadlocalIndex)
        {
            string logFilePath = $"C:\\Logs\\Thread{ThreadlocalIndex}Log";
            string logDir = System.IO.Path.GetDirectoryName(logFilePath);
            if (!Directory.Exists(logDir))
                Directory.CreateDirectory(logDir);
            StreamWriter _logWriter = new StreamWriter(logFilePath, append: true)
            {
                AutoFlush = true // 每次写入都立即刷新到磁盘
            };
            int _count = 0;
            string robot = "robot";
            if (ThreadlocalIndex == 4)
            {
                robot = "robot1";

            }
            else
            {
                robot = "robot";
            }
            while (_isRunning)
            {
                try
                {
                    _count++;
                    string startTime = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff");
                    string startMessage = $"Thread{ThreadlocalIndex}开始读时间:{startTime}, Count: {_count}, Value of R[437]";
                    _logWriter.WriteLine(startMessage);

                    Console.WriteLine(startMessage);


					var temp =await ReadNumRegisterAsync("192.168.10.102",437);

                    string endTime = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff");
                    string endMessage = $"Thread{ThreadlocalIndex}读结束时间:{endTime}, Count: {_count}, Value of R[437]={temp}";
                    _logWriter.WriteLine(endMessage);

                    Console.WriteLine(endMessage);
                }
                catch (Exception ex)
                {
                    string errorMessage = $"Error reading robot variable: {ex.Message}";
                    Console.WriteLine(errorMessage);
                }

                //Thread.Sleep(500);
            }
            _logWriter.Close();
        }

        public async Task<int> ReadNumRegisterAsync(string host, int addr)
        {
            System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
            string url = $"http://{host}/karel/ComGet?sFc=28";
            var httpClient = new HttpClient();
            HttpResponseMessage httpResponseMessage = await httpClient.GetAsync(url);
            if (httpResponseMessage.StatusCode != System.Net.HttpStatusCode.OK)
            {
                //约定-1未特殊值
                return -1;
            }
            byte[] bytes = await httpResponseMessage.Content.ReadAsByteArrayAsync();
            string html = Encoding.GetEncoding("GB2312").GetString(bytes);
            //解析寄存器值
            HtmlAgilityPack.HtmlDocument doc = new HtmlAgilityPack.HtmlDocument();
            doc.LoadHtml(html);
            HtmlNode inputNode = doc.DocumentNode.SelectSingleNode($"//body//form//table//tr[{addr + 1}]//td[3]/p/input");
            int registerVal = inputNode.GetAttributeValue("value", -1);
            return registerVal;
        }

        #endregion

        #region
        private bool _isRunning = true;


        public void StartReadingInMultipleThreads(int threadCount)
        {
            for (int i = 0; i < threadCount; i++)
            {
                int ThreadlocalIndex = i; //创建局部变量，防止闭包捕获
                Task.Run(() => ReadRobotVariableLoop1(ThreadlocalIndex));
            }
        }

        private void ReadRobotVariableLoop(int ThreadlocalIndex)
        {
			string logFilePath = $"C:\\Logs\\Thread{ThreadlocalIndex}Log";
            string logDir = System.IO.Path.GetDirectoryName(logFilePath);
            if (!Directory.Exists(logDir))
                Directory.CreateDirectory(logDir);
            StreamWriter _logWriter = new StreamWriter(logFilePath, append: true)
            {
                AutoFlush = true // 每次写入都立即刷新到磁盘
            };
            int _count = 0;
            string robot = "robot";
            //if (ThreadlocalIndex == 4)
            //{
            //    robot = "robot1";

            //}
            //else
            //{
            //    robot = "robot";
            //}
            while (_isRunning)
            {
				try
				{
					_count++;
					string startTime = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff");
					string startMessage = $"Thread{ThreadlocalIndex}开始读时间:{startTime}, Count: {_count}, Value of R[437]";
					_logWriter.WriteLine(startMessage);

					Console.WriteLine(startMessage);

					var cut_robot = NestWorkflow.Instance.DeviceManager.GetDevice<Robim.Device.Robot.Robot>(robot);
					var temp = cut_robot.RpRobotInterface.ReadVar("R[437]", 1);
                    var temp2 = cut_robot.RpRobotInterface.ReadVarPose($"PR[2]");

                    string endTime = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff");
					string endMessage = $"Thread{ThreadlocalIndex}读结束时间:{endTime}, Count: {_count}, Value of R[437]={temp}";
					_logWriter.WriteLine(endMessage);

					Console.WriteLine(endMessage);
				}
                catch (Exception ex)
                {
                    string errorMessage = $"Error reading robot variable: {ex.Message}";
                    Console.WriteLine(errorMessage);
                }

                //Thread.Sleep(500);
            }
            _logWriter.Close();
        }

        public void Stop()
        {
            _isRunning = false;
        }

        private void 线程开始_Click(object sender, RoutedEventArgs e)
        {
            _isRunning = true;
            StartReadingInMultipleThreads(10);
        }

        private void 线程停止_Click(object sender, RoutedEventArgs e)
        {
            Stop();
        }

		#endregion

		private async void 测试_Click(object sender, RoutedEventArgs e)
		{
			// 1. 构建邮件内容
			var message = new MimeMessage();
			message.From.Add(new MailboxAddress("发件人名称", "3111928696@qq.com"));
			message.To.Add(MailboxAddress.Parse("xiaochuang_pan@roboticplus.com"));
			message.Subject = "这是带有多个JSON附件的测试邮件";

			// 2. 创建邮件正文
			var bodyBuilder = new BodyBuilder
			{
				TextBody = "你好，这是一封测试邮件，包含多个 JSON 文件附件，请查收。"
			};

			// 3. 多个附件路径（可以是任意数量）
			List<string> attachmentFilePaths = new List<string>
		    {
                @"C:\Users\12940\Desktop\浏览器下载\7e78ca21-bb00-4e38-aed9-758a6a77e885_-1.zip",
                @"D:\DJ\project\zhongyuanA\web_cam\bin\Debug\net8.0-windows\Resources\ProtobufFiles\ProtobufNestFiles\3185f966-f645-43b3-88ae-c4fc46d2cbc5_-1_20250623111916050.json",
                @"D:\DJ\project\zhongyuanA\web_cam\bin\Debug\net8.0-windows\Resources\ProtobufFiles\ProtobufNestFiles\3185f966-f645-43b3-88ae-c4fc46d2cbc5_-1_20250623105813334.json"
            };

			// 4. 检查每个文件是否存在并添加为附件
			foreach (var filePath in attachmentFilePaths)
			{
				if (File.Exists(filePath))
				{
					bodyBuilder.Attachments.Add(filePath);
					Console.WriteLine($"✅ 已添加附件: {System.IO.Path.GetFileName(filePath)}");
				}
				else
				{
					Console.WriteLine($"❌ 文件不存在，跳过: {filePath}");
				}
			}

			message.Body = bodyBuilder.ToMessageBody();

			// 5. 发送邮件
			using (var client = new SmtpClient())
			{
				try
				{
					await client.ConnectAsync("smtp.qq.com", 587, SecureSocketOptions.StartTls);

					// 替换为你的 QQ 邮箱地址和授权码
					await client.AuthenticateAsync("3111928696@qq.com", "wfifdzcbcqqfdghe");

					await client.SendAsync(message);
					Console.WriteLine("✅ 邮件发送成功！");
				}
				catch (Exception ex)
				{
					Console.WriteLine($"❌ 发送失败: {ex.Message}");
					if (ex.InnerException != null)
					{
						Console.WriteLine($"内部异常: {ex.InnerException.Message}");
					}
				}
				finally
				{
					await client.DisconnectAsync(true);
				}
			}
		}
	}
}
