using CustomBossChallenge.Api;
using Xunit;

namespace CustomBossChallenge.UnitTests;

/// <summary>Which class of towers has done the most damage since a moment (#576)</summary>
public class ClassDamageTests
{
    private const int Primary = 1, Military = 2, Magic = 4;

    [Fact]
    public void What_was_done_before_the_first_look_does_not_count()
    {
        var damage = new ClassDamage();
        damage.Look([(1, Primary, 5000), (2, Magic, 10)]);
        Assert.Equal(0, damage.Most());
        damage.Look([(1, Primary, 5001), (2, Magic, 30)]);
        Assert.Equal(Magic, damage.Most());
        Assert.Equal((1, 20, 21), (damage.Of(Primary), damage.Of(Magic), damage.Of(Primary | Magic)));
    }

    [Fact]
    public void A_tower_that_is_placed_later_counts_from_nothing()
    {
        var damage = new ClassDamage();
        damage.Look([]);
        damage.Look([(7, Military, 40)]);
        Assert.Equal(40, damage.Of(Military));
    }

    [Fact]
    public void A_sold_tower_keeps_what_it_did()
    {
        var damage = new ClassDamage();
        damage.Look([(1, Magic, 0), (2, Primary, 0)]);
        damage.Look([(1, Magic, 500), (2, Primary, 100)]);
        damage.Look([(2, Primary, 150)]);
        Assert.Equal((500, 150), (damage.Of(Magic), damage.Of(Primary)));
        Assert.Equal(Magic, damage.Most());
    }

    [Fact]
    public void Restart_counts_on_from_the_last_look()
    {
        var damage = new ClassDamage();
        damage.Look([(1, Magic, 0)]);
        damage.Look([(1, Magic, 500)]);
        damage.Restart();
        Assert.Equal((0, 0L), (damage.Most(), damage.Of(Magic)));
        damage.Look([(1, Magic, 520)]);
        Assert.Equal(20, damage.Of(Magic));
    }

    [Fact]
    public void A_number_that_fell_is_not_taken_off()
    {
        var damage = new ClassDamage();
        damage.Look([(1, Magic, 100)]);
        damage.Look([(1, Magic, 50)]);
        Assert.Equal(0, damage.Of(Magic));
        damage.Look([(1, Magic, 60)]);
        Assert.Equal(10, damage.Of(Magic));
    }

    [Fact]
    public void A_tower_of_two_classes_counts_for_both_and_one_of_none_for_nothing()
    {
        var damage = new ClassDamage();
        damage.Look([]);
        damage.Look([(1, Primary | Magic, 30), (2, 0, 1000)]);
        Assert.Equal((30, 30), (damage.Of(Primary), damage.Of(Magic)));
        Assert.Equal(Primary, damage.Most());
    }

    [Fact]
    public void Forget_starts_all_over()
    {
        var damage = new ClassDamage();
        damage.Look([(1, Magic, 0)]);
        damage.Look([(1, Magic, 500)]);
        damage.Forget();
        damage.Look([(1, Magic, 900)]);
        Assert.Equal(0, damage.Of(Magic));
    }
}
