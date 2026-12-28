namespace WuGesture.App;

/// <summary>
/// 自绘标题栏的窗体侧接线：把绘制、命中测试和窗口消息转发给 <see cref="TitleBarController"/>，
/// 只保留必须由 <see cref="Form"/> 自身处理的 <c>WM_NCCALCSIZE</c> 基类调用和托盘隐藏保护。
/// </summary>
internal sealed partial class MainForm
{
    private const int WmNcCalcSize = 0x0083;
    private const int WmShowWindow = 0x0018;

    private readonly TitleBarController titleBar;

    private void ConfigureTitleBarPainting()
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
        UpdateStyles();
    }

    /// <summary>
    /// Hosts the WebView so the painted title bar keeps its own strip above the web content.
    /// </summary>
    private Panel CreateContentHost()
    {
        var host = new Panel
        {
            Dock = DockStyle.Fill
        };
        Controls.Add(host);
        titleBar.AttachContentHost(host);
        return host;
    }

    internal void ApplyTitleBarTheme(Color captionColor, Color textColor, bool useDarkPalette)
    {
        titleBar.ApplyTheme(captionColor, textColor, useDarkPalette);
    }

    internal void ApplyTitleBarHidden(bool hidden)
    {
        titleBar.ApplyHidden(hidden);
    }

    private void ApplyTitleBarMetrics()
    {
        titleBar.ApplyMetrics();
    }

    private void InvalidateTitleBar()
    {
        titleBar.Invalidate();
    }

    private void DisposeTitleBarFonts()
    {
        titleBar.Dispose();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        titleBar.Paint(e.Graphics);
    }

    protected override void WndProc(ref Message m)
    {
        switch (m.Msg)
        {
            case WmNcCalcSize when m.WParam != IntPtr.Zero:
                // Let Windows compute the standard non-client layout first, then extend the client area.
                base.WndProc(ref m);
                titleBar.AdjustClientArea(ref m);
                return;
            case WmShowWindow when m.WParam != IntPtr.Zero && ShouldKeepWindowHidden():
                // Alt+Tab and Task View hold a snapshot of the windows that were visible when they opened.
                // Releasing the switcher can therefore ask the shell to show a form that has already been
                // hidden to the tray. That path does not run RestoreFromTray, so the WebView2 host is still
                // released and the window would paint an empty client area. The close request wins: refuse
                // the show, and hide once more through the message queue in case the shell completes its
                // ShowWindow call after this message returns.
                AppLogger.Information(
                    "MainForm",
                    "hidden-window-rehidden",
                    "An external activation tried to show the configuration window while it was hidden to the tray; keeping it hidden.");
                ForceHideWindow();
                BeginInvokeSafe(() =>
                {
                    if (ShouldKeepWindowHidden())
                    {
                        ForceHideWindow();
                    }
                });
                return;
        }

        if (titleBar.TryHandleMessage(ref m))
        {
            return;
        }

        base.WndProc(ref m);
    }
}
