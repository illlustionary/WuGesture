import { describe, expect, it } from 'vitest'
import appSource from 'virtual:raw-source?path=./src/App.vue&raw'
import {
  NESTED_TRANSITION_FADE_FORWARDS,
  NESTED_TRANSITION_META_KEY,
  SETTINGS_FADE_FORWARDS_TRANSITION,
  resolveAppRouteTransitionKey,
  resolveNestedRouteTransitionName,
  resolveNestedRouteViewKey,
  usesFadeForwardsTransition
} from './routeTransition'

const settingsMeta = { [NESTED_TRANSITION_META_KEY]: NESTED_TRANSITION_FADE_FORWARDS }

function settingsRoute(name: string) {
  return {
    name: `settings-${name}`,
    path: `/settings/${name}`,
    meta: settingsMeta,
    matched: [{ path: '/settings' }, { path: name, name: `settings-${name}` }]
  }
}

describe('路由过渡判定', () => {
  it('仅 nestedTransition=fade-forwards 的路由启用 FadeForwards 嵌套过渡', () => {
    expect(usesFadeForwardsTransition({ meta: settingsMeta })).toBe(true)
    expect(usesFadeForwardsTransition({ meta: {} })).toBe(false)
    expect(usesFadeForwardsTransition({})).toBe(false)
    expect(usesFadeForwardsTransition(null)).toBe(false)
  })
})

describe('resolveAppRouteTransitionKey', () => {
  it('设置子页切换统一落到父级 /settings 外壳 key，避免重建 NestedRouteView', () => {
    const keys = ['mouse-trail', 'gesture-hint', 'level-osd', 'app-behavior', 'sidebar', 'extensions', 'backup'].map(
      name => resolveAppRouteTransitionKey(settingsRoute(name))
    )

    expect(keys.every(key => key === '/settings')).toBe(true)
  })

  it('父级外壳有 name 时优先使用 name', () => {
    expect(
      resolveAppRouteTransitionKey({
        name: 'settings-mouse-trail',
        path: '/settings/mouse-trail',
        meta: settingsMeta,
        matched: [{ name: 'settings-shell', path: '/settings' }]
      })
    ).toBe('settings-shell')
  })

  it('缺少 matched 信息时安全回落到当前路由标识', () => {
    expect(
      resolveAppRouteTransitionKey({
        name: 'settings-mouse-trail',
        path: '/settings/mouse-trail',
        meta: settingsMeta,
        matched: []
      })
    ).toBe('settings-mouse-trail')
  })

  it('非设置路由保持按当前路由名/路径切换的原有行为', () => {
    expect(resolveAppRouteTransitionKey({ name: 'global', path: '/global', meta: {} })).toBe('global')
    expect(resolveAppRouteTransitionKey({ name: 'edge-corner', path: '/edge/corner' })).toBe('edge-corner')
    expect(resolveAppRouteTransitionKey({ path: '/dev/md3' })).toBe('/dev/md3')
  })
})

describe('NestedRouteView 过渡配置', () => {
  it('设置路由启用 settings-fade-forwards，其余嵌套路由保持直接渲染', () => {
    expect(resolveNestedRouteTransitionName({ meta: settingsMeta })).toBe(SETTINGS_FADE_FORWARDS_TRANSITION)
    expect(resolveNestedRouteTransitionName({ meta: {} })).toBe('')
    expect(resolveNestedRouteTransitionName(null)).toBe('')
  })

  it('子路由 key 按子页名称区分不同设置页实例', () => {
    expect(resolveNestedRouteViewKey(settingsRoute('mouse-trail'))).toBe('settings-mouse-trail')
    expect(resolveNestedRouteViewKey({ path: '/settings/theme' })).toBe('/settings/theme')
  })

  it('App.vue 外层路由视图使用解析后的 key，并保留 route-slide 过渡', () => {
    expect(appSource).toContain('resolveAppRouteTransitionKey(viewRoute)')
    expect(appSource).toContain('name="route-slide"')
  })
})
