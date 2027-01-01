// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.IO;
using System.Runtime.InteropServices;

// Build-time only. The installed program never needs a shader compiler,
// writable cache, external script or DirectX SDK.
public static class YiShiShaderBuild {
    [DllImport("d3dcompiler_47.dll",ExactSpelling=true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    static extern int D3DCompile(byte[] source,UIntPtr length,string name,IntPtr macros,IntPtr include,
        string entry,string target,uint flags,uint effect,out IntPtr result,out IntPtr errors);
    delegate IntPtr Pointer(IntPtr self);
    delegate UIntPtr BlobSize(IntPtr self);
    static T Entry<T>(IntPtr self,int slot) where T:class {
        var p=Marshal.ReadIntPtr(Marshal.ReadIntPtr(self),slot*IntPtr.Size);
        return (T)(object)Marshal.GetDelegateForFunctionPointer(p,typeof(T));
    }
    public static void Compile(string src,string entry,string output){
        IntPtr program=IntPtr.Zero,errors=IntPtr.Zero;
        try{
            var bytes=File.ReadAllBytes(src);
            int hr=D3DCompile(bytes,(UIntPtr)bytes.Length,Path.GetFileName(src),IntPtr.Zero,IntPtr.Zero,
                              entry,"cs_5_0",1u<<11,0,out program,out errors);
            if(hr<0 && errors!=IntPtr.Zero)throw new InvalidOperationException(
                Marshal.PtrToStringAnsi(Entry<Pointer>(errors,3)(errors)));
            if(hr<0)Marshal.ThrowExceptionForHR(hr);
            int n=checked((int)Entry<BlobSize>(program,4)(program).ToUInt64());
            byte[] result=new byte[n];
            Marshal.Copy(Entry<Pointer>(program,3)(program),result,0,n);
            File.WriteAllBytes(output,result);
        }finally{
            if(program!=IntPtr.Zero)Marshal.Release(program);
            if(errors!=IntPtr.Zero)Marshal.Release(errors);
        }
    }
}
