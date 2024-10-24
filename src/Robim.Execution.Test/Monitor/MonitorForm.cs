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
        public MonitorForm()
        {
            InitializeComponent();
        }

        private void 工单状态ToolStripMenuItem_Click(object sender, EventArgs e)
        {

        }

        private void 下料工位料框状态ToolStripMenuItem_Click(object sender, EventArgs e)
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
    }
}
