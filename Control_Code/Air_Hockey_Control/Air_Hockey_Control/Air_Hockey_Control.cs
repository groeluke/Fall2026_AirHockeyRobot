/*Luke Groesbeck
*Fall 2026
*RCET 5th Semester Project Air Hockey Robot
*https://github.com/groeluke/Fall2026_AirHockeyRobot.git
*/
using System;                                        // basic types and math
using System.Drawing;                                // colors, points, drawing
using System.Globalization;                          // makes numbers use a "." decimal point
using System.Runtime.InteropServices;                // lets us call Windows COM functions
using System.Windows.Forms;                          // form controls

namespace Air_Hockey_Control
{
    public partial class Air_Hockey_Control : Form
    {
        const double HomeX = 0;                      // home head x in inches
        const double HomeY = 30;                     // home head y in inches
        const double Step = 0.25;                    // check the path every 0.25 in
        const double MaxStep = 2.0;                  // never move the head more than 2 in per tick

        double headX = HomeX, headY = HomeY;         // where the head is now
        double wantX = HomeX, wantY = HomeY;         // where the mouse wants the head
        ArmPose pose;                                // current arm angles and elbow spots
        Mach3Link mach = new Mach3Link();            // our link to Mach3
        bool connected = false;                      // true once Connect worked
        System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();  // ticks every 50 ms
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
            ConnectButton.Text = "Connect to Mach3"; // button caption
            SendCheckBox.Text = "Send moves to Mach3";   // box caption
            SendCheckBox.Checked = false;            // always starts OFF for safety
            FeedUpDown.Minimum = 60;                 // slowest feed, degrees per minute
            FeedUpDown.Maximum = 3000;               // fastest feed allowed
            FeedUpDown.Value = 600;                  // safe starting speed

            ConnectButton.Click += ConnectButton_Click;            // wire up Connect
            SendCheckBox.CheckedChanged += SendCheckBox_Changed;   // wire up the Send box
            Move90Button.Click += GoHome_Click;                    // wire up Go Home
            MoveFullRangeButton.Click += Stop_Click;               // wire up Stop
            ExitButton.Click += (s, e) => Close();                 // Exit closes the window
            MainPictureBox.Paint += MainPictureBox_Paint;          // draw the table and arms
            MainPictureBox.MouseMove += MainPictureBox_MouseMove;  // mouse sets the target
            MainPictureBox.MouseLeave += (s, e) => { wantX = headX; wantY = headY; };  // mouse left: hold

            pose = FiveBar.Solve(HomeX, HomeY);      // work out the home pose
            ShowAngles();                            // show it on the labels and sliders
            StatusLabel.Text = "Not connected. Send is OFF.";      // starting message

            timer.Interval = 50;                     // tick every 50 ms
            timer.Tick += Timer_Tick;                // run Timer_Tick on each tick
            timer.Start();                           // start ticking
        }

        void MainPictureBox_Click(object sender, EventArgs e) { }  // designer needs this to exist

        void ConnectButton_Click(object sender, EventArgs e)       // Connect button pressed
        {
            try                                      // catch errors so the app doesn't crash
            {
                mach.Connect();                      // attach to Mach3
                connected = true;                    // remember it worked
                StatusLabel.Text = "Connected to Mach3.";          // tell the user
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
                ConnectButton_Click(null, null);     // try to connect first
                if (!connected) SendCheckBox.Checked = false;      // still not connected, untick again
            }
            wantX = headX; wantY = headY;            // forget old mouse target so nothing jumps
        }

        void GoHome_Click(object sender, EventArgs e)    // Go Home pressed
        {
            wantX = HomeX; wantY = HomeY;            // set the target to home (moves in short steps)
        }

        void Stop_Click(object sender, EventArgs e)      // Stop pressed
        {
            SendCheckBox.Checked = false;            // stop sending to Mach3
            wantX = headX; wantY = headY;            // hold the head where it is
            StatusLabel.Text = "Stopped. Send is OFF.";    // tell the user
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

        void MainPictureBox_MouseMove(object sender, MouseEventArgs e)   // mouse moved over the table
        {
            float s = Scale();                       // pixels per inch
            wantX = (e.X - MainPictureBox.Width / 2.0) / s;    // pixel x to inches
            wantY = 42 - e.Y / s;                    // pixel y to inches
        }

        void Timer_Tick(object sender, EventArgs e)  // runs every 50 ms
        {
            if (SendCheckBox.Checked && connected && mach.IsMoving()) return;  // wait for Mach3 to finish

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
                try                                  // catch Mach3 errors
                {
                    mach.MoveTo(pose.LeftDeg, pose.RightDeg, (double)FeedUpDown.Value);  // send the move
                }
                catch (Exception ex)                 // Mach3 call failed
                {
                    SendCheckBox.Checked = false;    // turn sending off
                    StatusLabel.Text = "Mach3 error: " + ex.Message;   // show why
                }
            }
            MainPictureBox.Invalidate();             // redraw the picture
        }

        void ShowAngles()                            // update labels and sliders
        {
            Servo1PositionLabel.Text = "Left servo: " + pose.LeftDeg.ToString("0.0") + "°";    // left angle text
            Servo2PositionLabel.Text = "Right servo: " + pose.RightDeg.ToString("0.0") + "°";  // right angle text
            Servo1TrackBar.Value = (int)Math.Max(Servo1TrackBar.Minimum, Math.Min(Servo1TrackBar.Maximum, Math.Round(pose.LeftDeg)));   // slider, clamped
            Servo2TrackBar.Value = (int)Math.Max(Servo2TrackBar.Minimum, Math.Min(Servo2TrackBar.Maximum, Math.Round(pose.RightDeg)));  // slider, clamped
        }

        void MainPictureBox_Paint(object sender, PaintEventArgs e)     // draws the table and arms
        {
            Graphics g = e.Graphics;                 // the drawing surface
            g.Clear(Color.White);                    // white background
            g.DrawRectangle(Pens.Gray,               // gray box = allowed head zone
                ToScreen(-FiveBar.ZoneX, FiveBar.ZoneYMax).X, ToScreen(-FiveBar.ZoneX, FiveBar.ZoneYMax).Y,
                2 * FiveBar.ZoneX * Scale(), (FiveBar.ZoneYMax - FiveBar.ZoneYMin) * Scale());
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

    // ======================= MACH3 LINK =======================
    public static class ComHelper
    {
        [DllImport("oleaut32.dll")]                  // Windows function: find a running COM program
        static extern int GetActiveObject(ref Guid clsid, IntPtr reserved,
            [MarshalAs(UnmanagedType.IUnknown)] out object obj);

        [DllImport("ole32.dll")]                     // Windows function: turn a name into an id number
        static extern int CLSIDFromProgID([MarshalAs(UnmanagedType.LPWStr)] string progId, out Guid clsid);

        public static object GetRunning(string progId)
        {
            Guid clsid;                              // place for the id number
            if (CLSIDFromProgID(progId, out clsid) != 0)           // nonzero means name not found
                throw new Exception("Program id not found: " + progId);   // say what failed
            object obj;                              // place for the running program
            if (GetActiveObject(ref clsid, IntPtr.Zero, out obj) != 0)    // nonzero means not running
                throw new Exception("Mach3 is not running.");     // tell the user to start Mach3
            return obj;                              // hand it back
        }
    }

    public class Mach3Link
    {
        dynamic scripter;                            // Mach3 script object (type checked at run time)

        public void Connect()                        // attach to the running Mach3
        {
            object app = ComHelper.GetRunning("Mach4.Document");   // Mach3 COM name (unverified)
            scripter = ((dynamic)app).GetScriptDispatch();         // object that runs commands
        }

        public bool IsMoving()                       // true while Mach3 is still moving
        {
            return Convert.ToInt32(scripter.IsMoving()) != 0;      // 0 means stopped
        }

        public void MoveTo(double left, double right, double feed) // send one move
        {
            string line = string.Format(CultureInfo.InvariantCulture,
                "G1 X{0:0.00} Y{1:0.00} F{2:0}", left, right, feed);   // e.g. "G1 X133.17 Y46.83 F600"
            scripter.Code(line);                     // tell Mach3 to run it
        }
    }
}
