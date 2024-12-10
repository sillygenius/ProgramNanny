namespace Robim.Execution.Monitor
{
    partial class OrderRecordQueryForm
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
			groupBox1 = new GroupBox();
			DataQuarybutton = new Button();
			groupBox2 = new GroupBox();
			dataGridView1 = new DataGridView();
			工单零件查询groupBox = new GroupBox();
			输入查询零件工单号label = new Label();
			输入查询零件工单号textBox = new TextBox();
			工单零件查询button = new Button();
			查询结果导出groupBox = new GroupBox();
			查询结果导出button = new Button();
			groupBox1.SuspendLayout();
			groupBox2.SuspendLayout();
			((System.ComponentModel.ISupportInitialize)dataGridView1).BeginInit();
			工单零件查询groupBox.SuspendLayout();
			查询结果导出groupBox.SuspendLayout();
			SuspendLayout();
			// 
			// groupBox1
			// 
			groupBox1.Controls.Add(DataQuarybutton);
			groupBox1.Location = new Point(12, 12);
			groupBox1.Name = "groupBox1";
			groupBox1.Size = new Size(116, 63);
			groupBox1.TabIndex = 0;
			groupBox1.TabStop = false;
			groupBox1.Text = "工单查询";
			// 
			// DataQuarybutton
			// 
			DataQuarybutton.Location = new Point(6, 22);
			DataQuarybutton.Name = "DataQuarybutton";
			DataQuarybutton.Size = new Size(75, 23);
			DataQuarybutton.TabIndex = 0;
			DataQuarybutton.Text = "工单查询";
			DataQuarybutton.UseVisualStyleBackColor = true;
			DataQuarybutton.Click += DataQuarybutton_Click;
			// 
			// groupBox2
			// 
			groupBox2.Controls.Add(dataGridView1);
			groupBox2.Location = new Point(12, 81);
			groupBox2.Name = "groupBox2";
			groupBox2.Size = new Size(1710, 945);
			groupBox2.TabIndex = 1;
			groupBox2.TabStop = false;
			groupBox2.Text = "查询结果";
			// 
			// dataGridView1
			// 
			dataGridView1.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.AllCells;
			dataGridView1.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
			dataGridView1.Location = new Point(6, 22);
			dataGridView1.Name = "dataGridView1";
			dataGridView1.Size = new Size(1698, 917);
			dataGridView1.TabIndex = 0;
			// 
			// 工单零件查询groupBox
			// 
			工单零件查询groupBox.Controls.Add(输入查询零件工单号label);
			工单零件查询groupBox.Controls.Add(输入查询零件工单号textBox);
			工单零件查询groupBox.Controls.Add(工单零件查询button);
			工单零件查询groupBox.Location = new Point(134, 12);
			工单零件查询groupBox.Name = "工单零件查询groupBox";
			工单零件查询groupBox.Size = new Size(546, 63);
			工单零件查询groupBox.TabIndex = 2;
			工单零件查询groupBox.TabStop = false;
			工单零件查询groupBox.Text = "工单零件查询";
			// 
			// 输入查询零件工单号label
			// 
			输入查询零件工单号label.AutoSize = true;
			输入查询零件工单号label.Location = new Point(16, 28);
			输入查询零件工单号label.Name = "输入查询零件工单号label";
			输入查询零件工单号label.Size = new Size(128, 17);
			输入查询零件工单号label.TabIndex = 2;
			输入查询零件工单号label.Text = "输入查询零件工单号：";
			// 
			// 输入查询零件工单号textBox
			// 
			输入查询零件工单号textBox.Location = new Point(150, 25);
			输入查询零件工单号textBox.Name = "输入查询零件工单号textBox";
			输入查询零件工单号textBox.Size = new Size(226, 23);
			输入查询零件工单号textBox.TabIndex = 1;
			// 
			// 工单零件查询button
			// 
			工单零件查询button.Location = new Point(382, 25);
			工单零件查询button.Name = "工单零件查询button";
			工单零件查询button.Size = new Size(122, 23);
			工单零件查询button.TabIndex = 0;
			工单零件查询button.Text = "工单零件查询";
			工单零件查询button.UseVisualStyleBackColor = true;
			工单零件查询button.Click += 工单零件查询button_Click;
			// 
			// 查询结果导出groupBox
			// 
			查询结果导出groupBox.Controls.Add(查询结果导出button);
			查询结果导出groupBox.Location = new Point(686, 12);
			查询结果导出groupBox.Name = "查询结果导出groupBox";
			查询结果导出groupBox.Size = new Size(1036, 63);
			查询结果导出groupBox.TabIndex = 3;
			查询结果导出groupBox.TabStop = false;
			查询结果导出groupBox.Text = "查询结果导出";
			// 
			// 查询结果导出button
			// 
			查询结果导出button.Location = new Point(6, 22);
			查询结果导出button.Name = "查询结果导出button";
			查询结果导出button.Size = new Size(133, 23);
			查询结果导出button.TabIndex = 0;
			查询结果导出button.Text = "查询结果导出";
			查询结果导出button.UseVisualStyleBackColor = true;
			查询结果导出button.Click += 查询结果导出button_Click;
			// 
			// OrderRecordQueryForm
			// 
			AutoScaleDimensions = new SizeF(7F, 17F);
			AutoScaleMode = AutoScaleMode.Font;
			ClientSize = new Size(1734, 1038);
			Controls.Add(查询结果导出groupBox);
			Controls.Add(工单零件查询groupBox);
			Controls.Add(groupBox2);
			Controls.Add(groupBox1);
			Name = "OrderRecordQueryForm";
			Text = "OrderRecordQuery";
			groupBox1.ResumeLayout(false);
			groupBox2.ResumeLayout(false);
			((System.ComponentModel.ISupportInitialize)dataGridView1).EndInit();
			工单零件查询groupBox.ResumeLayout(false);
			工单零件查询groupBox.PerformLayout();
			查询结果导出groupBox.ResumeLayout(false);
			ResumeLayout(false);
		}

		#endregion

		private GroupBox groupBox1;
        private Button DataQuarybutton;
        private GroupBox groupBox2;
        private DataGridView dataGridView1;
        private GroupBox 工单零件查询groupBox;
        private Button 工单零件查询button;
        private Label 输入查询零件工单号label;
        private TextBox 输入查询零件工单号textBox;
		private GroupBox 查询结果导出groupBox;
		private Button 查询结果导出button;
	}
}