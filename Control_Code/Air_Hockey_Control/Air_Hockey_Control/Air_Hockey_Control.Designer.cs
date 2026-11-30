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
            StatusLabel = new Label();
            ComListBox = new ListBox();
            PortsComboBox = new ComboBox();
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
            ((System.ComponentModel.ISupportInitialize)Servo2TrackBar).BeginInit();
            ((System.ComponentModel.ISupportInitialize)Servo1TrackBar).BeginInit();
            ((System.ComponentModel.ISupportInitialize)MainPictureBox).BeginInit();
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
            // ComListBox
            // 
            ComListBox.FormattingEnabled = true;
            ComListBox.Location = new Point(188, 333);
            ComListBox.Name = "ComListBox";
            ComListBox.Size = new Size(236, 54);
            ComListBox.TabIndex = 20;
            // 
            // PortsComboBox
            // 
            PortsComboBox.FormattingEnabled = true;
            PortsComboBox.Location = new Point(12, 333);
            PortsComboBox.Name = "PortsComboBox";
            PortsComboBox.Size = new Size(170, 33);
            PortsComboBox.TabIndex = 19;
            // 
            // Move90Button
            // 
            Move90Button.Location = new Point(667, 289);
            Move90Button.Name = "Move90Button";
            Move90Button.Size = new Size(121, 46);
            Move90Button.TabIndex = 18;
            Move90Button.Text = "Move 90°";
            Move90Button.UseVisualStyleBackColor = true;
            // 
            // MoveFullRangeButton
            // 
            MoveFullRangeButton.Location = new Point(667, 341);
            MoveFullRangeButton.Name = "MoveFullRangeButton";
            MoveFullRangeButton.Size = new Size(121, 46);
            MoveFullRangeButton.TabIndex = 17;
            MoveFullRangeButton.Text = "Full Range";
            MoveFullRangeButton.UseVisualStyleBackColor = true;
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
            // 
            // MainPictureBox
            // 
            MainPictureBox.Location = new Point(12, 12);
            MainPictureBox.Name = "MainPictureBox";
            MainPictureBox.Size = new Size(548, 316);
            MainPictureBox.TabIndex = 11;
            MainPictureBox.TabStop = false;
            // 
            // ConnectButton
            // 
            ConnectButton.Location = new Point(198, 391);
            ConnectButton.Name = "ConnectButton";
            ConnectButton.Size = new Size(121, 49);
            ConnectButton.TabIndex = 22;
            ConnectButton.Text = "Connect";
            ConnectButton.UseVisualStyleBackColor = true;
            // 
            // SendCheckBox
            // 
            SendCheckBox.AutoSize = true;
            SendCheckBox.Location = new Point(457, 341);
            SendCheckBox.Name = "SendCheckBox";
            SendCheckBox.Size = new Size(121, 29);
            SendCheckBox.TabIndex = 23;
            SendCheckBox.Text = "checkBox1";
            SendCheckBox.UseVisualStyleBackColor = true;
            // 
            // Air_Hockey_Control
            // 
            AutoScaleDimensions = new SizeF(10F, 25F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(800, 450);
            Controls.Add(SendCheckBox);
            Controls.Add(ConnectButton);
            Controls.Add(StatusLabel);
            Controls.Add(ComListBox);
            Controls.Add(PortsComboBox);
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
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private Label StatusLabel;
        private ListBox ComListBox;
        private ComboBox PortsComboBox;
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
    }
}
