import { describe, expect, it } from 'vitest'
import { DEFAULT_UI_SETTINGS } from '@/constants/gestureEditorUiDefaults'
import {
  MAX_TRAJECTORY_POINTS,
  buildTrajectoryPathData,
  buildTrajectoryStyle,
  getTrajectoryLength,
  normalizeTrajectory,
  resolveTrajectoryDurationMs,
  synthesizePatternTrajectory
} from './gestureTrajectory'

describe('normalizeTrajectory', () => {
  it('非数组或有效点不足两个时返回空数组', () => {
    expect(normalizeTrajectory(null)).toEqual([])
    expect(normalizeTrajectory(undefined)).toEqual([])
    expect(normalizeTrajectory('Right')).toEqual([])
    expect(normalizeTrajectory({ 0: [0, 0] })).toEqual([])
    expect(normalizeTrajectory([])).toEqual([])
    expect(normalizeTrajectory([[10, 20]])).toEqual([])
    expect(
      normalizeTrajectory([
        [10, 20],
        [NaN, 30]
      ])
    ).toEqual([])
  })

  it('过滤非法点并四舍五入、clamp 到 0..1000', () => {
    expect(
      normalizeTrajectory([
        [0, 0],
        [NaN, 5],
        [10, Infinity],
        ['10', '20'],
        [10, 20, 30],
        'bad',
        [2000, -5],
        [1500.4, 999.6],
        [10.4, 10.6]
      ])
    ).toEqual([
      [0, 0],
      [1000, 0],
      [1000, 1000],
      [10, 11]
    ])
  })

  it('返回新数组且不修改输入', () => {
    const input = [
      [10.4, 20.6],
      [30, 40]
    ]
    const snapshot = JSON.parse(JSON.stringify(input))
    const result = normalizeTrajectory(input)

    expect(result).toEqual([
      [10, 21],
      [30, 40]
    ])
    expect(result).not.toBe(input)
    expect(result[0]).not.toBe(input[0])
    expect(input).toEqual(snapshot)
  })

  it('超过 512 点时等距抽样并保留首尾，不截断尾部', () => {
    const input = Array.from({ length: 600 }, (_, index) => [index, index])
    const result = normalizeTrajectory(input)

    expect(result).toHaveLength(MAX_TRAJECTORY_POINTS)
    expect(result[0]).toEqual([0, 0])
    expect(result[MAX_TRAJECTORY_POINTS - 1]).toEqual([599, 599])
    expect(result[1]).toEqual([1, 1])
    expect(result[256]).toEqual([300, 300])
    expect(result[result.length - 2][0]).toBeLessThan(599)
  })
})

describe('buildTrajectoryPathData', () => {
  it('空轨迹返回空字符串', () => {
    expect(buildTrajectoryPathData([])).toBe('')
    expect(buildTrajectoryPathData(null)).toBe('')
    expect(buildTrajectoryPathData([[1, 2]])).toBe('')
  })

  it('生成 M/L 路径并归一化坐标', () => {
    expect(
      buildTrajectoryPathData([
        [10.4, 20.6],
        [30, 40],
        [500, 1000]
      ])
    ).toBe('M 10 21 L 30 40 L 500 1000')
  })
})

describe('getTrajectoryLength 与 resolveTrajectoryDurationMs', () => {
  it('累加折线欧氏距离', () => {
    expect(getTrajectoryLength([])).toBe(0)
    expect(
      getTrajectoryLength([
        [0, 0],
        [300, 400]
      ])
    ).toBe(500)
    expect(
      getTrajectoryLength([
        [0, 0],
        [0, 100],
        [100, 100]
      ])
    ).toBe(200)
  })

  it('按 1200 单位/秒换算时长并限制在 400..1600ms', () => {
    expect(resolveTrajectoryDurationMs([])).toBe(400)
    expect(
      resolveTrajectoryDurationMs([
        [0, 0],
        [100, 0]
      ])
    ).toBe(400)
    expect(
      resolveTrajectoryDurationMs([
        [0, 0],
        [300, 400]
      ])
    ).toBe(417)
    expect(
      resolveTrajectoryDurationMs([
        [0, 0],
        [1000, 0]
      ])
    ).toBe(833)
    expect(
      resolveTrajectoryDurationMs([
        [0, 0],
        [1000, 0],
        [1000, 1000],
        [0, 1000]
      ])
    ).toBe(1600)
  })
})

describe('synthesizePatternTrajectory', () => {
  it('空方向或未知方向返回空数组', () => {
    expect(synthesizePatternTrajectory('')).toEqual([])
    expect(synthesizePatternTrajectory('   ')).toEqual([])
    expect(synthesizePatternTrajectory('Unknown')).toEqual([])
    expect(synthesizePatternTrajectory(null)).toEqual([])
  })

  it('Right 生成向右的居中水平折线', () => {
    expect(synthesizePatternTrajectory('Right')).toEqual([
      [150, 500],
      [850, 500]
    ])
    expect(synthesizePatternTrajectory('right')).toEqual(synthesizePatternTrajectory('Right'))
    expect(synthesizePatternTrajectory('Down')).toEqual([
      [500, 150],
      [500, 850]
    ])
  })

  it('Down, Right 生成先下后右的三点折线', () => {
    expect(synthesizePatternTrajectory('Down, Right')).toEqual([
      [150, 150],
      [150, 850],
      [850, 850]
    ])
    expect(synthesizePatternTrajectory('down,right')).toEqual(synthesizePatternTrajectory('Down, Right'))
  })

  it('八个方向都生成合法点集且所有片段等长', () => {
    for (const direction of ['Right', 'DownRight', 'Down', 'DownLeft', 'Left', 'UpLeft', 'Up', 'UpRight']) {
      const points = synthesizePatternTrajectory(direction)
      expect(points).toHaveLength(2)
      expect(getTrajectoryLength(points)).toBeGreaterThan(600)
      for (const [x, y] of points) {
        expect(Number.isInteger(x)).toBe(true)
        expect(Number.isInteger(y)).toBe(true)
        expect(x).toBeGreaterThanOrEqual(0)
        expect(x).toBeLessThanOrEqual(1000)
        expect(y).toBeGreaterThanOrEqual(0)
        expect(y).toBeLessThanOrEqual(1000)
      }
    }

    const points = synthesizePatternTrajectory('Up, DownRight, Left')
    expect(points).toHaveLength(4)
    const segmentLengths = points.slice(1).map((point, index) => {
      const [prevX, prevY] = points[index]
      return Math.hypot(point[0] - prevX, point[1] - prevY)
    })
    for (const length of segmentLengths) {
      expect(length).toBeGreaterThan(690)
      expect(length).toBeLessThan(710)
    }
    expect(segmentLengths[0]).toBeCloseTo(segmentLengths[1], -1)
    expect(segmentLengths[1]).toBeCloseTo(segmentLengths[2], -1)
  })
})

describe('buildTrajectoryStyle', () => {
  const mouseTrail = {
    inactiveColor: '#111111',
    activeColor: '#222222',
    inactiveOpacity: 50,
    activeOpacity: 80,
    inactiveThickness: 2,
    activeThickness: 4
  }

  it('按激活状态读取轨迹线设置', () => {
    expect(buildTrajectoryStyle(mouseTrail, false, 'thumbnail')).toEqual({
      color: '#111111',
      opacity: 0.5,
      strokeWidth: 2
    })
    expect(buildTrajectoryStyle(mouseTrail, true, 'thumbnail')).toEqual({
      color: '#222222',
      opacity: 0.8,
      strokeWidth: 4
    })
  })

  it('全屏尺寸按比例放大粗细', () => {
    expect(buildTrajectoryStyle(mouseTrail, true, 'fullscreen')).toEqual({
      color: '#222222',
      opacity: 0.8,
      strokeWidth: 12
    })
    expect(buildTrajectoryStyle(mouseTrail, false, 'fullscreen').strokeWidth).toBe(6)
  })

  it('设置缺失时回退到默认轨迹线设置', () => {
    const defaults = DEFAULT_UI_SETTINGS.mouseTrail

    expect(buildTrajectoryStyle(null, false)).toEqual({
      color: defaults.inactiveColor,
      opacity: defaults.inactiveOpacity / 100,
      strokeWidth: defaults.inactiveThickness
    })
    expect(buildTrajectoryStyle(undefined, true)).toEqual({
      color: defaults.activeColor,
      opacity: defaults.activeOpacity / 100,
      strokeWidth: defaults.activeThickness
    })
    expect(buildTrajectoryStyle({}, true, 'thumbnail')).toEqual({
      color: defaults.activeColor,
      opacity: defaults.activeOpacity / 100,
      strokeWidth: defaults.activeThickness
    })
    expect(buildTrajectoryStyle({ activeColor: '#abcdef' }, true, 'thumbnail')).toEqual({
      color: '#abcdef',
      opacity: defaults.activeOpacity / 100,
      strokeWidth: defaults.activeThickness
    })
  })
})
