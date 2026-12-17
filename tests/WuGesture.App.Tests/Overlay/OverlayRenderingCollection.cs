namespace WuGesture.App.Tests;

/// <summary>
/// GDI+ 位图渲染测试共享 OsdIconLibrary 缓存的 GraphicsPath，串行执行避免并发使用同一路径报错。
/// </summary>
[CollectionDefinition("OverlayRendering", DisableParallelization = true)]
public sealed class OverlayRenderingCollectionDefinition
{
}
