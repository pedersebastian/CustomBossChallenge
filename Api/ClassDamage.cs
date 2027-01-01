using System;
using System.Collections.Generic;

namespace CustomBossChallenge.Api;

/// <summary>
/// The damage each class of towers has done since a moment, added up from what each tower has done in all. A tower is followed by
/// itself and not the class as a whole: one that is sold takes its number with it, and the class's would fall. A class is a bit,
/// as in the game's <c>TowerSet</c>; a tower of several counts for each. Kept free of the game's types for the unit tests.
/// </summary>
internal sealed class ClassDamage
{
    private readonly Dictionary<long, long> seen = new();
    private readonly Dictionary<int, long> sums = new();
    private bool first = true;

    /// <summary>Nothing is known: what the towers have done until the first <see cref="Look"/> is not counted</summary>
    public void Forget()
    {
        seen.Clear();
        sums.Clear();
        first = true;
    }

    /// <summary>Counts from nothing again, from what the towers had done when they were last looked at</summary>
    public void Restart() => sums.Clear();

    /// <summary>
    /// Every tower there is now: who it is, its classes as bits, and all the damage it has done. One that is new since the last look
    /// has done all of it meanwhile.
    /// </summary>
    public void Look(IEnumerable<(long Tower, int Classes, long Damage)> towers)
    {
        foreach (var (tower, classes, damage) in towers)
        {
            var before = first ? damage : seen.GetValueOrDefault(tower);
            seen[tower] = damage;
            // A number that fell is another tower's, or was set by a mod: nothing is known of what it did
            if (damage <= before) continue;
            for (var bits = classes; bits != 0; bits &= bits - 1)
            {
                var one = bits & -bits;
                sums[one] = sums.GetValueOrDefault(one) + damage - before;
            }
        }

        first = false;
    }

    /// <summary>What the classes in <paramref name="classes"/> have done, added up</summary>
    public long Of(int classes)
    {
        long sum = 0;
        for (var bits = classes; bits != 0; bits &= bits - 1) sum += sums.GetValueOrDefault(bits & -bits);
        return sum;
    }

    /// <summary>The one class that has done the most, the lowest bit of equals, or 0 when none has done any</summary>
    public int Most()
    {
        var (most, damage) = (0, 0L);
        foreach (var (one, sum) in sums)
        {
            if (sum > damage || sum == damage && one < most) (most, damage) = (one, sum);
        }

        return most;
    }
}
