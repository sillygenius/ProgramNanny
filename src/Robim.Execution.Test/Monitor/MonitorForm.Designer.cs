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
            groupBox1 = new GroupBox();
            屏蔽向中控发送数据checkBox = new CheckBox();
            工单下切割任务按顺序排序checkBox = new CheckBox();
            屏蔽重复向下料视觉发送下料零件信息PartId校验checkBox = new CheckBox();
            menuStrip1.SuspendLayout();
            groupBox1.SuspendLayout();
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
            // groupBox1
            // 
            groupBox1.Controls.Add(屏蔽重复向下料视觉发送下料零件信息PartId校验checkBox);
            groupBox1.Controls.Add(屏蔽向中控发送数据checkBox);
            groupBox1.Controls.Add(工单下切割任务按顺序排序checkBox);
            groupBox1.Location = new Point(12, 28);
            groupBox1.Name = "groupBox1";
            groupBox1.Size = new Size(776, 165);
            groupBox1.TabIndex = 1;
            groupBox1.TabStop = false;
            groupBox1.Text = "杂项";
            // 
            // 屏蔽向中控发送数据checkBox
            // 
            屏蔽向中控发送数据checkBox.AutoSize = true;
            屏蔽向中控发送数据checkBox.Location = new Point(6, 49);
            屏蔽向中控发送数据checkBox.Name = "屏蔽向中控发送数据checkBox";
            屏蔽向中控发送数据checkBox.Size = new Size(135, 21);
            屏蔽向中控发送数据checkBox.TabIndex = 1;
            屏蔽向中控发送数据checkBox.Text = "屏蔽向中控发送数据";
            屏蔽向中控发送数据checkBox.UseVisualStyleBackColor = true;
            屏蔽向中控发送数据checkBox.CheckedChanged += 屏蔽向中控发送数据checkBox_CheckedChanged;
            // 
            // 工单下切割任务按顺序排序checkBox
            // 
            工单下切割任务按顺序排序checkBox.AutoSize = true;
            工单下切割任务按顺序排序checkBox.Location = new Point(6, 22);
            工单下切割任务按顺序排序checkBox.Name = "工单下切割任务按顺序排序checkBox";
            工单下切割任务按顺序排序checkBox.Size = new Size(195, 21);
            工单下切割任务按顺序排序checkBox.TabIndex = 0;
            工单下切割任务按顺序排序checkBox.Text = "拉取工单下切割任务按顺序排序";
            工单下切割任务按顺序排序checkBox.UseVisualStyleBackColor = true;
            工单下切割任务按顺序排序checkBox.CheckedChanged += 工单下切割任务按顺序排序checkBox_CheckedChanged;
            // 
            // 屏蔽重复向下料视觉发送下料零件信息PartId校验checkBox
            // 
            屏蔽重复向下料视觉发送下料零件信息PartId校验checkBox.AutoSize = true;
            屏蔽重复向下料视觉发送下料零件信息PartId校验checkBox.Location = new Point(6, 76);
            屏蔽重复向下料视觉发送下料零件信息PartId校验checkBox.Name = "屏蔽重复向下料视觉发送下料零件信息PartId校验checkBox";
            屏蔽重复向下料视觉发送下料零件信息PartId校验checkBox.Size = new Size(290, 21);
            屏蔽重复向下料视觉发送下料零件信息PartId校验checkBox.TabIndex = 2;
            屏蔽重复向下料视觉发送下料零件信息PartId校验checkBox.Text = "屏蔽重复向下料视觉发送下料零件信息PartId校验";
            屏蔽重复向下料视觉发送下料零件信息PartId校验checkBox.UseVisualStyleBackColor = true;
            屏蔽重复向下料视觉发送下料零件信息PartId校验checkBox.CheckedChanged += 屏蔽重复向下料视觉发送下料零件信息PartId校验checkBox_CheckedChanged;
            // 
            // MonitorForm
            // 
            AutoScaleDimensions = new SizeF(7F, 17F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(800, 450);
            Controls.Add(groupBox1);
            Controls.Add(menuStrip1);
            Name = "MonitorForm";
            Text = "MonitorForm";
            FormClosed += MonitorForm_FormClosed;
            menuStrip1.ResumeLayout(false);
            menuStrip1.PerformLayout();
            groupBox1.ResumeLayout(false);
            groupBox1.PerformLayout();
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
        private GroupBox groupBox1;
        private CheckBox 工单下切割任务按顺序排序checkBox;
        private CheckBox 屏蔽向中控发送数据checkBox;
        private CheckBox 屏蔽重复向下料视觉发送下料零件信息PartId校验checkBox;
    }
}