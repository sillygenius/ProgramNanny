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
            屏蔽进行零件重复加工的判断checkBox = new CheckBox();
            屏蔽重复向下料视觉发送下料零件信息PartId校验checkBox = new CheckBox();
            屏蔽向中控发送数据checkBox = new CheckBox();
            工单下切割任务按顺序排序checkBox = new CheckBox();
            RobotExternalControbutton = new Button();
            groupBox2 = new GroupBox();
            groupBox3 = new GroupBox();
            GenPartNametextBox = new TextBox();
            txtNestNametextBox = new TextBox();
            panel = new Panel();
            PartIndexlabel = new Label();
            OnButtonPrevPartbutton = new Button();
            OnButtonNextPartbutton = new Button();
            cbWriteUnloadInfoToVisioncheckBox = new CheckBox();
            OnButtonWritePlcUnloadProfileInfobutton = new Button();
            OnButtonWritePlcUnloadPartInfobutton = new Button();
            txtNestFiletextBox = new TextBox();
            OnButtonSelectNestFilebutton = new Button();
            groupBox4 = new GroupBox();
            groupBox5 = new GroupBox();
            空跑流程checkBox = new CheckBox();
            跳过点激光测量动作直接读机器人点激光值checkBox = new CheckBox();
            跳过型材定位步骤checkBox = new CheckBox();
            groupBox6 = new GroupBox();
            label2 = new Label();
            R值textBox = new TextBox();
            label1 = new Label();
            WriteRValueToRobotButton = new Button();
            R地址textBox = new TextBox();
            跳过推料步骤checkBox = new CheckBox();
            menuStrip1.SuspendLayout();
            groupBox1.SuspendLayout();
            groupBox2.SuspendLayout();
            groupBox3.SuspendLayout();
            panel.SuspendLayout();
            groupBox4.SuspendLayout();
            groupBox5.SuspendLayout();
            groupBox6.SuspendLayout();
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
            groupBox1.Controls.Add(屏蔽进行零件重复加工的判断checkBox);
            groupBox1.Controls.Add(屏蔽重复向下料视觉发送下料零件信息PartId校验checkBox);
            groupBox1.Controls.Add(屏蔽向中控发送数据checkBox);
            groupBox1.Controls.Add(工单下切割任务按顺序排序checkBox);
            groupBox1.Location = new Point(6, 22);
            groupBox1.Name = "groupBox1";
            groupBox1.Size = new Size(400, 165);
            groupBox1.TabIndex = 1;
            groupBox1.TabStop = false;
            groupBox1.Text = "杂项";
            // 
            // 屏蔽进行零件重复加工的判断checkBox
            // 
            屏蔽进行零件重复加工的判断checkBox.AutoSize = true;
            屏蔽进行零件重复加工的判断checkBox.Location = new Point(6, 103);
            屏蔽进行零件重复加工的判断checkBox.Name = "屏蔽进行零件重复加工的判断checkBox";
            屏蔽进行零件重复加工的判断checkBox.Size = new Size(183, 21);
            屏蔽进行零件重复加工的判断checkBox.TabIndex = 3;
            屏蔽进行零件重复加工的判断checkBox.Text = "屏蔽进行零件重复加工的判断";
            屏蔽进行零件重复加工的判断checkBox.UseVisualStyleBackColor = true;
            屏蔽进行零件重复加工的判断checkBox.CheckedChanged += 屏蔽进行零件重复加工的判断checkBox_CheckedChanged;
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
            // RobotExternalControbutton
            // 
            RobotExternalControbutton.Location = new Point(6, 22);
            RobotExternalControbutton.Name = "RobotExternalControbutton";
            RobotExternalControbutton.Size = new Size(143, 23);
            RobotExternalControbutton.TabIndex = 4;
            RobotExternalControbutton.Text = "机器人外部控制";
            RobotExternalControbutton.UseVisualStyleBackColor = true;
            RobotExternalControbutton.Click += RobotExternalControbutton_Click;
            // 
            // groupBox2
            // 
            groupBox2.Controls.Add(groupBox3);
            groupBox2.Controls.Add(cbWriteUnloadInfoToVisioncheckBox);
            groupBox2.Controls.Add(OnButtonWritePlcUnloadProfileInfobutton);
            groupBox2.Controls.Add(OnButtonWritePlcUnloadPartInfobutton);
            groupBox2.Controls.Add(txtNestFiletextBox);
            groupBox2.Controls.Add(OnButtonSelectNestFilebutton);
            groupBox2.Location = new Point(6, 210);
            groupBox2.Name = "groupBox2";
            groupBox2.Size = new Size(400, 239);
            groupBox2.TabIndex = 2;
            groupBox2.TabStop = false;
            groupBox2.Text = "加载Nest文件写下料零件信息";
            // 
            // groupBox3
            // 
            groupBox3.Controls.Add(GenPartNametextBox);
            groupBox3.Controls.Add(txtNestNametextBox);
            groupBox3.Controls.Add(panel);
            groupBox3.Location = new Point(6, 61);
            groupBox3.Name = "groupBox3";
            groupBox3.Size = new Size(261, 161);
            groupBox3.TabIndex = 8;
            groupBox3.TabStop = false;
            groupBox3.Text = "工件信息";
            // 
            // GenPartNametextBox
            // 
            GenPartNametextBox.Location = new Point(9, 87);
            GenPartNametextBox.Name = "GenPartNametextBox";
            GenPartNametextBox.Size = new Size(246, 23);
            GenPartNametextBox.TabIndex = 8;
            // 
            // txtNestNametextBox
            // 
            txtNestNametextBox.Location = new Point(6, 22);
            txtNestNametextBox.Name = "txtNestNametextBox";
            txtNestNametextBox.Size = new Size(249, 23);
            txtNestNametextBox.TabIndex = 0;
            // 
            // panel
            // 
            panel.Controls.Add(PartIndexlabel);
            panel.Controls.Add(OnButtonPrevPartbutton);
            panel.Controls.Add(OnButtonNextPartbutton);
            panel.Location = new Point(6, 51);
            panel.Name = "panel";
            panel.Size = new Size(249, 31);
            panel.TabIndex = 7;
            // 
            // PartIndexlabel
            // 
            PartIndexlabel.AutoSize = true;
            PartIndexlabel.Location = new Point(29, 7);
            PartIndexlabel.Name = "PartIndexlabel";
            PartIndexlabel.Size = new Size(68, 17);
            PartIndexlabel.TabIndex = 7;
            PartIndexlabel.Text = "零件索引：";
            // 
            // OnButtonPrevPartbutton
            // 
            OnButtonPrevPartbutton.Location = new Point(3, 3);
            OnButtonPrevPartbutton.Name = "OnButtonPrevPartbutton";
            OnButtonPrevPartbutton.Size = new Size(23, 23);
            OnButtonPrevPartbutton.TabIndex = 5;
            OnButtonPrevPartbutton.Text = "《";
            OnButtonPrevPartbutton.UseVisualStyleBackColor = true;
            OnButtonPrevPartbutton.Click += OnButtonPrevPartbutton_Click;
            // 
            // OnButtonNextPartbutton
            // 
            OnButtonNextPartbutton.Location = new Point(223, 3);
            OnButtonNextPartbutton.Name = "OnButtonNextPartbutton";
            OnButtonNextPartbutton.Size = new Size(23, 23);
            OnButtonNextPartbutton.TabIndex = 6;
            OnButtonNextPartbutton.Text = "》";
            OnButtonNextPartbutton.UseVisualStyleBackColor = true;
            OnButtonNextPartbutton.Click += OnButtonNextPartbutton_Click;
            // 
            // cbWriteUnloadInfoToVisioncheckBox
            // 
            cbWriteUnloadInfoToVisioncheckBox.AutoSize = true;
            cbWriteUnloadInfoToVisioncheckBox.Location = new Point(284, 75);
            cbWriteUnloadInfoToVisioncheckBox.Name = "cbWriteUnloadInfoToVisioncheckBox";
            cbWriteUnloadInfoToVisioncheckBox.Size = new Size(87, 21);
            cbWriteUnloadInfoToVisioncheckBox.TabIndex = 4;
            cbWriteUnloadInfoToVisioncheckBox.Text = "直接写视觉";
            cbWriteUnloadInfoToVisioncheckBox.UseVisualStyleBackColor = true;
            // 
            // OnButtonWritePlcUnloadProfileInfobutton
            // 
            OnButtonWritePlcUnloadProfileInfobutton.Location = new Point(285, 129);
            OnButtonWritePlcUnloadProfileInfobutton.Name = "OnButtonWritePlcUnloadProfileInfobutton";
            OnButtonWritePlcUnloadProfileInfobutton.Size = new Size(75, 23);
            OnButtonWritePlcUnloadProfileInfobutton.TabIndex = 3;
            OnButtonWritePlcUnloadProfileInfobutton.Text = "余料下料";
            OnButtonWritePlcUnloadProfileInfobutton.UseVisualStyleBackColor = true;
            OnButtonWritePlcUnloadProfileInfobutton.Click += OnButtonWritePlcUnloadProfileInfobutton_Click;
            // 
            // OnButtonWritePlcUnloadPartInfobutton
            // 
            OnButtonWritePlcUnloadPartInfobutton.Location = new Point(285, 100);
            OnButtonWritePlcUnloadPartInfobutton.Name = "OnButtonWritePlcUnloadPartInfobutton";
            OnButtonWritePlcUnloadPartInfobutton.Size = new Size(75, 23);
            OnButtonWritePlcUnloadPartInfobutton.TabIndex = 2;
            OnButtonWritePlcUnloadPartInfobutton.Text = "零件下料";
            OnButtonWritePlcUnloadPartInfobutton.UseVisualStyleBackColor = true;
            OnButtonWritePlcUnloadPartInfobutton.Click += OnButtonWritePlcUnloadPartInfobutton_Click;
            // 
            // txtNestFiletextBox
            // 
            txtNestFiletextBox.Location = new Point(6, 32);
            txtNestFiletextBox.Name = "txtNestFiletextBox";
            txtNestFiletextBox.Size = new Size(261, 23);
            txtNestFiletextBox.TabIndex = 1;
            // 
            // OnButtonSelectNestFilebutton
            // 
            OnButtonSelectNestFilebutton.Location = new Point(273, 32);
            OnButtonSelectNestFilebutton.Name = "OnButtonSelectNestFilebutton";
            OnButtonSelectNestFilebutton.Size = new Size(98, 23);
            OnButtonSelectNestFilebutton.TabIndex = 0;
            OnButtonSelectNestFilebutton.Text = "选择Nest文件";
            OnButtonSelectNestFilebutton.UseVisualStyleBackColor = true;
            OnButtonSelectNestFilebutton.Click += OnButtonSelectNestFilebutton_Click;
            // 
            // groupBox4
            // 
            groupBox4.Controls.Add(groupBox1);
            groupBox4.Controls.Add(groupBox2);
            groupBox4.Location = new Point(12, 28);
            groupBox4.Name = "groupBox4";
            groupBox4.Size = new Size(419, 466);
            groupBox4.TabIndex = 3;
            groupBox4.TabStop = false;
            groupBox4.Text = "新能";
            // 
            // groupBox5
            // 
            groupBox5.Controls.Add(跳过推料步骤checkBox);
            groupBox5.Controls.Add(空跑流程checkBox);
            groupBox5.Controls.Add(跳过点激光测量动作直接读机器人点激光值checkBox);
            groupBox5.Controls.Add(跳过型材定位步骤checkBox);
            groupBox5.Controls.Add(groupBox6);
            groupBox5.Controls.Add(RobotExternalControbutton);
            groupBox5.Location = new Point(442, 31);
            groupBox5.Name = "groupBox5";
            groupBox5.Size = new Size(346, 463);
            groupBox5.TabIndex = 5;
            groupBox5.TabStop = false;
            groupBox5.Text = "中远A";
            // 
            // 空跑流程checkBox
            // 
            空跑流程checkBox.AutoSize = true;
            空跑流程checkBox.Location = new Point(6, 313);
            空跑流程checkBox.Name = "空跑流程checkBox";
            空跑流程checkBox.Size = new Size(75, 21);
            空跑流程checkBox.TabIndex = 10;
            空跑流程checkBox.Text = "空跑流程";
            空跑流程checkBox.UseVisualStyleBackColor = true;
            空跑流程checkBox.CheckedChanged += 空跑流程checkBox_CheckedChanged;
            // 
            // 跳过点激光测量动作直接读机器人点激光值checkBox
            // 
            跳过点激光测量动作直接读机器人点激光值checkBox.AutoSize = true;
            跳过点激光测量动作直接读机器人点激光值checkBox.Location = new Point(6, 286);
            跳过点激光测量动作直接读机器人点激光值checkBox.Name = "跳过点激光测量动作直接读机器人点激光值checkBox";
            跳过点激光测量动作直接读机器人点激光值checkBox.Size = new Size(255, 21);
            跳过点激光测量动作直接读机器人点激光值checkBox.TabIndex = 9;
            跳过点激光测量动作直接读机器人点激光值checkBox.Text = "跳过点激光测量动作直接读机器人点激光值";
            跳过点激光测量动作直接读机器人点激光值checkBox.UseVisualStyleBackColor = true;
            跳过点激光测量动作直接读机器人点激光值checkBox.CheckedChanged += 跳过点激光测量动作直接读机器人点激光值checkBox_CheckedChanged;
            // 
            // 跳过型材定位步骤checkBox
            // 
            跳过型材定位步骤checkBox.AutoSize = true;
            跳过型材定位步骤checkBox.Location = new Point(6, 259);
            跳过型材定位步骤checkBox.Name = "跳过型材定位步骤checkBox";
            跳过型材定位步骤checkBox.Size = new Size(123, 21);
            跳过型材定位步骤checkBox.TabIndex = 8;
            跳过型材定位步骤checkBox.Text = "跳过型材定位步骤";
            跳过型材定位步骤checkBox.UseVisualStyleBackColor = true;
            跳过型材定位步骤checkBox.CheckedChanged += 跳过型材定位步骤checkBox_CheckedChanged;
            // 
            // groupBox6
            // 
            groupBox6.Controls.Add(label2);
            groupBox6.Controls.Add(R值textBox);
            groupBox6.Controls.Add(label1);
            groupBox6.Controls.Add(WriteRValueToRobotButton);
            groupBox6.Controls.Add(R地址textBox);
            groupBox6.Location = new Point(6, 56);
            groupBox6.Name = "groupBox6";
            groupBox6.Size = new Size(301, 152);
            groupBox6.TabIndex = 7;
            groupBox6.TabStop = false;
            groupBox6.Text = "写机器人R寄存器值";
            // 
            // label2
            // 
            label2.AutoSize = true;
            label2.Location = new Point(29, 59);
            label2.Name = "label2";
            label2.Size = new Size(32, 17);
            label2.TabIndex = 9;
            label2.Text = "值：";
            // 
            // R值textBox
            // 
            R值textBox.Location = new Point(67, 56);
            R值textBox.Name = "R值textBox";
            R值textBox.Size = new Size(66, 23);
            R值textBox.TabIndex = 8;
            R值textBox.Text = "0";
            // 
            // label1
            // 
            label1.AutoSize = true;
            label1.Location = new Point(9, 28);
            label1.Name = "label1";
            label1.Size = new Size(52, 17);
            label1.TabIndex = 7;
            label1.Text = "R地址：";
            // 
            // WriteRValueToRobotButton
            // 
            WriteRValueToRobotButton.Location = new Point(42, 95);
            WriteRValueToRobotButton.Name = "WriteRValueToRobotButton";
            WriteRValueToRobotButton.Size = new Size(91, 23);
            WriteRValueToRobotButton.TabIndex = 6;
            WriteRValueToRobotButton.Text = "写入机器人";
            WriteRValueToRobotButton.UseVisualStyleBackColor = true;
            WriteRValueToRobotButton.Click += WriteRValueToRobotButton_Click;
            // 
            // R地址textBox
            // 
            R地址textBox.Location = new Point(67, 22);
            R地址textBox.Name = "R地址textBox";
            R地址textBox.Size = new Size(66, 23);
            R地址textBox.TabIndex = 5;
            R地址textBox.Text = "R[5000]";
            // 
            // 跳过推料步骤checkBox
            // 
            跳过推料步骤checkBox.AutoSize = true;
            跳过推料步骤checkBox.Location = new Point(6, 232);
            跳过推料步骤checkBox.Name = "跳过推料步骤checkBox";
            跳过推料步骤checkBox.Size = new Size(99, 21);
            跳过推料步骤checkBox.TabIndex = 11;
            跳过推料步骤checkBox.Text = "跳过推料步骤";
            跳过推料步骤checkBox.UseVisualStyleBackColor = true;
            跳过推料步骤checkBox.CheckedChanged += 跳过推料步骤checkBox_CheckedChanged;
            // 
            // MonitorForm
            // 
            AutoScaleDimensions = new SizeF(7F, 17F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(800, 506);
            Controls.Add(groupBox5);
            Controls.Add(groupBox4);
            Controls.Add(menuStrip1);
            Name = "MonitorForm";
            Text = "MonitorForm";
            FormClosed += MonitorForm_FormClosed;
            menuStrip1.ResumeLayout(false);
            menuStrip1.PerformLayout();
            groupBox1.ResumeLayout(false);
            groupBox1.PerformLayout();
            groupBox2.ResumeLayout(false);
            groupBox2.PerformLayout();
            groupBox3.ResumeLayout(false);
            groupBox3.PerformLayout();
            panel.ResumeLayout(false);
            panel.PerformLayout();
            groupBox4.ResumeLayout(false);
            groupBox5.ResumeLayout(false);
            groupBox5.PerformLayout();
            groupBox6.ResumeLayout(false);
            groupBox6.PerformLayout();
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
		private CheckBox 屏蔽进行零件重复加工的判断checkBox;
		private GroupBox groupBox2;
		private TextBox txtNestFiletextBox;
		private Button OnButtonSelectNestFilebutton;
		private Button OnButtonWritePlcUnloadPartInfobutton;
		private Button OnButtonWritePlcUnloadProfileInfobutton;
		private CheckBox cbWriteUnloadInfoToVisioncheckBox;
		private Button OnButtonNextPartbutton;
		private Button OnButtonPrevPartbutton;
		private Panel panel;
		private GroupBox groupBox3;
		private TextBox txtNestNametextBox;
		private TextBox GenPartNametextBox;
		private Label PartIndexlabel;
		private Button RobotExternalControbutton;
        private GroupBox groupBox4;
        private GroupBox groupBox5;
        private GroupBox groupBox6;
        private Button WriteRValueToRobotButton;
        private TextBox R地址textBox;
        private Label label2;
        private TextBox R值textBox;
        private Label label1;
        private CheckBox checkBox1;
        private CheckBox 跳过型材定位步骤checkBox;
        private CheckBox checkBox2;
        private CheckBox 跳过点激光测量动作直接读机器人点激光值checkBox;
        private CheckBox 空跑流程checkBox;
        private CheckBox 跳过推料步骤checkBox;
    }
}