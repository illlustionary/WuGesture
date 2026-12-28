using System.Text.Json.Nodes;
using WuGesture.App.Extensions;

namespace WuGesture.App.Tests.Extensions;

[Collection("Extensions")]
public sealed partial class ExtensionManifestTests : IDisposable
{
    private static readonly Version HostVersion = new(1, 17, 0);
    private readonly ExtensionTestEnvironment env = new();

    public void Dispose()
    {
        env.Dispose();
    }

    [Fact]
    public void Parse_ValidManifest_ReturnsLoadedWithAllFields()
    {
        var json = ExtensionTestEnvironment.BuildManifest(
            name: "任务栏控制",
            version: "1.2.3",
            author: "illlustionary",
            description: "完全隐藏任务栏",
            license: "MIT",
            homepage: "https://example.com");

        var result = Parse(json);

        Assert.Equal(ExtensionStatus.Loaded, result.Status);
        Assert.True(result.IsValid);
        Assert.Null(result.Error);
        var manifest = Assert.IsType<ExtensionManifest>(result.Manifest);
        Assert.Equal(1, manifest.SchemaVersion);
        Assert.Equal(ExtensionTestEnvironment.DefaultExtensionId, manifest.Id);
        Assert.Equal("任务栏控制", manifest.Name);
        Assert.Equal("1.2.3", manifest.Version);
        Assert.Equal("illlustionary", manifest.Author);
        Assert.Equal("完全隐藏任务栏", manifest.Description);
        Assert.Equal(ExtensionTestEnvironment.PluginAssemblyFileName, manifest.EntryAssembly);
        Assert.Equal(ExtensionTestEnvironment.DefaultEntryType, manifest.EntryType);
        Assert.Equal(1, manifest.ApiVersion);
        Assert.Equal("1.0.0", manifest.MinHostVersion);
        Assert.Equal("MIT", manifest.License);
        Assert.Equal("https://example.com", manifest.Homepage);
        Assert.Equal(
            Path.Combine(env.ExtensionsDirectory, ExtensionTestEnvironment.DefaultExtensionId, ExtensionTestEnvironment.PluginAssemblyFileName),
            result.EntryAssemblyPath);
    }

    [Fact]
    public void Parse_MissingOptionalFields_DefaultsToEmptyStrings()
    {
        var json = ExtensionTestEnvironment.BuildMinimalManifest();

        var result = Parse(json);

        Assert.Equal(ExtensionStatus.Loaded, result.Status);
        var manifest = Assert.IsType<ExtensionManifest>(result.Manifest);
        Assert.Equal("", manifest.Author);
        Assert.Equal("", manifest.Description);
        Assert.Equal("", manifest.License);
        Assert.Equal("", manifest.Homepage);
    }

    [Theory]
    [InlineData("schemaVersion")]
    [InlineData("id")]
    [InlineData("name")]
    [InlineData("version")]
    [InlineData("entryAssembly")]
    [InlineData("entryType")]
    [InlineData("apiVersion")]
    [InlineData("minHostVersion")]
    public void Parse_MissingRequiredField_ReturnsManifestInvalid(string fieldName)
    {
        var json = ExtensionTestEnvironment.MutateManifest(node => node.Remove(fieldName));

        var result = Parse(json);

        Assert.Equal(ExtensionStatus.ManifestInvalid, result.Status);
        Assert.Null(result.Manifest);
        Assert.Contains(fieldName, result.Error);
    }

    [Fact]
    public void Parse_InvalidJson_ReturnsManifestInvalid()
    {
        var result = Parse("{ not valid json");

        Assert.Equal(ExtensionStatus.ManifestInvalid, result.Status);
        Assert.Null(result.Manifest);
        Assert.Contains("JSON", result.Error);
    }

    [Fact]
    public void Parse_NonObjectRoot_ReturnsManifestInvalid()
    {
        var result = Parse("[]");

        Assert.Equal(ExtensionStatus.ManifestInvalid, result.Status);
        Assert.Null(result.Manifest);
    }

    [Fact]
    public void Parse_IdNotMatchingDirectoryName_ReturnsManifestInvalid()
    {
        var json = ExtensionTestEnvironment.BuildManifest(id: "other.extension");

        var result = Parse(json);

        Assert.Equal(ExtensionStatus.ManifestInvalid, result.Status);
        Assert.Contains("文件夹名", result.Error);
    }

    [Theory]
    [InlineData("a")]
    [InlineData("Bad.Id")]
    [InlineData("-bad.id")]
    [InlineData(".bad.id")]
    [InlineData("bad_id")]
    [InlineData("bad id")]
    public void Parse_InvalidIdFormat_ReturnsManifestInvalid(string id)
    {
        var json = ExtensionTestEnvironment.BuildManifest(id: id);

        var result = Parse(json, folderName: id);

        Assert.Equal(ExtensionStatus.ManifestInvalid, result.Status);
        Assert.Contains("id", result.Error);
    }

    [Theory]
    [InlineData("../evil.dll")]
    [InlineData("..\\evil.dll")]
    [InlineData("/evil.dll")]
    [InlineData("\\evil.dll")]
    [InlineData("C:\\Windows\\evil.dll")]
    [InlineData("C:evil.dll")]
    [InlineData("sub/evil.dll")]
    [InlineData("sub\\evil.dll")]
    [InlineData("")]
    [InlineData("   ")]
    public void Parse_UnsafeEntryAssembly_ReturnsManifestInvalid(string entryAssembly)
    {
        var json = ExtensionTestEnvironment.BuildManifest(entryAssembly: entryAssembly);

        var result = Parse(json);

        Assert.Equal(ExtensionStatus.ManifestInvalid, result.Status);
        Assert.Null(result.Manifest);
    }
}
