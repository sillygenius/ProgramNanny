namespace Robim.Execution.Monitor
{
    partial class MonitorForm
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            menuStrip1 = new MenuStrip();
            OrderRecordQueryFormToolStripMenuItem = new ToolStripMenuItem();
            RobimExecutionLog查询 = new ToolStripMenuItem();
            robimLog查询ToolStripMenuItem = new ToolStripMenuItem();
            menuStrip1.SuspendLayout();
            SuspendLayout();
            // 
            // menuStrip1
            // 
            menuStrip1.Items.AddRange(new ToolStripItem[] { OrderRecordQueryFormToolStripMenuItem, RobimExecutionLog查询, robimLog查询ToolStripMenuItem });
            menuStrip1.Location = new Point(0, 0);
            menuStrip1.Name = "menuStrip1";
            menuStrip1.Size = new Size(800, 25);
            menuStrip1.TabIndex = 0;
            menuStrip1.Text = "menuStrip1";
            // 
            // OrderRecordQueryFormToolStripMenuItem
            // 
            OrderRecordQueryFormToolStripMenuItem.Name = "OrderRecordQueryFormToolStripMenuItem";
            OrderRecordQueryFormToolStripMenuItem.Size = new Size(121, 21);
            OrderRecordQueryFormToolStripMenuItem.Text = "OrderRecord查询";
            OrderRecordQueryFormToolStripMenuItem.Click += OrderRecord查询ToolStripMenuItem_Click;
            // 
            // RobimExecutionLog查询
            // 
            RobimExecutionLog查询.Name = "RobimExecutionLog查询";
            RobimExecutionLog查询.Size = new Size(159, 21);
            RobimExecutionLog查询.Text = "RobimExecutionLog查询";
            RobimExecutionLog查询.Click += RobimExecutionLog查询ToolStripMenuItem_Click;
            // 
            // robimLog查询ToolStripMenuItem
            // 
            robimLog查询ToolStripMenuItem.Name = "robimLog查询ToolStripMenuItem";
            robimLog查询ToolStripMenuItem.Size = new Size(104, 21);
            robimLog查询ToolStripMenuItem.Text = "RobimLog查询";
            robimLog查询ToolStripMenuItem.Click += robimLog查询ToolStripMenuItem_Click;
            // 
            // MonitorForm
            // 
            AutoScaleDimensions = new SizeF(7F, 17F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(800, 450);
            Controls.Add(menuStrip1);
            Name = "MonitorForm";
            Text = "MonitorForm";
            FormClosed += MonitorForm_FormClosed;
            menuStrip1.ResumeLayout(false);
            menuStrip1.PerformLayout();
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private MenuStrip menuStrip1;
        private ToolStripMenuItem OrderRecordQueryFormToolStripMenuItem;
        private ToolStripMenuItem 全流程状态ToolStripMenuItem;
        private ToolStripMenuItem 下料工位料框状态ToolStripMenuItem;
        private ToolStripMenuItem RobimExecutionLog查询;
        private ToolStripMenuItem robimLog查询ToolStripMenuItem;
    }
}