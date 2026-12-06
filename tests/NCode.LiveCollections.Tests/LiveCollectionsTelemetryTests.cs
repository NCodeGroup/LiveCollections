// Copyright © NCode Group
// SPDX-License-Identifier: Apache-2.0

namespace NCode.LiveCollections.Tests;

public class LiveCollectionsTelemetryTests
{
    #region MeterName Tests

    [Fact]
    public void MeterName_Always_IsNCodeLiveCollections()
    {
        const string expected = "NCode.LiveCollections";

        Assert.Equal(expected, LiveCollectionsTelemetry.MeterName);
    }

    #endregion

    #region ActivitySourceName Tests

    [Fact]
    public void ActivitySourceName_Always_IsNCodeLiveCollections()
    {
        const string expected = "NCode.LiveCollections";

        Assert.Equal(expected, LiveCollectionsTelemetry.ActivitySourceName);
    }

    #endregion
}
