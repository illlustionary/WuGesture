import { describe, expect, it } from 'vitest'
import { buildGestureSegments, GESTURE_DIRECTION_DETAILS } from './gestureDirectionSegments'

describe('buildGestureSegments', () => {
  it('按 arrow.svg 的向上基准给八个方向设置正确旋转', () => {
    expect(GESTURE_DIRECTION_DETAILS.Up.rotation).toBe(0)
    expect(GESTURE_DIRECTION_DETAILS.Down.rotation).toBe(180)
    expect(GESTURE_DIRECTION_DETAILS.Left.rotation).toBe(-90)
    expect(GESTURE_DIRECTION_DETAILS.Right.rotation).toBe(90)
    expect(GESTURE_DIRECTION_DETAILS.UpLeft.rotation).toBe(-45)
    expect(GESTURE_DIRECTION_DETAILS.UpRight.rotation).toBe(45)
    expect(GESTURE_DIRECTION_DETAILS.DownLeft.rotation).toBe(-135)
    expect(GESTURE_DIRECTION_DETAILS.DownRight.rotation).toBe(135)
  })

  it('拆分手势文本并保留未知片段的原始文本', () => {
    const segments = buildGestureSegments('Up, Down，Left Unknown', '')

    expect(segments.map(segment => segment.value)).toEqual(['Up', 'Down', 'Left', 'Unknown'])
    expect(segments[0]).toMatchObject({ label: '向上', rotation: 0, isDirection: true })
    expect(segments[3]).toMatchObject({ label: 'Unknown', rotation: 0, isDirection: false })
  })

  it('滚轮向上不旋转，滚轮向下旋转 180 度', () => {
    const up = buildGestureSegments('', 'up')
    const down = buildGestureSegments('', 'down')

    expect(up).toHaveLength(1)
    expect(up[0]).toMatchObject({ label: '滚轮向上', rotation: 0, isWheel: true })
    expect(down).toHaveLength(1)
    expect(down[0]).toMatchObject({ label: '滚轮向下', rotation: 180, isWheel: true })
  })

  it('忽略无效滚轮修饰', () => {
    expect(buildGestureSegments('Up', 'left')).toHaveLength(1)
  })
})
