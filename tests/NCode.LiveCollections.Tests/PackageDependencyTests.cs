// Copyright © NCode Group
// SPDX-License-Identifier: Apache-2.0

using System.Reflection;
using System.Runtime.Versioning;

namespace NCode.LiveCollections.Tests;

public class PackageDependencyTests
{
    #region GetReferencedAssemblies Tests

    [Theory]
    [InlineData(typeof(DefaultRegistration))]
    [InlineData(typeof(ICollectionDataSourceFactory))]
    public void GetReferencedAssemblies_WhenMicrosoftExtensions_MatchTargetFrameworkMajorVersion(Type typeInPackage)
    {
        var assembly = typeInPackage.Assembly;
        var targetFramework = assembly.GetCustomAttribute<TargetFrameworkAttribute>();
        Assert.NotNull(targetFramework);
        var expectedMajor = new FrameworkName(targetFramework.FrameworkName).Version.Major;

        var references = assembly
            .GetReferencedAssemblies()
            .Where(x => x.Name is { } name && name.StartsWith("Microsoft.Extensions.", StringComparison.Ordinal))
            .ToList();

        Assert.NotEmpty(references);
        Assert.All(references, x => Assert.Equal(expectedMajor, x.Version?.Major));
    }

    #endregion

    #region GetCustomAttributes Tests

    [Theory]
    [InlineData(typeof(DefaultRegistration))]
    [InlineData(typeof(ICollectionDataSourceFactory))]
    public void GetCustomAttributes_WhenPackageIsTrimAndAotCompatible_DeclaresBothInAssemblyMetadata(
        Type typeInPackage
    )
    {
        var metadata = typeInPackage
            .Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .Select(attribute => (attribute.Key, attribute.Value))
            .ToList();

        Assert.Contains(("IsTrimmable", "True"), metadata);
        Assert.Contains(("IsAotCompatible", "True"), metadata);
    }

    #endregion
}
