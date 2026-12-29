using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using Microsoft.Win32.SafeHandles;

namespace RecycleMiao
{
    // Narrow scope on purpose. Read attributes only, never the contents of a dropped file.
    internal sealed class Meal
    {
        internal readonly string FullPath;
        internal readonly long Bytes;
        readonly FileId id;
        static readonly HashSet<string> Allowed = new HashSet<string>(
            ".txt .md .csv .log .rtf .pdf .doc .docx .xls .xlsx .ppt .pptx .png .jpg .jpeg .gif .bmp .webp".Split(' '),
            StringComparer.OrdinalIgnoreCase);

        [StructLayout(LayoutKind.Sequential)]
        struct FileId
        {
            public uint Attributes;
            public System.Runtime.InteropServices.ComTypes.FILETIME Created, Accessed, Written;
            public uint Volume, SizeHigh, SizeLow, Links, IndexHigh, IndexLow;
        }
        [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
        static extern SafeFileHandle CreateFile(string name, uint access, uint sharing, IntPtr security, uint mode, uint flags, IntPtr template);
        [DllImport("kernel32.dll", SetLastError=true)]
        static extern bool GetFileInformationByHandle(SafeFileHandle file, out FileId info);

        internal static bool ValidPath(string file)
        {
            if (String.IsNullOrEmpty(file) || file.Length < 4 || file.Length >= 248 ||
                !Char.IsLetter(file[0]) || file[1] != ':' || file[2] != '\\' ||
                file.IndexOf(':', 2) >= 0 || Path.GetFullPath(file) != file ||
                !Allowed.Contains(Path.GetExtension(file))) return false;
            foreach (char c in file)
                if (Char.IsControl(c) || Char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format) return false;
            foreach (string part in file.Substring(3).Split('\\'))
                if (part.TrimEnd(' ', '.') != part) return false;
            return true;
        }
        internal Meal(string file)
        {
            if (!ValidPath(file)) throw new IOException("只收本地的普通文档或图片，建议先试 .txt 副本。");
            DriveInfo drive = new DriveInfo(file.Substring(0,3));
            if (drive.DriveType != DriveType.Fixed || drive.DriveFormat != "NTFS")
                throw new IOException("只支持本地固定 NTFS 磁盘。");
            foreach (var system in new [] { Environment.SpecialFolder.Windows, Environment.SpecialFolder.ProgramFiles,
                     Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.CommonApplicationData })
            {
                string p = Environment.GetFolderPath(system);
                if (p.Length > 0 && file.StartsWith(p + "\\", StringComparison.OrdinalIgnoreCase))
                    throw new IOException("不收系统目录里的文件。");
            }
            const FileAttributes blocked = FileAttributes.System | FileAttributes.Hidden | FileAttributes.Offline |
                FileAttributes.ReparsePoint | FileAttributes.Device | (FileAttributes)0x440000;
            for (string p = file; p.Length > 3; p = Path.GetDirectoryName(p))
            {
                var attr = File.GetAttributes(p);
                if ((attr & blocked) != 0 || (p == file && (attr & (FileAttributes.ReadOnly | FileAttributes.Directory)) != 0))
                    throw new IOException("跳过文件夹、只读、隐藏、系统、云占位文件和链接。");
            }
            using (var handle = CreateFile(file, 0x80, 7, IntPtr.Zero, 3, 0x00200000, IntPtr.Zero))
            {
                if (handle.IsInvalid || !GetFileInformationByHandle(handle, out id) ||
                    id.Links != 1 || (id.Attributes & ((uint)blocked | 0x11)) != 0)
                    throw new IOException("文件有链接或无法检查，请换一份普通副本。");
            }
            Bytes = ((long)id.SizeHigh << 32) | id.SizeLow;
            if (Bytes > 20*1024*1024) throw new IOException("文件超过 20 MB，换份小一点的吧。");
            FullPath = file;
        }
        internal bool Unchanged()
        {
            try {
                var now = new Meal(FullPath);
                return now.id.Volume == id.Volume && now.id.IndexHigh == id.IndexHigh && now.id.IndexLow == id.IndexLow &&
                    now.Bytes == Bytes && now.id.Written.Equals(id.Written) && now.id.Created.Equals(id.Created);
            } catch { return false; }
        }
    }

    // IFileOperation vtable order matters. There is intentionally no direct-delete fallback.
    internal static class Bin
    {
        [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellItem {}
        [DllImport("shell32.dll", CharSet=CharSet.Unicode, PreserveSig=false)]
        static extern void SHCreateItemFromParsingName(string path, IntPtr context, ref Guid iid,
            [MarshalAs(UnmanagedType.Interface)] out IShellItem item);

        [ComImport, Guid("947AAB5F-0A5C-4C13-B4D6-4BF7836FC9F8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IOperation
        {
            void Advise(); void Unadvise();
            void SetOperationFlags(uint flags);
            void SetProgressMessage(); void SetProgressDialog(); void SetProperties();
            void SetOwnerWindow(IntPtr owner);
            void ApplyPropertiesToItem(); void ApplyPropertiesToItems();
            void RenameItem(); void RenameItems(); void MoveItem(); void MoveItems(); void CopyItem(); void CopyItems();
            void DeleteItem(IShellItem item, [MarshalAs(UnmanagedType.Interface)] IProgress sink);
            void DeleteItems(); void NewItem();
            void PerformOperations();
            [return:MarshalAs(UnmanagedType.Bool)] bool GetAnyOperationsAborted();
        }
        internal static bool Recycle(Meal file, IntPtr owner)
        {
            if (!file.Unchanged()) return false;
            Guid id = new Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE");
            IShellItem item;
            SHCreateItemFromParsingName(file.FullPath, IntPtr.Zero, ref id, out item);
            IOperation op = null;
            try
            {
                op = (IOperation)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("3AD05575-8857-4850-9277-11B85BDB8E09")));
                if (owner != IntPtr.Zero) op.SetOwnerWindow(owner);
                // FOFX_RECYCLEONDELETE | FOFX_ADDUNDORECORD | FOF_WANTNUKEWARNING | FOF_NO_CONNECTED_ELEMENTS
                op.SetOperationFlags(0x80000 | 0x20000000 | 0x4000 | 0x2000);
                var sink = new Progress(file);
                op.DeleteItem(item, sink);
                op.PerformOperations();
                bool aborted = op.GetAnyOperationsAborted();
                GC.KeepAlive(sink);
                return !aborted && sink.Recycled;
            }
            finally
            {
                if (op != null) Marshal.ReleaseComObject(op);
                Marshal.ReleaseComObject(item);
            }
        }
    }

    [ComVisible(true), Guid("04B0F1A7-9490-44BC-96E1-4296A31252E2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IProgress
    {
        void StartOperations(); void FinishOperations(int hr);
        void PreRenameItem(uint flags, IntPtr a, IntPtr b);
        void PostRenameItem(uint flags, IntPtr a, IntPtr b, int hr, IntPtr c);
        void PreMoveItem(uint flags, IntPtr a, IntPtr b, IntPtr c);
        void PostMoveItem(uint flags, IntPtr a, IntPtr b, IntPtr c, int hr, IntPtr d);
        void PreCopyItem(uint flags, IntPtr a, IntPtr b, IntPtr c);
        void PostCopyItem(uint flags, IntPtr a, IntPtr b, IntPtr c, int hr, IntPtr d);
        [PreserveSig] int PreDeleteItem(uint flags, IntPtr item);
        void PostDeleteItem(uint flags, IntPtr item, int hr, IntPtr result);
        void PreNewItem(uint flags, IntPtr a, IntPtr b);
        void PostNewItem(uint flags, IntPtr a, IntPtr b, IntPtr c, uint attrs, int hr, IntPtr d);
        void UpdateProgress(uint total, uint done);
        void ResetTimer(); void PauseTimer(); void ResumeTimer();
    }
    [ComVisible(true), ClassInterface(ClassInterfaceType.None)]
    public sealed class Progress : IProgress
    {
        const int Cancel = unchecked((int)0x800704C7);
        readonly Meal file;
        bool started;
        internal bool Recycled;
        internal Progress(Meal meal) { file = meal; }
        public int PreDeleteItem(uint flags, IntPtr item)
        {
            // TSF_DELETE_RECYCLE_IF_POSSIBLE must be present. Refuse a second, permanent operation.
            if (started || (flags & 0x80) == 0 || !file.Unchanged()) return Cancel;
            started = true;
            return 0;
        }
        public void PostDeleteItem(uint flags, IntPtr item, int hr, IntPtr result)
        {
            // Windows can report a nonzero success HRESULT, e.g. COPYENGINE_S_DONT_PROCESS_CHILDREN.
            Recycled = started && hr >= 0 && result != IntPtr.Zero;
        }
        public void StartOperations() {} public void FinishOperations(int h) {}
        public void PreRenameItem(uint f, IntPtr a, IntPtr b) {}
        public void PostRenameItem(uint f, IntPtr a, IntPtr b, int h, IntPtr c) {}
        public void PreMoveItem(uint f, IntPtr a, IntPtr b, IntPtr c) {}
        public void PostMoveItem(uint f, IntPtr a, IntPtr b, IntPtr c, int h, IntPtr d) {}
        public void PreCopyItem(uint f, IntPtr a, IntPtr b, IntPtr c) {}
        public void PostCopyItem(uint f, IntPtr a, IntPtr b, IntPtr c, int h, IntPtr d) {}
        public void PreNewItem(uint f, IntPtr a, IntPtr b) {}
        public void PostNewItem(uint f, IntPtr a, IntPtr b, IntPtr c, uint g, int h, IntPtr d) {}
        public void UpdateProgress(uint t, uint d) {}
        public void ResetTimer() {} public void PauseTimer() {} public void ResumeTimer() {}
    }
}
