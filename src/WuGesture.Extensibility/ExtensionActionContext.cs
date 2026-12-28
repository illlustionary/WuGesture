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
    /// v1 宿主三条入口（手势、边缘操作、扩展页手动执行）均不注入，始终为 <see langword="null"/>；保留待 v2。
    /// </summary>
    [Obsolete("v1 宿主不会注入 ShowToast 回调（始终为 null），该成员保留待 v2。")]
    public Action<string, int>? ShowToast { get; init; }
}
