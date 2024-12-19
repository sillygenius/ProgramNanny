using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Robim.Execution.Monitor
{
    public partial class RobimExecutionLogQueryForm : Form
    {
        public RobimExecutionLogQueryForm()
        {
            InitializeComponent();
            Load += RobimExecutionLogQueryForm_Load;
        }
        private void RobimExecutionLogQueryForm_Load(object sender, EventArgs e)
        {

        }
        private CancellationTokenSource _cancellationTokenSource;

        // 封装InvokeRequired检查
        private void InvokeIfRequired(Delegate action)
        {
            if (richTextBox1.InvokeRequired)
            {
                richTextBox1.Invoke(action);
            }
            else
            {
                action.DynamicInvoke();
            }
        }

        // 开始查询的方法
        private async Task StartDataQuery(string targetString)
        {
            StopDataQuery(); // 确保任何之前的查询都已停止
            _cancellationTokenSource = new CancellationTokenSource();

            try
            {
                await Task.Run(() => DataQuery(targetString, _cancellationTokenSource.Token));
            }
            catch (OperationCanceledException)
            {
                InsertLogEntryWithHighlighting("查询已由用户取消", System.Drawing.Color.Blue);
            }
            catch (Exception ex)
            {
                InsertLogEntryWithHighlighting($"执行查询时发生错误: {ex.Message}", System.Drawing.Color.Red);
            }
        }

        // 停止查询的方法
        private void StopDataQuery()
        {
            if (_cancellationTokenSource != null)
            {
                _cancellationTokenSource.Cancel();
                _cancellationTokenSource = null;
                InsertLogEntryWithHighlighting("停止查询", System.Drawing.Color.Blue);
            }
        }

        private async void DataQuery(string targetString, CancellationToken cancellationToken)
        {
            if (InvokeRequired)
            {
                Invoke(new Action(() => richTextBox1.Clear()));
            }
            else
            {
                richTextBox1.Clear();
            }

            string path = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
            string logDirectory = Path.Combine(path, "Logs", "Execution");
            if (!Directory.Exists(logDirectory))
            {
                InsertLogEntryWithHighlighting($"查询的文件夹不存在: {logDirectory}", System.Drawing.Color.Red);
                return;
            }

            var files = Directory.GetFiles(logDirectory, "*.log")
                             .OrderByDescending(f => new FileInfo(f).LastWriteTime);

            // 计算文件总数并显示
            int totalFiles = files.Count();
            if (InvokeRequired)
            {
                Invoke(new Action(() =>
                {
                    fileCountLabel.Text = $"总文件数: {totalFiles}";
                }));
            }
            else
            {
                fileCountLabel.Text = $"总文件数: {totalFiles}";
            }

            string pattern = $@"^(.*){Regex.Escape(targetString)}(.*)$";
            Regex regex = new Regex(pattern, RegexOptions.Multiline);

            int foundCount = 0;
            int queryLimit = int.Parse(查询数量设置textBox.Text.Trim());
            int queryLimitUpper = int.Parse(QueryResultDisplayedUpperLineTextBox.Text.Trim());
            int queryLimitDown = int.Parse(QueryResultDisplayedDownLineTextBox.Text.Trim());

            // 设置进度条
            if (InvokeRequired)
            {
                Invoke(new Action(() =>
                {
                    progressBar1.Minimum = 0;
                    progressBar1.Maximum = queryLimit;
                    progressBar1.Value = 0;
                }));
            }
            else
            {
                progressBar1.Minimum = 0;
                progressBar1.Maximum = queryLimit;
                progressBar1.Value = 0;
            }

            int processedFiles = 0; // 用于跟踪已处理的文件数量

            foreach (var file in files)
            {
                if (foundCount >= queryLimit || cancellationToken.IsCancellationRequested) break;
                cancellationToken.ThrowIfCancellationRequested(); // 抛出异常如果取消了

                string tempFilePath = Path.GetTempFileName();
                try
                {
                    using (FileStream sourceStream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    using (FileStream destStream = new FileStream(tempFilePath, FileMode.Create, FileAccess.Write, FileShare.None))
                    {
                        byte[] buffer = new byte[4096];
                        int bytesRead;
                        while ((bytesRead = sourceStream.Read(buffer, 0, buffer.Length)) > 0)
                        {
                            destStream.Write(buffer, 0, bytesRead);
                        }
                    }
                    using (StreamReader reader = new StreamReader(tempFilePath))
                    {
                        List<string> lines = new List<string>();
                        string line;
                        while ((line = reader.ReadLine()) != null)
                        {
                            lines.Add(line); // 读取所有行到列表中
                        }

                        // 从最后一行开始逆序遍历
                        for (int i = lines.Count - 1; i >= 0; i--)
                        {
                            if (regex.IsMatch(lines[i]))
                            {
                                if (foundCount >= queryLimit || cancellationToken.IsCancellationRequested) break;
                                cancellationToken.ThrowIfCancellationRequested(); // 抛出异常如果取消了
                                foundCount++;

                                string QueryResult = "";
                                int start = Math.Max(i - queryLimitUpper, 0);
                                int end = Math.Min(i + queryLimitDown, lines.Count - 1);
                                int p = 0;
                                Color TempColor;
                                for (int j = start; j <= end; j++)
                                {
                                    p++;
                                    if (foundCount == 1 && p == 1)
                                    {
                                        QueryResult = "";
                                    }
                                    else if (p == 1)
                                    {
                                        QueryResult = Environment.NewLine;
                                    }
                                    else
                                    {
                                        QueryResult = "";
                                    }
                                    if (j == i && (queryLimitUpper != 0 || queryLimitDown != 0))
                                    {
                                        TempColor = Color.Green;
                                    }
                                    else
                                    {
                                        TempColor = Color.Black;
                                    }
                                    bool containsError = lines[j].Contains("[ERR]");
                                    if (containsError)
                                    {
                                        TempColor = Color.Red;
                                    }
                                    QueryResult += $"查询第{foundCount}条，第{p}行：" + lines[j];
                                    InsertLogEntryWithHighlighting(QueryResult, TempColor);
                                }

                                // 更新进度
                                InvokeIfRequired(new Action(() => progressBar1.Value = foundCount));
                            }
                        }
                    }
                }
                catch (OperationCanceledException)
                {
                    // 查询被用户取消
                    InsertLogEntryWithHighlighting("查询已由用户取消", System.Drawing.Color.Blue);
                    break;
                }
                catch (Exception ex)
                {
                    InsertLogEntryWithHighlighting($"读取文件 {file} 出错: {ex.Message}", System.Drawing.Color.Red);
                }
                finally
                {
                    if (File.Exists(tempFilePath))
                    {
                        File.Delete(tempFilePath);
                    }
                }

                // 更新已处理文件计数
                processedFiles++;
                if (InvokeRequired)
                {
                    Invoke(new Action(() =>
                    {
                        fileCountLabel.Text = $"总文件数: {totalFiles}, 已处理: {processedFiles}，查询到结果：{foundCount}";
                    }));
                }
                else
                {
                    fileCountLabel.Text = $"总文件数: {totalFiles}, 已处理: {processedFiles}，查询到结果：{foundCount}";
                }
            }

            if (foundCount == 0 && !cancellationToken.IsCancellationRequested)
            {
                InsertLogEntryWithHighlighting($"未搜索到你要找的内容", System.Drawing.Color.Red);
            }

            if (InvokeRequired)
            {
                Invoke(new Action(() => progressBar1.Value = queryLimit));
            }
            else
            {
                progressBar1.Value = queryLimit;
            }

            if (InvokeRequired)
            {
                Invoke(new Action(() =>
                {
                    fileCountLabel.Text = $"总文件数: {totalFiles}, 已处理: {processedFiles}，查询到结果：{foundCount},查询结束";
                }));
            }
            else
            {
                fileCountLabel.Text = $"总文件数: {totalFiles}, 已处理: {processedFiles}，查询到结果：{foundCount}，查询结束";
            }

        }

        // 插入带高亮的日志条目
        private void InsertLogEntryWithHighlighting(string logEntry, System.Drawing.Color? color = null)
        {
            var finalColor = color ?? System.Drawing.Color.Black;
            InvokeIfRequired(new Action(() =>
            {
                richTextBox1.SelectionStart = richTextBox1.TextLength;
                richTextBox1.SelectionLength = 0;
                richTextBox1.SelectionColor = finalColor;
                richTextBox1.AppendText(logEntry + Environment.NewLine);
                richTextBox1.SelectionColor = richTextBox1.ForeColor; // 重置颜色
            }));
        }


        // UI事件处理器
        private async void 查询button1_Click(object sender, EventArgs e)
        {
            await StartDataQuery(关键字查询textBox.Text.Trim());
        }

        private async void 写下料零件信息给下料视觉button_Click(object sender, EventArgs e)
        {
            if (sender is Button button)
            {
                await StartDataQuery(button?.Text.Trim());
            }
        }

        private void 停止查询button_Click(object sender, EventArgs e)
        {
            StopDataQuery();
        }

        private async void 切割NewNestbutton_Click(object sender, EventArgs e)
        {
            if (sender is Button button)
            {
                await StartDataQuery(button?.Text.Trim());
            }
        }

        private async void 桁架取料信号为button_Click(object sender, EventArgs e)
        {
            if (sender is Button button)
            {
                await StartDataQuery(button?.Text.Trim());
            }
        }

        private async void 写PLC型材信息button_Click(object sender, EventArgs e)
        {
            if (sender is Button button)
            {
                await StartDataQuery(button?.Text.Trim());
            }
        }

        private async void 开始执行WebCam的NestWorkflowStateChanged处理button_Click(object sender, EventArgs e)
        {
            if (sender is Button button)
            {
                await StartDataQuery(button?.Text.Trim());
            }
        }
    }
}
