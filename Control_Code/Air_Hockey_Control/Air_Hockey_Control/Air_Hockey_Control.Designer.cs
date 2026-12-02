namespace Air_Hockey_Control
{
    partial class Air_Hockey_Control
    {
        /// <summary>
        ///  Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        ///  Clean up any resources being used.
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
        ///  Required method for Designer support - do not modify
        ///  the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            components = new System.ComponentModel.Container();
            StatusLabel = new Label();
            Move90Button = new Button();
            MoveFullRangeButton = new Button();
            Servo2TrackBar = new TrackBar();
            Servo2PositionLabel = new Label();
            Servo1PositionLabel = new Label();
            Servo1TrackBar = new TrackBar();
            ExitButton = new Button();
            MainPictureBox = new PictureBox();
            ConnectButton = new Button();
            SendCheckBox = new CheckBox();
            FeedUpDown = new NumericUpDown();
            StatusTimer = new System.Windows.Forms.Timer(components);
            LeftMinusButton = new Button();
            LeftPlusButton = new Button();
            RightMinusButton = new Button();
            RightPlusButton = new Button();
            ((System.ComponentModel.ISupportInitialize)Servo2TrackBar).BeginInit();
            ((System.ComponentModel.ISupportInitialize)Servo1TrackBar).BeginInit();
            ((System.ComponentModel.ISupportInitialize)MainPictureBox).BeginInit();
            ((System.ComponentModel.ISupportInitialize)FeedUpDown).BeginInit();
            SuspendLayout();
            // 
            // StatusLabel
            // 
            StatusLabel.AutoSize = true;
            StatusLabel.Location = new Point(12, 415);
            StatusLabel.Name = "StatusLabel";
            StatusLabel.Size = new Size(59, 25);
            StatusLabel.TabIndex = 21;
            StatusLabel.Text = "label1";
            // 
            // Move90Button
            // 
            Move90Button.Location = new Point(667, 289);
            Move90Button.Name = "Move90Button";
            Move90Button.Size = new Size(121, 46);
            Move90Button.TabIndex = 18;
            Move90Button.Text = "Move 90°";
            Move90Button.UseVisualStyleBackColor = true;
            Move90Button.Click += GoHome_Click;
            // 
            // MoveFullRangeButton
            // 
            MoveFullRangeButton.Location = new Point(667, 341);
            MoveFullRangeButton.Name = "MoveFullRangeButton";
            MoveFullRangeButton.Size = new Size(121, 46);
            MoveFullRangeButton.TabIndex = 17;
            MoveFullRangeButton.Text = "Full Range";
            MoveFullRangeButton.UseVisualStyleBackColor = true;
            MoveFullRangeButton.Click += Stop_Click;
            // 
            // Servo2TrackBar
            // 
            Servo2TrackBar.Location = new Point(566, 111);
            Servo2TrackBar.Name = "Servo2TrackBar";
            Servo2TrackBar.Size = new Size(222, 69);
            Servo2TrackBar.TabIndex = 16;
            // 
            // Servo2PositionLabel
            // 
            Servo2PositionLabel.AutoSize = true;
            Servo2PositionLabel.Location = new Point(566, 183);
            Servo2PositionLabel.Name = "Servo2PositionLabel";
            Servo2PositionLabel.Size = new Size(72, 25);
            Servo2PositionLabel.TabIndex = 15;
            Servo2PositionLabel.Text = "Servo 2";
            // 
            // Servo1PositionLabel
            // 
            Servo1PositionLabel.AutoSize = true;
            Servo1PositionLabel.Location = new Point(566, 83);
            Servo1PositionLabel.Name = "Servo1PositionLabel";
            Servo1PositionLabel.Size = new Size(72, 25);
            Servo1PositionLabel.TabIndex = 14;
            Servo1PositionLabel.Text = "Servo 1";
            // 
            // Servo1TrackBar
            // 
            Servo1TrackBar.Location = new Point(566, 11);
            Servo1TrackBar.Name = "Servo1TrackBar";
            Servo1TrackBar.Size = new Size(222, 69);
            Servo1TrackBar.TabIndex = 13;
            // 
            // ExitButton
            // 
            ExitButton.Location = new Point(667, 391);
            ExitButton.Name = "ExitButton";
            ExitButton.Size = new Size(121, 46);
            ExitButton.TabIndex = 12;
            ExitButton.Text = "Exit";
            ExitButton.UseVisualStyleBackColor = true;
            ExitButton.Click += ExitButton_Click;
            // 
            // MainPictureBox
            // 
            MainPictureBox.Location = new Point(12, 12);
            MainPictureBox.Name = "MainPictureBox";
            MainPictureBox.Size = new Size(548, 316);
            MainPictureBox.TabIndex = 11;
            MainPictureBox.TabStop = false;
            MainPictureBox.Paint += MainPictureBox_Paint;
            MainPictureBox.MouseMove += MainPictureBox_MouseMove;
            // 
            // ConnectButton
            // 
            ConnectButton.Location = new Point(667, 234);
            ConnectButton.Name = "ConnectButton";
            ConnectButton.Size = new Size(121, 49);
            ConnectButton.TabIndex = 22;
            ConnectButton.Text = "Connect";
            ConnectButton.UseVisualStyleBackColor = true;
            ConnectButton.Click += ConnectButton_Click;
            // 
            // SendCheckBox
            // 
            SendCheckBox.AutoSize = true;
            SendCheckBox.Location = new Point(155, 334);
            SendCheckBox.Name = "SendCheckBox";
            SendCheckBox.Size = new Size(169, 29);
            SendCheckBox.TabIndex = 23;
            SendCheckBox.Text = " Send Check Box";
            SendCheckBox.UseVisualStyleBackColor = true;
            SendCheckBox.CheckedChanged += SendCheckBox_Changed;
            // 
            // FeedUpDown
            // 
            FeedUpDown.Location = new Point(155, 368);
            FeedUpDown.Name = "FeedUpDown";
            FeedUpDown.Size = new Size(158, 31);
            FeedUpDown.TabIndex = 24;
            // 
            // StatusTimer
            // 
            StatusTimer.Interval = 50;
            StatusTimer.Tick += StatusTimer_Tick;
            // 
            // LeftMinusButton
            // 
            LeftMinusButton.Location = new Point(399, 334);
            LeftMinusButton.Name = "LeftMinusButton";
            LeftMinusButton.Size = new Size(112, 34);
            LeftMinusButton.TabIndex = 25;
            LeftMinusButton.Text = "Left - 1°";
            LeftMinusButton.UseVisualStyleBackColor = true;
            LeftMinusButton.Click += LeftMinusButton_Click;
            // 
            // LeftPlusButton
            // 
            LeftPlusButton.Location = new Point(399, 374);
            LeftPlusButton.Name = "LeftPlusButton";
            LeftPlusButton.Size = new Size(112, 34);
            LeftPlusButton.TabIndex = 26;
            LeftPlusButton.Text = "Left + 1°";
            LeftPlusButton.UseVisualStyleBackColor = true;
            LeftPlusButton.Click += LeftPlusButton_Click;
            // 
            // RightMinusButton
            // 
            RightMinusButton.Location = new Point(517, 334);
            RightMinusButton.Name = "RightMinusButton";
            RightMinusButton.Size = new Size(112, 34);
            RightMinusButton.TabIndex = 27;
            RightMinusButton.Text = "Right - 1°";
            RightMinusButton.UseVisualStyleBackColor = true;
            RightMinusButton.Click += RightMinusButton_Click;
            // 
            // RightPlusButton
            // 
            RightPlusButton.Location = new Point(517, 374);
            RightPlusButton.Name = "RightPlusButton";
            RightPlusButton.Size = new Size(112, 34);
            RightPlusButton.TabIndex = 28;
            RightPlusButton.Text = "Right + 1°";
            RightPlusButton.UseVisualStyleBackColor = true;
            RightPlusButton.Click += RightPlusButton_Click;
            // 
            // Air_Hockey_Control
            // 
            AutoScaleDimensions = new SizeF(10F, 25F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(800, 450);
            Controls.Add(RightPlusButton);
            Controls.Add(RightMinusButton);
            Controls.Add(LeftPlusButton);
            Controls.Add(LeftMinusButton);
            Controls.Add(FeedUpDown);
            Controls.Add(SendCheckBox);
            Controls.Add(ConnectButton);
            Controls.Add(StatusLabel);
            Controls.Add(Move90Button);
            Controls.Add(MoveFullRangeButton);
            Controls.Add(Servo2TrackBar);
            Controls.Add(Servo2PositionLabel);
            Controls.Add(Servo1PositionLabel);
            Controls.Add(Servo1TrackBar);
            Controls.Add(ExitButton);
            Controls.Add(MainPictureBox);
            Name = "Air_Hockey_Control";
            Text = "Form1";
            ((System.ComponentModel.ISupportInitialize)Servo2TrackBar).EndInit();
            ((System.ComponentModel.ISupportInitialize)Servo1TrackBar).EndInit();
            ((System.ComponentModel.ISupportInitialize)MainPictureBox).EndInit();
            ((System.ComponentModel.ISupportInitialize)FeedUpDown).EndInit();
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private Label StatusLabel;
        private Button Move90Button;
        private Button MoveFullRangeButton;
        private TrackBar Servo2TrackBar;
        private Label Servo2PositionLabel;
        private Label Servo1PositionLabel;
        private TrackBar Servo1TrackBar;
        private Button ExitButton;
        private PictureBox MainPictureBox;
        private Button ConnectButton;
        private CheckBox SendCheckBox;
        private NumericUpDown FeedUpDown;
        private System.Windows.Forms.Timer StatusTimer;
        private Button LeftMinusButton;
        private Button LeftPlusButton;
        private Button RightMinusButton;
        private Button RightPlusButton;
    }
}
