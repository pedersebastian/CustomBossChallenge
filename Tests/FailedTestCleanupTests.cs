using System.Collections;
using CustomBossChallenge.Api.Testing;
using Il2CppAssets.Scripts.Unity.UI_New.Popups;

namespace CustomBossChallenge.Tests;

/// <summary>
/// A test that fails still puts back what every test changes (#421): with <c>CBC_FAILURE_CLEANUP=1</c> and
/// <c>CBC_TESTS=FailedTestCleanupATest,FailedTestCleanupBTest</c>, the first fails on purpose with a popup open and the second
/// checks that the stores, the temporary folder and the popup are gone. A normal run doesn't run them: one fails on purpose.
/// </summary>
public class FailedTestCleanupATest : CustomBossTest
{
    public const string SwitchVariable = "CBC_FAILURE_CLEANUP";

    /// <summary>What the failing test had, for the second to check</summary>
    internal static string? FailedFolder;

    internal static bool Asked => System.Environment.GetEnvironmentVariable(SwitchVariable) == "1";

    protected override IEnumerator Run()
    {
        if (!Asked)
        {
            TestRunReport.OnRequest(Name, $"fails on purpose; needs {SwitchVariable}=1, see FailedTestCleanupATest");
            yield break;
        }

        FailedFolder = TempFolder;
        PopupScreen.instance.ShowOkPopup("A popup the failing test leaves open");
        yield return WaitFor(() => PopupScreen.instance.GetFirstActivePopup() != null, "The popup opening");
        Fail("Failing on purpose, to check what is put back after a failed test");
    }
}

/// <summary>Checks what <see cref="FailedTestCleanupATest"/> left, run right after it</summary>
public class FailedTestCleanupBTest : CustomBossTest
{
    protected override IEnumerator Run()
    {
        if (!FailedTestCleanupATest.Asked)
        {
            TestRunReport.OnRequest(Name, $"needs {FailedTestCleanupATest.SwitchVariable}=1, see FailedTestCleanupATest");
            yield break;
        }

        AssertNotNull(FailedTestCleanupATest.FailedFolder, "FailedTestCleanupATest ran first");
        // Deleted in the same cleanup that puts the player's stores back
        Assert(!System.IO.Directory.Exists(FailedTestCleanupATest.FailedFolder),
            $"The failed test's folder is deleted: {FailedTestCleanupATest.FailedFolder}");
        Assert(PopupScreen.instance.GetFirstActivePopup() == null, "The failed test's popup is closed");
        yield break;
    }
}
