namespace WuGesture.Extensibility;

/// <summary>
/// 宿主传给扩展动作的执行上下文。属性均为初始化时设置，动作实现只应读取。
/// </summary>
public sealed class ExtensionActionContext
{
    /// <summary>
    /// 手势起始窗口句柄；边缘操作或无法定位时可能为 <see cref="IntPtr.Zero"/>。
    /// </summary>
    public IntPtr TargetWindow { get; init; }

    /// <summary>
    /// 手势起点/光标的屏幕 X 坐标（物理像素）。
    /// </summary>
    public int CursorX { get; init; }

    /// <summary>
    /// 手势起点/光标的屏幕 Y 坐标（物理像素）。
    /// </summary>
    public int CursorY { get; init; }

    /// <summary>
    /// 宿主提示回调（可选）：参数依次为提示文本与显示时长（毫秒），调用方可留空。
    /// </summary>
    public Action<string, int>? ShowToast { get; init; }
}
