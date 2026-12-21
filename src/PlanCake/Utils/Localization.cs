using System.Globalization;
using WxKit;
using App = Oire.PlanCake.Utils.Constants.App;

namespace Oire.PlanCake.Utils;

/// <summary>
/// gettext front end. Import it as <c>using static Oire.PlanCake.Utils.Localization;</c>
/// and wrap every user-visible literal in <see cref="_(String)"/>.
/// </summary>
/// <remarks>
/// <para>
/// Catalogs are <c>.po</c> sources under <c>locale/</c>. The build compiles them and embeds them
/// in the assembly, with wxWidgets' own catalogs for the same languages, so its stock labels and
/// dialogs follow the interface language too. <c>.resx</c> is not used.
/// </para>
/// <para>
/// <see cref="SetLanguage"/> must be called once at startup, before any window is created.
/// </para>
/// </remarks>
internal static class Localization {
    /// <summary>The catalogs of PlanCake's own assembly, whatever process loads it (the tests' host).</summary>
    private static readonly EmbeddedTranslationsLoader _catalogs = new(typeof(Localization).Assembly);

    private static string? _languageOverride;

    /// <summary>
    /// The languages with an embedded catalog, by culture name (<c>ru</c>). English, the language
    /// of the source strings, has none.
    /// </summary>
    public static IReadOnlyList<string> AvailableLanguages { get; } =
        [.. _catalogs.GetAvailableTranslations(App.Name).Select(code => code.Replace('_', '-'))];

    /// <summary>
    /// Switches the UI language. Call once at startup with <c>Config.General.Language</c>, and again
    /// whenever the user changes it in Settings: on the UI thread, or before there is one. Windows
    /// made earlier keep their text until it is set again.
    /// </summary>
    /// <param name="language">A culture name such as <c>"fr-FR"</c>, or
    /// <see cref="App.SystemLanguageName"/> to follow the OS.</param>
    public static void SetLanguage(string? language) {
        _languageOverride = language;

        var culture = GetCurrentCulture();
        Thread.CurrentThread.CurrentUICulture = culture;
        Thread.CurrentThread.CurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.DefaultThreadCurrentCulture = culture;

        var translations = new Translations(_catalogs) { Language = culture.Name.Replace('-', '_') };
        translations.AddStandardCatalog();
        translations.AddCatalog(App.Name);
        Translations.Current = translations;

        // What has no window to take its direction from, such as a message box shown before the
        // main window, takes the application's.
        Application.LayoutDirection = culture.TextInfo.IsRightToLeft
            ? LayoutDirection.RightToLeft
            : LayoutDirection.LeftToRight;
    }

    /// <summary>
    /// Resolves the culture whose catalog should be loaded: the override if one is set,
    /// otherwise the OS UI culture, falling back to the neutral parent and finally to en-US
    /// when no catalog matches.
    /// </summary>
    public static CultureInfo GetCurrentCulture() {
        var culture = String.IsNullOrWhiteSpace(_languageOverride) || _languageOverride == App.SystemLanguageName
            ? CultureInfo.InstalledUICulture
            : new CultureInfo(_languageOverride);

        if (HasCatalog(culture)) {
            return culture;
        }

        // No fr-CA catalog? Try fr. No fr either? English, which is compiled into the
        // source literals and so always available.
        return HasCatalog(culture.Parent) ? culture.Parent : new CultureInfo("en-US");
    }

    private static bool HasCatalog(CultureInfo culture) =>
        AvailableLanguages.Contains(culture.Name, StringComparer.OrdinalIgnoreCase);

    public static string _(string text) => Gettext._(text);

    public static string _(string text, params object?[] args) => Gettext._(text, args);

    public static string _n(string text, string pluralText, long n) => Gettext._n(text, pluralText, n);

    public static string _n(string text, string pluralText, long n, params object?[] args) =>
        Gettext._n(text, pluralText, n, args);

    public static string _p(string context, string text) => Gettext._p(context, text);

    public static string _p(string context, string text, params object?[] args) =>
        Gettext._p(context, text, args);

    public static string _pn(string context, string text, string pluralText, long n) =>
        Gettext._pn(context, text, pluralText, n);

    public static string _pn(string context, string text, string pluralText, long n, params object?[] args) =>
        Gettext._pn(context, text, pluralText, n, args);
}
