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
            var result = await GetDataAsync();
            if (result != null)
            {
                dataGridView1.Columns.Clear();
                var properties = result.GetType().GetProperties();
                foreach (var property in properties)
                {
                    // 添加一个新的列
                    DataGridViewColumn column = new DataGridViewTextBoxColumn();
                    column.HeaderText = property.Name; // 列标题为属性名
                    column.DataPropertyName = property.Name; // 数据源属性名
                    dataGridView1.Columns.Add(column);
                }
                dataGridView1.DataSource = result;
            }
            
        }

        private async Task<List<object>> GetDataAsync()
        {
            var task = NestWorkflow.GetDataTable();
            return await task;
        }

    }
}
