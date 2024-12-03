namespace Robim.Execution.Monitor
{
    partial class RobimLogQueryForm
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
            QueryButton = new Button();
            Button = new Button();
            关键字查询textBox = new TextBox();
            groupBox1 = new GroupBox();
            button8 = new Button();
            button7 = new Button();
            button6 = new Button();
            button5 = new Button();
            button4 = new Button();
            button3 = new Button();
            button2 = new Button();
            button1 = new Button();
            groupBox2 = new GroupBox();
            groupBox3 = new GroupBox();
            停止查询button = new Button();
            label3 = new Label();
            QueryResultDisplayedDownLineTextBox = new TextBox();
            label2 = new Label();
            QueryResultDisplayedUpperLineTextBox = new TextBox();
            label1 = new Label();
            查询数量设置textBox = new TextBox();
            groupBox4 = new GroupBox();
            progressBar1 = new ProgressBar();
            fileCountLabel = new Label();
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
            // QueryButton
            // 
            QueryButton.Location = new Point(14, 22);
            QueryButton.Name = "QueryButton";
            QueryButton.Size = new Size(75, 23);
            QueryButton.TabIndex = 1;
            QueryButton.Text = "查询";
            QueryButton.UseVisualStyleBackColor = true;
            QueryButton.Click += 查询button1_Click;
            // 
            // Button
            // 
            Button.Location = new Point(14, 20);
            Button.Name = "Button";
            Button.Size = new Size(137, 27);
            Button.TabIndex = 2;
            Button.Text = "满框调度";
            Button.UseVisualStyleBackColor = true;
            Button.Click += 写下料零件信息给下料视觉button_Click;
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
            groupBox1.Controls.Add(button8);
            groupBox1.Controls.Add(button7);
            groupBox1.Controls.Add(button6);
            groupBox1.Controls.Add(button5);
            groupBox1.Controls.Add(button4);
            groupBox1.Controls.Add(button3);
            groupBox1.Controls.Add(button2);
            groupBox1.Controls.Add(button1);
            groupBox1.Controls.Add(Button);
            groupBox1.Location = new Point(12, 12);
            groupBox1.Name = "groupBox1";
            groupBox1.Size = new Size(1209, 86);
            groupBox1.TabIndex = 4;
            groupBox1.TabStop = false;
            groupBox1.Text = "固定查询";
            // 
            // button8
            // 
            button8.Location = new Point(385, 53);
            button8.Name = "button8";
            button8.Size = new Size(235, 23);
            button8.TabIndex = 10;
            button8.Text = "备料内容上传";
            button8.UseVisualStyleBackColor = true;
            button8.Click += button8_Click;
            // 
            // button7
            // 
            button7.Location = new Point(157, 53);
            button7.Name = "button7";
            button7.Size = new Size(222, 23);
            button7.TabIndex = 9;
            button7.Text = "型材线体允许投料(自动叫料)";
            button7.UseVisualStyleBackColor = true;
            button7.Click += button7_Click;
            // 
            // button6
            // 
            button6.Location = new Point(14, 53);
            button6.Name = "button6";
            button6.Size = new Size(137, 23);
            button6.TabIndex = 8;
            button6.Text = "型材切割任务报工";
            button6.UseVisualStyleBackColor = true;
            button6.Click += button6_Click;
            // 
            // button5
            // 
            button5.Location = new Point(1021, 19);
            button5.Name = "button5";
            button5.Size = new Size(75, 23);
            button5.TabIndex = 7;
            button5.Text = "上报总控";
            button5.UseVisualStyleBackColor = true;
            button5.Click += button5_Click;
            // 
            // button4
            // 
            button4.Location = new Point(880, 19);
            button4.Name = "button4";
            button4.Size = new Size(135, 23);
            button4.TabIndex = 6;
            button4.Text = "切割任务下发信息";
            button4.UseVisualStyleBackColor = true;
            button4.Click += button4_Click;
            // 
            // button3
            // 
            button3.Location = new Point(626, 19);
            button3.Name = "button3";
            button3.Size = new Size(248, 25);
            button3.TabIndex = 5;
            button3.Text = "[总控=>大界]空框到位，空料框信息收到";
            button3.UseVisualStyleBackColor = true;
            button3.Click += button3_Click;
            // 
            // button2
            // 
            button2.Location = new Point(385, 20);
            button2.Name = "button2";
            button2.Size = new Size(235, 27);
            button2.TabIndex = 4;
            button2.Text = "接收总控下发型材线上料点来料信息";
            button2.UseVisualStyleBackColor = true;
            button2.Click += button2_Click;
            // 
            // button1
            // 
            button1.Location = new Point(157, 20);
            button1.Name = "button1";
            button1.Size = new Size(222, 27);
            button1.TabIndex = 3;
            button1.Text = "接收总控下发型材备料完成信息";
            button1.UseVisualStyleBackColor = true;
            button1.Click += button1_Click;
            // 
            // groupBox2
            // 
            groupBox2.Controls.Add(关键字查询textBox);
            groupBox2.Controls.Add(QueryButton);
            groupBox2.Location = new Point(12, 104);
            groupBox2.Name = "groupBox2";
            groupBox2.Size = new Size(467, 55);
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
            停止查询button.Location = new Point(587, 20);
            停止查询button.Name = "停止查询button";
            停止查询button.Size = new Size(75, 23);
            停止查询button.TabIndex = 7;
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
            // groupBox4
            // 
            groupBox4.Controls.Add(progressBar1);
            groupBox4.Controls.Add(fileCountLabel);
            groupBox4.Location = new Point(485, 104);
            groupBox4.Name = "groupBox4";
            groupBox4.Size = new Size(736, 55);
            groupBox4.TabIndex = 8;
            groupBox4.TabStop = false;
            groupBox4.Text = "查询进度";
            // 
            // progressBar1
            // 
            progressBar1.Location = new Point(6, 22);
            progressBar1.Name = "progressBar1";
            progressBar1.Size = new Size(265, 23);
            progressBar1.TabIndex = 7;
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
            // RobimLogQueryForm
            // 
            AutoScaleDimensions = new SizeF(7F, 17F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(1233, 694);
            Controls.Add(groupBox4);
            Controls.Add(groupBox3);
            Controls.Add(groupBox2);
            Controls.Add(groupBox1);
            Name = "RobimLogQueryForm";
            Text = "RobimLogQuery";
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
        private Button QueryButton;
        private Button Button;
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
        private Button button1;
        private Button button2;
        private Button button6;
        private Button button5;
        private Button button4;
        private Button button3;
        private Button button8;
        private Button button7;
        private GroupBox groupBox4;
        private ProgressBar progressBar1;
        private Label fileCountLabel;
        private Button 停止查询button;
    }
}