using AwesomeAssertions;
using Oire.PlanCake.Ui;
using Oire.PlanCake.Utils;
using WxKit;
using Xunit;

namespace Oire.PlanCake.Tests;

/// <summary>
/// Mnemonics are unique on every menu level (submenus and context menus included) and in every
/// dialog, in English and in every shipped catalog. A duplicate makes the letter cycle between two
/// items or controls instead of acting, on that language only. These tests stand in for running the application once in each language.
/// </summary>
[Collection(LocalizationCollection.Name)]
public class MnemonicTests: IDisposable {
    public MnemonicTests() => Localization.SetLanguage("en-US");

    public void Dispose() {
        Localization.SetLanguage("en-US");
        GC.SuppressFinalize(this);
    }

    public static TheoryData<string> Languages() => new(LanguageList.SupportedCodes);

    [Theory]
    [MemberData(nameof(Languages))]
    public void MenuBar_HasUniqueMnemonicsOnEveryLevel(string language) {
        UseLanguage(language);

        Gui.Run(() => Gui.ForEach([new MainWindow()], window => {
            var spec = ((MainWindow)window).BuildMenuSpec();

            Mnemonics.Clashes(spec).Should().BeEmpty();
            ItemsWithoutMnemonic(spec.Items).Should().BeEmpty("every menu and command is reached by a letter");
        }));
    }

    [Theory]
    [MemberData(nameof(Languages))]
    public void ContextMenus_HaveUniqueMnemonics(string language) {
        UseLanguage(language);

        var block = MainWindow.BlockMenuSpec(Nothing, Nothing, Nothing, Nothing);
        var list = MainWindow.NotesListMenuSpec(Nothing, Nothing);

        block.Items.Should().HaveCount(4);

        foreach (var spec in new[] { block, list }) {
            Mnemonics.Clashes(spec).Should().BeEmpty();
            ItemsWithoutMnemonic(spec.Items).Should().BeEmpty();
        }
    }

    [Theory]
    [MemberData(nameof(Languages))]
    public void Forms_HaveUniqueMnemonics(string language) {
        UseLanguage(language);

        Gui.Run(() => Gui.ForEach(AllWindows.Create(), dialog =>
            Mnemonics.Clashes(Gui.Descendants(dialog).OfType<Control>().Where(TakesMnemonic).Select(control => control.Label))
                .Should().BeEmpty("{0} in {1} needs a letter of its own for each control", dialog.GetType().Name, language)
        ));
    }

    [Theory]
    [MemberData(nameof(Languages))]
    public void Forms_GiveEveryButtonAndCheckBoxAMnemonic(string language) {
        UseLanguage(language);

        Gui.Run(() => Gui.ForEach(AllWindows.Create(), dialog =>
            Gui.Descendants(dialog)
                .Where(control => control is Button or CheckBox)
                .Select(button => button.Label)
                .Where(label => Mnemonics.Of(label) is null)
                .Should().BeEmpty("every button of {0} in {1} is reached by Alt and a letter", dialog.GetType().Name, language)
        ));
    }

    [Fact]
    public void Forms_CoverEveryFormOfTheApplication() => Gui.Run(() => {
        var built = new List<Type>();
        Gui.ForEach(AllWindows.Create(), window => built.Add(window.GetType()));

        built.Should().BeEquivalentTo(AllWindows.Types, "a new form must have its mnemonics checked in every catalog too");
    });

    private static void Nothing() { }

    /// <summary>Switches the interface language and makes sure its catalog is really there.</summary>
    private static void UseLanguage(string language) {
        Localization.SetLanguage(language);
        Localization.GetCurrentCulture().TwoLetterISOLanguageName.Should()
            .Be(language, "the {0} catalog must be embedded in the application", language);
    }

    /// <summary>
    /// Items a user cannot reach by a letter: every item but a separator and a language choice
    /// (language names carry no mnemonics, being written each in its own language).
    /// </summary>
    private static IEnumerable<string> ItemsWithoutMnemonic(IReadOnlyList<MenuItemSpec> items) => items
        .Where(item => item.Kind is MenuItemKind.Normal or MenuItemKind.Check && Mnemonics.Of(item.Text) is null)
        .Select(item => item.Text)
        .Concat(items.Where(item => item.Submenu is not null).SelectMany(item => ItemsWithoutMnemonic(item.Submenu!.Items)));

    /// <summary>Controls whose text is a caption with a mnemonic, not content the user typed.</summary>
    private static bool TakesMnemonic(Control control) => control is StaticText or Button or CheckBox;
}
