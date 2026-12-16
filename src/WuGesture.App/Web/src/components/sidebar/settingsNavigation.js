/**
 * 侧栏设置区导航与折叠分组配置。
 * 两个折叠分组互斥展开（手风琴），单页入口直接放在分组之后。
 */
export const SIDEBAR_SETTINGS_GROUPS = [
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
  },
  {
    key: 'behavior',
    title: '手势&行为',
    icon: 'gauge',
    items: [
      { to: '/settings/sensitivity', label: '手势灵敏度', icon: 'gauge' },
      { to: '/settings/app-behavior', label: '应用行为', icon: 'toggle-left' }
    ]
  }
]

export const SIDEBAR_SETTINGS_LINKS = [{ to: '/settings/backup', label: '备份&恢复', icon: 'cloud' }]

function normalizePath(path) {
  return String(path ?? '').replace(/\/+$/, '') || '/'
}

export function getSettingsGroupByPath(path) {
  const current = normalizePath(path)
  return SIDEBAR_SETTINGS_GROUPS.find(group => group.items.some(item => item.to === current)) ?? null
}

export function getSettingsGroupKeyByPath(path) {
  return getSettingsGroupByPath(path)?.key ?? ''
}

/** 手风琴切换：点击已展开分组会收起，点击另一分组会展开它并自动收起原分组。 */
export function nextExpandedSettingsGroup(currentKey, toggledKey) {
  return currentKey === toggledKey ? '' : toggledKey
}
