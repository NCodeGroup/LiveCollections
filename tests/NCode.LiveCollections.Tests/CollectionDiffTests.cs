// Copyright © NCode Group
// SPDX-License-Identifier: Apache-2.0

using System.Collections.Immutable;

namespace NCode.LiveCollections.Tests;

public class CollectionDiffTests
{
    #region Constructor Tests

    [Fact]
    public void Constructor_WithItems_ExposesThemAsAddedAndRemoved()
    {
        ImmutableArray<int> added = [1, 2];
        ImmutableArray<int> removed = [3];

        var diff = new CollectionDiff<int>(added, removed);

        int[] expectedAdded = [1, 2];
        int[] expectedRemoved = [3];
        Assert.Equal<int>(expectedAdded, diff.Added);
        Assert.Equal<int>(expectedRemoved, diff.Removed);
    }

    [Fact]
    public void Constructor_WithDefaultArrays_ExposesEmptyArrays()
    {
        var diff = new CollectionDiff<int>(default, default);

        Assert.Empty(diff.Added);
        Assert.Empty(diff.Removed);
    }

    [Fact]
    public void Constructor_WhenAddedIsDefault_TreatsAddedAsEmpty()
    {
        ImmutableArray<int> removed = [3];

        var diff = new CollectionDiff<int>(default, removed);

        int[] expectedRemoved = [3];
        Assert.Empty(diff.Added);
        Assert.Equal<int>(expectedRemoved, diff.Removed);
        Assert.False(diff.IsEmpty);
    }

    [Fact]
    public void Constructor_WhenRemovedIsDefault_TreatsRemovedAsEmpty()
    {
        ImmutableArray<int> added = [1, 2];

        var diff = new CollectionDiff<int>(added, default);

        int[] expectedAdded = [1, 2];
        Assert.Equal<int>(expectedAdded, diff.Added);
        Assert.Empty(diff.Removed);
        Assert.False(diff.IsEmpty);
    }

    #endregion

    #region IsEmpty Property Tests

    [Fact]
    public void IsEmpty_WhenAddedAndRemovedAreEmpty_ReturnsTrue()
    {
        ImmutableArray<int> added = [];
        ImmutableArray<int> removed = [];
        var diff = new CollectionDiff<int>(added, removed);

        Assert.True(diff.IsEmpty);
    }

    [Fact]
    public void IsEmpty_WhenAddedHasItems_ReturnsFalse()
    {
        ImmutableArray<int> added = [1];
        ImmutableArray<int> removed = [];
        var diff = new CollectionDiff<int>(added, removed);

        Assert.False(diff.IsEmpty);
    }

    [Fact]
    public void IsEmpty_WhenRemovedHasItems_ReturnsFalse()
    {
        ImmutableArray<int> added = [];
        ImmutableArray<int> removed = [1];
        var diff = new CollectionDiff<int>(added, removed);

        Assert.False(diff.IsEmpty);
    }

    #endregion

    #region Compute Tests

    [Fact]
    public void Compute_WhenAnItemIsAdded_ReturnsItAsAddedOnly()
    {
        int[] previous = [1, 2];
        int[] current = [1, 2, 3];

        var diff = CollectionDiff.Compute(previous, current);

        int[] expectedAdded = [3];
        Assert.Equal<int>(expectedAdded, diff.Added);
        Assert.Empty(diff.Removed);
    }

    [Fact]
    public void Compute_WhenAnItemIsRemoved_ReturnsItAsRemovedOnly()
    {
        int[] previous = [1, 2, 3];
        int[] current = [1, 3];

        var diff = CollectionDiff.Compute(previous, current);

        int[] expectedRemoved = [2];
        Assert.Equal<int>(expectedRemoved, diff.Removed);
        Assert.Empty(diff.Added);
    }

    [Fact]
    public void Compute_WhenItemsAreReordered_ReturnsAnEmptyDiff()
    {
        int[] previous = [1, 2, 3];
        int[] current = [3, 1, 2];

        var diff = CollectionDiff.Compute(previous, current);

        Assert.True(diff.IsEmpty);
    }

    [Fact]
    public void Compute_WhenBothAreEmpty_ReturnsAnEmptyDiff()
    {
        int[] previous = [];
        int[] current = [];

        var diff = CollectionDiff.Compute(previous, current);

        Assert.True(diff.IsEmpty);
    }

    [Fact]
    public void Compute_WhenADuplicateIsAdded_ReturnsTheExtraOccurrenceOnly()
    {
        int[] previous = [1, 2];
        int[] current = [1, 2, 1];

        var diff = CollectionDiff.Compute(previous, current);

        int[] expectedAdded = [1];
        Assert.Equal<int>(expectedAdded, diff.Added);
        Assert.Empty(diff.Removed);
    }

    [Fact]
    public void Compute_WhenADuplicateIsRemoved_ReturnsTheMissingOccurrenceOnly()
    {
        int[] previous = [1, 1, 2];
        int[] current = [1, 2];

        var diff = CollectionDiff.Compute(previous, current);

        int[] expectedRemoved = [1];
        Assert.Equal<int>(expectedRemoved, diff.Removed);
        Assert.Empty(diff.Added);
    }

    [Fact]
    public void Compute_WhenItemsAreAdded_ListsThemInTheCurrentCollectionsOrder()
    {
        int[] previous = [2];
        int[] current = [3, 2, 1];

        var diff = CollectionDiff.Compute(previous, current);

        int[] expectedAdded = [3, 1];
        Assert.Equal<int>(expectedAdded, diff.Added);
    }

    [Fact]
    public void Compute_WhenItemsAreRemoved_ListsThemInThePreviousCollectionsOrder()
    {
        int[] previous = [3, 2, 1];
        int[] current = [2];

        var diff = CollectionDiff.Compute(previous, current);

        int[] expectedRemoved = [3, 1];
        Assert.Equal<int>(expectedRemoved, diff.Removed);
    }

    [Fact]
    public void Compute_WithTheDefaultComparer_ReturnsItemsThatDifferInCaseAsChanges()
    {
        string[] previous = ["a"];
        string[] current = ["A"];

        var diff = CollectionDiff.Compute(previous, current);

        string[] expectedAdded = ["A"];
        string[] expectedRemoved = ["a"];
        Assert.Equal<string>(expectedAdded, diff.Added);
        Assert.Equal<string>(expectedRemoved, diff.Removed);
    }

    [Fact]
    public void Compute_WithACustomComparer_ReturnsTheAddedAndRemovedItems()
    {
        string[] previous = ["a", "b"];
        string[] current = ["B", "c"];
        var comparer = StringComparer.OrdinalIgnoreCase;

        var diff = CollectionDiff.Compute(previous, current, comparer);

        string[] expectedAdded = ["c"];
        string[] expectedRemoved = ["a"];
        Assert.Equal<string>(expectedAdded, diff.Added);
        Assert.Equal<string>(expectedRemoved, diff.Removed);
    }

    [Fact]
    public void Compute_WithACustomComparer_ReturnsAnEmptyDiffForItemsItCallsEqual()
    {
        string[] previous = ["a", "B"];
        string[] current = ["A", "b"];
        var comparer = StringComparer.OrdinalIgnoreCase;

        var diff = CollectionDiff.Compute(previous, current, comparer);

        Assert.True(diff.IsEmpty);
    }

    [Fact]
    public void Compute_WithACustomComparerWhenAnItemOccursMoreOften_ReturnsItsLastOccurrencesAsAdded()
    {
        string[] previous = ["a"];
        string[] current = ["A", "a"];
        var comparer = StringComparer.OrdinalIgnoreCase;

        var diff = CollectionDiff.Compute(previous, current, comparer);

        string[] expectedAdded = ["a"];
        Assert.Equal<string>(expectedAdded, diff.Added);
        Assert.Empty(diff.Removed);
    }

    [Fact]
    public void Compute_WithACustomComparerWhenAnItemOccursLessOften_ReturnsItsLastOccurrencesAsRemoved()
    {
        string[] previous = ["A", "a"];
        string[] current = ["a"];
        var comparer = StringComparer.OrdinalIgnoreCase;

        var diff = CollectionDiff.Compute(previous, current, comparer);

        string[] expectedRemoved = ["a"];
        Assert.Equal<string>(expectedRemoved, diff.Removed);
        Assert.Empty(diff.Added);
    }

    [Fact]
    public void Compute_WhenItemsAreNull_CountsThemLikeOtherItems()
    {
        string?[] previous = [null, "a"];
        string?[] current = [null, null, "a"];

        var diff = CollectionDiff.Compute(previous, current);

        string?[] expectedAdded = [null];
        Assert.Equal<string?>(expectedAdded, diff.Added);
        Assert.Empty(diff.Removed);
    }

    [Fact]
    public void Compute_WithAComparerThatRejectsNull_NeverPassesNullToIt()
    {
        string?[] previous = [null, "a"];
        string?[] current = ["A", null, null];
        var comparer = StringComparer.OrdinalIgnoreCase;

        var diff = CollectionDiff.Compute(previous, current, comparer);

        string?[] expectedAdded = [null];
        Assert.Equal<string?>(expectedAdded, diff.Added);
        Assert.Empty(diff.Removed);
    }

    [Fact]
    public void Compute_WhenGivenLazySequences_EnumeratesEachOnce()
    {
        var enumerations = 0;
        var previous = Lazy(1);
        var current = Lazy(2);

        _ = CollectionDiff.Compute(previous, current);

        Assert.Equal(2, enumerations);
        return;

        // A deferred sequence of one item that counts each time it starts to be enumerated.
        IEnumerable<int> Lazy(int item)
        {
            enumerations++;
            yield return item;
        }
    }

    [Fact]
    public void Compute_WhenPreviousIsNull_ThrowsArgumentNullException()
    {
        IEnumerable<int> previous = null!;
        IEnumerable<int> current = [1];

        var exception = Assert.Throws<ArgumentNullException>(() => CollectionDiff.Compute(previous, current));

        Assert.Equal("previous", exception.ParamName);
    }

    [Fact]
    public void Compute_WhenCurrentIsNull_ThrowsArgumentNullException()
    {
        IEnumerable<int> previous = [1];
        IEnumerable<int> current = null!;

        var exception = Assert.Throws<ArgumentNullException>(() => CollectionDiff.Compute(previous, current));

        Assert.Equal("current", exception.ParamName);
    }

    [Fact]
    public void Compute_WithAComparerWhenPreviousIsNull_ThrowsArgumentNullException()
    {
        IEnumerable<string> previous = null!;
        IEnumerable<string> current = ["a"];
        var comparer = StringComparer.OrdinalIgnoreCase;

        var exception = Assert.Throws<ArgumentNullException>(() => CollectionDiff.Compute(previous, current, comparer));

        Assert.Equal("previous", exception.ParamName);
    }

    [Fact]
    public void Compute_WithAComparerWhenCurrentIsNull_ThrowsArgumentNullException()
    {
        IEnumerable<string> previous = ["a"];
        IEnumerable<string> current = null!;
        var comparer = StringComparer.OrdinalIgnoreCase;

        var exception = Assert.Throws<ArgumentNullException>(() => CollectionDiff.Compute(previous, current, comparer));

        Assert.Equal("current", exception.ParamName);
    }

    [Fact]
    public void Compute_WhenComparerIsNull_ThrowsArgumentNullException()
    {
        IEnumerable<string> previous = ["a"];
        IEnumerable<string> current = ["b"];
        IEqualityComparer<string> comparer = null!;

        var exception = Assert.Throws<ArgumentNullException>(() => CollectionDiff.Compute(previous, current, comparer));

        Assert.Equal("comparer", exception.ParamName);
    }

    #endregion
}
