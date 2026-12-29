using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace RecycleMiao
{
    // A second copy can request one skin by name. No files, paths, scripts or feed actions cross this boundary.
    internal static class SkinSwitch
    {
        const int CopyData=0x004A, Tag=0x4D49414F;
        internal const int Unavailable=4;
        [StructLayout(LayoutKind.Sequential)]
        struct Request { internal IntPtr Tag; internal int Size; internal IntPtr Text; }
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]
        static extern IntPtr SendMessageTimeout(IntPtr hwnd,int msg,IntPtr sender,ref Request data,uint flags,uint ms,out IntPtr result);
        [DllImport("user32.dll")]
        static extern uint GetWindowThreadProcessId(IntPtr hwnd,out int pid);

        static bool SameProgram(Process a,Process b)
        {
            return b.Id!=a.Id && b.SessionId==a.SessionId &&
                String.Equals(a.MainModule.FileName,b.MainModule.FileName,StringComparison.OrdinalIgnoreCase);
        }
        internal static int Send(string name)
        {
            if(!SkinLibrary.ValidName(name))return 2;
            try {
                using(var self=Process.GetCurrentProcess())
                using(var source=new HwndSource(new HwndSourceParameters("RecycleMiao.Skin"){WindowStyle=0,Width=1,Height=1}))
                {
                    foreach(var other in Process.GetProcessesByName(self.ProcessName))
                    using(other)
                    {
                        try {
                            if(!SameProgram(self,other))continue;
                            IntPtr target=other.MainWindowHandle;
                            if(target==IntPtr.Zero)continue;
                            var data=new Request{Tag=new IntPtr(Tag),Size=name.Length*2,Text=Marshal.StringToHGlobalUni(name)};
                            try {
                                IntPtr answer;
                                if(SendMessageTimeout(target,CopyData,source.Handle,ref data,3,6000,out answer)==IntPtr.Zero)
                                    return Unavailable;
                                // A zero reply means this window did not understand our protocol.
                                return answer.ToInt64()==1?0:answer.ToInt64()==2?2:Unavailable;
                            } finally {Marshal.FreeHGlobal(data.Text);}
                        } catch(InvalidOperationException){} catch(System.ComponentModel.Win32Exception){}
                    }
                }
            }catch(Exception){return Unavailable;}
            return Unavailable;
        }

        internal static void Listen(HwndSource window,Func<string,int> change)
        {
            window.AddHook(delegate(IntPtr hwnd,int message,IntPtr sender,IntPtr payload,ref bool handled) {
                if(message!=CopyData || payload==IntPtr.Zero || sender==IntPtr.Zero)return IntPtr.Zero;
                try {
                    var req=(Request)Marshal.PtrToStructure(payload,typeof(Request));
                    if(req.Tag.ToInt64()!=Tag || req.Size<2 || req.Size>128 || req.Size%2!=0 || req.Text==IntPtr.Zero)
                        return IntPtr.Zero;
                    int pid;
                    if(GetWindowThreadProcessId(sender,out pid)==0)return IntPtr.Zero;
                    using(var self=Process.GetCurrentProcess())
                    using(var other=Process.GetProcessById(pid))
                        if(!SameProgram(self,other))return IntPtr.Zero;
                    string name=Marshal.PtrToStringUni(req.Text,req.Size/2);
                    handled=true;
                    int code=SkinLibrary.ValidName(name)?change(name):2;
                    return new IntPtr(code==0?1:code);
                }catch(Exception){handled=true;return new IntPtr(Unavailable);}
            });
        }
    }
}
