using WxKit;

namespace Oire.PlanCake.Ui;

/// <summary>
/// A key with its modifiers, as one value: the Windows virtual-key code in the low 16 bits, Ctrl,
/// Alt and Shift above them. The shortcut table (<see cref="HostCommands"/>) is written with it
/// because keys reach the window from two sources that share nothing else: WxKit's key events and
/// the accelerator keys WebView2 reports.
/// </summary>
[Flags]
public enum Keys {
    None = 0,

    Back = 0x08,
    Tab = 0x09,
    Enter = 0x0D,

    ShiftKey = 0x10,
    ControlKey = 0x11,

    /// <summary>Alt, either one.</summary>
    Menu = 0x12,
    Escape = 0x1B,
    Space = 0x20,
    Left = 0x25,
    Up = 0x26,
    Right = 0x27,
    Down = 0x28,
    Delete = 0x2E,

    D0 = 0x30,
    D1 = 0x31,
    D9 = 0x39,

    A = 0x41,
    E = 0x45,
    F = 0x46,
    H = 0x48,
    L = 0x4C,
    O = 0x4F,
    S = 0x53,
    V = 0x56,
    Y = 0x59,
    Z = 0x5A,

    /// <summary>The Applications key, which opens a context menu.</summary>
    Apps = 0x5D,
    Add = 0x6B,
    Subtract = 0x6D,

    F1 = 0x70,
    F4 = 0x73,
    F5 = 0x74,
    F6 = 0x75,
    F8 = 0x77,
    F9 = 0x78,
    F10 = 0x79,
    F24 = 0x87,

    LMenu = 0xA4,
    RMenu = 0xA5,

    // The keys whose character depends on the layout; the names are the US ones.
    OemSemicolon = 0xBA,
    Oemplus = 0xBB,
    Oemcomma = 0xBC,
    OemMinus = 0xBD,
    Oemtilde = 0xC0,
    OemOpenBrackets = 0xDB,
    OemQuotes = 0xDE,
    Oem8 = 0xDF,
    OemBackslash = 0xE2,

    /// <summary>The bits that hold the key.</summary>
    KeyCode = 0xFFFF,

    Shift = 0x10000,
    Control = 0x20000,
    Alt = 0x40000,

    /// <summary>The bits that hold the modifiers.</summary>
    Modifiers = Shift | Control | Alt,
}

/// <summary>Makes a <see cref="Keys"/> value of what WxKit and WebView2 report.</summary>
internal static class KeyData {
    /// <summary>The key of a WxKit key event.</summary>
    public static Keys Of(KeyEventArgs e) {
        ArgumentNullException.ThrowIfNull(e);

        return Combine(
            (uint)e.RawKeyCode,
            control: e.Modifiers.HasFlag(KeyModifiers.Control),
            alt: e.Modifiers.HasFlag(KeyModifiers.Alt),
            shift: e.Modifiers.HasFlag(KeyModifiers.Shift)
        );
    }

    /// <summary>A virtual key, as WebView2 reports it, with the modifiers held down.</summary>
    public static Keys Combine(uint virtualKey, bool control, bool alt, bool shift) =>
        ((Keys)virtualKey & Keys.KeyCode)
        | (control ? Keys.Control : Keys.None)
        | (alt ? Keys.Alt : Keys.None)
        | (shift ? Keys.Shift : Keys.None);
}
