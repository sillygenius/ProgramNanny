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

        public MonitorForm()
        {
            InitializeComponent();
            this.ControlBox = false;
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

        private void 工单状态ToolStripMenuItem_Click(object sender, EventArgs e)
        {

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
    }
}
