using Hub.Core;

namespace Hub.Tests;

public static class GameKeyboardTests
{
    public static void TestFocusWaitsForAWindowThatActivatesLate()
    {
        int checks = 0, slept = 0;
        bool focused = GameKeyboard.WaitUntil(() => ++checks >= 9, 1500, ms => slept += ms);
        Check.True(focused, "focused");
        Check.True(slept > 150, $"waited past the old fixed 150 ms: {slept}");
    }

    public static void TestFocusGivesUpWhenTheWindowNeverActivates()
    {
        int slept = 0;
        bool focused = GameKeyboard.WaitUntil(() => false, 1500, ms => slept += ms);
        Check.True(!focused, "focused");
        Check.True(slept >= 1500 && slept < 1600, $"slept {slept}");
    }
}
