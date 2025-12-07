#Requires AutoHotkey v2.0.0+
;==============================================================
; commandLineToArgvW — Wrapper for shellapi.h CommandLineToArgvW
;
; GitHub: https://github.com/SevenKeyboard/command-line-to-argv-w
; Author: SevenKeyboard Ltd. (2025)
; License: The Unlicense
;
; Documentation / References:
;   CommandLineToArgvW function (shellapi.h):
;     https://learn.microsoft.com/en-us/windows/win32/api/shellapi/nf-shellapi-commandlinetoargvw
;==============================================================
commandLineToArgvW(cmdLine := "")    {
    args := []
    if (pArgs:=dllCall("Shell32.dll\CommandLineToArgvW", "WStr",cmdLine, "Ptr*",&nArgs:=0, "Ptr"))    {
        loop nArgs
            args.push(strGet(numGet((A_Index-1)*A_PtrSize+pArgs,"Ptr"),"UTF-16"))
        dllCall("Kernel32.dll\LocalFree", "Ptr",pArgs)
    }
    return args
}