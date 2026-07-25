using FluentAssertions;
using Nocturne.Core.Models.V4.Inventory;
using Xunit;

namespace Nocturne.Core.Models.Tests.V4;

/// <summary>
/// A storage location doubles as the path segment of its own page, so these tests pin down exactly
/// which names survive that round trip. The frontend keeps a mirrored copy of this rule in
/// <c>src/lib/utils/location-name.ts</c>; the two must agree.
/// </summary>
[Trait("Category", "Unit")]
public class InventoryLocationNameTests
{
    [Theory]
    [InlineData("Travel bag")]
    [InlineData("Mom's house")]
    [InlineData("Kitchen (top drawer)")]
    [InlineData("Fridge & freezer")]
    [InlineData("back-up supplies")]
    [InlineData("Bag_2")]
    [InlineData("Shelf 3.1")]
    public void IsValid_AcceptsEverydayStashNames(string name)
    {
        InventoryLocationName.IsValid(name).Should().BeTrue();
    }

    [Theory]
    [InlineData("Työpöytä")]
    [InlineData("Sac à dos")]
    [InlineData("仕事用バッグ")]
    public void IsValid_AcceptsNonAsciiLetters(string name)
    {
        // The rule excludes URL-hostile characters, not the rest of the alphabet — a Finnish or
        // Japanese stash name is as valid as an English one.
        InventoryLocationName.IsValid(name).Should().BeTrue();
    }

    [Theory]
    [InlineData("kitchen/drawer")]
    [InlineData("Bag #1")]
    [InlineData("desk?")]
    [InlineData("50% shelf")]
    [InlineData("back\\room")]
    public void IsValid_RejectsCharactersThatBreakTheLocationsOwnUrl(string name)
    {
        InventoryLocationName.IsValid(name).Should().BeFalse();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void IsValid_TreatsBlankAsValid(string? name)
    {
        // Stock with no location is the ordinary case — someone who never splits their supplies —
        // not an error to reject.
        InventoryLocationName.IsValid(name).Should().BeTrue();
    }

    [Fact]
    public void IsValid_MeasuresLengthAfterTrimming()
    {
        var atLimit = new string('a', InventoryLocationName.MaxLength);

        InventoryLocationName.IsValid(atLimit).Should().BeTrue();
        InventoryLocationName.IsValid($"  {atLimit}  ").Should().BeTrue();
        InventoryLocationName.IsValid(atLimit + "a").Should().BeFalse();
    }

    [Fact]
    public void UnassignedSlug_CannotCollideWithARealName()
    {
        // The whole point of the leading underscore: no name a user can type will ever equal it,
        // so the reserved route segment needs no collision-suffix logic.
        InventoryLocationName.IsValid(InventoryLocationName.UnassignedSlug).Should().BeFalse();
    }

    [Theory]
    [InlineData("_none")]
    [InlineData("_anything")]
    public void IsValid_RejectsALeadingUnderscore(string name)
    {
        InventoryLocationName.IsValid(name).Should().BeFalse();
    }

    [Fact]
    public void IsValid_AllowsUnderscoresAwayFromTheStart()
    {
        InventoryLocationName.IsValid("Bag_2").Should().BeTrue();
    }
}
