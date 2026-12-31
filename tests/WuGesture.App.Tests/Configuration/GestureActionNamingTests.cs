using WuGesture.App.Configuration;
using WuGesture.App.Extensions;

namespace WuGesture.App.Tests;

public sealed class GestureActionNamingTests
{
    [Fact]
    public void Resolve_PrefersCustomNameThenLibraryNameThenDefaultName()
    {
        var action = TestData.Window("toggle-maximize");
        var context = new GestureActionNameContext(
            [new GestureActionDefinition { Id = "act_1", Name = "最大化窗口" }],
            []);

        Assert.Equal("我的窗口", context.Resolve("  我的窗口  ", "act_1", action));
        Assert.Equal("最大化窗口", context.Resolve("", "act_1", action));
        Assert.Equal("窗口：最大化/还原", context.Resolve("", "missing", action));
    }

    [Theory]
    [InlineData("toggle-maximize", "窗口：最大化/还原")]
    [InlineData("toggle-topmost", "窗口：置顶/取消置顶")]
    [InlineData("minimize", "窗口：最小化")]
    [InlineData("close", "窗口：关闭窗口")]
    [InlineData("unknown", "窗口控制")]
    public void GetDefaultActionName_WindowOperations(string operation, string expected)
    {
        var context = new GestureActionNameContext([], []);

        Assert.Equal(expected, context.GetDefaultActionName(TestData.Window(operation)));
    }

    [Fact]
    public void GetDefaultActionName_VolumeBrightnessProgramAndHotkey()
    {
        var context = new GestureActionNameContext([], []);

        Assert.Equal("静音", context.GetDefaultActionName(TestData.Volume(GestureConfigContract.Operations.Mute)));
        Assert.Equal(
            "音量-5",
            context.GetDefaultActionName(TestData.Volume(GestureConfigContract.Operations.Decrease, 0)));
        Assert.Equal(
            "亮度+2",
            context.GetDefaultActionName(new GestureActionConfig
            {
                Type = GestureConfigContract.ActionTypes.Brightness,
                Operation = GestureConfigContract.Operations.Increase,
                Amount = 2
            }));
        Assert.Equal("notepad", context.GetDefaultActionName(TestData.Program(@"C:\Windows\notepad.exe")));
        Assert.Equal("打开文件或程序", context.GetDefaultActionName(new GestureActionConfig { Type = "program" }));
        Assert.Equal("快捷键：Alt + ←", context.GetDefaultActionName(TestData.Hotkey("Alt", "Left")));
        Assert.Equal("快捷键", context.GetDefaultActionName(TestData.Hotkey()));
    }

    [Fact]
    public void GetDefaultActionName_ExtensionUsesDisplayNameThenIdentifierThenFallback()
    {
        var context = new GestureActionNameContext(
            [],
            [
                new ExtensionSnapshot(
                    "test.extension",
                    "示例扩展",
                    "1.0.0",
                    "author",
                    "",
                    "MIT",
                    ExtensionStatus.Loaded,
                    true,
                    1,
                    "",
                    null,
                    [
                        new ExtensionActionSnapshot("hide", "隐藏任务栏", null),
                        new ExtensionActionSnapshot("nameless", "", null)
                    ])
            ]);

        Assert.Equal("隐藏任务栏", context.GetDefaultActionName(TestData.Extension("test.extension", "hide")));
        Assert.Equal(
            "扩展: test.extension/nameless",
            context.GetDefaultActionName(TestData.Extension("test.extension", "nameless")));
        Assert.Equal("扩展: test.extension/", context.GetDefaultActionName(TestData.Extension("test.extension", "")));
        Assert.Equal("扩展动作", context.GetDefaultActionName(TestData.Extension("", "")));
    }
}
