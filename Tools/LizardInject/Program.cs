using System.Runtime.InteropServices;
using System.Text;

internal static class Native
{
    internal const uint MemCommit = 0x1000;
    internal const uint MemReserve = 0x2000;
    internal const uint PageReadWrite = 4;

    internal const uint ProcessCreateThread = 0x0002;
    internal const uint ProcessQueryInformation = 0x0400;
    internal const uint ProcessVmOperation = 0x0008;
    internal const uint ProcessVmWrite = 0x0020;
    internal const uint ProcessVmRead = 0x0010;

    internal const uint Infinite = 0xFFFFFFFF;

    [DllImport("kernel32.dll", SetLastError = true)]
    internal static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, int dwProcessId);

    [DllImport("kernel32.dll", SetLastError = true)]
    internal static extern IntPtr VirtualAllocEx(IntPtr hProcess, IntPtr lpAddress, nuint dwSize, uint flAllocationType, uint flProtect);

    [DllImport("kernel32.dll", SetLastError = true)]
    internal static extern bool WriteProcessMemory(IntPtr hProcess, IntPtr lpBaseAddress, byte[] lpBuffer, nuint nSize, out nuint lpNumberOfBytesWritten);

    [DllImport("kernel32.dll", SetLastError = true)]
    internal static extern IntPtr CreateRemoteThread(IntPtr hProcess, IntPtr lpThreadAttributes, nuint dwStackSize, IntPtr lpStartAddress, IntPtr lpParameter, uint dwCreationFlags, out IntPtr lpThreadId);

    [DllImport("kernel32.dll", SetLastError = true)]
    internal static extern uint WaitForSingleObject(IntPtr hHandle, uint dwMilliseconds);

    [DllImport("kernel32.dll", SetLastError = true)]
    internal static extern bool CloseHandle(IntPtr hObject);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    internal static extern IntPtr GetModuleHandle(string lpModuleName);

    [DllImport("kernel32.dll", CharSet = CharSet.Ansi, ExactSpelling = true, SetLastError = true)]
    internal static extern IntPtr GetProcAddress(IntPtr hModule, string procName);
}

internal static class Program
{
    private static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        if (args.Length < 2)
        {
            Console.Error.WriteLine("Usage: LizardInject <pid> <fullPathToDll>");
            return 2;
        }

        if (!int.TryParse(args[0], out var pid) || pid <= 0)
        {
            Console.Error.WriteLine("Invalid pid.");
            return 2;
        }

        var dllPath = Path.GetFullPath(args[1]);
        if (!File.Exists(dllPath))
        {
            Console.Error.WriteLine($"Dll not found: {dllPath}");
            return 3;
        }

        var access = Native.ProcessCreateThread | Native.ProcessQueryInformation | Native.ProcessVmOperation |
                     Native.ProcessVmWrite | Native.ProcessVmRead;
        var hProcess = Native.OpenProcess(access, false, pid);
        if (hProcess == IntPtr.Zero)
        {
            Console.Error.WriteLine($"OpenProcess failed: {Marshal.GetLastWin32Error()}");
            return 4;
        }

        try
        {
            var pathBytes = Encoding.Unicode.GetBytes(dllPath + "\0");
            var size = (nuint)pathBytes.Length;
            var remoteMem = Native.VirtualAllocEx(hProcess, IntPtr.Zero, size, Native.MemCommit | Native.MemReserve, Native.PageReadWrite);
            if (remoteMem == IntPtr.Zero)
            {
                Console.Error.WriteLine($"VirtualAllocEx failed: {Marshal.GetLastWin32Error()}");
                return 5;
            }

            if (!Native.WriteProcessMemory(hProcess, remoteMem, pathBytes, size, out _))
            {
                Console.Error.WriteLine($"WriteProcessMemory failed: {Marshal.GetLastWin32Error()}");
                return 6;
            }

            var k32 = Native.GetModuleHandle("kernel32.dll");
            if (k32 == IntPtr.Zero)
            {
                Console.Error.WriteLine($"GetModuleHandle(kernel32) failed: {Marshal.GetLastWin32Error()}");
                return 7;
            }

            var loadLibraryW = Native.GetProcAddress(k32, "LoadLibraryW");
            if (loadLibraryW == IntPtr.Zero)
            {
                Console.Error.WriteLine($"GetProcAddress(LoadLibraryW) failed: {Marshal.GetLastWin32Error()}");
                return 8;
            }

            var hThread = Native.CreateRemoteThread(hProcess, IntPtr.Zero, 0, loadLibraryW, remoteMem, 0, out _);
            if (hThread == IntPtr.Zero)
            {
                Console.Error.WriteLine($"CreateRemoteThread failed: {Marshal.GetLastWin32Error()}");
                return 9;
            }

            try
            {
                var wait = Native.WaitForSingleObject(hThread, 30_000);
                if (wait != 0)
                {
                    Console.Error.WriteLine($"Remote LoadLibrary wait failed: {wait} (GetLastError {Marshal.GetLastWin32Error()})");
                    return 10;
                }
            }
            finally
            {
                Native.CloseHandle(hThread);
            }

            return 0;
        }
        finally
        {
            Native.CloseHandle(hProcess);
        }
    }
}
