using WuGesture.App.GestureEngine;

namespace WuGesture.App.Tests;

public sealed class ApplicationExclusionMatcherTests
{
    private static ExcludedApplicationConfig Rule(
        string name = "",
        string path = "",
        string displayName = "",
        bool disableEdgeActions = false,
        bool disableGestures = true)
    {
        return new ExcludedApplicationConfig
        {
            Name = name,
            Path = path,
            DisplayName = displayName,
            DisableGestures = disableGestures,
            DisableEdgeActions = disableEdgeActions
        };
    }

    [Fact]
    public void IsMatch_MatchesOnTheSameExecutablePath()
    {
        var rule = Rule(name: "notepad", path: @"C:\Tools\notepad.exe");

        Assert.True(ApplicationExclusionMatcher.IsMatch(rule, "other", @"c:\tools\NOTEPAD.exe"));
    }

    [Fact]
    public void IsMatch_FallsBackToTheProcessName()
    {
        var rule = Rule(name: "notepad", path: @"C:\Tools\notepad.exe");

        Assert.True(ApplicationExclusionMatcher.IsMatch(rule, "Notepad", @"D:\Portable\notepad.exe"));
        Assert.True(ApplicationExclusionMatcher.IsMatch(rule, "notepad", ""));
    }

    [Fact]
    public void IsMatch_RejectsDifferentApplications()
    {
        var rule = Rule(name: "notepad", path: @"C:\Tools\notepad.exe");

        Assert.False(ApplicationExclusionMatcher.IsMatch(rule, "code", @"C:\Tools\code.exe"));
    }

    [Fact]
    public void IsMatch_ComparesNamesWithoutDirectoryOrExtension()
    {
        var rule = Rule(name: @"C:\Windows\notepad.exe");

        Assert.True(ApplicationExclusionMatcher.IsMatch(rule, "notepad", ""));
        Assert.False(ApplicationExclusionMatcher.IsMatch(rule, "notepad-plus-plus", ""));
    }

    [Fact]
    public void IsMatch_IgnoresEmptyRules()
    {
        Assert.False(ApplicationExclusionMatcher.IsMatch(Rule(), "", ""));
        Assert.False(ApplicationExclusionMatcher.IsMatch(Rule(path: @"C:\Tools\notepad.exe"), "", ""));
    }

    [Fact]
    public void NormalizeApplications_DropsEmptyEntriesAndTrimsTheRest()
    {
        var rules = ApplicationExclusionMatcher.NormalizeApplications(
        [
            Rule(name: "  ", path: "  "),
            Rule(name: @" C:\Tools\notepad.exe ", path: " C:\\Tools\\notepad.exe ", displayName: " 记事本 ", disableEdgeActions: true),
            Rule(path: @"D:\Portable\code.exe")
        ]);

        Assert.Equal(2, rules.Count);
        Assert.Equal("notepad", rules[0].Name);
        Assert.Equal(@"C:\Tools\notepad.exe", rules[0].Path);
        Assert.Equal("记事本", rules[0].DisplayName);
        Assert.True(rules[0].DisableEdgeActions);
        Assert.True(rules[0].DisableGestures);
        // 只有路径的排除项保留空名称，运行时按路径匹配。
        Assert.Equal("", rules[1].Name);
        Assert.Equal(@"D:\Portable\code.exe", rules[1].Path);
        Assert.True(rules[1].DisableGestures);
        Assert.False(rules[1].DisableEdgeActions);
    }

    [Fact]
    public void NormalizeApplications_ReturnsAnEmptyListForMissingSource()
    {
        Assert.Empty(ApplicationExclusionMatcher.NormalizeApplications(null));
    }

    [Fact]
    public void NewExclusion_DefaultsToDisableGesturesAndKeepEdgeActionsEnabled()
    {
        var exclusion = new ExcludedApplicationConfig();

        Assert.True(exclusion.DisableGestures);
        Assert.False(exclusion.DisableEdgeActions);
    }

    [Fact]
    public void NormalizeApplications_PreservesExplicitlyDisabledGesturesAndEnabledEdgeActions()
    {
        var rules = ApplicationExclusionMatcher.NormalizeApplications(
        [
            Rule(name: "notepad", disableGestures: false, disableEdgeActions: true)
        ]);

        var rule = Assert.Single(rules);
        Assert.False(rule.DisableGestures);
        Assert.True(rule.DisableEdgeActions);
    }

    [Fact]
    public void IsGestureExcluded_RequiresTheGestureSwitch()
    {
        var matcher = new ApplicationExclusionMatcher(
        [
            Rule(name: "notepad", disableGestures: false, disableEdgeActions: true)
        ]);

        Assert.False(matcher.IsGestureExcluded("notepad", @"C:\Tools\notepad.exe"));
        Assert.False(matcher.IsGestureExcluded(IntPtr.Zero));

        matcher.Update([Rule(name: "notepad", disableGestures: true, disableEdgeActions: false)]);

        Assert.True(matcher.IsGestureExcluded("notepad", @"C:\Tools\notepad.exe"));
        Assert.False(matcher.IsGestureExcluded("code", @"C:\Tools\code.exe"));
    }

    [Fact]
    public void IsGestureExcluded_IsNotAffectedByDisableEdgeActions()
    {
        var matcher = new ApplicationExclusionMatcher(
        [
            Rule(name: "notepad", disableGestures: false, disableEdgeActions: true),
            Rule(name: "code", disableGestures: false, disableEdgeActions: false)
        ]);

        Assert.False(matcher.IsGestureExcluded("notepad", @"C:\Tools\notepad.exe"));
        Assert.False(matcher.IsGestureExcluded("code", @"C:\Tools\code.exe"));
    }

    [Fact]
    public void IsEdgeActionExcluded_RequiresTheEdgeActionSwitch()
    {
        var matcher = new ApplicationExclusionMatcher(
        [
            Rule(name: "notepad", disableGestures: true, disableEdgeActions: false)
        ]);

        Assert.False(matcher.IsEdgeActionExcluded("notepad", @"C:\Tools\notepad.exe"));
        Assert.False(matcher.IsEdgeActionExcluded());
        Assert.True(matcher.IsGestureExcluded("notepad", @"C:\Tools\notepad.exe"));

        matcher.Update([Rule(name: "notepad", disableGestures: false, disableEdgeActions: true)]);

        Assert.True(matcher.IsEdgeActionExcluded("notepad", @"C:\Tools\notepad.exe"));
        Assert.False(matcher.IsEdgeActionExcluded("code", @"C:\Tools\code.exe"));
    }

    [Fact]
    public void ExclusionSwitches_CanBeCombinedFreely()
    {
        var matcher = new ApplicationExclusionMatcher(
        [
            Rule(name: "gestures-only", disableGestures: true, disableEdgeActions: false),
            Rule(name: "edge-only", disableGestures: false, disableEdgeActions: true),
            Rule(name: "both", disableGestures: true, disableEdgeActions: true),
            Rule(name: "neither", disableGestures: false, disableEdgeActions: false)
        ]);

        Assert.True(matcher.IsGestureExcluded("gestures-only", @"C:\Tools\gestures-only.exe"));
        Assert.False(matcher.IsEdgeActionExcluded("gestures-only", @"C:\Tools\gestures-only.exe"));

        Assert.False(matcher.IsGestureExcluded("edge-only", @"C:\Tools\edge-only.exe"));
        Assert.True(matcher.IsEdgeActionExcluded("edge-only", @"C:\Tools\edge-only.exe"));

        Assert.True(matcher.IsGestureExcluded("both", @"C:\Tools\both.exe"));
        Assert.True(matcher.IsEdgeActionExcluded("both", @"C:\Tools\both.exe"));

        Assert.False(matcher.IsGestureExcluded("neither", @"C:\Tools\neither.exe"));
        Assert.False(matcher.IsEdgeActionExcluded("neither", @"C:\Tools\neither.exe"));
    }

    [Fact]
    public void Update_ClearsRuleFlagsWhenNoEntryEnablesASwitch()
    {
        var matcher = new ApplicationExclusionMatcher([Rule(name: "notepad")]);
        Assert.True(matcher.IsGestureExcluded("notepad", @"C:\Tools\notepad.exe"));

        matcher.Update([Rule(name: "notepad", disableGestures: false, disableEdgeActions: false)]);

        Assert.False(matcher.IsGestureExcluded("notepad", @"C:\Tools\notepad.exe"));
        Assert.False(matcher.IsEdgeActionExcluded("notepad", @"C:\Tools\notepad.exe"));
        Assert.False(matcher.IsGestureExcluded());
        Assert.False(matcher.IsEdgeActionExcluded());
    }
}
