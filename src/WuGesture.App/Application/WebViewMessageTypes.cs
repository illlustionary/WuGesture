namespace WuGesture.App;

internal static class WebViewMessageTypes
{
    public const string GetStatus = "get-status";
    public const string UiReady = "ui-ready";
    public const string SelectApplication = "select-application";
    public const string PickApplicationWindow = "pick-application-window";
    public const string OpenApplicationFolder = "open-application-folder";
    public const string OpenDataFolder = "open-data-folder";
    public const string SetPortableMode = "set-portable-mode";
    public const string StartGestureRecording = "start-gesture-recording";
    public const string StopGestureRecording = "stop-gesture-recording";
    public const string SetGesturePaused = "set-gesture-paused";
    public const string SetUserPaused = "set-user-paused";
    public const string StartHotkeyRecording = "start-hotkey-recording";
    public const string StopHotkeyRecording = "stop-hotkey-recording";
    public const string SaveRules = "save-rules";
    public const string WebDavTest = "webdav-test";
    public const string WebDavSave = "webdav-save";
    public const string WebDavRestore = "webdav-restore";
    public const string ExportConfig = "export-config";
    public const string ImportConfig = "import-config";
    public const string ReloadRules = "reload-rules";
    public const string ResetRules = "reset-rules";
    public const string PreviewLevelOsd = "preview-level-osd";
    public const string PreviewGestureHint = "preview-gesture-hint";
    public const string DiagnoseBrightness = "diagnose-brightness";
    public const string StartOverlayPositioning = "start-overlay-positioning";
    public const string StopOverlayPositioning = "stop-overlay-positioning";
    public const string CheckUpdate = "check-update";
    public const string StartUpdate = "start-update";
    public const string CancelUpdate = "cancel-update";
    public const string OpenUpdatePage = "open-update-page";

    public const string GestureRecorded = "gesture-recorded";
    public const string GestureActionFailed = "gesture-action-failed";
    public const string EdgeActionFailed = "edge-action-failed";
    public const string HotkeyRecorded = "hotkey-recorded";
    public const string Status = "status";
    public const string WindowState = "window-state";
    public const string Rules = "rules";
    public const string ApplicationSelected = "application-selected";
    public const string ConfigResult = "config-result";
    public const string WebDavResult = "webdav-result";
    public const string OverlayPositioning = "overlay-positioning";
    public const string BrightnessDiagnostic = "brightness-diagnostic";
    public const string UpdateAvailable = "update-available";
    public const string UpdateNone = "update-none";
    public const string UpdateError = "update-error";
    public const string UpdateProgress = "update-progress";
    public const string UpdateFailed = "update-failed";
    public const string UpdateRestarting = "update-restarting";
    public const string UpdateCompleted = "update-completed";
}
