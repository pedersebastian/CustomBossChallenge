using System;

namespace CustomBossChallenge.Api.Testing;

/// <summary>
/// A test too slow for the quick suite (#246): it only runs in the full suite, or in a quick run that names it in
/// <c>CBC_TESTS</c> because its area changed. New tests are in the quick suite unless they get this mark; a test
/// that takes more than about 20 seconds should get it. How long each test takes is in Tests/TestDurations.json, which
/// .github/scripts/Check-TestBudget.ps1 keeps each suite's total in budget with.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class FullSuiteOnlyAttribute : Attribute
{
    public string Reason { get; }

    public FullSuiteOnlyAttribute(string reason) => Reason = reason;
}
