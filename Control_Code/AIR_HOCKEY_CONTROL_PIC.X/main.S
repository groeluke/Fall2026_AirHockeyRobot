    ; Luke Groesbeck
    ; RCET 5th Semester Project - Air Hockey Robot
    ; PIC16F883: UART in, step and direction pulses out for two servo drives
    ; Linker code = -Wl,-presetVect=0000h,-pisrVect=0004h,-pcode=0008h
    ; GitHub Link : https://github.com/groeluke/Fall2026_AirHockeyRobot

; PIC16F883 Configuration Bit Settings
; CONFIG1
  CONFIG  FOSC = HS             ; 20 MHz crystal
  CONFIG  WDTE = OFF            ; watchdog off
  CONFIG  PWRTE = OFF           ; power-up timer off
  CONFIG  MCLRE = ON            ; MCLR pin is reset
  CONFIG  CP = OFF              ; no code protection
  CONFIG  CPD = OFF             ; no data protection
  CONFIG  BOREN = OFF           ; brown-out off
  CONFIG  IESO = OFF            ; no clock switchover
  CONFIG  FCMEN = OFF           ; no fail-safe clock monitor
  CONFIG  LVP = OFF             ; low-voltage programming off
; CONFIG2
  CONFIG  BOR4V = BOR40V        ; brown-out level 4.0 V
  CONFIG  WRT = OFF             ; no flash write protection

#include <xc.inc>

; ======================================================================
; PACKETS (every packet is: '$', command letter, length, then data bytes)
;   Identify  24 49 00                    reply 24 49 02 33 75
;   Move      24 4D 03 AXIS DH DL         one axis, signed pulse count, uses the timer
;                                         reply 24 44 01 AXIS when finished
;   Rate      24 52 01 N                  timer mode speed, pulse rate = 25000 / N Hz (N = 1..255)
;   Burst     24 42 06 NH NL LH LL RH RL  both axes at once, as fast as the delay allows
;                                         pulse rate = 5000000 / (6 x n + 25) Hz, n = NH:NL (1..65535)
;                                         no Stop while it runs
;                                         replies 24 44 01 00 and 24 44 01 01 when finished
;   Stop      24 58 00                    stops the timer mode moves, no reply
;   Servo     24 53 01 N                  N = 1 servo drives ON (RB4 high), N = 0 OFF (RB4 low), no reply
;   Errors    24 45 02 06 01 busy      24 45 02 06 02 bad value
;             24 45 02 01 00 framing   24 45 02 02 00 overrun
; PINS: RB0 left pulse, RB1 left direction, RB2 right pulse, RB3 right direction
;       RB4 servo enable (through a transistor to the drives' SON input, low at reset = drives off)
; SERIAL: about 115200 baud (113636 with the 20 MHz crystal), 8N1
; ======================================================================

;bit numbers inside registers (so the code can use names)
CARRY_BIT           EQU 0       ;STATUS: carry (also "no borrow" after a subtract)
ZERO_BIT            EQU 2       ;STATUS: the last result was zero
GLOBAL_INT_BIT      EQU 7       ;INTCON: all interrupts on or off
PERIPH_INT_BIT      EQU 6       ;INTCON: peripheral interrupts on or off
TIMER2_FLAG_BIT     EQU 1       ;PIR1: the Timer2 tick happened
RX_FLAG_BIT         EQU 5       ;PIR1: a serial byte arrived
TX_READY_BIT        EQU 4       ;PIR1: the serial transmitter is free
RX_OVERRUN_BIT      EQU 1       ;RCSTA: receive overrun error
RX_FRAMING_BIT      EQU 2       ;RCSTA: framing error
RX_ENABLE_BIT       EQU 4       ;RCSTA: receiver on
SIGN_BIT            EQU 7       ;top bit of a byte (set means a negative number)

;pins on PORTB
LEFT_PULSE_BIT      EQU 0       ;RB0
LEFT_DIR_BIT        EQU 1       ;RB1
RIGHT_PULSE_BIT     EQU 2       ;RB2
RIGHT_DIR_BIT       EQU 3       ;RB3
SERVO_BIT           EQU 4       ;RB4 servo enable (high = drives on)
LEFT_PULSE_MASK     EQU 0b00000001  ;only the left pulse pin
RIGHT_PULSE_MASK    EQU 0b00000100  ;only the right pulse pin
BOTH_PULSE_MASK     EQU 0b00000101  ;both pulse pins

;packet letters and fixed numbers
PACKET_START        EQU 0x24    ;'$' starts every packet
CMD_IDENTIFY        EQU 0x49    ;'I'
CMD_MOVE            EQU 0x4D    ;'M'
CMD_RATE            EQU 0x52    ;'R'
CMD_BURST           EQU 0x42    ;'B'
CMD_STOP            EQU 0x58    ;'X'
CMD_SERVO           EQU 0x53    ;'S' servo drives on/off
REPLY_DONE_LETTER   EQU 0x44    ;'D'
REPLY_ERROR_LETTER  EQU 0x45    ;'E'
ID_BYTE_A           EQU 0x33    ;identity answer, first byte
ID_BYTE_B           EQU 0x75    ;identity answer, second byte
LENGTH_MOVE         EQU 3       ;move packet has 3 data bytes
LENGTH_RATE         EQU 1       ;rate packet has 1 data byte
LENGTH_BURST        EQU 6       ;burst packet has 6 data bytes
	
;parser states
STATE_WAIT_START    EQU 0       ;waiting for '$'
STATE_COMMAND       EQU 1       ;next byte is the command letter
STATE_LENGTH        EQU 2       ;next byte is the length
STATE_PAYLOAD       EQU 3       ;next bytes are data

;what to say next (pending_reply)
REPLY_NONE          EQU 0       ;nothing to say
REPLY_ID            EQU 1       ;send the identity answer
REPLY_BAD_VALUE     EQU 3       ;send the bad-value error
REPLY_FRAMING       EQU 4       ;send the framing error
REPLY_OVERRUN       EQU 5       ;send the overrun error
REPLY_BUSY          EQU 6       ;send the busy error

;settings
BAUD_DIVIDER        EQU 10      ;113636 baud at 20 MHz (1.4% off 115200)
TIMER2_PERIOD       EQU 24      ;5 MHz / 4 / 25 = 50 kHz fast tick (every 20 us)
START_DIVIDER       EQU 50      ;slow start: 25000 / 50 = about 500 pulses per second
SETTLE_LOOPS        EQU 50      ;about 30 us wait after changing a direction pin

;saved registers during the interrupt
SAVED_W             EQU 0x70    ;W saved during the interrupt (common RAM)
SAVED_STATUS        EQU 0x71    ;STATUS saved during the interrupt (common RAM)

;RAM, bank 0 
; received packet
rx_byte             EQU 0x20    ;latest received byte
rx_state            EQU 0x21    ;which part of the packet we are reading
rx_command          EQU 0x22    ;command letter of this packet
rx_length           EQU 0x23    ;how many data bytes this packet has
rx_count            EQU 0x24    ;data bytes received so far
rx_payload0         EQU 0x25    ;data bytes of the packet (must stay in a row)
rx_payload1         EQU 0x26
rx_payload2         EQU 0x27
rx_payload3         EQU 0x28
rx_payload4         EQU 0x29
rx_payload5         EQU 0x2A
; the same data bytes under names that say what they mean
move_axis           EQU rx_payload0     ;move packet: 0 = left, 1 = right
move_delta_hi       EQU rx_payload1     ;move packet: signed pulse count, high byte
move_delta_lo       EQU rx_payload2     ;move packet: signed pulse count, low byte
rate_value          EQU rx_payload0     ;rate packet: the divider N
burst_in_delay_hi   EQU rx_payload0     ;burst packet: delay n, high byte
burst_in_delay_lo   EQU rx_payload1     ;burst packet: delay n, low byte
burst_in_left_hi    EQU rx_payload2     ;burst packet: left pulse count, high byte
burst_in_left_lo    EQU rx_payload3     ;burst packet: left pulse count, low byte
burst_in_right_hi   EQU rx_payload4     ;burst packet: right pulse count, high byte
burst_in_right_lo   EQU rx_payload5     ;burst packet: right pulse count, low byte
; reply packet
tx_byte0            EQU 0x2B    ;reply bytes (must stay in a row)
tx_byte1            EQU 0x2C
tx_byte2            EQU 0x2D
tx_byte3            EQU 0x2E
tx_byte4            EQU 0x2F
tx_length           EQU 0x30    ;how many bytes the reply has
tx_count            EQU 0x31    ;how many bytes were already sent
pending_reply       EQU 0x32    ;what to say next (REPLY_ numbers)
; timer mode moves
left_steps_hi       EQU 0x33    ;left pulses still to send, high byte
left_steps_lo       EQU 0x34    ;left pulses still to send, low byte
right_steps_hi      EQU 0x35    ;right pulses still to send, high byte
right_steps_lo      EQU 0x36    ;right pulses still to send, low byte
port_shadow         EQU 0x37    ;copy of PORTB, so all four pins are written together
left_done           EQU 0x38    ;bit 0 set when the left axis finished
right_done          EQU 0x39    ;bit 0 set when the right axis finished
tick_countdown      EQU 0x3A    ;speed divider: ticks left before the next pulse step
tick_divider        EQU 0x3B    ;speed divider: the reload value N
; turning a signed count into a size and a sign
move_hi             EQU 0x3C    ;size of the move, high byte
move_lo             EQU 0x3D    ;size of the move, low byte
move_negative       EQU 0x3E    ;bit 0 set when the move was negative
settle_count        EQU 0x3F    ;counter for the short direction wait
; burst mode
delay_hi            EQU 0x40    ;delay count, high (loop form)
delay_lo            EQU 0x41    ;delay count, low (loop form)
wait_hi             EQU 0x42    ;working copy of the delay, high
wait_lo             EQU 0x43    ;working copy of the delay, low
loop_hi             EQU 0x44    ;pulses left in this burst, high (loop form)
loop_lo             EQU 0x45    ;pulses left in this burst, low
pins_high           EQU 0x46    ;PORTB value with the pulse pins high
pins_low            EQU 0x47    ;PORTB value with the pulse pins low
burst_hi            EQU 0x48    ;pulses wanted in this burst, high
burst_lo            EQU 0x49    ;pulses wanted in this burst, low
left_total_hi       EQU 0x4A    ;left pulses for the whole move, high
left_total_lo       EQU 0x4B    ;left pulses for the whole move, low
right_total_hi      EQU 0x4C    ;right pulses for the whole move, high
right_total_lo      EQU 0x4D    ;right pulses for the whole move, low
shared_hi           EQU 0x4E    ;pulses both axes share, high
shared_lo           EQU 0x4F    ;pulses both axes share, low
extra_hi            EQU 0x50    ;extra pulses for the longer axis, high
extra_lo            EQU 0x51    ;extra pulses for the longer axis, low
extra_pin_mask      EQU 0x52    ;pulse pin of the longer axis
left_negative       EQU 0x53    ;bit 0 set when the left move is negative
right_negative      EQU 0x54    ;bit 0 set when the right move is negative

PSECT resetVect,class=CODE,delta=2
ResetVector:
    GOTO Setup                  ;start here after reset

PSECT isrVect,class=CODE,delta=2
InterruptVector:
    GOTO    InterruptHandler    ;jump to the interrupt code

PSECT code,class=CODE,delta=2

; SETUP
Setup:
    BANKSEL ANSEL               ;bank 3
    CLRF    ANSEL               ;all PORTA pins digital
    CLRF    ANSELH              ;all PORTB pins digital
    CLRF    BAUDCTL             ;8-bit baud generator
    BANKSEL TXSTA               ;bank 1
    MOVLW   0b00100100          ;transmitter on, high-speed baud
    MOVWF   TXSTA
    MOVLW   BAUD_DIVIDER
    MOVWF   SPBRG               ;serial speed
    MOVLW   TIMER2_PERIOD
    MOVWF   PR2                 ;Timer2 period
    BSF     TRISC,6             ;TX pin (UART needs the bit set)
    BSF     TRISC,7             ;RX pin
    CLRF    TRISB               ;PORTB all outputs (pulses and directions)
    MOVLW   0b00000010          ;enable only the Timer2 interrupt
    MOVWF   PIE1
    BANKSEL RCSTA               ;back to bank 0
    MOVLW   0b10010000          ;serial port on, continuous receive
    MOVWF   RCSTA
    CLRF    port_shadow         ;all outputs low
    CLRF    PORTB               ;put that on the pins
    MOVLW   STATE_WAIT_START
    MOVWF   rx_state            ;parser waits for '$'
    CLRF    pending_reply       ;no reply waiting
    CLRF    tx_length           ;nothing to send
    CLRF    tx_count            ;nothing sent
    CLRF    left_steps_hi       ;both axes idle
    CLRF    left_steps_lo
    CLRF    right_steps_hi
    CLRF    right_steps_lo
    CLRF    left_done           ;no finished move
    CLRF    right_done
    MOVLW   START_DIVIDER
    MOVWF   tick_divider        ;speed divider reload value
    MOVLW   1
    MOVWF   tick_countdown      ;first tick reloads the divider
    MOVLW   0b00000101          ;Timer2 on, prescaler 1:4, postscaler 1:1
    MOVWF   T2CON
    BCF     PIR1,TIMER2_FLAG_BIT    ;clear the Timer2 flag
    BSF     INTCON,PERIPH_INT_BIT   ;allow peripheral interrupts
    BSF     INTCON,GLOBAL_INT_BIT   ;global interrupts on

; MAIN LOOP
Main:
    CALL    ServiceRx           ;look at received bytes
    CALL    ServiceReply        ;build a reply if one is waiting
    CALL    ServiceTx           ;send the next reply byte
    GOTO    Main                ;repeat forever

; RECEIVING
;ServiceRx: check for UART errors, then pass a received byte to the parser
ServiceRx:
    BTFSC   RCSTA,RX_OVERRUN_BIT    ;overrun error?
    GOTO    RxOverrun               ;yes, deal with it
    BTFSS   PIR1,RX_FLAG_BIT        ;did a byte arrive?
    RETURN                          ;no
    BTFSC   RCSTA,RX_FRAMING_BIT    ;framing error?
    GOTO    RxFraming               ;yes, deal with it
    MOVF    RCREG,W                 ;read the byte (clears the flag)
    MOVWF   rx_byte                 ;keep it
    CALL    ParseRxByte             ;let the parser use it
    RETURN

RxOverrun:
    BCF     RCSTA,RX_ENABLE_BIT     ;receiver off clears the overrun
    BSF     RCSTA,RX_ENABLE_BIT     ;receiver back on
RxFlush:
    BTFSS   PIR1,RX_FLAG_BIT        ;any bytes left?
    GOTO    RxOverrunDone           ;no
    MOVF    RCREG,W                 ;throw one away
    GOTO    RxFlush                 ;check again
RxOverrunDone:
    MOVLW   REPLY_OVERRUN
    GOTO    QueueError

RxFraming:
    MOVF    RCREG,W                 ;read the bad byte (clears the flag)
    MOVLW   REPLY_FRAMING
QueueError:
    MOVWF   pending_reply           ;remember which error to report
    MOVLW   STATE_WAIT_START
    MOVWF   rx_state                ;drop any half-built packet
    RETURN

; PACKET PARSER (one received byte moves it along)
ParseRxByte:
    MOVF    rx_state,W
    XORLW   STATE_WAIT_START
    BTFSC   STATUS,ZERO_BIT
    GOTO    StateWaitStart
    MOVF    rx_state,W
    XORLW   STATE_COMMAND
    BTFSC   STATUS,ZERO_BIT
    GOTO    StateCommand
    MOVF    rx_state,W
    XORLW   STATE_LENGTH
    BTFSC   STATUS,ZERO_BIT
    GOTO    StateLength
    MOVF    rx_state,W
    XORLW   STATE_PAYLOAD
    BTFSC   STATUS,ZERO_BIT
    GOTO    StatePayload
    GOTO    ResetParser             ;unknown state, start over

StateWaitStart:
    MOVF    rx_byte,W
    XORLW   PACKET_START            ;is it '$'?
    BTFSS   STATUS,ZERO_BIT
    RETURN                          ;no, keep waiting
    MOVLW   STATE_COMMAND           ;yes, next is the command
    MOVWF   rx_state
    RETURN

StateCommand:
    MOVF    rx_byte,W
    MOVWF   rx_command              ;save the command letter
    XORLW   CMD_IDENTIFY
    BTFSC   STATUS,ZERO_BIT
    GOTO    CommandOk
    MOVF    rx_command,W
    XORLW   CMD_MOVE
    BTFSC   STATUS,ZERO_BIT
    GOTO    CommandOk
    MOVF    rx_command,W
    XORLW   CMD_RATE
    BTFSC   STATUS,ZERO_BIT
    GOTO    CommandOk
    MOVF    rx_command,W
    XORLW   CMD_BURST
    BTFSC   STATUS,ZERO_BIT
    GOTO    CommandOk
    MOVF    rx_command,W
    XORLW   CMD_SERVO
    BTFSC   STATUS,ZERO_BIT
    GOTO    CommandOk
    MOVF    rx_command,W
    XORLW   CMD_STOP
    BTFSS   STATUS,ZERO_BIT
    GOTO    ResetParser             ;unknown command, start over
CommandOk:
    MOVLW   STATE_LENGTH            ;next is the length
    MOVWF   rx_state
    RETURN

StateLength:
    MOVF    rx_byte,W
    MOVWF   rx_length               ;save the length
    MOVF    rx_command,W
    XORLW   CMD_MOVE
    BTFSC   STATUS,ZERO_BIT
    GOTO    CheckLengthMove
    MOVF    rx_command,W
    XORLW   CMD_RATE
    BTFSC   STATUS,ZERO_BIT
    GOTO    CheckLengthRate
    MOVF    rx_command,W
    XORLW   CMD_BURST
    BTFSC   STATUS,ZERO_BIT
    GOTO    CheckLengthBurst
    MOVF    rx_command,W
    XORLW   CMD_SERVO
    BTFSC   STATUS,ZERO_BIT
    GOTO    CheckLengthRate         ;servo packet has 1 data byte, like rate
    MOVF    rx_length,F             ;identify and stop need length 0
    BTFSS   STATUS,ZERO_BIT
    GOTO    ResetParser             ;wrong length
    GOTO    Dispatch                ;no data bytes, run it now
CheckLengthMove:
    MOVF    rx_length,W
    XORLW   LENGTH_MOVE
    BTFSS   STATUS,ZERO_BIT
    GOTO    ResetParser             ;wrong length
    GOTO    StartPayload
CheckLengthRate:
    MOVF    rx_length,W
    XORLW   LENGTH_RATE
    BTFSS   STATUS,ZERO_BIT
    GOTO    ResetParser             ;wrong length
    GOTO    StartPayload
CheckLengthBurst:
    MOVF    rx_length,W
    XORLW   LENGTH_BURST
    BTFSS   STATUS,ZERO_BIT
    GOTO    ResetParser             ;wrong length
StartPayload:
    CLRF    rx_count                ;no data bytes yet
    MOVLW   STATE_PAYLOAD           ;next bytes are data
    MOVWF   rx_state
    RETURN

StatePayload:
    MOVLW   rx_payload0             ;start of the data buffer
    ADDWF   rx_count,W              ;add how many we have
    MOVWF   FSR                     ;point at the next slot
    MOVF    rx_byte,W
    MOVWF   INDF                    ;store the byte
    INCF    rx_count,F              ;one more byte
    MOVF    rx_length,W
    XORWF   rx_count,W              ;zero when all arrived
    BTFSS   STATUS,ZERO_BIT
    RETURN                          ;still waiting for more

Dispatch:                           ;a whole packet has arrived
    MOVLW   STATE_WAIT_START
    MOVWF   rx_state                ;ready for the next packet
    MOVF    rx_command,W
    XORLW   CMD_IDENTIFY
    BTFSC   STATUS,ZERO_BIT
    GOTO    DoIdentify
    MOVF    rx_command,W
    XORLW   CMD_STOP
    BTFSC   STATUS,ZERO_BIT
    GOTO    DoStop
    MOVF    rx_command,W
    XORLW   CMD_RATE
    BTFSC   STATUS,ZERO_BIT
    GOTO    DoRate
    MOVF    rx_command,W
    XORLW   CMD_BURST
    BTFSC   STATUS,ZERO_BIT
    GOTO    DoBurstMove
    MOVF    rx_command,W
    XORLW   CMD_SERVO
    BTFSC   STATUS,ZERO_BIT
    GOTO    DoServo
    GOTO    DoMove                  ;must be a move

ResetParser:
    MOVLW   STATE_WAIT_START
    MOVWF   rx_state
    RETURN

; COMMANDS
DoIdentify:
    MOVF    pending_reply,F         ;is a reply already waiting?
    BTFSS   STATUS,ZERO_BIT
    RETURN                          ;yes, ignore
    MOVLW   REPLY_ID
    MOVWF   pending_reply
    RETURN

BadValue:
    MOVF    pending_reply,F
    BTFSS   STATUS,ZERO_BIT
    RETURN
    MOVLW   REPLY_BAD_VALUE
    MOVWF   pending_reply
    RETURN

BusyErr:
    MOVF    pending_reply,F
    BTFSS   STATUS,ZERO_BIT
    RETURN
    MOVLW   REPLY_BUSY
    MOVWF   pending_reply
    RETURN

DoStop:
    CALL    InterruptsOff
    CLRF    left_steps_hi           ;forget all pulses left
    CLRF    left_steps_lo
    CLRF    right_steps_hi
    CLRF    right_steps_lo
    BCF     port_shadow,LEFT_PULSE_BIT      ;both pulse pins low
    BCF     port_shadow,RIGHT_PULSE_BIT
    MOVF    port_shadow,W
    MOVWF   PORTB                   ;put that on the pins
    BSF     INTCON,GLOBAL_INT_BIT   ;interrupts back on
    RETURN

DoServo:                            ;data byte 0 = 1 on, 0 off (rate_value is the first data byte)
    CALL    InterruptsOff
    BCF     port_shadow,SERVO_BIT   ;assume off
    MOVF    rate_value,F
    BTFSS   STATUS,ZERO_BIT
    BSF     port_shadow,SERVO_BIT   ;not zero: on
    MOVF    port_shadow,W
    MOVWF   PORTB                   ;put it on the pin
    BSF     INTCON,GLOBAL_INT_BIT   ;interrupts back on
    RETURN

DoRate:
    MOVF    rate_value,F            ;look at the new divider value
    BTFSC   STATUS,ZERO_BIT         ;zero is not allowed
    GOTO    BadValue
    MOVF    rate_value,W
    MOVWF   tick_divider            ;new divider (pulse rate = 25000 / N)
    RETURN

; ---- timer mode move: one axis, pulses are made by the interrupt ----
DoMove:
    MOVF    move_axis,W
    XORLW   1
    BTFSC   STATUS,ZERO_BIT
    GOTO    DoRightMove             ;axis 1 is the right motor
    MOVF    move_axis,F
    BTFSS   STATUS,ZERO_BIT
    GOTO    BadValue                ;not axis 0 and not axis 1
    ; left motor
    MOVF    left_steps_hi,W         ;is it still moving?
    IORWF   left_steps_lo,W
    BTFSS   STATUS,ZERO_BIT
    GOTO    BusyErr                 ;yes, refuse
    MOVF    move_delta_hi,W         ;load the signed count
    MOVWF   move_hi
    MOVF    move_delta_lo,W
    MOVWF   move_lo
    CALL    MakeAbs                 ;now move_hi:move_lo = size, move_negative = sign
    MOVF    move_hi,W
    IORWF   move_lo,W
    BTFSS   STATUS,ZERO_BIT         ;size zero?
    GOTO    StartLeftMove
    BSF     left_done,0             ;zero move: report done at once
    RETURN
StartLeftMove:
    CALL    InterruptsOff           ;no interrupts while we set up
    BSF     port_shadow,LEFT_DIR_BIT        ;direction pin high = forward
    BTFSC   move_negative,0
    BCF     port_shadow,LEFT_DIR_BIT        ;negative move: direction low
    MOVF    port_shadow,W
    MOVWF   PORTB                   ;show the direction
    CALL    Settle                  ;wait about 30 us before pulsing
    MOVF    move_hi,W
    MOVWF   left_steps_hi           ;load the pulse count (this starts the move)
    MOVF    move_lo,W
    MOVWF   left_steps_lo
    BSF     INTCON,GLOBAL_INT_BIT   ;interrupts back on
    RETURN

DoRightMove:
    MOVF    right_steps_hi,W        ;is it still moving?
    IORWF   right_steps_lo,W
    BTFSS   STATUS,ZERO_BIT
    GOTO    BusyErr
    MOVF    move_delta_hi,W
    MOVWF   move_hi
    MOVF    move_delta_lo,W
    MOVWF   move_lo
    CALL    MakeAbs
    MOVF    move_hi,W
    IORWF   move_lo,W
    BTFSS   STATUS,ZERO_BIT
    GOTO    StartRightMove
    BSF     right_done,0            ;zero move: report done at once
    RETURN
StartRightMove:
    CALL    InterruptsOff
    BSF     port_shadow,RIGHT_DIR_BIT
    BTFSC   move_negative,0
    BCF     port_shadow,RIGHT_DIR_BIT
    MOVF    port_shadow,W
    MOVWF   PORTB
    CALL    Settle
    MOVF    move_hi,W
    MOVWF   right_steps_hi
    MOVF    move_lo,W
    MOVWF   right_steps_lo
    BSF     INTCON,GLOBAL_INT_BIT
    RETURN

; ---- burst move: both axes, interrupts off, pulses made by a delay loop ----
DoBurstMove:
    MOVF    left_steps_hi,W         ;is a timer mode move still running?
    IORWF   left_steps_lo,W
    IORWF   right_steps_hi,W
    IORWF   right_steps_lo,W
    BTFSS   STATUS,ZERO_BIT
    GOTO    BusyErr                 ;yes, refuse
    MOVF    burst_in_delay_hi,W     ;a delay of zero is not allowed
    IORWF   burst_in_delay_lo,W
    BTFSC   STATUS,ZERO_BIT
    GOTO    BadValue
    MOVF    burst_in_delay_hi,W     ;prepare the delay for the loop form
    MOVWF   delay_hi
    MOVF    burst_in_delay_lo,W     ;(zero flag is set if the low byte is zero)
    MOVWF   delay_lo
    BTFSS   STATUS,ZERO_BIT
    INCF    delay_hi,F              ;low byte not zero: one extra high round
    MOVF    burst_in_left_hi,W      ;left count: signed to size and sign
    MOVWF   move_hi
    MOVF    burst_in_left_lo,W
    MOVWF   move_lo
    CALL    MakeAbs
    MOVF    move_hi,W
    MOVWF   left_total_hi
    MOVF    move_lo,W
    MOVWF   left_total_lo
    MOVF    move_negative,W
    MOVWF   left_negative
    MOVF    burst_in_right_hi,W     ;right count: signed to size and sign
    MOVWF   move_hi
    MOVF    burst_in_right_lo,W
    MOVWF   move_lo
    CALL    MakeAbs
    MOVF    move_hi,W
    MOVWF   right_total_hi
    MOVF    move_lo,W
    MOVWF   right_total_lo
    MOVF    move_negative,W
    MOVWF   right_negative
    MOVF    left_total_hi,W         ;both moves zero?
    IORWF   left_total_lo,W
    IORWF   right_total_hi,W
    IORWF   right_total_lo,W
    BTFSS   STATUS,ZERO_BIT
    GOTO    BurstStart              ;no, go
    BSF     left_done,0             ;nothing to do: report done at once
    BSF     right_done,0
    RETURN

BurstStart:
    CALL    InterruptsOff           ;interrupts stay off for the whole burst
    BSF     port_shadow,LEFT_DIR_BIT        ;left direction forward
    BTFSC   left_negative,0
    BCF     port_shadow,LEFT_DIR_BIT        ;left negative
    BSF     port_shadow,RIGHT_DIR_BIT       ;right direction forward
    BTFSC   right_negative,0
    BCF     port_shadow,RIGHT_DIR_BIT       ;right negative
    BCF     port_shadow,LEFT_PULSE_BIT      ;both pulse pins low
    BCF     port_shadow,RIGHT_PULSE_BIT
    MOVF    port_shadow,W
    MOVWF   PORTB                   ;show the directions
    CALL    Settle                  ;wait about 30 us before pulsing

    ; work out how many pulses both axes share, and how many extra the longer axis needs
    MOVF    left_total_lo,W
    SUBWF   right_total_lo,W        ;W = right low - left low
    MOVWF   extra_lo
    MOVF    left_total_hi,W
    BTFSS   STATUS,CARRY_BIT        ;borrow from the low byte?
    INCF    left_total_hi,W         ;yes, take one more off the high byte
    SUBWF   right_total_hi,W        ;W = right high - left high
    MOVWF   extra_hi
    BTFSS   STATUS,CARRY_BIT        ;carry set = right is bigger or equal
    GOTO    LeftIsLonger
    MOVF    left_total_hi,W         ;right is longer: shared = left count
    MOVWF   shared_hi
    MOVF    left_total_lo,W
    MOVWF   shared_lo
    MOVLW   RIGHT_PULSE_MASK        ;the extra pulses go to the right pulse pin
    MOVWF   extra_pin_mask
    GOTO    CountsReady
LeftIsLonger:
    MOVF    right_total_hi,W        ;left is longer: shared = right count
    MOVWF   shared_hi
    MOVF    right_total_lo,W
    MOVWF   shared_lo
    MOVF    right_total_lo,W
    SUBWF   left_total_lo,W         ;W = left low - right low
    MOVWF   extra_lo
    MOVF    right_total_hi,W
    BTFSS   STATUS,CARRY_BIT
    INCF    right_total_hi,W
    SUBWF   left_total_hi,W         ;W = left high - right high
    MOVWF   extra_hi
    MOVLW   LEFT_PULSE_MASK         ;the extra pulses go to the left pulse pin
    MOVWF   extra_pin_mask

CountsReady:
    MOVF    shared_hi,W             ;phase 1: both axes pulse together
    IORWF   shared_lo,W
    BTFSC   STATUS,ZERO_BIT
    GOTO    BurstExtra              ;nothing shared
    MOVF    port_shadow,W
    IORLW   BOTH_PULSE_MASK         ;both pulse pins high
    MOVWF   pins_high
    MOVF    port_shadow,W
    MOVWF   pins_low                ;both pulse pins low
    MOVF    shared_hi,W
    MOVWF   burst_hi
    MOVF    shared_lo,W
    MOVWF   burst_lo
    CALL    SendPulses

BurstExtra:
    MOVF    extra_hi,W              ;phase 2: only the longer axis
    IORWF   extra_lo,W
    BTFSC   STATUS,ZERO_BIT
    GOTO    BurstEnd                ;no extra pulses
    MOVF    port_shadow,W
    IORWF   extra_pin_mask,W        ;only its pulse pin high
    MOVWF   pins_high
    MOVF    port_shadow,W
    MOVWF   pins_low
    MOVF    extra_hi,W
    MOVWF   burst_hi
    MOVF    extra_lo,W
    MOVWF   burst_lo
    CALL    SendPulses

BurstEnd:
    MOVF    port_shadow,W
    MOVWF   PORTB                   ;pulse pins low
    BSF     left_done,0             ;tell the PC both axes are finished
    BSF     right_done,0
    BSF     INTCON,GLOBAL_INT_BIT   ;interrupts back on
    RETURN

;SendPulses: sends burst_hi:burst_lo pulses by writing pins_high, waiting, writing pins_low, waiting
SendPulses:
    MOVF    burst_hi,W
    MOVWF   loop_hi
    MOVF    burst_lo,W              ;(zero flag is set if the low byte is zero)
    MOVWF   loop_lo
    BTFSS   STATUS,ZERO_BIT
    INCF    loop_hi,F               ;low byte not zero: one extra high round
PulseLoop:
    MOVF    pins_high,W
    MOVWF   PORTB                   ;pulse pin(s) high
    CALL    WaitHalfPulse
    MOVF    pins_low,W
    MOVWF   PORTB                   ;pulse pin(s) low
    CALL    WaitHalfPulse
    DECFSZ  loop_lo,F               ;one pulse done
    GOTO    PulseLoop
    DECFSZ  loop_hi,F
    GOTO    PulseLoop
    RETURN

;WaitHalfPulse: about 3 x n + 9 cycles, where n is the delay from the burst packet
WaitHalfPulse:
    MOVF    delay_lo,W
    MOVWF   wait_lo
    MOVF    delay_hi,W
    MOVWF   wait_hi
WaitLoop:
    DECFSZ  wait_lo,F
    GOTO    WaitLoop
    DECFSZ  wait_hi,F
    GOTO    WaitLoop
    RETURN

; HELPERS
;InterruptsOff: turns interrupts off and makes sure it stuck
InterruptsOff:
    BCF     INTCON,GLOBAL_INT_BIT   ;ask for interrupts off
    BTFSC   INTCON,GLOBAL_INT_BIT   ;did it stick? (an interrupt can sneak in)
    GOTO    InterruptsOff           ;no, try again
    RETURN

;MakeAbs: turns the signed count in move_hi:move_lo into a size (same registers) and a sign
MakeAbs:
    CLRF    move_negative           ;assume positive
    BTFSS   move_hi,SIGN_BIT        ;top bit set means negative
    RETURN
    MOVLW   1
    MOVWF   move_negative           ;remember it is negative
    COMF    move_hi,F               ;flip all bits
    COMF    move_lo,F
    INCF    move_lo,F               ;add one
    BTFSC   STATUS,ZERO_BIT         ;low byte rolled over?
    INCF    move_hi,F               ;carry into the high byte
    RETURN

;Settle: about 30 us so the drive sees the direction before the first pulse
Settle:
    MOVLW   SETTLE_LOOPS
    MOVWF   settle_count
SettleLoop:
    DECFSZ  settle_count,F
    GOTO    SettleLoop
    RETURN

; REPLIES
;ServiceReply: builds the next reply packet when the last one has finished sending
ServiceReply:
    MOVF    tx_length,W
    SUBWF   tx_count,W
    BTFSS   STATUS,CARRY_BIT        ;still sending?
    RETURN                          ;yes, wait
    MOVF    pending_reply,W
    BTFSC   STATUS,ZERO_BIT         ;no identity or error waiting?
    GOTO    CheckDone               ;then look for finished moves
    XORLW   REPLY_ID
    BTFSC   STATUS,ZERO_BIT
    GOTO    BuildId
    MOVF    pending_reply,W
    XORLW   REPLY_BAD_VALUE
    BTFSC   STATUS,ZERO_BIT
    GOTO    BuildBadValue
    MOVF    pending_reply,W
    XORLW   REPLY_FRAMING
    BTFSC   STATUS,ZERO_BIT
    GOTO    BuildFraming
    MOVF    pending_reply,W
    XORLW   REPLY_OVERRUN
    BTFSC   STATUS,ZERO_BIT
    GOTO    BuildOverrun
    GOTO    BuildBusy               ;must be busy

CheckDone:
    MOVF    left_done,F             ;left axis finished?
    BTFSS   STATUS,ZERO_BIT
    GOTO    BuildDoneLeft
    MOVF    right_done,F            ;right axis finished?
    BTFSS   STATUS,ZERO_BIT
    GOTO    BuildDoneRight
    RETURN                          ;nothing to say

BuildId:                            ;24 49 02 33 75
    MOVLW   PACKET_START
    MOVWF   tx_byte0
    MOVLW   CMD_IDENTIFY
    MOVWF   tx_byte1
    MOVLW   2
    MOVWF   tx_byte2
    MOVLW   ID_BYTE_A
    MOVWF   tx_byte3
    MOVLW   ID_BYTE_B
    MOVWF   tx_byte4
    MOVLW   5
    GOTO    FinishBuild

BuildDoneLeft:                      ;24 44 01 00
    CLRF    left_done
    CLRF    tx_byte3                ;axis 0
    GOTO    BuildDoneCommon
BuildDoneRight:                     ;24 44 01 01
    CLRF    right_done
    MOVLW   1
    MOVWF   tx_byte3                ;axis 1
BuildDoneCommon:
    MOVLW   PACKET_START
    MOVWF   tx_byte0
    MOVLW   REPLY_DONE_LETTER
    MOVWF   tx_byte1
    MOVLW   1
    MOVWF   tx_byte2
    MOVLW   4
    GOTO    FinishBuild

BuildBadValue:                      ;24 45 02 06 02
    MOVLW   6
    MOVWF   tx_byte3
    MOVLW   2
    MOVWF   tx_byte4
    GOTO    BuildErrorCommon
BuildBusy:                          ;24 45 02 06 01
    MOVLW   6
    MOVWF   tx_byte3
    MOVLW   1
    MOVWF   tx_byte4
    GOTO    BuildErrorCommon
BuildFraming:                       ;24 45 02 01 00
    MOVLW   1
    MOVWF   tx_byte3
    CLRF    tx_byte4
    GOTO    BuildErrorCommon
BuildOverrun:                       ;24 45 02 02 00
    MOVLW   2
    MOVWF   tx_byte3
    CLRF    tx_byte4
BuildErrorCommon:
    MOVLW   PACKET_START
    MOVWF   tx_byte0
    MOVLW   REPLY_ERROR_LETTER
    MOVWF   tx_byte1
    MOVLW   2
    MOVWF   tx_byte2
    MOVLW   5
FinishBuild:
    MOVWF   tx_length               ;how many bytes to send
    CLRF    tx_count                ;none sent yet
    CLRF    pending_reply           ;this reply is now being sent
    RETURN

;ServiceTx: send the next reply byte when the transmitter is free
ServiceTx:
    MOVF    tx_length,W
    SUBWF   tx_count,W
    BTFSC   STATUS,CARRY_BIT        ;all sent?
    RETURN
    BTFSS   PIR1,TX_READY_BIT       ;transmitter free?
    RETURN                          ;no, try later
    MOVLW   tx_byte0
    ADDWF   tx_count,W              ;address of the next byte
    MOVWF   FSR
    MOVF    INDF,W                  ;read it
    MOVWF   TXREG                   ;send it
    INCF    tx_count,F
    RETURN

; INTERRUPT (timer mode pulses)
; Runs every 20 us (50 kHz). The divider lets only every Nth tick through.
; Each tick that gets through flips a pulse pin: high on one, low on the next.
; One pulse = one count taken off on the falling edge, so pulse rate = 25000 / N.
InterruptHandler:
    MOVWF   SAVED_W                 ;save W
    SWAPF   STATUS,W
    MOVWF   SAVED_STATUS            ;save STATUS
    BANKSEL PIR1                    ;bank 0
    BTFSS   PIR1,TIMER2_FLAG_BIT    ;was it the Timer2 tick?
    GOTO    InterruptExit
    BCF     PIR1,TIMER2_FLAG_BIT    ;clear the flag

    DECFSZ  tick_countdown,F        ;count the divider down, skip the next line at zero
    GOTO    InterruptExit           ;not time to act yet
    MOVF    tick_divider,W          ;time to act: reload the divider
    MOVWF   tick_countdown

    MOVF    left_steps_hi,W         ;---- left axis ----
    IORWF   left_steps_lo,W
    BTFSC   STATUS,ZERO_BIT         ;nothing left to send?
    GOTO    RightStep
    BTFSS   port_shadow,LEFT_PULSE_BIT  ;pulse pin low?
    GOTO    LeftPulseRise               ;yes, raise it
    BCF     port_shadow,LEFT_PULSE_BIT  ;pulse pin high, so end the pulse
    MOVF    left_steps_lo,F
    BTFSC   STATUS,ZERO_BIT         ;low byte zero?
    DECF    left_steps_hi,F         ;borrow from the high byte
    DECF    left_steps_lo,F         ;one pulse done
    MOVF    left_steps_hi,W
    IORWF   left_steps_lo,W
    BTFSC   STATUS,ZERO_BIT         ;was that the last one?
    BSF     left_done,0             ;tell the main loop
    GOTO    RightStep
LeftPulseRise:
    BSF     port_shadow,LEFT_PULSE_BIT  ;start a pulse

RightStep:
    MOVF    right_steps_hi,W        ;---- right axis ----
    IORWF   right_steps_lo,W
    BTFSC   STATUS,ZERO_BIT
    GOTO    PortOut
    BTFSS   port_shadow,RIGHT_PULSE_BIT
    GOTO    RightPulseRise
    BCF     port_shadow,RIGHT_PULSE_BIT
    MOVF    right_steps_lo,F
    BTFSC   STATUS,ZERO_BIT
    DECF    right_steps_hi,F
    DECF    right_steps_lo,F
    MOVF    right_steps_hi,W
    IORWF   right_steps_lo,W
    BTFSC   STATUS,ZERO_BIT
    BSF     right_done,0
    GOTO    PortOut
RightPulseRise:
    BSF     port_shadow,RIGHT_PULSE_BIT

PortOut:
    MOVF    port_shadow,W
    MOVWF   PORTB                   ;one write puts all four pins out
InterruptExit:
    SWAPF   SAVED_STATUS,W
    MOVWF   STATUS                  ;restore STATUS
    SWAPF   SAVED_W,F
    SWAPF   SAVED_W,W               ;restore W
    RETFIE

    END