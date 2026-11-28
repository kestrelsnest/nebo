using Nebo.Client.Core;

namespace Nebo.Client.Core.Tests;

public class PackageTests
{
    [Fact]
    public void Six_packages_with_their_own_colours()
    {
        var book = new PackageBook();
        Assert.Equal(6, book.All.Count);
        Assert.Equal(["P1", "P2", "P3", "P4", "P5", "P6"], book.All.Select(p => p.Tag));
        Assert.Equal(6, book.All.Select(p => p.Color).Distinct().Count());
        Assert.All(book.All, p => Assert.NotNull(PackagePalette.Normal(p.Color)));
        Assert.Equal("#FF5CE1", PackagePalette.Normal("#ff5ce1"));
        Assert.Null(PackagePalette.Normal("#123456"));
        Assert.Equal(((byte)0x2E, (byte)0xE6, (byte)0xD6), PackagePalette.Rgb("#2EE6D6"));
    }

    [Fact]
    public void Channels_start_free_and_take_the_roles_given()
    {
        var plan = new ChannelPlan();
        Assert.Equal(Enumerable.Range(1, 10), plan.FreeChannels);
        Assert.Null(plan.ForPackage(1));

        plan.SetRole(3, "ATC");
        plan.SetRole(8, "ATC");
        plan.SetRole(1, "P5");
        Assert.Equal([3, 8], plan.AtcChannels);
        Assert.Equal(1, plan.ForPackage(5));
        Assert.Equal(5, plan.PackageOf(1));
        Assert.Equal(0, plan.PackageOf(3));

        // A package has one channel: giving it another frees the first.
        plan.SetRole(10, "P5");
        Assert.Equal(10, plan.ForPackage(5));
        Assert.Equal("", plan.Role(1));

        // Unknown roles are free; saved roles come back, a doubled package keeps its first channel.
        plan.SetRole(2, "P9");
        Assert.Equal("", plan.Role(2));
        plan.Load(["P2", "ATC", "P2", null, "junk"]);
        Assert.Equal(["P2", "ATC", "", "", "", "", "", "", "", ""], Enumerable.Range(1, 10).Select(plan.Role));
        Assert.Equal(["P2", "ATC", "", "", "", "", "", "", "", ""], plan.Save());
    }

    [Fact]
    public void An_aircraft_is_in_one_package()
    {
        var book = new PackageBook();
        var changes = 0;
        book.Changed += () => changes++;
        book.Add(1, 100);
        book.Add(1, 101);
        book.Add(3, 100);
        Assert.Equal([101L], book[1].Members);
        Assert.Equal(3, book.PackageOf(100)!.Number);
        book.Remove(101);
        Assert.Null(book.PackageOf(101));
        book.Remove(999);  // not in any: no change raised
        Assert.Equal(4, changes);
    }

    [Fact]
    public void Gone_aircraft_drop_out()
    {
        var book = new PackageBook();
        book.Add(2, 1);
        book.Add(2, 2);
        book.Prune(id => id == 2);
        Assert.Equal([2L], book[2].Members);
    }

    [Fact]
    public void On_ground_rule()
    {
        Assert.True(PictureStore.IsOnGround(false, 102, 100, false));    // parked: 2 m up
        Assert.False(PictureStore.IsOnGround(false, 160, 100, false));   // 60 m up: airborne
        Assert.False(PictureStore.IsOnGround(true, 110, 100, false));    // hovering helicopter
        Assert.True(PictureStore.IsOnGround(false, 22, 0, true));        // on a carrier deck
        Assert.False(PictureStore.IsOnGround(false, 22, 0, false));      // low over the sea, no ship
        Assert.False(PictureStore.IsOnGround(false, 5, null, false));    // terrain not known yet
    }
}
