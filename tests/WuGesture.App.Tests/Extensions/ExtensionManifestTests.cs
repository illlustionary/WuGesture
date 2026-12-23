using System.Text.Json.Nodes;
using WuGesture.App.Extensions;

namespace WuGesture.App.Tests.Extensions;

[Collection("Extensions")]
public sealed class ExtensionManifestTests : IDisposable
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

    [Fact]
    public void Parse_UnknownFields_AreIgnored()
    {
        var json = ExtensionTestEnvironment.MutateManifest(node =>
        {
            node["futureField"] = new JsonObject { ["nested"] = 1 };
            node["anotherUnknown"] = "ignored";
        });

        var result = Parse(json);

        Assert.Equal(ExtensionStatus.Loaded, result.Status);
    }

    [Fact]
    public void Parse_OptionalFieldWrongType_ReturnsManifestInvalid()
    {
        var json = ExtensionTestEnvironment.MutateManifest(node => node["license"] = 123);

        var result = Parse(json);

        Assert.Equal(ExtensionStatus.ManifestInvalid, result.Status);
    }

    [Fact]
    public void Parse_MissingKeywords_DefaultsToEmptyList()
    {
        var json = ExtensionTestEnvironment.BuildMinimalManifest();

        var result = Parse(json);

        Assert.Equal(ExtensionStatus.Loaded, result.Status);
        var manifest = Assert.IsType<ExtensionManifest>(result.Manifest);
        Assert.Empty(manifest.Keywords);
    }

    [Fact]
    public void Parse_NullKeywords_ReturnsEmptyList()
    {
        var json = """
            {
              "schemaVersion": 1,
              "id": "test.extension",
              "name": "测试扩展",
              "version": "1.0.0",
              "entryAssembly": "WuGesture.TestExtensions.dll",
              "entryType": "WuGesture.TestExtensions.TestExtension",
              "apiVersion": 1,
              "minHostVersion": "1.0.0",
              "keywords": null
            }
            """;

        var result = Parse(json);

        Assert.Equal(ExtensionStatus.Loaded, result.Status);
        var manifest = Assert.IsType<ExtensionManifest>(result.Manifest);
        Assert.Empty(manifest.Keywords);
    }

    [Fact]
    public void Parse_ValidKeywords_TrimsDropsEmptyDeduplicatesAndLimitsToEight()
    {
        var json = ExtensionTestEnvironment.MutateManifest(node =>
            node["keywords"] = new JsonArray(
                "  导航  ",
                "",
                "   ",
                "手势",
                "手势",
                "NAV",
                "nav",
                " k1 ",
                "k2",
                "k3",
                "k4",
                "k5",
                "k6",
                "k7",
                "k8"));

        var result = Parse(json);

        Assert.Equal(ExtensionStatus.Loaded, result.Status);
        var manifest = Assert.IsType<ExtensionManifest>(result.Manifest);
        Assert.Equal(["导航", "手势", "NAV", "k1", "k2", "k3", "k4", "k5"], manifest.Keywords);
    }

    [Fact]
    public void Parse_KeywordsWithBlankAndDuplicateItems_KeepsFirstUniqueEntryIgnoringCaseAndWhitespace()
    {
        var json = ExtensionTestEnvironment.MutateManifest(node =>
            node["keywords"] = new JsonArray("   ", "", "任务栏", " 任务栏 ", "任务栏"));

        var result = Parse(json);

        Assert.Equal(ExtensionStatus.Loaded, result.Status);
        var manifest = Assert.IsType<ExtensionManifest>(result.Manifest);
        Assert.Equal(["任务栏"], manifest.Keywords);
    }

    [Fact]
    public void Parse_KeywordsNotArray_ReturnsManifestInvalid()
    {
        JsonNode?[] invalidValues = ["手势", 123, true, new JsonObject { ["term"] = "手势" }];
        foreach (var value in invalidValues)
        {
            var json = ExtensionTestEnvironment.MutateManifest(node => node["keywords"] = value?.DeepClone());

            var result = Parse(json);

            Assert.Equal(ExtensionStatus.ManifestInvalid, result.Status);
            Assert.Null(result.Manifest);
            Assert.Equal("清单字段 keywords 必须是字符串数组。", result.Error);
        }
    }

    [Fact]
    public void Parse_KeywordsWithNonStringElement_ReturnsManifestInvalid()
    {
        JsonArray[] invalidArrays =
        [
            new JsonArray("手势", 42),
            new JsonArray("手势", true),
            new JsonArray("手势", new JsonObject { ["term"] = "导航" }),
            new JsonArray("手势", null)
        ];
        foreach (var array in invalidArrays)
        {
            var json = ExtensionTestEnvironment.MutateManifest(node => node["keywords"] = array.DeepClone());

            var result = Parse(json);

            Assert.Equal(ExtensionStatus.ManifestInvalid, result.Status);
            Assert.Null(result.Manifest);
            Assert.Equal("清单字段 keywords 的所有元素必须是字符串。", result.Error);
        }
    }

    [Fact]
    public void NormalizeKeywords_TrimsDropsEmptyDeduplicatesAndCapsAtEight()
    {
        var normalized = ExtensionManifest.NormalizeKeywords(["  a ", "", "   ", "A", "b", "c", "d", "e", "f", "g", "h", "i", "j"]);

        Assert.Equal(["a", "b", "c", "d", "e", "f", "g", "h"], normalized);
    }

    [Fact]
    public void NormalizeKeywords_EmptyOrBlankInput_ReturnsEmptyList()
    {
        Assert.Empty(ExtensionManifest.NormalizeKeywords(Array.Empty<string>()));
        Assert.Empty(ExtensionManifest.NormalizeKeywords(["", "   ", "\t"]));
    }

    private ExtensionManifestParseResult Parse(
        string json,
        string folderName = ExtensionTestEnvironment.DefaultExtensionId,
        Version? hostVersion = null)
    {
        return ExtensionManifest.Parse(
            json,
            Path.Combine(env.ExtensionsDirectory, folderName),
            hostVersion ?? HostVersion);
    }
}
