import { describe, expect, it } from 'vitest'
import motionSource from 'virtual:raw-source?path=./src/styles/tokens/_motion.scss&raw'

function reducedMotionBlock(source: string): string {
  const marker = '@media (prefers-reduced-motion: reduce)'
  const index = source.indexOf(marker)
  return index >= 0 ? source.slice(index) : ''
}

describe('MD3 动效令牌：页面切换柔和短位移', () => {
  it('定义旧页滑出淡出、新页滑入淡入时长与 16px 位移', () => {
    expect(motionSource).toMatch(/--md-sys-motion-duration-route:\s*260ms;/)
    expect(motionSource).toMatch(/--md-sys-motion-duration-route-exit:\s*160ms;/)
    expect(motionSource).toMatch(/--md-sys-motion-route-offset:\s*16px;/)
  })

  it('prefers-reduced-motion 下把页面切换时长归零', () => {
    const reduced = reducedMotionBlock(motionSource)

    expect(reduced).toContain('--md-sys-motion-duration-route: 0ms;')
    expect(reduced).toContain('--md-sys-motion-duration-route-exit: 0ms;')
  })
})
