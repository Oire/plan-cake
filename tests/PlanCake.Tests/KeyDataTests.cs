using AwesomeAssertions;
using Oire.PlanCake.Ui;
using Xunit;

namespace Oire.PlanCake.Tests;

/// <summary>A virtual key and the modifiers held with it, as the one value the shortcut table uses.</summary>
public class KeyDataTests {
    [Theory]
    [InlineData(0x4Fu, true, false, false, Keys.Control | Keys.O)]
    [InlineData(0x28u, false, true, true, Keys.Alt | Keys.Shift | Keys.Down)]
    [InlineData(0xBCu, true, false, false, Keys.Control | Keys.Oemcomma)]
    [InlineData(0x78u, false, false, false, Keys.F9)]
    public void Combine_AddsTheModifiersToTheKey(uint key, bool control, bool alt, bool shift, Keys expected) =>
        KeyData.Combine(key, control, alt, shift).Should().Be(expected);
}
