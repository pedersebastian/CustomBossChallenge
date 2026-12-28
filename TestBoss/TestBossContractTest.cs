using System.Collections;
using BTD_Mod_Helper.Api;
using CustomBossChallenge.Api;
using CustomBossChallenge.Api.Testing;

namespace CustomBossChallenge.TestBoss;

/// <summary>The ready-made test of a boss (<see cref="BossContractTest"/>), as a mod's own class has it, on the full test boss</summary>
public class TestBossContractTest : BossContractTest
{
    protected override ModCustomBoss Boss => ModContent.GetInstance<TestBossFull>();

    // The test boss is always built with the newest API and has no MinCbcVersion
    protected override bool ChecksMinCbcVersion => false;

    // The test boss is only in the list while a test asks for it
    protected override IEnumerator Run()
    {
        var before = System.Environment.GetEnvironmentVariable(TestBossFull.SwitchVariable);
        System.Environment.SetEnvironmentVariable(TestBossFull.SwitchVariable, "1");
        TestBossFull.Forget();
        try
        {
            yield return base.Run();
        }
        finally
        {
            TestBossFull.Forget();
            System.Environment.SetEnvironmentVariable(TestBossFull.SwitchVariable, before);
        }
    }
}
