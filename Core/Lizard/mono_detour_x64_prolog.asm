; Mono x64: callers may pass implicit context in R10/R11. C runtime attach (GetProcAddress etc.)
; clobbers all volatile regs — save/restore around LizardMonoPinExecutingThreadForDetour.

.code

EXTERN LizardMonoPinExecutingThreadForDetour:PROC

PUBLIC LizardMonoX64DetourPrelude
LizardMonoX64DetourPrelude PROC
    sub     rsp, 8            ; align RSP to 16 after return address (8 mod 16 -> 0 mod 16)
    push    r10
    push    r11
    sub     rsp, 20h          ; shadow for x64 callee
    call    LizardMonoPinExecutingThreadForDetour
    add     rsp, 20h
    pop     r11
    pop     r10
    add     rsp, 8
    ret
LizardMonoX64DetourPrelude ENDP

end
