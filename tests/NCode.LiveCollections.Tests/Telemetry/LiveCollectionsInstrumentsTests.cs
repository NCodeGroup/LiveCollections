// Copyright © NCode Group
// SPDX-License-Identifier: Apache-2.0

using NCode.LiveCollections.Telemetry;

namespace NCode.LiveCollections.Tests.Telemetry;

public class LiveCollectionsInstrumentsTests
{
    #region For Tests

    [Fact]
    public void For_WhenCalledTwiceWithOneMeterFactory_ReturnsOneInstance()
    {
        using var meterFactory = new TestMeterFactory();

        var first = LiveCollectionsInstruments.For(meterFactory);
        var second = LiveCollectionsInstruments.For(meterFactory);

        Assert.Same(first, second);
    }

    [Fact]
    public void For_WhenCalledWithTwoMeterFactories_ReturnsTwoInstances()
    {
        using var firstFactory = new TestMeterFactory();
        using var secondFactory = new TestMeterFactory();

        var first = LiveCollectionsInstruments.For(firstFactory);
        var second = LiveCollectionsInstruments.For(secondFactory);

        Assert.NotSame(first, second);
    }

    #endregion
}
