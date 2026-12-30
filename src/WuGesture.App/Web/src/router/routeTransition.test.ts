import { describe, expect, it } from 'vitest'
import appSource from 'virtual:raw-source?path=./src/App.vue&raw'
import { resolveAppRouteTransitionKey } from './routeTransition'

describe('路由过渡 key', () => {
  it('按实际路径区分页面，包括动态参数与嵌套子页', () => {
    expect(resolveAppRouteTransitionKey({ path: '/global', name: 'global' })).toBe('/global')
    expect(resolveAppRouteTransitionKey({ path: '/app/code.exe', name: 'app-scope' })).toBe('/app/code.exe')
    expect(resolveAppRouteTransitionKey({ path: '/app/msedge.exe', name: 'app-scope' })).toBe('/app/msedge.exe')
    expect(resolveAppRouteTransitionKey({ path: '/category/浏览器和编辑器', name: 'category-scope' })).toBe(
      '/category/浏览器和编辑器'
    )
    expect(resolveAppRouteTransitionKey({ path: '/settings/mouse-trail', name: 'settings-mouse-trail' })).toBe(
      '/settings/mouse-trail'
    )
    expect(resolveAppRouteTransitionKey({ path: '/settings/gesture-hint', name: 'settings-gesture-hint' })).toBe(
      '/settings/gesture-hint'
    )
    expect(resolveAppRouteTransitionKey({ path: '/edge/corner', name: 'edge-corner' })).toBe('/edge/corner')
    expect(resolveAppRouteTransitionKey({ path: '/edge/friction', name: 'edge-friction' })).toBe('/edge/friction')
  })

  it('缺少 path 时回退到路由名', () => {
    expect(resolveAppRouteTransitionKey({ name: 'global' })).toBe('global')
    expect(resolveAppRouteTransitionKey({})).toBe('')
  })

  it('App.vue 外层路由视图使用解析后的 key，并串行执行旧页轻移淡出后新页轻移淡入', () => {
    expect(appSource).toContain('resolveAppRouteTransitionKey(viewRoute)')
    expect(appSource).toContain('name="route-fade"')
    expect(appSource).toContain('mode="out-in"')
    expect(appSource).toContain('.route-fade-enter-active')
    expect(appSource).toContain('.route-fade-leave-active')
    expect(appSource).toContain('opacity var(--md-sys-motion-duration-route)')
    expect(appSource).toContain('transform var(--md-sys-motion-duration-route)')
    expect(appSource).toContain('opacity var(--md-sys-motion-duration-route-exit)')
    expect(appSource).toContain('transform var(--md-sys-motion-duration-route-exit)')
    expect(appSource).toMatch(
      /\.route-fade-leave-active\s*\{[\s\S]*?opacity var\(--md-sys-motion-duration-route-exit\) var\(--md-sys-motion-easing-emphasized-accelerate\)/
    )
    expect(appSource).toContain('.route-fade-enter-from')
    expect(appSource).toContain('transform: translateX(var(--md-sys-motion-route-offset))')
    expect(appSource).toContain('.route-fade-leave-to')
    expect(appSource).toContain('transform: translateX(calc(-1 * var(--md-sys-motion-route-offset)))')
  })
})
