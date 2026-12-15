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
        const double HomeY = 20;                     // home head y in inches (middle of the table area)
        const double Step = 0.25;                      // validate the path every 0.25 in
        const double MaxStep = 1.0;                   // advance the drawing target at most 0.1 in per move
        const double JogDegrees = 1.0;               // how far each jog button moves a motor
        const double StraightDeg = 90;               // an arm pointing straight out from the base reads as 0
        const bool ShowDebug = false;                // true = show a tick counter in the status label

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
            FeedUpDown.Minimum = 1;                  // degrees per second
            FeedUpDown.Maximum = 210;                // 35 motor rpm maximum (210 degrees per second)
            FeedUpDown.Increment = 1;
            FeedUpDown.Value = 210;                  // start at 35 motor rpm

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
            try                                                    // catch errors so the app doesn't crash
            {
                string name = pic.Connect();                       // find the PIC on a COM port
                connected = true;                                  // remember it worked
                Text = "Air Hockey Control - PIC on " + name;      // title bar shows the port
                StatusLabel.Text = "Connected to PIC on " + name;  // tell the user
                MessageBox.Show("Connected on " + name);           // popup so it can't be missed
            }
            catch (Exception ex)                                   // something went wrong
            {
                connected = false;                                 // not connected
                Text = "Air Hockey Control - NOT connected";       // title bar shows it
                StatusLabel.Text = "Connect failed";               // short message
                MessageBox.Show("Connect failed: " + ex.Message);  // popup with the full log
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
            if (!connected) { MessageBox.Show("Connect to the PIC first."); return; }   // need a link
            try
            {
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

        float Scale()                                // pixels per inch for drawing
        {
            return (float)Math.Min(MainPictureBox.Width / 68.0, MainPictureBox.Height / 56.0);   // fit 68 in wide, 56 in tall
        }

        PointF ToScreen(double x, double y)          // table inches to pixel position (y = 34 is the top, the servos are at y = 0)
        {
            float s = Scale();                       // pixels per inch
            return new PointF((float)(MainPictureBox.Width / 2.0 + x * s), (float)((34 - y) * s));
        }

        void MainPictureBox_MouseMove(object? sender, MouseEventArgs e)   // mouse moved over the picture
        {
            float s = Scale();                       // pixels per inch
            double x = (e.X - MainPictureBox.Width / 2.0) / s;    // pixel x to inches
            double y = 34 - e.Y / s;                 // pixel y to inches
            FiveBar.ClampToWorkspace(ref x, ref y);  // keep it inside the table area
            wantX = x; wantY = y;                    // the head follows this spot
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

            double r = FiveBar.HalfWidth - FiveBar.Margin;                       // usable half width
            List<PointF> edge = new List<PointF>();                              // corners of the allowed area
            edge.Add(ToScreen(-r, FiveBar.FrontY + FiveBar.Margin));             // bottom left
            for (int a = 180; a >= 0; a -= 5)                                    // the half circle from left to right
                edge.Add(ToScreen(r * Math.Cos(a * Math.PI / 180), FiveBar.CornerY + r * Math.Sin(a * Math.PI / 180)));
            edge.Add(ToScreen(r, FiveBar.FrontY + FiveBar.Margin));              // bottom right
            g.DrawPolygon(Pens.Gray, edge.ToArray());                            // gray outline = allowed head area
            g.DrawLine(Pens.Red, ToScreen(-FiveBar.HalfWidth, FiveBar.FrontY), ToScreen(FiveBar.HalfWidth, FiveBar.FrontY));   // red line = table front edge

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

        public const double FrontY = 8.3;            // table front edge, inches in front of the servo row (measured from the CAD, about ±0.3)
        public const double HalfWidth = 20.75;       // half the table width, inches
        public const double CornerY = FrontY + 3.0;  // where the 3 in round corner ends and the half circle begins
        public const double Margin = 1.0;            // keep the head this far inside the table edge
        public const double MaxElbowDepth = 20.0;    // an elbow may swing this far behind the servo row (CAD shows about 18.6)
        public const double MaxElbowOverhang = 12.0; // an elbow may go this far past a side wall (CAD shows about 11)
        public const double MinElbowAngle = 15.0;    // tightest fold allowed (the corners need about 17.7)
        public const double ReachMargin = 1.5;       // stay this far from fully stretched or folded

        public static bool InWorkspace(double x, double y)             // is this head spot inside the table area?
        {
            double r = HalfWidth - Margin;                             // usable half width
            if (Math.Abs(x) > r || y < FrontY + Margin) return false;  // outside the sides or too close to the front edge
            if (y <= CornerY) return true;                             // the straight part of the area
            double dy = y - CornerY;                                   // height above the arc center
            return x * x + dy * dy <= r * r;                           // inside the half circle
        }

        public static void ClampToWorkspace(ref double x, ref double y)    // pull a point back inside the area
        {
            double r = HalfWidth - Margin;                             // usable half width
            x = Math.Max(-r, Math.Min(r, x));                          // keep x inside the sides
            y = Math.Max(FrontY + Margin, y);                          // keep y behind the front limit
            if (y > CornerY)                                           // in the half circle part
            {
                double dy = y - CornerY;                               // height above the arc center
                double d = Math.Sqrt(x * x + dy * dy);                 // distance from the arc center
                if (d > r) { x *= r / d; y = CornerY + dy * r / d; }   // push it back onto the circle
            }
        }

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
            if (!InWorkspace(x, y)) { p.Status = "Outside workspace"; return p; }   // outside the allowed area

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
        public const double PulsesPerRev = 10000.0;                 // drive pulses per motor turn (set in the drive, confirm with the turn test)
        const double PulsesPerDeg = PulsesPerRev / 360.0;          // pulses for one degree
        const double MaxFeedDegPerSec = 1000.0;                     // hard software cap: 35 motor rpm
        public int LeftSign = 1;                                   // set to -1 if the left motor turns the wrong way
        public int RightSign = 1;                                  // set to -1 if the right motor turns the wrong way
        public string LastError = "";                              // newest error text from the PIC
        public string ConnectLog = "";                             // what happened on each port, for the popup

        SerialPort? port;                                          // the open port, null when not connected
        List<byte> rx = new List<byte>();                          // received bytes not decoded yet
        bool leftBusy, rightBusy;                                  // true until the PIC says the move is done
        double refLeft, refRight;                                  // angles that count as zero pulses
        int sentLeft, sentRight;                                   // pulses already sent since the reference
        int lastPr2 = -1;                                          // last rate value sent to the PIC
        double rateHz = 5000;                                    // pulse rate the PIC is using, pulses per second
        DateTime busyDeadline = DateTime.MinValue;                 // give up waiting for "done" after this time

        public bool IsConnected { get { return port != null; } }   // true when the PIC port is open

        public string Connect()                                    // find the PIC by its identity reply
        {
            ConnectLog = "";                                       // start a fresh log
            string[] names = SerialPort.GetPortNames();            // every COM port Windows sees
            ConnectLog += "Ports found: " + (names.Length == 0 ? "none" : string.Join(", ", names)) + "\n";   // list them
            foreach (string name in names)                         // try every COM port
            {
                foreach (int baud in new int[] { 115200, 57600, 9600 })    // the expected speed, then two others for the log
                {
                    try
                    {
                        SerialPort p = new SerialPort(name, baud, Parity.None, 8, StopBits.One);   // make the port
                        p.ReadTimeout = 100;                       // don't hang on reads
                        p.WriteTimeout = 250;                      // don't hang on writes
                        p.Open();                                  // open it (fails if another program has it)
                        p.DiscardInBuffer();                       // throw away old bytes
                        p.Write(new byte[] { 0x24, 0x49, 0x00 }, 0, 3);    // identity request
                        System.Threading.Thread.Sleep(300);        // give the PIC time to answer
                        byte[] reply = new byte[p.BytesToRead];    // room for the answer
                        p.Read(reply, 0, reply.Length);            // read it
                        string hex = BitConverter.ToString(reply);     // the answer as hex text
                        ConnectLog += name + " @" + baud + ": got [" + hex + "]\n";   // log it
                        if (baud == 115200 && hex.Contains("24-49-02-33-75"))   // the PIC's identity reply at the right speed
                        {
                            port = p;                              // keep this port
                            rx.Clear(); lastPr2 = -1;              // fresh start
                            leftBusy = false; rightBusy = false;   // nothing moving
                            return name;                           // tell the form which port
                        }
                        p.Close();                                 // not the PIC, close it
                    }
                    catch (Exception ex)                           // open or write failed
                    {
                        ConnectLog += name + " @" + baud + ": " + ex.Message + "\n";   // log the reason
                    }
                }
            }
            throw new Exception("PIC not found on any COM port\n\n" + ConnectLog);   // nothing answered, include the log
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

        int MinDiv = 1;                                      // fastest divider allowed for now (12.5 kHz); change to 1 after you see no overrun errors

        void SetRate(double feedDegPerSec)                         // choose the pulse rate
        {
            double hz = feedDegPerSec * PulsesPerDeg;              // pulses per second wanted
            int n = (int)Math.Round(25000.0 / hz);                 // PIC divider value (pulse rate = 25000 / n)
            n = Math.Max(MinDiv, Math.Min(255, n));                // keep inside what the PIC allows
            rateHz = 25000.0 / n;                                  // the rate the PIC will really use
            if (n == lastPr2) return;                              // already set
            Send(0x24, 0x52, 0x01, (byte)n);                       // set-rate packet
            lastPr2 = n;                                           // remember it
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

        const double FastAboveHz = 5000.0;                         // use bounded burst mode above the timer mode's 5 kHz step

        void SendBurst(int dl, int dr, double hz)                  // one packet, both axes, as fast as the delay allows
        {
            int n = (int)Math.Round((5000000.0 / hz - 25.0) / 6.0);    // delay count (rate = 5,000,000 / (6n + 25))
            n = Math.Max(1, Math.Min(65535, n));                   // n = 1 is the fastest, about 161 kHz
            rateHz = 5000000.0 / (6.0 * n + 25.0);                 // the rate it will really make
            Send(0x24, 0x42, 0x06, (byte)((n >> 8) & 0xFF), (byte)(n & 0xFF),
                 (byte)((dl >> 8) & 0xFF), (byte)(dl & 0xFF), (byte)((dr >> 8) & 0xFF), (byte)(dr & 0xFF));   // burst packet
            leftBusy = true; rightBusy = true;                     // the PIC reports both axes when it finishes
            ExpectBusy(Math.Max(Math.Abs(dl), Math.Abs(dr)));      // total time = the longer axis
        }

        double ClampFeed(double feedDegPerSec)
        {
            if (double.IsNaN(feedDegPerSec) || double.IsInfinity(feedDegPerSec) || feedDegPerSec <= 0)
                throw new ArgumentOutOfRangeException(nameof(feedDegPerSec), "Feed must be a positive number.");
            return Math.Min(feedDegPerSec, MaxFeedDegPerSec);
        }
        public void MoveTo(double leftDeg, double rightDeg, double feed)   // go to these joint angles (feed = degrees per second)
        {
            feed = ClampFeed(feed);
            double hz = feed * PulsesPerDeg;                       // pulses per second wanted
            int tl = (int)Math.Round((leftDeg - refLeft) * PulsesPerDeg) * LeftSign;     // left target in pulses
            int tr = (int)Math.Round((rightDeg - refRight) * PulsesPerDeg) * RightSign;  // right target in pulses
            int dl = Math.Max(-32767, Math.Min(32767, tl - sentLeft));    // left pulses still to send
            int dr = Math.Max(-32767, Math.Min(32767, tr - sentRight));   // right pulses still to send
            if (hz > FastAboveHz)                                  // faster than the timed mode can make
            {
                if (dl == 0 && dr == 0) return;                    // nothing to do
                SendBurst(dl, dr, hz);                             // fast burst
                sentLeft += dl; sentRight += dr;                   // remember what we sent
                return;
            }
            SetRate(feed);                                         // timed mode: set the speed first
            if (dl != 0) { SendMove(0, dl); sentLeft += dl; leftBusy = true; ExpectBusy(dl); }     // move axis 0
            if (dr != 0) { SendMove(1, dr); sentRight += dr; rightBusy = true; ExpectBusy(dr); }   // move axis 1
        }

        public void MoveAxisDegrees(int axis, double deg, double feed)   // test move: one motor, relative degrees
        {
            feed = ClampFeed(feed);
            double hz = feed * PulsesPerDeg;                       // pulses per second wanted
            int pulses = (int)Math.Round(deg * PulsesPerDeg);      // degrees to pulses
            pulses = Math.Max(-32767, Math.Min(32767, pulses));    // keep inside 16 bits
            if (pulses == 0) return;                               // nothing to do
            if (hz > FastAboveHz)                                  // faster than the timed mode can make
            {
                SendBurst(axis == 0 ? pulses : 0, axis == 1 ? pulses : 0, hz);   // fast burst on one axis
                return;
            }
            SetRate(feed);                                         // timed mode: set the speed first
            SendMove((byte)axis, pulses);                          // send it
            if (axis == 0) leftBusy = true; else rightBusy = true; // wait for this axis
            ExpectBusy(pulses);                                    // set the timeout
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
