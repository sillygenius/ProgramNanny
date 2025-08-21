namespace Robim.Execution.Monitor
{
    partial class LoadNestForm_zya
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
            groupBox2 = new GroupBox();
            PlanToCutPathApprochPointbutton = new Button();
            groupBox3 = new GroupBox();
            panel3 = new Panel();
            MacorIndexlabel = new Label();
            OnButtonPrevMacorbuttonbutton = new Button();
            OnButtonNextMacorbuttonbutton = new Button();
            panel2 = new Panel();
            DaoIndexlabel = new Label();
            OnButtonPrevDaobutton = new Button();
            OnButtonNextDaobutton = new Button();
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
            panel1 = new Panel();
            menuStrip1.SuspendLayout();
            groupBox2.SuspendLayout();
            groupBox3.SuspendLayout();
            panel3.SuspendLayout();
            panel2.SuspendLayout();
            panel.SuspendLayout();
            groupBox4.SuspendLayout();
            panel1.SuspendLayout();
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
            // groupBox2
            // 
            groupBox2.Controls.Add(PlanToCutPathApprochPointbutton);
            groupBox2.Controls.Add(groupBox3);
            groupBox2.Controls.Add(cbWriteUnloadInfoToVisioncheckBox);
            groupBox2.Controls.Add(OnButtonWritePlcUnloadProfileInfobutton);
            groupBox2.Controls.Add(OnButtonWritePlcUnloadPartInfobutton);
            groupBox2.Controls.Add(txtNestFiletextBox);
            groupBox2.Controls.Add(OnButtonSelectNestFilebutton);
            groupBox2.Location = new Point(13, 38);
            groupBox2.Name = "groupBox2";
            groupBox2.Size = new Size(403, 307);
            groupBox2.TabIndex = 2;
            groupBox2.TabStop = false;
            groupBox2.Text = "加载Nest文件写下料零件信息";
            // 
            // PlanToCutPathApprochPointbutton
            // 
            PlanToCutPathApprochPointbutton.Location = new Point(248, 278);
            PlanToCutPathApprochPointbutton.Name = "PlanToCutPathApprochPointbutton";
            PlanToCutPathApprochPointbutton.Size = new Size(133, 23);
            PlanToCutPathApprochPointbutton.TabIndex = 9;
            PlanToCutPathApprochPointbutton.Text = "规划到切割靠近点";
            PlanToCutPathApprochPointbutton.UseVisualStyleBackColor = true;
            PlanToCutPathApprochPointbutton.Click += PlanToCutPathApprochPointbutton_Click;
            // 
            // groupBox3
            // 
            groupBox3.Controls.Add(panel3);
            groupBox3.Controls.Add(panel2);
            groupBox3.Controls.Add(GenPartNametextBox);
            groupBox3.Controls.Add(txtNestNametextBox);
            groupBox3.Controls.Add(panel);
            groupBox3.Location = new Point(6, 61);
            groupBox3.Name = "groupBox3";
            groupBox3.Size = new Size(272, 216);
            groupBox3.TabIndex = 8;
            groupBox3.TabStop = false;
            groupBox3.Text = "工件信息";
            // 
            // panel3
            // 
            panel3.Controls.Add(MacorIndexlabel);
            panel3.Controls.Add(OnButtonPrevMacorbuttonbutton);
            panel3.Controls.Add(OnButtonNextMacorbuttonbutton);
            panel3.Location = new Point(6, 116);
            panel3.Name = "panel3";
            panel3.Size = new Size(249, 31);
            panel3.TabIndex = 10;
            // 
            // MacorIndexlabel
            // 
            MacorIndexlabel.AutoSize = true;
            MacorIndexlabel.Location = new Point(29, 7);
            MacorIndexlabel.Name = "MacorIndexlabel";
            MacorIndexlabel.Size = new Size(56, 17);
            MacorIndexlabel.TabIndex = 7;
            MacorIndexlabel.Text = "宏索引：";
            // 
            // OnButtonPrevMacorbuttonbutton
            // 
            OnButtonPrevMacorbuttonbutton.Location = new Point(3, 3);
            OnButtonPrevMacorbuttonbutton.Name = "OnButtonPrevMacorbuttonbutton";
            OnButtonPrevMacorbuttonbutton.Size = new Size(23, 23);
            OnButtonPrevMacorbuttonbutton.TabIndex = 5;
            OnButtonPrevMacorbuttonbutton.Text = "《";
            OnButtonPrevMacorbuttonbutton.UseVisualStyleBackColor = true;
            OnButtonPrevMacorbuttonbutton.Click += OnButtonPrevMacorbuttonbutton_Click;
            // 
            // OnButtonNextMacorbuttonbutton
            // 
            OnButtonNextMacorbuttonbutton.Location = new Point(223, 3);
            OnButtonNextMacorbuttonbutton.Name = "OnButtonNextMacorbuttonbutton";
            OnButtonNextMacorbuttonbutton.Size = new Size(23, 23);
            OnButtonNextMacorbuttonbutton.TabIndex = 6;
            OnButtonNextMacorbuttonbutton.Text = "》";
            OnButtonNextMacorbuttonbutton.UseVisualStyleBackColor = true;
            OnButtonNextMacorbuttonbutton.Click += OnButtonNextMacorbuttonbutton_Click;
            // 
            // panel2
            // 
            panel2.Controls.Add(DaoIndexlabel);
            panel2.Controls.Add(OnButtonPrevDaobutton);
            panel2.Controls.Add(OnButtonNextDaobutton);
            panel2.Location = new Point(6, 161);
            panel2.Name = "panel2";
            panel2.Size = new Size(249, 31);
            panel2.TabIndex = 9;
            // 
            // DaoIndexlabel
            // 
            DaoIndexlabel.AutoSize = true;
            DaoIndexlabel.Location = new Point(29, 7);
            DaoIndexlabel.Name = "DaoIndexlabel";
            DaoIndexlabel.Size = new Size(56, 17);
            DaoIndexlabel.TabIndex = 7;
            DaoIndexlabel.Text = "刀索引：";
            // 
            // OnButtonPrevDaobutton
            // 
            OnButtonPrevDaobutton.Location = new Point(3, 3);
            OnButtonPrevDaobutton.Name = "OnButtonPrevDaobutton";
            OnButtonPrevDaobutton.Size = new Size(23, 23);
            OnButtonPrevDaobutton.TabIndex = 5;
            OnButtonPrevDaobutton.Text = "《";
            OnButtonPrevDaobutton.UseVisualStyleBackColor = true;
            OnButtonPrevDaobutton.Click += OnButtonPrevDaobutton_Click;
            // 
            // OnButtonNextDaobutton
            // 
            OnButtonNextDaobutton.Location = new Point(223, 3);
            OnButtonNextDaobutton.Name = "OnButtonNextDaobutton";
            OnButtonNextDaobutton.Size = new Size(23, 23);
            OnButtonNextDaobutton.TabIndex = 6;
            OnButtonNextDaobutton.Text = "》";
            OnButtonNextDaobutton.UseVisualStyleBackColor = true;
            OnButtonNextDaobutton.Click += OnButtonNextDaobutton_Click;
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
            groupBox4.Controls.Add(groupBox2);
            groupBox4.Location = new Point(15, 16);
            groupBox4.Name = "groupBox4";
            groupBox4.Size = new Size(467, 418);
            groupBox4.TabIndex = 3;
            groupBox4.TabStop = false;
            groupBox4.Text = "新能";
            // 
            // panel1
            // 
            panel1.Controls.Add(groupBox4);
            panel1.Location = new Point(0, 28);
            panel1.Name = "panel1";
            panel1.Size = new Size(800, 466);
            panel1.TabIndex = 4;
            // 
            // LoadNestForm_zya
            // 
            AutoScaleDimensions = new SizeF(7F, 17F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(800, 506);
            Controls.Add(panel1);
            Controls.Add(menuStrip1);
            Name = "LoadNestForm_zya";
            Text = "LoadNestForm";
            FormClosed += LoadNestForm_zya_FormClosed;
            menuStrip1.ResumeLayout(false);
            menuStrip1.PerformLayout();
            groupBox2.ResumeLayout(false);
            groupBox2.PerformLayout();
            groupBox3.ResumeLayout(false);
            groupBox3.PerformLayout();
            panel3.ResumeLayout(false);
            panel3.PerformLayout();
            panel2.ResumeLayout(false);
            panel2.PerformLayout();
            panel.ResumeLayout(false);
            panel.PerformLayout();
            groupBox4.ResumeLayout(false);
            panel1.ResumeLayout(false);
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
        private GroupBox groupBox4;
        private CheckBox checkBox1;
        private CheckBox checkBox2;
        private Panel panel1;
        private Panel panel2;
        private Label DaoIndexlabel;
        private Button OnButtonPrevDaobutton;
        private Button OnButtonNextDaobutton;
        private Button PlanToCutPathApprochPointbutton;
        private Panel panel3;
        private Label MacorIndexlabel;
        private Button OnButtonPrevMacorbuttonbutton;
        private Button OnButtonNextMacorbuttonbutton;
    }
}