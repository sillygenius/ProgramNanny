using Robim.Execution.ProfileCutting;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Forms;
using Robim.Logging;
using System.IO;

namespace Robim.Execution.Monitor
{
	public partial class OrderRecordQueryForm : Form, Robim.Logging.ILoggerHost
	{
		public NestWorkflow NestWorkflow
		{
			get
			{
				return NestWorkflow.Instance;

			}
		}
		public ILogger Logger { get; set; }

		public OrderRecordQueryForm()
		{
			InitializeComponent();
		}

		private async void DataQuarybutton_Click(object sender, EventArgs e)
		{
			Button btn = (Button)sender;
			string caption = btn.Text as string;

			this.LogInfo($"点击了数据库查询按钮[{caption}]");

			if (NestWorkflow == null)
			{
				this.LogError("NestWorkflow == null");
				return;
			}
			this.LogInfo($"点击查询[->]按钮。");
			var result = await NestWorkflow.GetDataTable();
			if (result != null)
			{
				dataGridView1.Columns.Clear();
				//var properties = result.GetType().GetProperties();
				//foreach (var property in properties)
				//{
				//    // 添加一个新的列
				//    DataGridViewColumn column = new DataGridViewTextBoxColumn();
				//    column.HeaderText = property.Name; // 列标题为属性名
				//    column.DataPropertyName = property.Name; // 数据源属性名
				//    dataGridView1.Columns.Add(column);
				//}
				dataGridView1.DataSource = result;
			}
		}

		private async void 工单零件查询button_Click(object sender, EventArgs e)
		{
			// 确保sender是Button类型
			if (sender is not Button btn)
			{
				this.LogError("The sender is not a Button.");
				return;
			}

			string caption = btn.Text;

			this.LogInfo($"点击了[{caption}]按钮。");

			if (NestWorkflow == null)
			{
				this.LogError("NestWorkflow is not initialized.");
				return;
			}

			string queryNumber = 输入查询零件工单号textBox.Text.Trim();
			if (string.IsNullOrWhiteSpace(queryNumber))
			{
				this.LogError("查询零件工单号不能为空。");
				return;
			}

			try
			{
				var result = await NestWorkflow.GetPartDataTable(queryNumber);

				if (result != null && result.Any())
				{
					dataGridView1.DataSource = null;
					dataGridView1.Columns.Clear();

					dataGridView1.AutoGenerateColumns = true;
					dataGridView1.DataSource = result;
				}
				else
				{
					this.LogInfo("查询结果为空。");
				}
			}
			catch (Exception ex)
			{
				this.LogError($"查询失败: {ex.Message}");
			}
		}

		private void ExportToCSV()
		{
			if (dataGridView1.Rows.Count > 0)
			{
				SaveFileDialog saveFileDialog = new SaveFileDialog();
				saveFileDialog.Filter = "CSV file (*.csv)|*.csv";
				saveFileDialog.Title = "Export to CSV";
				saveFileDialog.ShowDialog();

				if (saveFileDialog.FileName != "")
				{
					try
					{
						StreamWriter writer = new StreamWriter(saveFileDialog.FileName);

						// 写入列标题
						for (int i = 0; i < dataGridView1.ColumnCount - 1; i++)
						{
							writer.Write(dataGridView1.Columns[i].HeaderText + ",");
						}
						writer.WriteLine(dataGridView1.Columns[dataGridView1.ColumnCount - 1].HeaderText);

						// 写入行数据
						foreach (DataGridViewRow row in dataGridView1.Rows)
						{
							for (int i = 0; i < dataGridView1.ColumnCount - 1; i++)
							{
								writer.Write(row.Cells[i].Value?.ToString() + ",");
							}
							writer.WriteLine(row.Cells[dataGridView1.ColumnCount - 1].Value?.ToString());
						}

						writer.Close();
						this.LogInfo($"Data exported successfully.");
					}
					catch (Exception ex)
					{
						this.LogError($"Error: {ex.Message}");
					}
				}
			}
		}

		private void 查询结果导出button_Click(object sender, EventArgs e)
		{
			ExportToCSV();
		}
	}
}
