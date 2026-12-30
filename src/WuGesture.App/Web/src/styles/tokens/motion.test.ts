import { describe, expect, it } from 'vitest'
import motionSource from 'virtual:raw-source?path=./src/styles/tokens/_motion.scss&raw'

function reducedMotionBlock(source: string): string {
  const marker = '@media (prefers-reduced-motion: reduce)'
  const index = source.indexOf(marker)
  return index >= 0 ? source.slice(index) : ''
}

describe('MD3 动效令牌：设置子页 FadeForwards', () => {
  it('定义总时长、淡入/淡出分段时间与位移上限', () => {
    expect(motionSource).toMatch(/--md-sys-motion-duration-route-fade:\s*450ms;/)
    expect(motionSource).toMatch(/--md-sys-motion-duration-route-fade-in:\s*338ms;/)
    expect(motionSource).toMatch(/--md-sys-motion-duration-route-fade-out:\s*113ms;/)
    expect(motionSource).toMatch(/--md-sys-motion-route-fade-offset:\s*min\(25%,\s*180px\);/)
  })

  it('prefers-reduced-motion 下把 FadeForwards 时长归零', () => {
    const reduced = reducedMotionBlock(motionSource)

    expect(reduced).toContain('--md-sys-motion-duration-route-fade: 0ms;')
    expect(reduced).toContain('--md-sys-motion-duration-route-fade-in: 0ms;')
    expect(reduced).toContain('--md-sys-motion-duration-route-fade-out: 0ms;')
  })
})
