using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Robim.Execution.Monitor
{
    public partial class RobimLogQueryForm : Form
    {
        public RobimLogQueryForm()
        {
            InitializeComponent();
            Load += RobimLogQueryForm_Load;
        }
        private void RobimLogQueryForm_Load(object sender, EventArgs e)
        {

        }
        private void Dataquery(string targetString)
        {
            richTextBox1.Clear();
            string path = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
            string logsPath = Path.Combine(path, "Logs");
            // 获取第一层中的所有子目录，并过滤出符合日期格式的目录
            var firstLayerDirs = Directory.EnumerateDirectories(logsPath)
                                          .Select(d => new DirectoryInfo(d))
                                          .Where(di => IsDateFolder(di.Name))
                                          .OrderByDescending(di => di.LastWriteTimeUtc)
                                          .ToList();
            //if (!Directory.Exists(logDirectory))
            //{
            //    InsertLogEntryWithHighlighting($"查询的文件夹不存在: {logDirectory}", System.Drawing.Color.Red);
            //    return;
            //}
            // 遍历第一层中的文件夹
            int foundCount = 0;
            int queryLimit = int.Parse(查询数量设置textBox.Text.Trim());
            int queryLimitUpper = int.Parse(QueryResultDisplayedUpperLineTextBox.Text.Trim());
            int queryLimitDown = int.Parse(QueryResultDisplayedDownLineTextBox.Text.Trim());

            foreach (var firstLayerDir in firstLayerDirs)
            {
                if (foundCount >= queryLimit) break;
                string firstLayerPath = firstLayerDir.FullName;

                // 获取第二层中的所有子目录，并按最后写入时间排序
                var secondLayerDirs = Directory.EnumerateDirectories(firstLayerPath)
                                               .Select(d => new DirectoryInfo(d))
                                               .OrderByDescending(di => di.LastWriteTimeUtc)
                                               .ToList();

                // 遍历第二层中的文件夹
                foreach (var secondLayerDir in secondLayerDirs)
                {
                    if (foundCount >= queryLimit) break;
                    string logDirectory = secondLayerDir.FullName;
                    if (!Directory.Exists(logDirectory))
                    {
                        InsertLogEntryWithHighlighting($"查询的文件夹不存在: {logDirectory}", System.Drawing.Color.Red);
                        continue;
                    }
                    var files = Directory.GetFiles(logDirectory, "*.log")
                             .OrderByDescending(f => new FileInfo(f).LastWriteTime);

                    string pattern = $@"^(.*){Regex.Escape(targetString)}(.*)$";
                    Regex regex = new Regex(pattern, RegexOptions.Multiline);
                    //遍历第二层中的文件
                    foreach (var file in files)
                    {
                        if (foundCount >= queryLimit) break;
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
                                string t1 = "";
                                // 从最后一行开始逆序遍历
                                for (int i = lines.Count - 1; i >= 0; i--)
                                {
                                    if (regex.IsMatch(lines[i]))
                                    {
                                        if (foundCount >= queryLimit) break;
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
                                                t1 = "";
                                            }
                                            else if (p == 1)
                                            {
                                                t1 = Environment.NewLine;
                                            }
                                            else
                                            {
                                                t1 = "";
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
                                            QueryResult = t1 + $"查询第{foundCount}条，第{p}行：" + lines[j] + Environment.NewLine;
                                            InsertLogEntryWithHighlighting(QueryResult, TempColor);
                                        }
                                    }
                                }
                            }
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
                    }
                }
            }
            if (foundCount == 0)
            {
                InsertLogEntryWithHighlighting($"未搜索到你要找的内容", System.Drawing.Color.Red);
            }
        }

        // 检查文件夹名称是否符合日期格式
        private bool IsDateFolder(string folderName)
        {
            return DateTime.TryParseExact(folderName, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);
        }
        private void InsertLogEntryWithHighlighting(string logEntry, System.Drawing.Color? color = null)
        {
            // 如果颜色未指定，则使用默认颜色（例如黑色）
            System.Drawing.Color finalColor = color ?? System.Drawing.Color.Black;

            // 开始一个新段落
            richTextBox1.Select(richTextBox1.TextLength, 0);
            richTextBox1.SelectionStart = richTextBox1.TextLength;
            richTextBox1.SelectionLength = 0;

            // 设置颜色并添加文本
            richTextBox1.SelectionColor = finalColor;
            richTextBox1.AppendText(logEntry);
            // 将文本选择重置为正常颜色
            richTextBox1.Select(richTextBox1.TextLength, 0);
            richTextBox1.SelectionColor = richTextBox1.ForeColor;
        }


        private void 查询button1_Click(object sender, EventArgs e)
        {
            Dataquery(关键字查询textBox.Text.Trim());
        }

        private void 写下料零件信息给下料视觉button_Click(object sender, EventArgs e)
        {
            if (sender is Button button)
            {
                Dataquery(button?.Text.Trim());
            }
        }

        private void button1_Click(object sender, EventArgs e)
        {
            if (sender is Button button)
            {
                Dataquery(button?.Text.Trim());
            }
        }

        private void button4_Click(object sender, EventArgs e)
        {
            if (sender is Button button)
            {
                Dataquery(button?.Text.Trim());
            }
        }

        private void button3_Click(object sender, EventArgs e)
        {
            if (sender is Button button)
            {
                Dataquery(button?.Text.Trim());
            }
        }

        private void button2_Click(object sender, EventArgs e)
        {
            if (sender is Button button)
            {
                Dataquery(button?.Text.Trim());
            }
        }

        private void button5_Click(object sender, EventArgs e)
        {
            if (sender is Button button)
            {
                Dataquery(button?.Text.Trim());
            }
        }

        private void button6_Click(object sender, EventArgs e)
        {
            if (sender is Button button)
            {
                Dataquery(button?.Text.Trim());
            }
        }

        private void button8_Click(object sender, EventArgs e)
        {
            if (sender is Button button)
            {
                Dataquery(button?.Text.Trim());
            }
        }

        private void button7_Click(object sender, EventArgs e)
        {
            if (sender is Button button)
            {
                Dataquery(button?.Text.Trim());
            }
        }
    }
}
