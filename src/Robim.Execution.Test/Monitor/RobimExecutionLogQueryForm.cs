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
        private void Dataquery(string targetString)
        {
            richTextBox1.Clear();
            string path = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
            string logDirectory = Path.Combine(path, "Logs","Execution");
            if (!Directory.Exists(logDirectory))
            {
                InsertLogEntryWithHighlighting($"查询的文件夹不存在: {logDirectory}", System.Drawing.Color.Red);
                return;
            }


            var files = Directory.GetFiles(logDirectory, "*.log")
                             .OrderByDescending(f => new FileInfo(f).LastWriteTime);

            string pattern = $@"^(.*){Regex.Escape(targetString)}(.*)$";
            Regex regex = new Regex(pattern, RegexOptions.Multiline);

            int foundCount = 0;
            int queryLimit = int.Parse(查询数量设置textBox.Text.Trim());
            int queryLimitUpper = int.Parse(QueryResultDisplayedUpperLineTextBox.Text.Trim());
            int queryLimitDown = int.Parse(QueryResultDisplayedDownLineTextBox.Text.Trim());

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
            if (foundCount == 0)
            {
                InsertLogEntryWithHighlighting($"未搜索到你要找的内容", System.Drawing.Color.Red);
            }
        }
        private void InsertLogEntryWithHighlighting(string logEntry,System.Drawing.Color? color = null)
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
    }
}
