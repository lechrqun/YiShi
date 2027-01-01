import ctypes as c, ctypes.wintypes as w, os, sys, subprocess as sp, uuid
u=c.WinDLL("user32",use_last_error=True)
k=c.WinDLL("kernel32",use_last_error=True)
class SI(c.Structure):
    _fields_=[("size",w.DWORD),("r",w.LPWSTR),("desktop",w.LPWSTR),("title",w.LPWSTR),("nums",w.DWORD*8),("show",w.WORD),("res",w.WORD),("res2",c.c_void_p),("stdin",w.HANDLE),("stdout",w.HANDLE),("stderr",w.HANDLE)]
class PI(c.Structure):
    _fields_=[("process",w.HANDLE),("thread",w.HANDLE),("pid",w.DWORD),("tid",w.DWORD)]
u.CreateDesktopW.restype=w.HANDLE
ds="YishiProof_"+uuid.uuid4().hex
desk=u.CreateDesktopW(ds,None,None,0,0x01ff,None)
if not desk: raise c.WinError(c.get_last_error())
try:
    si=SI();si.size=c.sizeof(SI);si.desktop=ds
    pi=PI()
    binary=os.path.abspath(sys.argv[1])
    args=c.create_unicode_buffer(sp.list2cmdline([binary]+sys.argv[2:]))
    if not k.CreateProcessW(binary,args,None,None,False,0x08000000,None,os.path.dirname(binary),c.byref(si),c.byref(pi)):raise c.WinError(c.get_last_error())
    p=w.HANDLE(pi.process)
    if k.WaitForSingleObject(p,18000000)!=0:
        k.TerminateProcess(p,65)
        raise TimeoutError("proof timed out")
    code=w.DWORD()
    k.GetExitCodeProcess(p,c.byref(code))
    k.CloseHandle(w.HANDLE(pi.thread));k.CloseHandle(p)
    print("Exited",code.value);sys.exit(code.value)
finally:
    u.CloseDesktop(w.HANDLE(desk))

