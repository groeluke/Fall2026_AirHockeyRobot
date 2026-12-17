# Fall2026_AirHockeyRobot

RCET 5th semester capstone, Idaho State University (Fall 2026).
**Team:** Luke Groesbeck (arms, servo drives, PIC, C# control) and Luke Kloer (camera, AI training).
**Instructor:** Tim Rossiter

A portable air hockey robot based on a plot clock: two AC servo drives move a five-bar arm so the head can reach the whole table. The goal is to return the puck at up to 60 mph, with a camera tracking the puck and an AI model deciding where to hit.

## Status (December 2026)

| Part | Status |
|---|---|
| Five-bar arm geometry and reach | Done. Arms measured, forearms lengthened for full table reach |
| Servo drives controlled by a PIC (pulse and direction) | Working. About 1,000 rpm in burst mode on the bench |
| PC to PIC serial link and C# control program | Working. Connect, jog, mouse-follow with reach limits |
| Arm motion under load | **Not stable yet.** Drives trip on moves. See "Known issues" |
| Servo enable (SON) through the PIC, e-stop | Designed, not finished |
| Camera and AI | [Luke Kloer to fill in] |

## Hardware

- 2x 750 W AC servo motor and drive kits (80AST-A1C02430 motor, T3D series drive), 17-bit absolute encoder
- PIC16F883 at 20 MHz, MAX232 level shifter, USB-serial adapter
- Aluminum extrusion rolling frame, 3D-printed mounts, ABS arms
- Mach3 CNC boards (used for early testing only)

## How it works

The PC (C# WinForms program) sends short packets over serial to the PIC. The PIC makes the pulse and direction signals for each drive.

- Pins: RB0 left pulse, RB1 left direction, RB2 right pulse, RB3 right direction, RB4 servo enable
- Serial: 8N1, about 115200 baud (113,636 with the 20 MHz crystal)
- Packets: `$`, command letter, length, data bytes

| Command | Packet | Reply |
|---|---|---|
| Identify | `24 49 00` | `24 49 02 33 75` |
| Move | `24 4D 03 AXIS DH DL` | `24 44 01 AXIS` when done |
| Rate | `24 52 01 N` (rate = 25000 / N Hz) | none |
| Burst | `24 42 06 NH NL LH LL RH RL` (rate = 5,000,000 / (6n + 25) Hz) | `24 44 01 00` and `24 44 01 01` |
| Stop | `24 58 00` | none |
| Servo enable | `24 53 01 N` | none |

The drives are set to 10,000 pulses per revolution, so rpm = pulse rate / 10,000 x 60. The control program caps the speed at 15 rpm while testing.

## Repository layout

[Update these to match your folders]
- `Assembly/` PIC firmware (`main.S`)
- `CSharp/` Windows control program
- `CAD/` Inventor files (open `Assembly3.iam` for the full arm range)
- `Datasheets_and_Manuals/` T3D manual, motor, PIC16F883, MAX232 and Mach3 documents
- `Report/` capstone report and slides

## Building and running

1. Open the firmware in MPLAB X and program the PIC16F883 with a PICkit 3. Unplug the PICkit afterward and power-cycle the board.
2. Open the C# program in Visual Studio. The `System.IO.Ports` package is needed.
3. Plug in the USB-serial adapter, click **Connect to PIC**, then jog one motor by 1 degree to check direction.
4. Support the arms before turning on **Send moves to PIC**. The drives hold the arms only while they are enabled.

## Known issues

- With the arms attached, the drives with default gains were unstable (the motors bounced on a 1-degree command) and a drive error trips on moves. The arms add far more inertia than the default gains handle.
- Plan: lower the position and speed gains (P-009, P-005, P-006), set the position-error trip (P-080), consider a 5:1 to 10:1 gearbox, and add a PIC-controlled servo enable with a hardware e-stop.
- Always test with the arms off first and keep the speed at 15 rpm or less.

## Weekly log

### Week 1
Learned what the project needs. Parts were ordered, the frame was built and the arm lengths were measured. Servos ordered: 750 W AC servo kits. **Total hours:** 20. **Parts cost:** none yet, since the frame and hardware were reused from the old bot.

### Week 2
Configured the AI models and finalized arm lengths. The parts were printed and washed. The servos were ordered and updated datasheets were added to the repo. The camera system worked and was connected to a TV, and we started the mount for the new camera. **Next week:** connect to the servos and build a Windows Forms app for control, and work on the frame, motor and camera mounts.

### Week 3
The motors arrived with the Mach3 boards. We connected to the motors with the Mach3 software and tested the signals the board sent. The speed signal is just a frequency on P+, and D+ is direction (5 V = counterclockwise, 0 V = clockwise) [confirm]. This is on the CN1 connector, and P- and D- go to ground. Testing showed that sending a frequency controls the speed. We then worked on the CAD files, assembly code, C# code and wiring diagram.

### Week 4
Mach3 would not connect to our C# program, so a PIC16F883 now makes the pulse and direction signals. We built the PIC-to-PC serial link (identify, move, rate, burst, stop) and checked it with an oscilloscope. Speed tests ran at about 1,000 rpm in burst mode. [Add your hours.]

### Week 5
Arms mounted on the motors. The motors were unstable under load, so we studied the drive's tuning and protection settings, and designed a PIC-controlled servo enable (SON). Wrote the final report and the presentation. [Add your hours.]
