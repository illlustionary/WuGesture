/**
 * 侧栏三种显示模式：完整展开（expanded）、仅图标（rail）、收起后悬浮展开（collapsed）。
 * 底部切换按钮按该顺序循环，图标与提示文案由 SIDEBAR_MODE_CONTROLS 统一提供。
 */
export const SIDEBAR_MODES = Object.freeze({
  expanded: 'expanded',
  rail: 'rail',
  collapsed: 'collapsed'
})

export const SIDEBAR_MODE_ORDER = Object.freeze([SIDEBAR_MODES.expanded, SIDEBAR_MODES.rail, SIDEBAR_MODES.collapsed])

export const SIDEBAR_MODE_CONTROLS = Object.freeze({
  expanded: Object.freeze({ icon: 'panel-left-contract', label: '切换到仅图标' }),
  rail: Object.freeze({ icon: 'panel-left', label: '切换到悬浮展开' }),
  collapsed: Object.freeze({ icon: 'panel-left-expand', label: '切换为完整展开' })
})

export function resolveSidebarMode(sidebar) {
  if (sidebar?.collapsed) {
    return SIDEBAR_MODES.collapsed
  }

  return sidebar?.iconOnly ? SIDEBAR_MODES.rail : SIDEBAR_MODES.expanded
}

export function nextSidebarMode(mode) {
  const index = SIDEBAR_MODE_ORDER.indexOf(mode)
  if (index < 0) {
    return SIDEBAR_MODE_ORDER[0]
  }

  return SIDEBAR_MODE_ORDER[(index + 1) % SIDEBAR_MODE_ORDER.length]
}

export function sidebarSettingsForMode(mode) {
  if (mode === SIDEBAR_MODES.rail) {
    return { collapsed: false, iconOnly: true }
  }

  if (mode === SIDEBAR_MODES.collapsed) {
    return { collapsed: true, iconOnly: true }
  }

  return { collapsed: false, iconOnly: false }
}
