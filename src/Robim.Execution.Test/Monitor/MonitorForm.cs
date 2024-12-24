using Robim.Execution.ProfileCutting;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Robim.Execution.Monitor
{
    public partial class MonitorForm : Form
    {
        private static volatile MonitorForm _instance; // 使用volatile确保多线程下的可见性
        private static object syncRoot = new Object();

        public NestWorkflow NestWorkflow
        {
            get
            {
                return NestWorkflow.Instance;

            }
        }

        public MonitorForm()
        {
            InitializeComponent();
            //this.ControlBox = false;
             工单下切割任务按顺序排序checkBox.Checked= NestWorkflow.TaskSequenceEnable;
             屏蔽向中控发送数据checkBox.Checked= NestWorkflow.DataSentToCentralControllerIsBlocked;
            屏蔽重复向下料视觉发送下料零件信息PartId校验checkBox.Checked= NestWorkflow.RepeatDataSentToUpLoadCamIsBlocked;
        }

        public static MonitorForm Instance
        {
            get
            {
                if (_instance == null)
                {
                    lock (syncRoot)
                    {
                        if (_instance == null)
                        {
                            _instance = new MonitorForm();
                        }
                    }
                }
                return _instance;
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

        private void MonitorForm_FormClosed(object sender, FormClosedEventArgs e)
        {
            _instance = null;
        }

        private void OrderRecord查询ToolStripMenuItem_Click(object sender, EventArgs e)
        {
            OrderRecordQueryForm orderRecordQueryForm = new OrderRecordQueryForm();
            orderRecordQueryForm.Show();
        }

        private void MonitorForm_Load(object sender, EventArgs e)
        {

        }

        private void 工单下切割任务按顺序排序checkBox_CheckedChanged(object sender, EventArgs e)
        {
            NestWorkflow.TaskSequenceEnable = 工单下切割任务按顺序排序checkBox.Checked;
        }

        private void 屏蔽向中控发送数据checkBox_CheckedChanged(object sender, EventArgs e)
        {
            NestWorkflow.DataSentToCentralControllerIsBlocked = 屏蔽向中控发送数据checkBox.Checked;
        }

        private void 屏蔽重复向下料视觉发送下料零件信息PartId校验checkBox_CheckedChanged(object sender, EventArgs e)
        {
            NestWorkflow.RepeatDataSentToUpLoadCamIsBlocked = 屏蔽重复向下料视觉发送下料零件信息PartId校验checkBox.Checked;
        }
    }
}
