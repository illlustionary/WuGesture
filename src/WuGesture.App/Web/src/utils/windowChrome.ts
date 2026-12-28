/**
 * 根据标题栏隐藏设置与窗口最大化状态解析 App 根容器的样式类。
 *
 * - `hideTitleBar` 开启时附加 `app-shell--frameless`，仅作为“标题栏已隐藏”的标记
 *   （宿主隐藏整条自绘标题栏）；标题栏显示与隐藏两种模式下，右侧留白与内容圆角都生效。
 * - 窗口未最大化时附加 `app-shell--content-rounded`：整个应用最右侧留白 3px，
 *   右侧主内容容器 `.app-shell__content` 四角 8px 圆角（左侧边栏保持贴边直角、不参与圆角）；
 *   最大化时不附加，取消留白与圆角贴满屏幕。
 *
 * @param {{ appearance?: { hideTitleBar?: boolean } } | null | undefined} uiSettings 界面设置
 * @param {boolean | null | undefined} isWindowMaximized 窗口当前是否最大化
 * @returns {string[]} 需要附加到 `.app-shell` 的 class 列表
 */
export interface AppShellSettings {
  appearance?: {
    hideTitleBar?: boolean
  } | null
}

export function resolveAppShellClasses(
  uiSettings: AppShellSettings | null | undefined,
  isWindowMaximized: boolean | null | undefined = false
): string[] {
  const classes: string[] = []

  if (uiSettings?.appearance?.hideTitleBar) {
    classes.push('app-shell--frameless')
  }

  if (!isWindowMaximized) {
    classes.push('app-shell--content-rounded')
  }

  return classes
}
