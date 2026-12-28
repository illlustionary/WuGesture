/**
 * 侧栏设置区导航与折叠分组配置。
 * 一个折叠分组（手风琴）与分组之后的单页入口。
 */
export type IconName = string
export interface SidebarSettingsItem {
  to: string
  label: string
  icon: IconName
}

export interface SidebarSettingsGroup {
  key: string
  title: string
  icon: IconName
  items: SidebarSettingsItem[]
}

export const SIDEBAR_SETTINGS_GROUPS: readonly SidebarSettingsGroup[] = [
  {
    key: 'appearance',
    title: '外观&提示',
    icon: 'sparkle',
    items: [
      { to: '/settings/theme', label: '主题&外观', icon: 'sparkle' },
      { to: '/settings/sidebar', label: '侧栏', icon: 'panel-left' },
      { to: '/settings/mouse-trail', label: '轨迹线', icon: 'spline' },
      { to: '/settings/gesture-hint', label: '手势提示', icon: 'message-square' },
      { to: '/settings/level-osd', label: '音量&亮度提示', icon: 'monitor' }
    ]
  }
]

export const SIDEBAR_SETTINGS_LINKS: readonly SidebarSettingsItem[] = [
  { to: '/settings/app-behavior', label: '应用行为', icon: 'toggle-left' },
  { to: '/settings/extensions', label: '扩展', icon: 'briefcase' },
  { to: '/settings/backup', label: '备份&恢复', icon: 'cloud' }
]

function normalizePath(path: string | null | undefined): string {
  return String(path ?? '').replace(/\/+$/, '') || '/'
}

export function getSettingsGroupByPath(path: string | null | undefined): SidebarSettingsGroup | null {
  const current = normalizePath(path)
  return SIDEBAR_SETTINGS_GROUPS.find(group => group.items.some(item => item.to === current)) ?? null
}

export function getSettingsGroupKeyByPath(path: string | null | undefined): string {
  return getSettingsGroupByPath(path)?.key ?? ''
}

/** 手风琴切换：点击已展开分组会收起，点击另一分组会展开它并自动收起原分组。 */
export function nextExpandedSettingsGroup(currentKey: string, toggledKey: string): string {
  return currentKey === toggledKey ? '' : toggledKey
}
