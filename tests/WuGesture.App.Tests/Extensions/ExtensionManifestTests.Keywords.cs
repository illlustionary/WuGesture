using System.Text.Json.Nodes;
using WuGesture.App.Extensions;

namespace WuGesture.App.Tests.Extensions;

public sealed partial class ExtensionManifestTests
{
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
              "entryAssembly": "WuGesture.ExtensionTestFixtures.dll",
              "entryType": "WuGesture.ExtensionTestFixtures.TestExtension",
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
