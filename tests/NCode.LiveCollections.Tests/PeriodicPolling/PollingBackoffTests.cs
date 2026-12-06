// Copyright © NCode Group
// SPDX-License-Identifier: Apache-2.0

using NCode.LiveCollections.PeriodicPolling;

namespace NCode.LiveCollections.Tests.PeriodicPolling;

public class PollingBackoffTests
{
    #region GetDelay Tests

    [Fact]
    public void GetDelay_WhenFailuresRepeat_DoublesTheDelay()
    {
        var oneMinute = TimeSpan.FromMinutes(1);
        var cap = TimeSpan.FromMinutes(16);
        var random = new FixedRandomSource(0);
        var backoff = new PollingBackoff(oneMinute, cap, random);

        var first = backoff.GetDelay(1);
        var second = backoff.GetDelay(2);
        var third = backoff.GetDelay(3);

        var twoMinutes = TimeSpan.FromMinutes(2);
        var fourMinutes = TimeSpan.FromMinutes(4);
        TimeSpan[] expected = [oneMinute, twoMinutes, fourMinutes];
        TimeSpan[] actual = [first, second, third];
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void GetDelay_WhenTheDoublingPassesTheCap_StopsAtTheCap()
    {
        var oneMinute = TimeSpan.FromMinutes(1);
        var cap = TimeSpan.FromMinutes(4);
        var random = new FixedRandomSource(0);
        var backoff = new PollingBackoff(oneMinute, cap, random);

        var atTheCap = backoff.GetDelay(3);
        var wellPastTheCap = backoff.GetDelay(10);

        var twoMinutes = TimeSpan.FromMinutes(2);
        TimeSpan[] expected = [twoMinutes, twoMinutes];
        TimeSpan[] actual = [atTheCap, wellPastTheCap];
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void GetDelay_WhenTheRandomValueIsHalf_WaitsThreeQuartersOfTheCeiling()
    {
        var oneMinute = TimeSpan.FromMinutes(1);
        var cap = TimeSpan.FromMinutes(8);
        var random = new FixedRandomSource(0.5);
        var backoff = new PollingBackoff(oneMinute, cap, random);

        var delay = backoff.GetDelay(1);

        var expected = TimeSpan.FromSeconds(90);
        Assert.Equal(expected, delay);
    }

    [Fact]
    public void GetDelay_WhenTheRandomValueIsJustBelowOne_StaysBelowTheCeiling()
    {
        var oneMinute = TimeSpan.FromMinutes(1);
        var cap = TimeSpan.FromMinutes(8);
        var justBelowOne = Math.BitDecrement(1.0);
        var random = new FixedRandomSource(justBelowOne);
        var backoff = new PollingBackoff(oneMinute, cap, random);

        var delay = backoff.GetDelay(1);

        var twoMinutes = TimeSpan.FromMinutes(2);
        var oneTick = TimeSpan.FromTicks(1);
        var justUnderTwo = twoMinutes - oneTick;
        Assert.InRange(delay, oneMinute, justUnderTwo);
    }

    [Fact]
    public void GetDelay_WhenTheFailureCountIsTheLargest_ReturnsHalfTheCap()
    {
        var oneMinute = TimeSpan.FromMinutes(1);
        var cap = TimeSpan.FromMinutes(4);
        var random = new FixedRandomSource(0);
        var backoff = new PollingBackoff(oneMinute, cap, random);

        var delay = backoff.GetDelay(int.MaxValue);

        var expected = TimeSpan.FromMinutes(2);
        Assert.Equal(expected, delay);
    }

    [Fact]
    public void GetDelay_WithTheLongestCap_StaysBelowTheCap()
    {
        var oneMinute = TimeSpan.FromMinutes(1);
        var cap = PollingBackoff.LongestMaxDelay;
        var justBelowOne = Math.BitDecrement(1.0);
        var random = new FixedRandomSource(justBelowOne);
        var backoff = new PollingBackoff(oneMinute, cap, random);

        var delay = backoff.GetDelay(int.MaxValue);

        var halfCap = cap / 2;
        Assert.InRange(delay, halfCap, cap);
    }

    #endregion
}
