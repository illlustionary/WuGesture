import { describe, expect, it } from 'vitest'
import nestedRouteViewSource from 'virtual:raw-source?path=./src/components/layout/NestedRouteView.vue&raw'

describe('NestedRouteView 设置子页 FadeForwards 过渡', () => {
  it('设置路由通过内部 Transition 与子页 key 承载过渡', () => {
    expect(nestedRouteViewSource).toContain('resolveNestedRouteTransitionName')
    expect(nestedRouteViewSource).toContain('resolveNestedRouteViewKey(viewRoute)')
    expect(nestedRouteViewSource).toContain('<Transition :name="transitionName">')
    expect(nestedRouteViewSource).toContain('nested-route-frame')
    expect(nestedRouteViewSource).toContain('background: var(--md-sys-color-surface)')
  })

  it('新页自右侧偏移位置滑入淡入，旧页向右移动并快速淡出', () => {
    const enterActive = nestedRouteViewSource.match(/\.settings-fade-forwards-enter-active\s*\{([^}]*)\}/)?.[1] ?? ''
    const leaveActive = nestedRouteViewSource.match(/\.settings-fade-forwards-leave-active\s*\{([^}]*)\}/)?.[1] ?? ''
    const enterFrom = nestedRouteViewSource.match(/\.settings-fade-forwards-enter-from\s*\{([^}]*)\}/)?.[1] ?? ''
    const leaveTo = nestedRouteViewSource.match(/\.settings-fade-forwards-leave-to\s*\{([^}]*)\}/)?.[1] ?? ''

    expect(enterActive).toContain('opacity var(--md-sys-motion-duration-route-fade-in)')
    expect(enterActive).toContain('transform var(--md-sys-motion-duration-route-fade)')
    expect(enterActive).toContain('var(--md-sys-motion-easing-emphasized)')
    expect(leaveActive).toContain('position: absolute')
    expect(leaveActive).toContain('pointer-events: none')
    expect(leaveActive).toContain('opacity var(--md-sys-motion-duration-route-fade-out)')
    expect(leaveActive).toContain('transform var(--md-sys-motion-duration-route-fade)')
    expect(enterFrom).toContain('opacity: 0')
    expect(enterFrom).toContain('transform: translateX(var(--md-sys-motion-route-fade-offset))')
    expect(leaveTo).toContain('opacity: 0')
    expect(leaveTo).toContain('transform: translateX(var(--md-sys-motion-route-fade-offset))')
  })
})
