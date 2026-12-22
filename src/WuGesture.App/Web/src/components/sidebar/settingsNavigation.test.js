import { describe, expect, it } from 'vitest'
import {
  SIDEBAR_SETTINGS_GROUPS,
  SIDEBAR_SETTINGS_LINKS,
  getSettingsGroupByPath,
  getSettingsGroupKeyByPath,
  nextExpandedSettingsGroup
} from './settingsNavigation'

describe('侧栏设置导航分组', () => {
  it('只保留外观&提示一个折叠分组，包含主题与各类浮层入口', () => {
    expect(SIDEBAR_SETTINGS_GROUPS.map(group => [group.key, group.title, group.icon])).toEqual([
      ['appearance', '外观&提示', 'sparkle']
    ])
    expect(SIDEBAR_SETTINGS_GROUPS[0].items.map(item => [item.to, item.label])).toEqual([
      ['/settings/theme', '主题&外观'],
      ['/settings/sidebar', '侧栏'],
      ['/settings/mouse-trail', '轨迹线'],
      ['/settings/gesture-hint', '手势提示'],
      ['/settings/level-osd', '音量&亮度提示']
    ])
  })

  it('应用行为、扩展与备份&恢复是分组之后的单页入口', () => {
    expect(SIDEBAR_SETTINGS_LINKS).toEqual([
      { to: '/settings/app-behavior', label: '应用行为', icon: 'toggle-left' },
      { to: '/settings/extensions', label: '扩展', icon: 'briefcase' },
      { to: '/settings/backup', label: '备份&恢复', icon: 'cloud' }
    ])
  })

  it('按路由路径解析所属分组，忽略末尾斜杠', () => {
    expect(getSettingsGroupKeyByPath('/settings/theme')).toBe('appearance')
    expect(getSettingsGroupKeyByPath('/settings/level-osd/')).toBe('appearance')
    expect(getSettingsGroupKeyByPath('/settings/sensitivity')).toBe('')
    expect(getSettingsGroupKeyByPath('/settings/app-behavior')).toBe('')
    expect(getSettingsGroupByPath('/settings/backup')).toBeNull()
    expect(getSettingsGroupKeyByPath('/about')).toBe('')
    expect(getSettingsGroupKeyByPath('/settings/update')).toBe('')
  })

  it('手风琴切换：展开另一个分组时自动收起原分组，再次点击当前分组会收起', () => {
    expect(nextExpandedSettingsGroup('', 'appearance')).toBe('appearance')
    expect(nextExpandedSettingsGroup('appearance', 'other')).toBe('other')
    expect(nextExpandedSettingsGroup('other', 'other')).toBe('')
  })
})
