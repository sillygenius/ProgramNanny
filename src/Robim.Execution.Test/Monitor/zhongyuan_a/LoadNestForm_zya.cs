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
using System.Net.Http;
using System.Text.Json;
using SmtpClient = MailKit.Net.Smtp.SmtpClient;
using WebResponse = Robim.Execution.Test.DTO.WebResponse;
using System.Text;
using System.Threading.Tasks;

namespace Robim.Execution.Monitor
{
    public partial class LoadNestForm_zya : Form, RP.Log.ILoggerHost
    {
        private static volatile LoadNestForm_zya _MonitorFormInstance; // 使用volatile确保多线程下的可见性

        private static object syncRoot = new Object();

        public NestWorkflow NestWorkflow
        {
            get
            {
                return NestWorkflow.Instance;
            }
        }

        public ILogger Logger { get; set; }

        public LoadNestForm_zya()
        {
            InitializeComponent();

            DaoIndexlabel.Text = $"刀索引：{DaoNum}";

            MacorIndexlabel.Text = $"宏索引：{MacorNum}";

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

        public static LoadNestForm_zya MonitorFormInstance
        {
            get
            {
                if (_MonitorFormInstance == null)
                {
                    lock (syncRoot)
                    {
                        if (_MonitorFormInstance == null)
                        {
                            _MonitorFormInstance = new LoadNestForm_zya();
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

        private void LoadNestForm_zya_FormClosed(object sender, FormClosedEventArgs e)
        {
            _MonitorFormInstance = null;
        }

        private void OrderRecord查询ToolStripMenuItem_Click(object sender, EventArgs e)
        {
            OrderRecordQueryForm orderRecordQueryForm = new OrderRecordQueryForm();
            orderRecordQueryForm.Show();
        }

        #region 复选框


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

        int DaoNum = 1;
        private void OnButtonPrevDaobutton_Click(object sender, EventArgs e)
        {
            this.LogInfo($"点击刀索引[<-]按钮。DaoNum={DaoNum}");
            DaoNum -= 1;
            DaoIndexlabel.Text = $"刀索引：{DaoNum}";
            this.LogInfo($"DaoNum={DaoNum}");
        }

        private void OnButtonNextDaobutton_Click(object sender, EventArgs e)
        {
            this.LogInfo($"点击刀索引[<-]按钮。DaoNum={DaoNum}");
            DaoNum += 1;
            DaoIndexlabel.Text = $"刀索引：{DaoNum}";
            this.LogInfo($"DaoNum={DaoNum}");
        }

        private async void PlanToCutPathApprochPointbutton_Click(object sender, EventArgs e)
        {
            string url = $"http://localhost:8081/web-cam/api/singleStep/planToCutPathApprochPoint1/{NestWorkflow.NestLoadFileWorkflow.Nest.No}/{NestWorkflow.NestLoadFileWorkflow.Nest.SerialNumber}/{MacorNum}/{DaoNum}";
            int? result = await HTTPGET(url);
            if(result == 0)
            {
                this.LogInfo($"调试窗口调用规划到靠近点成功，url={url}");
            }
            else
            {
                this.LogError($"调试窗口调用规划到靠近点失败，url={url}");
            }


        }

        int MacorNum = 1;
        private void OnButtonPrevMacorbuttonbutton_Click(object sender, EventArgs e)
        {
            this.LogInfo($"点击宏索引[<-]按钮。MacorNum={MacorNum}");
            MacorNum -= 1;
            MacorIndexlabel.Text = $"宏索引：{MacorNum}";
            this.LogInfo($"MacorNum={MacorNum}");
        }

        private void OnButtonNextMacorbuttonbutton_Click(object sender, EventArgs e)
        {
            this.LogInfo($"点击宏索引[<-]按钮。MacorNum={MacorNum}");
            MacorNum += 1;
            MacorIndexlabel.Text = $"宏索引：{MacorNum}";
            this.LogInfo($"MacorNum={MacorNum}");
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

    }
}
