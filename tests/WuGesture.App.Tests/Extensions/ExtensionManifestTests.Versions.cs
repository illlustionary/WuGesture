using System.Text.Json.Nodes;
using WuGesture.App.Extensions;

namespace WuGesture.App.Tests.Extensions;

public sealed partial class ExtensionManifestTests
{
    [Fact]
    public void Parse_ApiVersionHigherThanSdk_ReturnsApiUnsupported()
    {
        var json = ExtensionTestEnvironment.BuildManifest(apiVersion: 2);

        var result = Parse(json);

        Assert.Equal(ExtensionStatus.ApiUnsupported, result.Status);
        Assert.NotNull(result.Manifest);
        Assert.NotNull(result.EntryAssemblyPath);
        Assert.Contains("2", result.Error);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Parse_ApiVersionBelowOne_ReturnsManifestInvalid(int apiVersion)
    {
        var json = ExtensionTestEnvironment.BuildManifest(apiVersion: apiVersion);

        var result = Parse(json);

        Assert.Equal(ExtensionStatus.ManifestInvalid, result.Status);
        Assert.Null(result.Manifest);
    }

    [Fact]
    public void Parse_ApiVersionNotInteger_ReturnsManifestInvalid()
    {
        JsonNode?[] invalidValues = [1.5, "1", null];
        foreach (var value in invalidValues)
        {
            var json = ExtensionTestEnvironment.MutateManifest(node => node["apiVersion"] = value?.DeepClone());

            var result = Parse(json);

            Assert.Equal(ExtensionStatus.ManifestInvalid, result.Status);
        }
    }

    [Theory]
    [InlineData("1.18.0")]
    [InlineData("1.17.1")]
    [InlineData("2.0")]
    public void Parse_MinHostVersionHigherThanHost_ReturnsHostTooOld(string minHostVersion)
    {
        var json = ExtensionTestEnvironment.BuildManifest(minHostVersion: minHostVersion);

        var result = Parse(json, hostVersion: HostVersion);

        Assert.Equal(ExtensionStatus.HostTooOld, result.Status);
        Assert.NotNull(result.Manifest);
        Assert.Contains(minHostVersion, result.Error);
    }

    [Theory]
    [InlineData("1.17.0")]
    [InlineData("1.17")]
    [InlineData("1.0.0")]
    public void Parse_MinHostVersionAtOrBelowHost_ReturnsLoaded(string minHostVersion)
    {
        var json = ExtensionTestEnvironment.BuildManifest(minHostVersion: minHostVersion);

        var result = Parse(json, hostVersion: HostVersion);

        Assert.Equal(ExtensionStatus.Loaded, result.Status);
    }

    [Fact]
    public void Parse_DebugHostVersionZero_SkipsMinHostVersionCheck()
    {
        var json = ExtensionTestEnvironment.BuildManifest(minHostVersion: "99.0.0");

        var result = Parse(json, hostVersion: new Version(0, 0, 0));

        Assert.Equal(ExtensionStatus.Loaded, result.Status);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("1")]
    [InlineData("1.2.3.4")]
    [InlineData("1.2.x")]
    [InlineData("")]
    public void Parse_InvalidMinHostVersionFormat_ReturnsManifestInvalid(string minHostVersion)
    {
        var json = ExtensionTestEnvironment.BuildManifest(minHostVersion: minHostVersion);

        var result = Parse(json);

        Assert.Equal(ExtensionStatus.ManifestInvalid, result.Status);
        Assert.Null(result.Manifest);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void Parse_UnsupportedSchemaVersion_ReturnsManifestInvalid(int schemaVersion)
    {
        var json = ExtensionTestEnvironment.BuildManifest(schemaVersion: schemaVersion);

        var result = Parse(json);

        Assert.Equal(ExtensionStatus.ManifestInvalid, result.Status);
    }
}
