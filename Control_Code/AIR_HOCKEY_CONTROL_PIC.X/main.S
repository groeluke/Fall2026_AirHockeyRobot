    ; Luke Groesbeck
    ; RCET 5th Semester Project - Air Hockey Robot
    ; PIC16F883: UART in, step and direction pulses out for two servo drives
    ; Linker code = -Wl,-presetVect=0000h,-pisrVect=0004h,-pcode=0008h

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

W_TEMP          EQU 0x70        ;W saved during the ISR (common RAM)
STATUS_TEMP     EQU 0x71        ;STATUS saved during the ISR (common RAM)

;bank 0 RAM
tx_data0        EQU 0x20        ;reply byte 0
tx_data1        EQU 0x21        ;reply byte 1
tx_data2        EQU 0x22        ;reply byte 2
tx_data3        EQU 0x23        ;reply byte 3
tx_data4        EQU 0x24        ;reply byte 4
tx_data5        EQU 0x25        ;reply byte 5
rx_byte         EQU 0x26        ;latest received byte
rx_state        EQU 0x27        ;0 wait '$', 1 command, 2 length, 3 data bytes
rx_command      EQU 0x28        ;'I' 0x49, 'M' 0x4D, 'R' 0x52, 'X' 0x58
rx_len          EQU 0x29        ;payload length from the packet
rx_count        EQU 0x2A        ;payload bytes received so far
rx_buf0         EQU 0x2B        ;payload byte 0 (axis, or rate value)
rx_buf1         EQU 0x2C        ;payload byte 1 (delta high)
rx_buf2         EQU 0x2D        ;payload byte 2 (delta low)
reply_pending   EQU 0x2E        ;0 none, 1 ID, 3 bad value, 4 framing, 5 overrun, 6 busy
tx_length       EQU 0x2F        ;bytes in the reply packet
tx_count        EQU 0x30        ;bytes already sent
c0h             EQU 0x31        ;axis 0 pulses left, high byte
c0l             EQU 0x32        ;axis 0 pulses left, low byte
c1h             EQU 0x33        ;axis 1 pulses left, high byte
c1l             EQU 0x34        ;axis 1 pulses left, low byte
pb              EQU 0x35        ;copy of PORTB (bit0 X pulse, bit1 X dir, bit2 Y pulse, bit3 Y dir)
done0           EQU 0x36        ;bit0 = 1 when axis 0 finished a move
done1           EQU 0x37        ;bit0 = 1 when axis 1 finished a move
mv_h            EQU 0x38        ;move size (absolute), high byte
mv_l            EQU 0x39        ;move size (absolute), low byte
mv_neg          EQU 0x3A        ;bit0 = 1 if the move was negative
mv_tmp          EQU 0x3B        ;counter for the short delay
divcnt          EQU 0x3C        ;speed divider: counts fast ticks down to zero
divrel          EQU 0x3D        ;speed divider reload value N (1 to 255)

; Packets ('$' 0x24, 'I' 0x49, 'M' 0x4D, 'R' 0x52, 'X' 0x58, 'D' 0x44, 'E' 0x45)
; ID request   24 49 00                  reply 24 49 02 33 75
; Move         24 4D 03 AXIS DH DL       reply 24 44 01 AXIS when finished
; Set rate     24 52 01 N                N = 1..255, pulse rate = 25000/N Hz
; Stop         24 58 00                  no reply
; Errors       24 45 02 06 01 busy, 24 45 02 06 02 bad value,
;              24 45 02 01 00 framing, 24 45 02 02 00 overrun
; Pins: RB0 X pulse, RB1 X direction, RB2 Y pulse, RB3 Y direction
; Serial: about 115200 baud (113636 with the 20 MHz crystal), 8N1

PSECT resetVect,class=CODE,delta=2
ResetVector:
    GOTO Setup                  ;start here after reset

PSECT isrVect,class=CODE,delta=2
InterruptVector:
    GOTO    IsrHandler          ;jump to the interrupt code

PSECT code,class=CODE,delta=2

Setup:
    BANKSEL ANSEL               ;bank 3
    CLRF    ANSEL               ;all PORTA pins digital
    CLRF    ANSELH              ;all PORTB pins digital
    CLRF    BAUDCTL             ;8-bit baud generator
    BANKSEL TXSTA               ;bank 1
    MOVLW   0b00100100          ;transmitter on, high-speed baud
    MOVWF   TXSTA               ;write it
    MOVLW   10                  ;113636 baud at 20 MHz (1.4% off 115200)
    MOVWF   SPBRG               ;write it
    MOVLW   24                  ;Timer2 period: 5 MHz / 4 / 25 = 50 kHz fast tick
    MOVWF   PR2                 ;write it
    BSF     TRISC,6             ;TX pin (UART needs the bit set)
    BSF     TRISC,7             ;RX pin
    CLRF    TRISB               ;PORTB all outputs (pulses and directions)
    MOVLW   0b00000010          ;enable only the Timer2 interrupt
    MOVWF   PIE1                ;write it
    BANKSEL RCSTA               ;back to bank 0
    MOVLW   0b10010000          ;serial port on, continuous receive
    MOVWF   RCSTA               ;write it
    CLRF    pb                  ;all outputs low
    CLRF    PORTB               ;put that on the pins
    CLRF    rx_state            ;parser waits for '$'
    CLRF    reply_pending       ;no reply waiting
    CLRF    tx_length           ;nothing to send
    CLRF    tx_count            ;nothing sent
    CLRF    c0h                 ;axis 0 idle
    CLRF    c0l
    CLRF    c1h                 ;axis 1 idle
    CLRF    c1l
    CLRF    done0               ;no finished move
    CLRF    done1               ;no finished move
    MOVLW   50                  ;slow start: 25000 / 50 = about 500 pulses per second
    MOVWF   divrel              ;speed divider reload value
    MOVLW   1
    MOVWF   divcnt              ;first tick reloads the divider
    MOVLW   0b00000101          ;Timer2 on, prescaler 1:4, postscaler 1:1
    MOVWF   T2CON               ;write it
    BCF     PIR1,1              ;clear the Timer2 flag
    BSF     INTCON,6            ;allow peripheral interrupts
    BSF     INTCON,7            ;global interrupts on

Main:
    CALL    ServiceRx           ;look at received bytes
    CALL    ServiceReply        ;build a reply if one is waiting
    CALL    ServiceTx           ;send the next reply byte
    GOTO    Main                ;repeat forever

;ServiceRx: check for UART errors, then pass a received byte to the parser
ServiceRx:
    BTFSC   RCSTA,1             ;overrun error?
    GOTO    RxOverrun           ;yes, deal with it
    BTFSS   PIR1,5              ;RCIF = a byte arrived
    RETURN                      ;nothing arrived
    BTFSC   RCSTA,2             ;framing error?
    GOTO    RxFraming           ;yes, deal with it
    MOVF    RCREG,W             ;read the byte (clears RCIF)
    MOVWF   rx_byte             ;keep it
    CALL    ParseRxByte         ;let the parser use it
    RETURN

RxOverrun:
    BCF     RCSTA,4             ;receiver off clears the overrun
    BSF     RCSTA,4             ;receiver back on
RxFlush:
    BTFSS   PIR1,5              ;any bytes left?
    GOTO    RxOverrunDone       ;no
    MOVF    RCREG,W             ;throw one away
    GOTO    RxFlush             ;check again
RxOverrunDone:
    MOVLW   5                   ;reply code 5 = overrun
    GOTO    QueueError

RxFraming:
    MOVF    RCREG,W             ;read the bad byte (clears the flag)
    MOVLW   4                   ;reply code 4 = framing
QueueError:
    MOVWF   reply_pending       ;remember which error to report
    CLRF    rx_state            ;drop any half-built packet
    RETURN

;ParseRxByte: one received byte moves the packet parser along
ParseRxByte:
    MOVF    rx_state,W          ;get the state
    BTFSC   STATUS,2            ;state 0?
    GOTO    StateStart
    MOVF    rx_state,W
    XORLW   1                   ;state 1?
    BTFSC   STATUS,2
    GOTO    StateCommand
    MOVF    rx_state,W
    XORLW   2                   ;state 2?
    BTFSC   STATUS,2
    GOTO    StateLength
    MOVF    rx_state,W
    XORLW   3                   ;state 3?
    BTFSC   STATUS,2
    GOTO    StateData
    CLRF    rx_state            ;unknown state, start over
    RETURN

StateStart:
    MOVF    rx_byte,W           ;get the byte
    XORLW   0x24                ;is it '$'?
    BTFSS   STATUS,2
    RETURN                      ;no, keep waiting
    MOVLW   1                   ;yes, next is the command
    MOVWF   rx_state
    RETURN

StateCommand:
    MOVF    rx_byte,W
    MOVWF   rx_command          ;save the command letter
    XORLW   0x49                ;'I'?
    BTFSC   STATUS,2
    GOTO    CmdOk
    MOVF    rx_command,W
    XORLW   0x4D                ;'M'?
    BTFSC   STATUS,2
    GOTO    CmdOk
    MOVF    rx_command,W
    XORLW   0x52                ;'R'?
    BTFSC   STATUS,2
    GOTO    CmdOk
    MOVF    rx_command,W
    XORLW   0x58                ;'X'?
    BTFSS   STATUS,2
    GOTO    ResetParser         ;unknown command, start over
CmdOk:
    MOVLW   2                   ;next is the length
    MOVWF   rx_state
    RETURN

StateLength:
    MOVF    rx_byte,W
    MOVWF   rx_len              ;save the length
    MOVF    rx_command,W
    XORLW   0x4D                ;move needs length 3
    BTFSC   STATUS,2
    GOTO    LenCheck3
    MOVF    rx_command,W
    XORLW   0x52                ;rate needs length 1
    BTFSC   STATUS,2
    GOTO    LenCheck1
    MOVF    rx_len,F            ;'I' and 'X' need length 0
    BTFSS   STATUS,2
    GOTO    ResetParser         ;wrong length
    GOTO    Dispatch            ;no payload, run it now
LenCheck3:
    MOVF    rx_len,W
    XORLW   3
    BTFSS   STATUS,2
    GOTO    ResetParser         ;wrong length
    GOTO    StartData
LenCheck1:
    MOVF    rx_len,W
    XORLW   1
    BTFSS   STATUS,2
    GOTO    ResetParser         ;wrong length
StartData:
    CLRF    rx_count            ;no payload bytes yet
    MOVLW   3                   ;next bytes are payload
    MOVWF   rx_state
    RETURN

StateData:
    MOVLW   rx_buf0             ;start of the payload buffer
    ADDWF   rx_count,W          ;add how many we have
    MOVWF   FSR                 ;point at the next slot
    MOVF    rx_byte,W
    MOVWF   INDF                ;store the byte
    INCF    rx_count,F          ;one more byte
    MOVF    rx_len,W
    XORWF   rx_count,W          ;zero when all arrived
    BTFSS   STATUS,2
    RETURN                      ;still waiting for more

Dispatch:                       ;a whole packet has arrived
    CLRF    rx_state            ;ready for the next packet
    MOVF    rx_command,W
    XORLW   0x49                ;'I'?
    BTFSC   STATUS,2
    GOTO    DoId
    MOVF    rx_command,W
    XORLW   0x58                ;'X'?
    BTFSC   STATUS,2
    GOTO    DoStop
    MOVF    rx_command,W
    XORLW   0x52                ;'R'?
    BTFSC   STATUS,2
    GOTO    DoRate
    GOTO    DoMove              ;must be 'M'

ResetParser:
    CLRF    rx_state
    RETURN

DoId:
    MOVF    reply_pending,F     ;is a reply already waiting?
    BTFSS   STATUS,2
    RETURN                      ;yes, ignore
    MOVLW   1                   ;queue the ID reply
    MOVWF   reply_pending
    RETURN

BadValue:
    MOVF    reply_pending,F
    BTFSS   STATUS,2
    RETURN
    MOVLW   3                   ;queue the bad-value error
    MOVWF   reply_pending
    RETURN

BusyErr:
    MOVF    reply_pending,F
    BTFSS   STATUS,2
    RETURN
    MOVLW   6                   ;queue the busy error
    MOVWF   reply_pending
    RETURN

DoStop:
    BCF     INTCON,7            ;interrupts off
    BTFSC   INTCON,7            ;make sure they are off
    GOTO    $-2
    CLRF    c0h                 ;forget all pulses left
    CLRF    c0l
    CLRF    c1h
    CLRF    c1l
    BCF     pb,0                ;both pulse pins low
    BCF     pb,2
    MOVF    pb,W
    MOVWF   PORTB               ;put that on the pins
    BSF     INTCON,7            ;interrupts back on
    RETURN

DoRate:
    MOVF    rx_buf0,F           ;look at the new divider value
    BTFSC   STATUS,2            ;zero is not allowed
    GOTO    BadValue            ;refuse it
    MOVF    rx_buf0,W
    MOVWF   divrel              ;new divider reload value (pulse rate = 25000 / N)
    RETURN

DoMove:
    MOVF    rx_buf0,W           ;axis number
    XORLW   1
    BTFSC   STATUS,2
    GOTO    MoveAxis1           ;axis 1
    MOVF    rx_buf0,F
    BTFSS   STATUS,2
    GOTO    BadValue            ;not 0 and not 1
    MOVF    c0h,W               ;axis 0: is it still moving?
    IORWF   c0l,W
    BTFSS   STATUS,2
    GOTO    BusyErr             ;yes, refuse
    CALL    MakeAbs             ;mv_h:mv_l = size, mv_neg = sign
    MOVF    mv_h,W
    IORWF   mv_l,W
    BTFSS   STATUS,2            ;size zero?
    GOTO    Move0Go
    BSF     done0,0             ;zero move: report done at once
    RETURN
Move0Go:
    BCF     INTCON,7            ;interrupts off while we set up
    BTFSC   INTCON,7
    GOTO    $-2
    BSF     pb,1                ;direction pin high = forward
    BTFSC   mv_neg,0
    BCF     pb,1                ;negative move: direction low
    MOVF    pb,W
    MOVWF   PORTB               ;show the direction
    CALL    Settle              ;wait about 30 us before pulsing
    MOVF    mv_h,W
    MOVWF   c0h                 ;load the pulse count (starts the move)
    MOVF    mv_l,W
    MOVWF   c0l
    BSF     INTCON,7            ;interrupts back on
    RETURN

MoveAxis1:
    MOVF    c1h,W               ;axis 1: is it still moving?
    IORWF   c1l,W
    BTFSS   STATUS,2
    GOTO    BusyErr
    CALL    MakeAbs
    MOVF    mv_h,W
    IORWF   mv_l,W
    BTFSS   STATUS,2
    GOTO    Move1Go
    BSF     done1,0             ;zero move: report done at once
    RETURN
Move1Go:
    BCF     INTCON,7
    BTFSC   INTCON,7
    GOTO    $-2
    BSF     pb,3                ;direction pin high = forward
    BTFSC   mv_neg,0
    BCF     pb,3                ;negative move: direction low
    MOVF    pb,W
    MOVWF   PORTB
    CALL    Settle
    MOVF    mv_h,W
    MOVWF   c1h
    MOVF    mv_l,W
    MOVWF   c1l
    BSF     INTCON,7
    RETURN

;MakeAbs: turns the signed delta in rx_buf1:rx_buf2 into a size and a sign
MakeAbs:
    MOVF    rx_buf1,W
    MOVWF   mv_h                ;copy high byte
    MOVF    rx_buf2,W
    MOVWF   mv_l                ;copy low byte
    CLRF    mv_neg              ;assume positive
    BTFSS   mv_h,7              ;top bit set means negative
    RETURN
    MOVLW   1
    MOVWF   mv_neg              ;remember it is negative
    COMF    mv_h,F              ;flip all bits
    COMF    mv_l,F
    INCF    mv_l,F              ;add one
    BTFSC   STATUS,2            ;low byte rolled over?
    INCF    mv_h,F              ;carry into the high byte
    RETURN

;Settle: about 30 us so the drive sees the direction before the first pulse
Settle:
    MOVLW   50                  ;about 30 us at 20 MHz
    MOVWF   mv_tmp
SettleLoop:
    DECFSZ  mv_tmp,F
    GOTO    SettleLoop
    RETURN

;ServiceReply: builds the next reply packet when the last one has finished sending
ServiceReply:
    MOVF    tx_length,W
    SUBWF   tx_count,W
    BTFSS   STATUS,0            ;still sending?
    RETURN                      ;yes, wait
    MOVF    reply_pending,W
    BTFSC   STATUS,2            ;no error or ID waiting?
    GOTO    CheckDone           ;then look for finished moves
    XORLW   1
    BTFSC   STATUS,2
    GOTO    BuildId
    MOVF    reply_pending,W
    XORLW   3
    BTFSC   STATUS,2
    GOTO    BuildBadValue
    MOVF    reply_pending,W
    XORLW   4
    BTFSC   STATUS,2
    GOTO    BuildFraming
    MOVF    reply_pending,W
    XORLW   5
    BTFSC   STATUS,2
    GOTO    BuildOverrun
    GOTO    BuildBusy           ;must be 6

CheckDone:
    MOVF    done0,F             ;axis 0 finished?
    BTFSS   STATUS,2
    GOTO    BuildDone0
    MOVF    done1,F             ;axis 1 finished?
    BTFSS   STATUS,2
    GOTO    BuildDone1
    RETURN                      ;nothing to say

BuildId:                        ;24 49 02 33 75
    MOVLW   0x24
    MOVWF   tx_data0
    MOVLW   0x49
    MOVWF   tx_data1
    MOVLW   0x02
    MOVWF   tx_data2
    MOVLW   0x33
    MOVWF   tx_data3
    MOVLW   0x75
    MOVWF   tx_data4
    MOVLW   5
    GOTO    FinishBuild

BuildDone0:                     ;24 44 01 00
    CLRF    done0
    CLRF    tx_data3            ;axis 0
    GOTO    BuildDoneCommon
BuildDone1:                     ;24 44 01 01
    CLRF    done1
    MOVLW   1
    MOVWF   tx_data3            ;axis 1
BuildDoneCommon:
    MOVLW   0x24
    MOVWF   tx_data0
    MOVLW   0x44
    MOVWF   tx_data1
    MOVLW   0x01
    MOVWF   tx_data2
    MOVLW   4
    GOTO    FinishBuild

BuildBadValue:                  ;24 45 02 06 02
    MOVLW   0x06
    MOVWF   tx_data3
    MOVLW   0x02
    MOVWF   tx_data4
    GOTO    BuildErrCommon
BuildBusy:                      ;24 45 02 06 01
    MOVLW   0x06
    MOVWF   tx_data3
    MOVLW   0x01
    MOVWF   tx_data4
    GOTO    BuildErrCommon
BuildFraming:                   ;24 45 02 01 00
    MOVLW   0x01
    MOVWF   tx_data3
    CLRF    tx_data4
    GOTO    BuildErrCommon
BuildOverrun:                   ;24 45 02 02 00
    MOVLW   0x02
    MOVWF   tx_data3
    CLRF    tx_data4
BuildErrCommon:
    MOVLW   0x24
    MOVWF   tx_data0
    MOVLW   0x45
    MOVWF   tx_data1
    MOVLW   0x02
    MOVWF   tx_data2
    MOVLW   5
FinishBuild:
    MOVWF   tx_length           ;how many bytes to send
    CLRF    tx_count            ;none sent yet
    CLRF    reply_pending       ;this reply is now being sent
    RETURN

;ServiceTx: send the next reply byte when the transmitter is free
ServiceTx:
    MOVF    tx_length,W
    SUBWF   tx_count,W
    BTFSC   STATUS,0            ;all sent?
    RETURN
    BTFSS   PIR1,4              ;transmitter empty?
    RETURN                      ;no, try later
    MOVLW   tx_data0
    ADDWF   tx_count,W          ;address of the next byte
    MOVWF   FSR
    MOVF    INDF,W              ;read it
    MOVWF   TXREG               ;send it
    INCF    tx_count,F
    RETURN

;Interrupt: runs every 20 us (50 kHz). A divider (divrel) lets only every Nth tick through.
;Each tick that gets through flips a pulse pin: high on one, low on the next.
;One pulse = one count taken off on the falling edge, so pulse rate = 25000 / N.
IsrHandler:
    MOVWF   W_TEMP              ;save W
    SWAPF   STATUS,W
    MOVWF   STATUS_TEMP         ;save STATUS
    BANKSEL PIR1                ;bank 0
    BTFSS   PIR1,1              ;Timer2 tick?
    GOTO    IsrExit
    BCF     PIR1,1              ;clear the flag

    DECFSZ  divcnt,F            ;count the divider down, skip the next line at zero
    GOTO    IsrExit             ;not time to act yet
    MOVF    divrel,W            ;time to act: reload the divider
    MOVWF   divcnt

    MOVF    c0h,W               ;---- axis 0 ----
    IORWF   c0l,W
    BTFSC   STATUS,2            ;nothing left to send?
    GOTO    Axis1Step
    BTFSS   pb,0                ;pulse pin low?
    GOTO    A0Rise              ;yes, raise it
    BCF     pb,0                ;pulse pin high, so end the pulse
    MOVF    c0l,F
    BTFSC   STATUS,2            ;low byte zero?
    DECF    c0h,F               ;borrow from the high byte
    DECF    c0l,F               ;one pulse done
    MOVF    c0h,W
    IORWF   c0l,W
    BTFSC   STATUS,2            ;was that the last one?
    BSF     done0,0             ;tell the main loop
    GOTO    Axis1Step
A0Rise:
    BSF     pb,0                ;start a pulse

Axis1Step:
    MOVF    c1h,W               ;---- axis 1 ----
    IORWF   c1l,W
    BTFSC   STATUS,2
    GOTO    PortOut
    BTFSS   pb,2
    GOTO    A1Rise
    BCF     pb,2
    MOVF    c1l,F
    BTFSC   STATUS,2
    DECF    c1h,F
    DECF    c1l,F
    MOVF    c1h,W
    IORWF   c1l,W
    BTFSC   STATUS,2
    BSF     done1,0
    GOTO    PortOut
A1Rise:
    BSF     pb,2

PortOut:
    MOVF    pb,W
    MOVWF   PORTB               ;one write puts all four pins out
IsrExit:
    SWAPF   STATUS_TEMP,W
    MOVWF   STATUS              ;restore STATUS
    SWAPF   W_TEMP,F
    SWAPF   W_TEMP,W            ;restore W
    RETFIE

    END