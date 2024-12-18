namespace Robim.Execution.Monitor
{
    partial class RobimExecutionLogQueryForm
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
            richTextBox1 = new RichTextBox();
            button1 = new Button();
            写下料零件信息给下料视觉button = new Button();
            关键字查询textBox = new TextBox();
            groupBox1 = new GroupBox();
            写PLC型材信息button = new Button();
            桁架取料信号为button = new Button();
            切割NewNestbutton = new Button();
            groupBox2 = new GroupBox();
            groupBox3 = new GroupBox();
            停止查询button = new Button();
            label3 = new Label();
            QueryResultDisplayedDownLineTextBox = new TextBox();
            label2 = new Label();
            QueryResultDisplayedUpperLineTextBox = new TextBox();
            label1 = new Label();
            查询数量设置textBox = new TextBox();
            fileCountLabel = new Label();
            progressBar1 = new ProgressBar();
            groupBox4 = new GroupBox();
            开始执行WebCam的NestWorkflowStateChanged处理button = new Button();
            groupBox1.SuspendLayout();
            groupBox2.SuspendLayout();
            groupBox3.SuspendLayout();
            groupBox4.SuspendLayout();
            SuspendLayout();
            // 
            // richTextBox1
            // 
            richTextBox1.Location = new Point(6, 50);
            richTextBox1.Name = "richTextBox1";
            richTextBox1.Size = new Size(1197, 471);
            richTextBox1.TabIndex = 0;
            richTextBox1.Text = "";
            // 
            // button1
            // 
            button1.Location = new Point(14, 22);
            button1.Name = "button1";
            button1.Size = new Size(75, 23);
            button1.TabIndex = 1;
            button1.Text = "查询";
            button1.UseVisualStyleBackColor = true;
            button1.Click += 查询button1_Click;
            // 
            // 写下料零件信息给下料视觉button
            // 
            写下料零件信息给下料视觉button.Location = new Point(14, 20);
            写下料零件信息给下料视觉button.Name = "写下料零件信息给下料视觉button";
            写下料零件信息给下料视觉button.Size = new Size(172, 27);
            写下料零件信息给下料视觉button.TabIndex = 2;
            写下料零件信息给下料视觉button.Text = "写下料零件信息给下料视觉";
            写下料零件信息给下料视觉button.UseVisualStyleBackColor = true;
            写下料零件信息给下料视觉button.Click += 写下料零件信息给下料视觉button_Click;
            // 
            // 关键字查询textBox
            // 
            关键字查询textBox.Location = new Point(95, 22);
            关键字查询textBox.Name = "关键字查询textBox";
            关键字查询textBox.Size = new Size(322, 23);
            关键字查询textBox.TabIndex = 3;
            // 
            // groupBox1
            // 
            groupBox1.Controls.Add(开始执行WebCam的NestWorkflowStateChanged处理button);
            groupBox1.Controls.Add(写PLC型材信息button);
            groupBox1.Controls.Add(桁架取料信号为button);
            groupBox1.Controls.Add(切割NewNestbutton);
            groupBox1.Controls.Add(写下料零件信息给下料视觉button);
            groupBox1.Location = new Point(12, 12);
            groupBox1.Name = "groupBox1";
            groupBox1.Size = new Size(1209, 86);
            groupBox1.TabIndex = 4;
            groupBox1.TabStop = false;
            groupBox1.Text = "固定查询";
            // 
            // 写PLC型材信息button
            // 
            写PLC型材信息button.Location = new Point(548, 22);
            写PLC型材信息button.Name = "写PLC型材信息button";
            写PLC型材信息button.Size = new Size(172, 27);
            写PLC型材信息button.TabIndex = 5;
            写PLC型材信息button.Text = "写PLC型材信息";
            写PLC型材信息button.UseVisualStyleBackColor = true;
            写PLC型材信息button.Click += 写PLC型材信息button_Click;
            // 
            // 桁架取料信号为button
            // 
            桁架取料信号为button.Location = new Point(370, 20);
            桁架取料信号为button.Name = "桁架取料信号为button";
            桁架取料信号为button.Size = new Size(172, 27);
            桁架取料信号为button.TabIndex = 4;
            桁架取料信号为button.Text = "桁架取料信号为";
            桁架取料信号为button.UseVisualStyleBackColor = true;
            桁架取料信号为button.Click += 桁架取料信号为button_Click;
            // 
            // 切割NewNestbutton
            // 
            切割NewNestbutton.Location = new Point(192, 20);
            切割NewNestbutton.Name = "切割NewNestbutton";
            切割NewNestbutton.Size = new Size(172, 27);
            切割NewNestbutton.TabIndex = 3;
            切割NewNestbutton.Text = "切割New Nest";
            切割NewNestbutton.UseVisualStyleBackColor = true;
            切割NewNestbutton.Click += 切割NewNestbutton_Click;
            // 
            // groupBox2
            // 
            groupBox2.Controls.Add(关键字查询textBox);
            groupBox2.Controls.Add(button1);
            groupBox2.Location = new Point(12, 104);
            groupBox2.Name = "groupBox2";
            groupBox2.Size = new Size(441, 55);
            groupBox2.TabIndex = 5;
            groupBox2.TabStop = false;
            groupBox2.Text = "关键字查询";
            // 
            // groupBox3
            // 
            groupBox3.Controls.Add(停止查询button);
            groupBox3.Controls.Add(label3);
            groupBox3.Controls.Add(QueryResultDisplayedDownLineTextBox);
            groupBox3.Controls.Add(label2);
            groupBox3.Controls.Add(QueryResultDisplayedUpperLineTextBox);
            groupBox3.Controls.Add(label1);
            groupBox3.Controls.Add(查询数量设置textBox);
            groupBox3.Controls.Add(richTextBox1);
            groupBox3.Location = new Point(12, 165);
            groupBox3.Name = "groupBox3";
            groupBox3.Size = new Size(1209, 527);
            groupBox3.TabIndex = 6;
            groupBox3.TabStop = false;
            groupBox3.Text = "查询结果";
            // 
            // 停止查询button
            // 
            停止查询button.Location = new Point(617, 20);
            停止查询button.Name = "停止查询button";
            停止查询button.Size = new Size(75, 23);
            停止查询button.TabIndex = 6;
            停止查询button.Text = "停止查询";
            停止查询button.UseVisualStyleBackColor = true;
            停止查询button.Click += 停止查询button_Click;
            // 
            // label3
            // 
            label3.AutoSize = true;
            label3.Location = new Point(408, 23);
            label3.Name = "label3";
            label3.Size = new Size(128, 17);
            label3.TabIndex = 5;
            label3.Text = "查询结果下边行显示：";
            // 
            // QueryResultDisplayedDownLineTextBox
            // 
            QueryResultDisplayedDownLineTextBox.Location = new Point(542, 20);
            QueryResultDisplayedDownLineTextBox.Name = "QueryResultDisplayedDownLineTextBox";
            QueryResultDisplayedDownLineTextBox.Size = new Size(39, 23);
            QueryResultDisplayedDownLineTextBox.TabIndex = 4;
            QueryResultDisplayedDownLineTextBox.Text = "0";
            // 
            // label2
            // 
            label2.AutoSize = true;
            label2.Location = new Point(186, 23);
            label2.Name = "label2";
            label2.Size = new Size(128, 17);
            label2.TabIndex = 3;
            label2.Text = "查询结果上边行显示：";
            // 
            // QueryResultDisplayedUpperLineTextBox
            // 
            QueryResultDisplayedUpperLineTextBox.Location = new Point(320, 20);
            QueryResultDisplayedUpperLineTextBox.Name = "QueryResultDisplayedUpperLineTextBox";
            QueryResultDisplayedUpperLineTextBox.Size = new Size(39, 23);
            QueryResultDisplayedUpperLineTextBox.TabIndex = 2;
            QueryResultDisplayedUpperLineTextBox.Text = "0";
            // 
            // label1
            // 
            label1.AutoSize = true;
            label1.Location = new Point(14, 23);
            label1.Name = "label1";
            label1.Size = new Size(92, 17);
            label1.TabIndex = 1;
            label1.Text = "查询数量设置：";
            // 
            // 查询数量设置textBox
            // 
            查询数量设置textBox.Location = new Point(112, 20);
            查询数量设置textBox.Name = "查询数量设置textBox";
            查询数量设置textBox.Size = new Size(39, 23);
            查询数量设置textBox.TabIndex = 0;
            查询数量设置textBox.Text = "4";
            // 
            // fileCountLabel
            // 
            fileCountLabel.AutoSize = true;
            fileCountLabel.Location = new Point(277, 25);
            fileCountLabel.Name = "fileCountLabel";
            fileCountLabel.Size = new Size(56, 17);
            fileCountLabel.TabIndex = 8;
            fileCountLabel.Text = "查询进度";
            // 
            // progressBar1
            // 
            progressBar1.Location = new Point(6, 22);
            progressBar1.Name = "progressBar1";
            progressBar1.Size = new Size(265, 23);
            progressBar1.TabIndex = 7;
            // 
            // groupBox4
            // 
            groupBox4.Controls.Add(progressBar1);
            groupBox4.Controls.Add(fileCountLabel);
            groupBox4.Location = new Point(459, 104);
            groupBox4.Name = "groupBox4";
            groupBox4.Size = new Size(762, 55);
            groupBox4.TabIndex = 7;
            groupBox4.TabStop = false;
            groupBox4.Text = "查询进度";
            // 
            // 开始执行WebCam的NestWorkflowStateChanged处理button
            // 
            开始执行WebCam的NestWorkflowStateChanged处理button.Location = new Point(726, 22);
            开始执行WebCam的NestWorkflowStateChanged处理button.Name = "开始执行WebCam的NestWorkflowStateChanged处理button";
            开始执行WebCam的NestWorkflowStateChanged处理button.Size = new Size(352, 27);
            开始执行WebCam的NestWorkflowStateChanged处理button.TabIndex = 6;
            开始执行WebCam的NestWorkflowStateChanged处理button.Text = "开始执行WebCam的NestWorkflowStateChanged处理";
            开始执行WebCam的NestWorkflowStateChanged处理button.UseVisualStyleBackColor = true;
            开始执行WebCam的NestWorkflowStateChanged处理button.Click += 开始执行WebCam的NestWorkflowStateChanged处理button_Click;
            // 
            // RobimExecutionLogQueryForm
            // 
            AutoScaleDimensions = new SizeF(7F, 17F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(1233, 694);
            Controls.Add(groupBox4);
            Controls.Add(groupBox3);
            Controls.Add(groupBox2);
            Controls.Add(groupBox1);
            Name = "RobimExecutionLogQueryForm";
            Text = "RobimExecutionLogQuery";
            groupBox1.ResumeLayout(false);
            groupBox2.ResumeLayout(false);
            groupBox2.PerformLayout();
            groupBox3.ResumeLayout(false);
            groupBox3.PerformLayout();
            groupBox4.ResumeLayout(false);
            groupBox4.PerformLayout();
            ResumeLayout(false);
        }

        #endregion

        private RichTextBox richTextBox1;
        private Button button1;
        private Button 写下料零件信息给下料视觉button;
        private TextBox 关键字查询textBox;
        private GroupBox groupBox1;
        private GroupBox groupBox2;
        private GroupBox groupBox3;
        private Label label1;
        private TextBox 查询数量设置textBox;
        private Label label3;
        private TextBox QueryResultDisplayedDownLineTextBox;
        private Label label2;
        private TextBox QueryResultDisplayedUpperLineTextBox;
        private Button 停止查询button;
        private ProgressBar progressBar1;
        private Label fileCountLabel;
        private GroupBox groupBox4;
        private Button button2;
        private Button 切割NewNestbutton;
        private Button 桁架取料信号为button;
        private Button 写PLC型材信息button;
        private Button 开始执行WebCam的NestWorkflowStateChanged处理button;
    }
}