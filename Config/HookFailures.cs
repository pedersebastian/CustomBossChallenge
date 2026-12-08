namespace CustomBossChallenge.Config;

/// <summary>
/// Counts the failures in a row of a hook a boss gets every frame (#402): after <see cref="Limit"/> of them it isn't worth
/// calling again, and is not for the rest of the match. A call that works starts the count over.
/// </summary>
internal sealed class HookFailures
{
    public const int Limit = 60;

    private int inARow;

    public bool Stopped { get; private set; }

    /// <returns>True once: on the failure that stops the hook</returns>
    public bool Failed()
    {
        if (Stopped || ++inARow < Limit) return false;
        Stopped = true;
        return true;
    }

    public void Succeeded() => inARow = 0;
}
