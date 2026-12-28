using System.ComponentModel;
using System.Runtime.InteropServices;

namespace Oire.PlanCake.Tests;

/// <summary>
/// Gives the calling thread the manifest of <c>plancake.exe</c>, and with it version 6 of Windows'
/// common controls, the ones PlanCake runs with. The test host asks for none, and would get the
/// old ones, whose sizes and behavior differ.
/// </summary>
internal static class VisualStyles {
    private const uint ACTCTX_FLAG_RESOURCE_NAME_VALID = 0x8;

    /// <summary>The ID of an executable's own manifest among its resources.</summary>
    private const int CREATEPROCESS_MANIFEST_RESOURCE_ID = 1;

    /// <summary>Call before the thread loads wxWidgets; it stays in effect as long as the thread.</summary>
    public static void Enable() {
        var context = new NativeMethods.ACTCTX {
            Size = (uint)Marshal.SizeOf<NativeMethods.ACTCTX>(),
            Flags = ACTCTX_FLAG_RESOURCE_NAME_VALID,
            Source = Path.Combine(AppContext.BaseDirectory, "plancake.exe"),
            ResourceName = CREATEPROCESS_MANIFEST_RESOURCE_ID,
        };
        var handle = NativeMethods.CreateActCtx(ref context);

        if (handle == -1 || !NativeMethods.ActivateActCtx(handle, out _)) {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }
    }

    private static class NativeMethods {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct ACTCTX {
            public uint Size;
            public uint Flags;
            [MarshalAs(UnmanagedType.LPWStr)]
            public string Source;
            public ushort ProcessorArchitecture;
            public ushort LanguageId;
            public IntPtr AssemblyDirectory;
            public IntPtr ResourceName;
            public IntPtr ApplicationName;
            public IntPtr Module;
        }

        [DllImport("kernel32.dll", EntryPoint = "CreateActCtxW", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        public static extern IntPtr CreateActCtx(ref ACTCTX context);

        [DllImport("kernel32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool ActivateActCtx(IntPtr context, out IntPtr cookie);
    }
}
