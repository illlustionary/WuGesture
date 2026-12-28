namespace WuGesture.ExtensionTestFixtures;

/// <summary>
/// 跨加载上下文（ALC）观察插件行为的唯一通道：通过环境变量指向的标记文件追加行，
/// 因为每个 ALC 都有自己的静态状态，测试无法直接读取插件内部字段。
/// </summary>
internal static class TestMarker
{
    public const string EnvironmentVariableName = "WUGESTURE_TEST_EXTENSION_MARKER";

    public static void Append(string line)
    {
        var path = Environment.GetEnvironmentVariable(EnvironmentVariableName);
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        File.AppendAllText(path, line + Environment.NewLine);
    }
}
