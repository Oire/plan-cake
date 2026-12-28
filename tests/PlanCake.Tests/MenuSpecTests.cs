using AwesomeAssertions;
using Oire.PlanCake.Ui;
using WxKit;
using Xunit;

namespace Oire.PlanCake.Tests;

/// <summary>A menu as data, and the real menu made of it.</summary>
[Collection(LocalizationCollection.Name)]
public class MenuSpecTests {
    private static readonly Action _nothing = () => { };

    [Fact]
    public void Items_AreReturnedForTheirState() {
        var spec = new MenuSpec();

        var item = spec.AddItem("&Open...", "Ctrl+O", _nothing);
        var toggle = spec.AddCheckableItem("&Notes list", true, null, _nothing);
        var radio = spec.AddRadioItem("English", false, _nothing);
        var submenu = spec.AddSubmenu("&View", view => view.AddItem("Zoom in", "Ctrl+Plus", _nothing));
        spec.AddSeparator();

        item.Should().BeSameAs(spec.Items[0]);
        item.Shortcut.Should().Be("Ctrl+O");
        toggle.Kind.Should().Be(MenuItemKind.Check);
        toggle.IsChecked.Should().BeTrue();
        radio.Kind.Should().Be(MenuItemKind.Radio);
        submenu.Should().BeSameAs(spec.Items[3]);
        submenu.Submenu!.Items.Should().ContainSingle().Which.Text.Should().Be("Zoom in");
        spec.Items[4].IsSeparator.Should().BeTrue();
    }

    [Fact]
    public void CreateMenu_ShowsTheStateOfTheItemsAndTheirLaterChanges() => Gui.Run(() => {
        var spec = new MenuSpec();
        var item = spec.AddItem("&Open...", "Ctrl+O", _nothing);
        var toggle = spec.AddCheckableItem("&Notes list", true, null, _nothing);
        var first = spec.AddRadioItem("English", true, _nothing);
        var second = spec.AddRadioItem("Deutsch", false, _nothing);
        item.IsEnabled = false;

        using var menu = spec.CreateMenu();
        var items = menu.Items;

        items.Select(real => real.Kind).Should()
            .Equal(MenuItemKind.Normal, MenuItemKind.Check, MenuItemKind.Radio, MenuItemKind.Radio);
        items[0].Label.Should().Be("&Open...\tCtrl+O");
        items[0].IsEnabled.Should().BeFalse();
        items[1].IsChecked.Should().BeTrue();
        items[2].IsChecked.Should().BeTrue();

        item.IsEnabled = true;
        toggle.IsChecked = false;
        first.IsChecked = false;
        second.IsChecked = true;

        items[0].IsEnabled.Should().BeTrue();
        items[1].IsChecked.Should().BeFalse();
        items[2].IsChecked.Should().BeFalse();
        items[3].IsChecked.Should().BeTrue();
    });
}
