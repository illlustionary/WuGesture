namespace WuGesture.App.GestureEngine;

internal sealed class ApplicationExclusionMatcher
{
    private IReadOnlyList<ExcludedApplicationConfig> applications;
    private bool hasPathRules;
    private bool hasGestureRules;
    private bool hasEdgeActionRules;

    public ApplicationExclusionMatcher(IEnumerable<ExcludedApplicationConfig>? applications = null)
    {
        this.applications = NormalizeApplications(applications);
        RefreshRuleFlags();
    }

    public void Update(IEnumerable<ExcludedApplicationConfig>? nextApplications)
    {
        applications = NormalizeApplications(nextApplications);
        RefreshRuleFlags();
    }

    public bool IsGestureExcluded()
    {
        return IsGestureExcluded(NativeMethods.GetForegroundWindow());
    }

    public bool IsGestureExcluded(IntPtr window)
    {
        if (!hasGestureRules)
        {
            return false;
        }

        return TryGetApplication(window, hasPathRules, out var appName, out var appPath) &&
            IsGestureExcluded(appName, appPath);
    }

    public bool IsEdgeActionExcluded()
    {
        if (!hasEdgeActionRules)
        {
            return false;
        }

        return TryGetApplication(NativeMethods.GetForegroundWindow(), hasPathRules, out var appName, out var appPath) &&
            IsEdgeActionExcluded(appName, appPath);
    }

    internal bool IsGestureExcluded(string appName, string appPath)
    {
        return hasGestureRules &&
            applications.Any(application =>
                application.DisableGestures && IsMatch(application, appName, appPath));
    }

    internal bool IsEdgeActionExcluded(string appName, string appPath)
    {
        return hasEdgeActionRules &&
            applications.Any(application =>
                application.DisableEdgeActions && IsMatch(application, appName, appPath));
    }

    internal static IReadOnlyList<ExcludedApplicationConfig> NormalizeApplications(IEnumerable<ExcludedApplicationConfig>? source)
    {
        return (source ?? [])
            .Select(application => new ExcludedApplicationConfig
            {
                Name = ApplicationIdentityNormalizer.NormalizeProcessName(application.Name),
                DisplayName = (application.DisplayName ?? "").Trim(),
                Path = (application.Path ?? "").Trim(),
                DisableGestures = application.DisableGestures,
                DisableEdgeActions = application.DisableEdgeActions
            })
            .Where(application => application.Name.Length > 0 || application.Path.Length > 0)
            .ToArray();
    }

    internal static bool IsMatch(ExcludedApplicationConfig application, string appName, string appPath)
    {
        if (!string.IsNullOrWhiteSpace(application.Path) &&
            !string.IsNullOrWhiteSpace(appPath) &&
            string.Equals(application.Path.Trim(), appPath.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return !string.IsNullOrWhiteSpace(application.Name) &&
            string.Equals(ApplicationIdentityNormalizer.NormalizeProcessName(application.Name), appName, StringComparison.OrdinalIgnoreCase);
    }

    private void RefreshRuleFlags()
    {
        hasPathRules = applications.Any(application => application.Path.Length > 0);
        hasGestureRules = applications.Any(application => application.DisableGestures);
        hasEdgeActionRules = applications.Any(application => application.DisableEdgeActions);
    }

    private static bool TryGetApplication(IntPtr window, bool includePath, out string appName, out string appPath)
    {
        appName = "";
        appPath = "";

        if (!WindowProcessCache.TryGet(window, includePath, out var process))
        {
            return false;
        }

        appName = ApplicationIdentityNormalizer.NormalizeProcessName(process.ProcessName);
        if (includePath)
        {
            appPath = process.ExecutablePath.Trim();
        }

        return appName.Length > 0 || appPath.Length > 0;
    }
}
