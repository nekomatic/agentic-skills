* Minimal original .x68 annotation template demonstrating:
* - Parenthesized absolute size suffixes: (Expr).W / (Expr).L
* - Symbolic ROM resolution: ROM_BASE_ADDR+<Offset>
* - Anchor + Offset naming taxonomy
* - Non-POI banner comments ('; -----')

; --------------------------------------------------------------------------
; Function:   Func_Example_ValidateFrame (ROM_BASE_ADDR+$0120)
; Inferred C: uint16_t Func_Example_ValidateFrame(uint8_t *buf, uint16_t len)
; Devices:    None (pure buffer checksum helper)
; Returns:    D0.W = 1 if valid, 0 if invalid
; --------------------------------------------------------------------------
Func_Example_ValidateFrame:
	LINK.W	A6,#-4
	MOVEA.L	8(A6),A0                ; Arg 1: buffer base pointer
	MOVE.W	12(A6),D0               ; Arg 2: frame length in bytes
	CMPI.W	#4,D0                   ; Minimum header+checksum length?
	BCS.S	.invalid                ; Unsigned < 4 -> reject frame
	MOVEQ	#1,D0
	UNLK	A6
	RTS
.invalid:
	MOVEQ	#0,D0
	UNLK	A6
	RTS
