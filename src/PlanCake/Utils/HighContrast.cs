using System.Runtime.InteropServices;

namespace Oire.PlanCake.Utils;

/// <summary>Whether Windows is in a high contrast theme, whose own colors a control must keep.</summary>
internal static class HighContrast {
    private const uint SPI_GETHIGHCONTRAST = 0x0042;
    private const uint HCF_HIGHCONTRASTON = 0x00000001;

    public static bool IsOn {
        get {
            var info = new NativeMethods.HIGHCONTRAST { Size = (uint)Marshal.SizeOf<NativeMethods.HIGHCONTRAST>() };

            return NativeMethods.SystemParametersInfo(SPI_GETHIGHCONTRAST, info.Size, ref info, 0)
                && (info.Flags & HCF_HIGHCONTRASTON) != 0;
        }
    }

    private static class NativeMethods {
        [StructLayout(LayoutKind.Sequential)]
        public struct HIGHCONTRAST {
            public uint Size;
            public uint Flags;
            public IntPtr DefaultScheme;
        }

        [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool SystemParametersInfo(uint action, uint param, ref HIGHCONTRAST info, uint winIni);
    }
}
