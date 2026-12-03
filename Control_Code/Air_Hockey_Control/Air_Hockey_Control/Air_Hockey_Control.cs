/*Luke Groesbeck
*Fall 2026
*RCET 5th Semester Project Air Hockey Robot
*https://github.com/groeluke/Fall2026_AirHockeyRobot.git
*/

using System.IO.Ports;                               // SerialPort (if unknown, add the NuGet package System.IO.Ports)

namespace Air_Hockey_Control
{
    public partial class Air_Hockey_Control : Form
    {
        const double HomeX = 0;                      // home head x in inches
        const double HomeY = 30;                     // home head y in inches
        const double Step = 0.25;                    // check the path every 0.25 in
        const double MaxStep = 4.0;                  // never move the head more than 4 in per tick
        const double JogDegrees = 10.0;              // how far each jog button moves a motor
        const double StraightDeg = 90;               // an arm pointing straight out from the base reads as 0
        const bool ShowDebug = true;                 // true = show a tick counter in the status label (set false when the mouse works)

        double headX = HomeX, headY = HomeY;         // where the head is now
        double wantX = HomeX, wantY = HomeY;         // where the mouse wants the head
        ArmPose pose;                                // current arm angles and elbow spots
        PicLink pic = new PicLink();                 // our link to the PIC
        bool connected = false;                      // true once Connect worked
        bool wasSending = false;                     // was the Send box ticked on the last tick?
        int tickCount = 0;                           // counts timer ticks (for the debug readout)
        System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();  // ticks every 15 ms

        public Air_Hockey_Control()                  // runs when the form is created
        {
            InitializeComponent();                   // builds the controls from the designer file
            Text = "Air Hockey Control";             // window title
            Move90Button.Text = "Go Home";           // repurpose this button
            MoveFullRangeButton.Text = "Stop";       // repurpose this button
            Servo1TrackBar.Enabled = false;          // sliders only display, user can't drag them
            Servo2TrackBar.Enabled = false;          // same for servo 2
            Servo1TrackBar.Minimum = -180;           // allow negative angles
            Servo1TrackBar.Maximum = 360;            // allow angles up to 360
            Servo2TrackBar.Minimum = -180;           // same range for servo 2
            Servo2TrackBar.Maximum = 360;            // same range for servo 2
            ConnectButton.Text = "Connect to PIC";   // button caption
            SendCheckBox.Text = "Send moves to PIC"; // box caption
            SendCheckBox.Checked = false;            // always starts OFF for safety
            FeedUpDown.Minimum = 60;                 // slowest speed the PIC can make, degrees per second
            FeedUpDown.Maximum = 2500;               // fastest speed allowed
            FeedUpDown.Value = 300;                  // gentle start (about 50 rpm)

            pose = FiveBar.Solve(HomeX, HomeY);      // work out the home pose
            ShowAngles();                            // show it on the labels and sliders
            StatusLabel.Text = "Not connected. Send is OFF.";      // starting message

            timer.Interval = 15;                                   // tick every 15 ms
            timer.Tick -= Timer_Tick; timer.Tick += Timer_Tick;    // hook the timer (the -= avoids a double hook)
            MainPictureBox.MouseMove -= MainPictureBox_MouseMove;  // hook the mouse (the -= avoids a double hook)
            MainPictureBox.MouseMove += MainPictureBox_MouseMove;
            MainPictureBox.MouseLeave -= MainPictureBox_MouseLeave;    // hold still when the mouse leaves
            MainPictureBox.MouseLeave += MainPictureBox_MouseLeave;
            MainPictureBox.Paint -= MainPictureBox_Paint;          // hook the drawing
            MainPictureBox.Paint += MainPictureBox_Paint;
            timer.Start();                                         // start ticking
        }

        void ExitButton_Click(object sender, EventArgs e)      // Exit button pressed
        {
            Close();                                 // close the window
        }

        void ConnectButton_Click(object sender, EventArgs e)       // Connect button pressed
        {
            try                                      // catch errors so the app doesn't crash
            {
                string name = pic.Connect();         // find the PIC on a COM port
                connected = true;                    // remember it worked
                StatusLabel.Text = "Connected to PIC on " + name;  // tell the user
            }
            catch (Exception ex)                     // something went wrong
            {
                connected = false;                   // not connected
                StatusLabel.Text = "Connect failed: " + ex.Message;    // show why
            }
        }

        void SendCheckBox_Changed(object sender, EventArgs e)      // Send box ticked or unticked
        {
            if (SendCheckBox.Checked && !connected)  // ticked but not connected yet
            {
                ConnectButton_Click(this, EventArgs.Empty);    // call the connect handler without passing nulls
                if (!connected) SendCheckBox.Checked = false;      // still not connected, untick again
            }
            if (SendCheckBox.Checked) pic.SetReference(pose.LeftDeg, pose.RightDeg);   // arm must really be at this pose now
            wantX = headX; wantY = headY;            // forget old mouse target so nothing jumps
        }

        void GoHome_Click(object sender, EventArgs e)    // Go Home pressed
        {
            wantX = HomeX; wantY = HomeY;            // set the target to home (moves in short steps)
        }

        void Stop_Click(object sender, EventArgs e)      // Stop pressed
        {
            SendCheckBox.Checked = false;            // stop sending moves
            wantX = headX; wantY = headY;            // hold the head where it is
            if (!connected) { StatusLabel.Text = "Stopped. Not connected."; return; }   // nothing to stop
            try
            {
                pic.Stop();                          // tell the PIC to stop pulses
                bool alive = pic.Ping();             // check the PIC still answers
                if (alive)
                    StatusLabel.Text = "Stopped. PIC still connected. Send is OFF.";   // all good
                else
                {
                    pic.Close();                     // release the port so Connect works again
                    connected = false;               // we are not connected
                    StatusLabel.Text = "Stopped, but the PIC stopped answering. Click Connect.";   // say so
                }
            }
            catch (Exception ex)                     // the stop packet could not be sent
            {
                pic.Close();                         // release the port
                connected = false;                   // not connected
                StatusLabel.Text = "Stop failed: " + ex.Message + ". Click Connect.";   // show the real reason
            }
        }

        void Jog(int axis, double deg)               // move one motor a small amount
        {
            try
            {
                if (!connected) { StatusLabel.Text = "Connect to the PIC first."; return; }   // need a link
                if (pic.IsAxisMoving(axis)) { StatusLabel.Text = "That motor is still moving."; return; }   // only block the same motor
                pic.MoveAxisDegrees(axis, deg, (double)FeedUpDown.Value);   // send the move
                StatusLabel.Text = "Jog " + (axis == 0 ? "LEFT " : "RIGHT ") + deg + "°";   // tell the user
            }
            catch (Exception ex)                     // the send failed
            {
                StatusLabel.Text = "Jog failed: " + ex.Message;   // show why
            }
        }

        private void LeftMinusButton_Click(object sender, EventArgs e)
        {
            Jog(0, -JogDegrees);                     // left motor, reverse
        }

        private void LeftPlusButton_Click(object sender, EventArgs e)
        {
            Jog(0, JogDegrees);                      // left motor, forward
        }

        private void RightMinusButton_Click(object sender, EventArgs e)
        {
            Jog(1, -JogDegrees);                     // right motor, reverse
        }

        private void RightPlusButton_Click(object sender, EventArgs e)
        {
            Jog(1, JogDegrees);                      // right motor, forward
        }

        private void BothPlusButton_Click(object sender, EventArgs e)
        {
            if (!connected || pic.IsMoving()) { StatusLabel.Text = "Not connected, or still moving."; return; }   // one pair of moves at a time
            pic.MoveBothDegrees(JogDegrees, JogDegrees, (double)FeedUpDown.Value);   // both forward
        }

        private void BothMinusButton_Click(object sender, EventArgs e)
        {
            if (!connected || pic.IsMoving()) { StatusLabel.Text = "Not connected, or still moving."; return; }   // one pair of moves at a time
            pic.MoveBothDegrees(-JogDegrees, -JogDegrees, (double)FeedUpDown.Value);   // both reverse
        }

        float Scale()                                // pixels per inch for drawing
        {
            return (float)Math.Min(MainPictureBox.Width / 68.0, MainPictureBox.Height / 58.0);
        }

        PointF ToScreen(double x, double y)          // table inches to pixel position
        {
            float s = Scale();                       // pixels per inch
            return new PointF((float)(MainPictureBox.Width / 2.0 + x * s), (float)((42 - y) * s));
        }

        void MainPictureBox_MouseMove(object? sender, MouseEventArgs e)   // mouse moved over the table
        {
            float s = Scale();                       // pixels per inch
            double x = (e.X - MainPictureBox.Width / 2.0) / s;    // pixel x to inches
            double y = 42 - e.Y / s;                 // pixel y to inches
            wantX = Math.Max(-FiveBar.ZoneX, Math.Min(FiveBar.ZoneX, x));         // keep x inside the zone
            wantY = Math.Max(FiveBar.ZoneYMin, Math.Min(FiveBar.ZoneYMax, y));    // keep y inside the zone
        }

        void MainPictureBox_MouseLeave(object? sender, EventArgs e)   // mouse left the picture
        {
            wantX = headX; wantY = headY;            // hold the head where it is
        }

        void Timer_Tick(object? sender, EventArgs e)  // runs every 15 ms
        {
            if (ShowDebug)                           // debug readout
                StatusLabel.Text = "tick " + (++tickCount) + "  want " + wantX.ToString("0.0") + "," + wantY.ToString("0.0");

            if (SendCheckBox.Checked && !wasSending) pic.SetReference(pose.LeftDeg, pose.RightDeg);   // set zero when Send turns on
            wasSending = SendCheckBox.Checked;       // remember for next tick

            if (SendCheckBox.Checked && connected && pic.IsMoving()) return;   // wait for the PIC to finish

            if (pic.LastError != "")                 // the PIC reported a problem
            {
                StatusLabel.Text = pic.LastError;    // show it
                pic.LastError = "";                  // clear it so it shows once
            }

            double dx = wantX - headX, dy = wantY - headY;     // distance to the target
            double dist = Math.Sqrt(dx * dx + dy * dy);        // straight-line distance
            if (dist < 0.05) return;                 // close enough, do nothing

            double goal = Math.Min(dist, MaxStep);   // move at most MaxStep this tick
            double doneX = headX, doneY = headY;     // last spot known to be safe
            ArmPose donePose = pose;                 // pose at that safe spot
            for (double t = Step; t <= goal + 1e-9; t += Step)     // walk along the path in small steps
            {
                double nx = headX + dx / dist * Math.Min(t, goal); // next x on the path
                double ny = headY + dy / dist * Math.Min(t, goal); // next y on the path
                ArmPose p = FiveBar.Solve(nx, ny);   // check this spot against all the limits
                if (p.Status != "OK")                // refused by a safety limit
                {
                    StatusLabel.Text = "Blocked: " + p.Status;     // show which limit
                    break;                           // stop at the last safe spot
                }
                doneX = nx; doneY = ny; donePose = p;              // this spot is safe, remember it
            }

            if (doneX == headX && doneY == headY) return;          // could not move at all
            headX = doneX; headY = doneY; pose = donePose;         // accept the move
            ShowAngles();                            // update labels and sliders

            if (SendCheckBox.Checked && connected)   // sending is on
            {
                try                                  // catch PIC errors
                {
                    pic.MoveTo(pose.LeftDeg, pose.RightDeg, (double)FeedUpDown.Value);  // send the move
                }
                catch (Exception ex)                 // the send failed
                {
                    SendCheckBox.Checked = false;    // turn sending off
                    StatusLabel.Text = "PIC error: " + ex.Message;     // show why
                }
            }
            MainPictureBox.Invalidate();             // redraw the picture
        }

        void ShowAngles()                            // update labels and sliders
        {
            double l = pose.LeftDeg - StraightDeg;   // left angle from straight
            double r = pose.RightDeg - StraightDeg;  // right angle from straight
            Servo1PositionLabel.Text = "Left servo: " + l.ToString("0.0") + "°";    // left angle text
            Servo2PositionLabel.Text = "Right servo: " + r.ToString("0.0") + "°";   // right angle text
            Servo1TrackBar.Value = (int)Math.Max(Servo1TrackBar.Minimum, Math.Min(Servo1TrackBar.Maximum, Math.Round(l)));   // slider, clamped
            Servo2TrackBar.Value = (int)Math.Max(Servo2TrackBar.Minimum, Math.Min(Servo2TrackBar.Maximum, Math.Round(r)));   // slider, clamped
        }

        void MainPictureBox_Paint(object? sender, PaintEventArgs e)     // draws the table and arms
        {
            Graphics g = e.Graphics;                 // the drawing surface
            g.Clear(Color.White);                    // white background
            g.DrawRectangle(Pens.Gray,                                       // gray box = allowed head zone
                 ToScreen(-FiveBar.ZoneX, FiveBar.ZoneYMax).X,                // left edge in pixels
                 ToScreen(-FiveBar.ZoneX, FiveBar.ZoneYMax).Y,                // top edge in pixels
                 (float)(2 * FiveBar.ZoneX * Scale()),                        // width in pixels, as a float
                 (float)((FiveBar.ZoneYMax - FiveBar.ZoneYMin) * Scale()));   // height in pixels, as a float
            g.DrawLine(Pens.Red, ToScreen(-30, 0), ToScreen(30, 0));   // red line = goal line (y = 0)
            if (pose == null || pose.Status != "OK") return;           // nothing more to draw
            PointF sl = ToScreen(-FiveBar.Spacing / 2, 0);   // left servo spot
            PointF sr = ToScreen(FiveBar.Spacing / 2, 0);    // right servo spot
            PointF el = ToScreen(pose.LeftElbowX, pose.LeftElbowY);    // left elbow spot
            PointF er = ToScreen(pose.RightElbowX, pose.RightElbowY);  // right elbow spot
            PointF h = ToScreen(headX, headY);       // head spot
            g.DrawLine(Pens.Blue, sl, el);           // left upper arm
            g.DrawLine(Pens.Blue, el, h);            // left forearm
            g.DrawLine(Pens.Green, sr, er);          // right upper arm
            g.DrawLine(Pens.Green, er, h);           // right forearm
            g.FillEllipse(Brushes.Black, h.X - 6, h.Y - 6, 12, 12);    // head dot
        }

        private void StatusTimer_Tick(object sender, EventArgs e)
        {

        }

        protected override void OnFormClosed(FormClosedEventArgs e)    // runs when the window closes
        {
            pic.Close();                             // close the serial port
            base.OnFormClosed(e);                    // normal closing
        }
    }

    //  the ARM MATH
    public class ArmPose                             // holds one arm position
    {
        public string Status = "OK";                 // "OK" or the reason the spot was refused
        public double LeftDeg, RightDeg;             // servo angles in degrees
        public double LeftElbowX, LeftElbowY;        // left elbow position in inches
        public double RightElbowX, RightElbowY;      // right elbow position in inches
    }

    public static class FiveBar
    {
        public const double UpperArm = 23.0;         // servo to elbow, inches
        public const double Forearm = 28.05;         // elbow to head, inches
        public const double Spacing = 18.0;          // distance between the two servos, inches
        public const double WallX = 20.75;           // table side wall, inches from center

        public const double ZoneX = 8.0;             // head may go this far left or right of center
        public const double ZoneYMin = 18.0;         // closest the head may come to the goal line
        public const double ZoneYMax = 42.0;         // farthest the head may go
        public const double MaxElbowDepth = 0.0;     // how far an elbow may go behind the goal line
        public const double MaxElbowOverhang = 8.0;  // how far an elbow may go past a side wall
        public const double MinElbowAngle = 25.0;    // tightest allowed fold at an elbow, degrees
        public const double ReachMargin = 1.5;       // stay this far from fully stretched or folded

        // Works out one arm. Returns false if the head spot cannot be reached.
        static bool OneArm(double servoX, bool isLeft, double x, double y,
                           out double angleDeg, out double ex, out double ey, out double foldDeg)
        {
            angleDeg = 0; ex = 0; ey = 0; foldDeg = 0;                 // start with empty answers
            double dx = x - servoX;                                    // sideways distance servo to head
            double r = Math.Sqrt(dx * dx + y * y);                     // straight distance servo to head
            if (r < Math.Abs(Forearm - UpperArm) + ReachMargin) return false;   // too close to fold
            if (r > UpperArm + Forearm - ReachMargin) return false;    // too far to stretch

            double cosTilt = (UpperArm * UpperArm + r * r - Forearm * Forearm) / (2 * UpperArm * r);  // law of cosines
            double tilt = Math.Acos(Math.Max(-1, Math.Min(1, cosTilt)));   // angle between upper arm and line to head
            double baseAng = Math.Atan2(y, dx);                        // direction from servo to head
            double ang = isLeft ? baseAng + tilt : baseAng - tilt;     // elbows bend outward

            angleDeg = ang * 180.0 / Math.PI;                          // radians to degrees
            ex = servoX + UpperArm * Math.Cos(ang);                    // elbow x position
            ey = UpperArm * Math.Sin(ang);                             // elbow y position

            double cosFold = (UpperArm * UpperArm + Forearm * Forearm - r * r) / (2 * UpperArm * Forearm);  // elbow angle
            foldDeg = Math.Acos(Math.Max(-1, Math.Min(1, cosFold))) * 180.0 / Math.PI;  // radians to degrees
            return true;                                               // this arm works
        }

        // Checks a head position against every limit and returns the arm pose.
        public static ArmPose Solve(double x, double y)
        {
            ArmPose p = new ArmPose();                                 // empty answer
            if (x < -ZoneX || x > ZoneX || y < ZoneYMin || y > ZoneYMax)   // outside the allowed box
            { p.Status = "Outside zone"; return p; }

            double ang, ex, ey, fold;                                  // working variables
            if (!OneArm(-Spacing / 2, true, x, y, out ang, out ex, out ey, out fold))   // left arm
            { p.Status = "Left arm out of reach"; return p; }
            p.LeftDeg = ang; p.LeftElbowX = ex; p.LeftElbowY = ey;     // save the left arm result
            if (fold < MinElbowAngle) { p.Status = "Left elbow folds too far"; return p; }
            if (ey < -MaxElbowDepth) { p.Status = "Left elbow too deep"; return p; }
            if (-ex > WallX + MaxElbowOverhang) { p.Status = "Left elbow past wall"; return p; }

            if (!OneArm(Spacing / 2, false, x, y, out ang, out ex, out ey, out fold))   // right arm
            { p.Status = "Right arm out of reach"; return p; }
            p.RightDeg = ang; p.RightElbowX = ex; p.RightElbowY = ey;  // save the right arm result
            if (fold < MinElbowAngle) { p.Status = "Right elbow folds too far"; return p; }
            if (ey < -MaxElbowDepth) { p.Status = "Right elbow too deep"; return p; }
            if (ex > WallX + MaxElbowOverhang) { p.Status = "Right elbow past wall"; return p; }

            return p;                                                  // everything passed, Status is "OK"
        }
    }

    // PIC LINK (serial port to the PIC that makes the step and direction pulses)
    public class PicLink
    {
        public const double PulsesPerRev = 1000.0;                 // drive pulses per motor turn (set in the drive, confirm with the turn test)
        const double PulsesPerDeg = PulsesPerRev / 360.0;          // pulses for one degree
        public int LeftSign = 1;                                   // set to -1 if the left motor turns the wrong way
        public int RightSign = 1;                                  // set to -1 if the right motor turns the wrong way
        public string LastError = "";                              // newest error text from the PIC

        SerialPort? port;                                          // the open port, null when not connected
        List<byte> rx = new List<byte>();                          // received bytes not decoded yet
        bool leftBusy, rightBusy;                                  // true until the PIC says the move is done
        double refLeft, refRight;                                  // angles that count as zero pulses
        int sentLeft, sentRight;                                   // pulses already sent since the reference
        int lastPr2 = -1;                                          // last rate value sent to the PIC
        double rateHz = 500;                                       // pulse rate the PIC is using, pulses per second
        DateTime busyDeadline = DateTime.MinValue;                 // give up waiting for "done" after this time

        public bool IsConnected { get { return port != null; } }   // true when the PIC port is open

        public string Connect()                                    // find the PIC by its identity reply
        {
            foreach (string name in SerialPort.GetPortNames())     // try every COM port
            {
                try
                {
                    SerialPort p = new SerialPort(name, 115200, Parity.None, 8, StopBits.One);  // PIC runs at about 115200 now
                    p.ReadTimeout = 100;                           // don't hang on reads
                    p.WriteTimeout = 250;                          // don't hang on writes
                    p.Open();                                      // open the port
                    p.DiscardInBuffer();                           // throw away old bytes
                    p.Write(new byte[] { 0x24, 0x49, 0x00 }, 0, 3);   // identity request
                    System.Threading.Thread.Sleep(300);            // give the PIC time to answer
                    byte[] reply = new byte[p.BytesToRead];        // room for the answer
                    p.Read(reply, 0, reply.Length);                // read it
                    if (BitConverter.ToString(reply).Contains("24-49-02-33-75"))   // the PIC's identity reply
                    {
                        port = p;                                  // keep this port
                        rx.Clear(); lastPr2 = -1;                  // fresh start
                        leftBusy = false; rightBusy = false;       // nothing moving
                        return name;                               // tell the form which port
                    }
                    p.Close();                                     // not the PIC, close it
                }
                catch { }                                          // port busy or missing, try the next
            }
            throw new Exception("PIC not found on any COM port");  // nothing answered
        }

        public bool Ping()                                         // true if the PIC answers an identity request
        {
            if (port == null) return false;                        // port not open
            try
            {
                port.DiscardInBuffer();                            // throw away old bytes
                rx.Clear();                                        // forget partial packets
                Send(0x24, 0x49, 0x00);                            // identity request
                System.Threading.Thread.Sleep(300);                // give the PIC time to answer
                byte[] reply = new byte[port.BytesToRead];         // room for the answer
                port.Read(reply, 0, reply.Length);                 // read it
                return BitConverter.ToString(reply).Contains("24-49-02-33-75");   // the PIC's identity reply
            }
            catch { return false; }                                // any port error means no answer
        }

        public void SetReference(double leftDeg, double rightDeg)  // call when the arm is at this pose
        {
            refLeft = leftDeg; refRight = rightDeg;                // these angles are now zero pulses
            sentLeft = 0; sentRight = 0;                           // nothing sent yet
        }

        public bool IsMoving()                                     // true until both axes report done
        {
            ReadPackets();                                         // read any replies
            if ((leftBusy || rightBusy) && DateTime.Now > busyDeadline)   // waited far too long
            {
                leftBusy = false; rightBusy = false;               // stop waiting
                LastError = "PIC never said done (timeout)";       // tell the user
            }
            return leftBusy || rightBusy;                          // still moving?
        }

        public bool IsAxisMoving(int axis)                         // is this one motor still moving?
        {
            IsMoving();                                            // read replies and apply the timeout
            return axis == 0 ? leftBusy : rightBusy;               // 0 = left, 1 = right
        }

        void ReadPackets()                                         // decode replies from the PIC
        {
            if (port == null) return;                              // not connected
            int n = port.BytesToRead;                              // how many bytes waiting
            if (n > 0) { byte[] b = new byte[n]; port.Read(b, 0, n); rx.AddRange(b); }   // add them
            while (rx.Count >= 3)                                  // need at least '$', command, length
            {
                if (rx[0] != 0x24 || rx[2] > 24) { rx.RemoveAt(0); continue; }   // out of step, skip a byte
                int total = 3 + rx[2];                             // whole packet size
                if (rx.Count < total) return;                      // wait for the rest
                if (rx[1] == 0x44 && total == 4)                   // 'D' = move done
                {
                    if (rx[3] == 0) leftBusy = false; else rightBusy = false;   // which axis
                }
                else if (rx[1] == 0x45 && total == 5)              // 'E' = error
                {
                    LastError = "PIC error " + rx[3].ToString("X2") + " " + rx[4].ToString("X2");   // show it
                    leftBusy = false; rightBusy = false;           // don't wait forever
                }
                rx.RemoveRange(0, total);                          // packet used up
            }
        }

        void Send(params byte[] bytes)                             // write bytes to the PIC
        {
            if (port == null) throw new Exception("PIC not connected");   // safety
            port.Write(bytes, 0, bytes.Length);                    // send them
        }

        void SetRate(double feedDegPerSec)                         // choose the pulse rate
        {
            double hz = feedDegPerSec * PulsesPerDeg;              // pulses per second wanted
            int pr2 = (int)Math.Round(39062.5 / hz - 1);           // PIC rate value
            pr2 = Math.Max(4, Math.Min(255, pr2));                 // keep inside what the PIC allows
            rateHz = 39062.5 / (pr2 + 1);                          // the rate the PIC will really use
            if (pr2 == lastPr2) return;                            // already set
            Send(0x24, 0x52, 0x01, (byte)pr2);                     // set-rate packet
            lastPr2 = pr2;                                         // remember it
        }

        void SendMove(byte axis, int delta)                        // send one signed pulse count
        {
            Send(0x24, 0x4D, 0x03, axis, (byte)((delta >> 8) & 0xFF), (byte)(delta & 0xFF));   // move packet
        }

        void ExpectBusy(int pulses)                                // how long we wait for "done"
        {
            double seconds = Math.Abs(pulses) / rateHz + 2.0;      // move time plus 2 s of slack
            DateTime d = DateTime.Now.AddSeconds(seconds);         // time to give up
            if (d > busyDeadline) busyDeadline = d;                // keep the latest
        }

        public void MoveTo(double leftDeg, double rightDeg, double feed)   // go to these joint angles (feed = degrees per second)
        {
            SetRate(feed);                                         // set the speed first
            int tl = (int)Math.Round((leftDeg - refLeft) * PulsesPerDeg) * LeftSign;     // left target in pulses
            int tr = (int)Math.Round((rightDeg - refRight) * PulsesPerDeg) * RightSign;  // right target in pulses
            int dl = Math.Max(-32767, Math.Min(32767, tl - sentLeft));    // left pulses still to send
            int dr = Math.Max(-32767, Math.Min(32767, tr - sentRight));   // right pulses still to send
            if (dl != 0) { SendMove(0, dl); sentLeft += dl; leftBusy = true; ExpectBusy(dl); }     // move axis 0
            if (dr != 0) { SendMove(1, dr); sentRight += dr; rightBusy = true; ExpectBusy(dr); }   // move axis 1
        }

        public void MoveAxisDegrees(int axis, double deg, double feed)   // test move: one motor, relative degrees
        {
            SetRate(feed);                                         // set the speed first
            int pulses = (int)Math.Round(deg * PulsesPerDeg);      // degrees to pulses
            pulses = Math.Max(-32767, Math.Min(32767, pulses));    // keep inside 16 bits
            if (pulses == 0) return;                               // nothing to do
            SendMove((byte)axis, pulses);                          // send it
            if (axis == 0) leftBusy = true; else rightBusy = true; // wait for this axis
            ExpectBusy(pulses);                                    // set the timeout
        }

        public void MoveBothDegrees(double leftDeg, double rightDeg, double feed)   // both motors, relative degrees
        {
            SetRate(feed);                                         // set the speed first
            int pl = Math.Max(-32767, Math.Min(32767, (int)Math.Round(leftDeg * PulsesPerDeg)));    // left pulses
            int pr = Math.Max(-32767, Math.Min(32767, (int)Math.Round(rightDeg * PulsesPerDeg)));   // right pulses
            if (pl != 0) { SendMove(0, pl); leftBusy = true; ExpectBusy(pl); }     // start the left motor
            if (pr != 0) { SendMove(1, pr); rightBusy = true; ExpectBusy(pr); }    // start the right motor
        }

        public void Stop()                                         // stop all pulses now
        {
            if (port == null) return;                              // nothing to stop
            Send(0x24, 0x58, 0x00);                                // stop packet
            leftBusy = false; rightBusy = false;                   // forget the moves
        }

        public void Close()                                        // close the port
        {
            try { port?.Close(); } catch { }                       // ignore errors on close
            port = null;                                           // not connected now
        }
    }
}