using Oire.PlanCake.Ui;

namespace Oire.PlanCake.Tests;

/// <summary>Reads the letter after the <c>&amp;</c> in a menu item's or a control's text.</summary>
internal static class Mnemonics {
    /// <summary>The mnemonic, in upper case; <see langword="null"/> for none. <c>&amp;&amp;</c> is a plain ampersand.</summary>
    public static char? Of(string text) {
        for (var index = 0; index + 1 < text.Length; index++) {
            if (text[index] != '&') {
                continue;
            }

            if (text[index + 1] != '&') {
                return Char.ToUpperInvariant(text[index + 1]);
            }

            index++;
        }

        return null;
    }

    /// <summary>The texts that share a mnemonic, one entry for each clash.</summary>
    public static IEnumerable<string> Clashes(IEnumerable<string> texts) => texts
        .Where(text => Of(text) is not null)
        .GroupBy(Of)
        .Where(group => group.Count() > 1)
        .Select(group => String.Join(" / ", group));

    /// <summary>The clashes within each level of a menu.</summary>
    public static IEnumerable<string> Clashes(MenuSpec menu) => Clashes(menu.Items.Select(item => item.Text))
        .Concat(menu.Items.Where(item => item.Submenu is not null).SelectMany(item => Clashes(item.Submenu!)));
}
