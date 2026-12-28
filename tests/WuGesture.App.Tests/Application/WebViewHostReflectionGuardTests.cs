using System.Reflection;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace WuGesture.App.Tests;

/// <summary>
/// WebViewHost 通过反射读取 WinForms WebView2 包装器的私有 controller 字段来挂起/恢复浏览器。
/// 这个字段不是公开契约，WebView2 SDK 升级时可能改名；这里守护字段名，让升级在测试阶段就失败，
/// 而不是在运行时悄悄退化成“隐藏后仍常驻内存”。
/// </summary>
public sealed class WebViewHostReflectionGuardTests
{
    [Fact]
    public void WebView2WrapperStillExposesThePrivateControllerField()
    {
        var field = typeof(WebView2).GetField(
            WebViewHost.ControllerFieldName,
            BindingFlags.Instance | BindingFlags.NonPublic);

        Assert.NotNull(field);
        Assert.False(field.IsStatic);
        Assert.False(field.IsInitOnly);
        Assert.True(typeof(CoreWebView2Controller).IsAssignableFrom(field.FieldType));
    }
}
