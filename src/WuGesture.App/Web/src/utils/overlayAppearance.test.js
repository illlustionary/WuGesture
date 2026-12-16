import { describe, expect, it } from 'vitest'
import {
  computeLevelOsdPreviewMetrics,
  getGestureHintPreset,
  getLevelOsdPreset,
  resolveOverlayCardStyle
} from './overlayAppearance'

function expectPx(actual, expected) {
  expect(actual).toBeCloseTo(expected, 1)
}

describe('浮层外观预设', () => {
  it('follow 按界面风格映射造型，未知值回退经典预设', () => {
    expect(resolveOverlayCardStyle('follow', 'default')).toBe('classic')
    expect(resolveOverlayCardStyle('follow', 'expressive')).toBe('expressive')
    expect(resolveOverlayCardStyle('minimal', 'expressive')).toBe('minimal')
    expect(getGestureHintPreset('unknown')).toEqual(getGestureHintPreset('classic'))
    expect(getLevelOsdPreset('unknown')).toEqual(getLevelOsdPreset('classic'))
  })
})

describe('音量/亮度 OSD 预览尺寸换算', () => {
  it('经典造型的全部尺寸按实机常量乘以同一单位', () => {
    const scale = 0.86
    const metrics = computeLevelOsdPreviewMetrics('classic', 260, 120)

    expect(metrics.scale).toBeCloseTo(scale, 4)
    expect(metrics.unit).toBeCloseTo(scale, 2)
    expectPx(metrics.width, 260 * scale)
    expectPx(metrics.height, 120 * scale)
    expectPx(metrics.radius, 20 * scale)
    expectPx(metrics.padding, 20 * scale)
    expectPx(metrics.iconSize, 28 * scale)
    expectPx(metrics.rowTop, 16 * scale)
    expectPx(metrics.rowHeight, 52 * scale)
    expectPx(metrics.iconGap, 10 * scale)
    expectPx(metrics.labelGap, 6 * scale)
    expectPx(metrics.readingWidth, 96 * scale)
    expectPx(metrics.numberSize, 30 * scale)
    expectPx(metrics.labelSize, 13 * scale)
    expectPx(metrics.trackHeight, 4 * scale)
    expectPx(metrics.trackBottom, 24 * scale)
  })

  it('Expressive 造型的圆形图标、大号读数与粗进度条跟随同一单位', () => {
    const scale = 0.86
    const metrics = computeLevelOsdPreviewMetrics('expressive', 240, 220)

    expect(metrics.scale).toBeCloseTo(scale, 4)
    expectPx(metrics.width, 240 * scale)
    expectPx(metrics.height, 220 * scale)
    expectPx(metrics.radius, 32 * scale)
    expectPx(metrics.circleSize, 56 * scale)
    expectPx(metrics.circleTop, 28 * scale)
    expectPx(metrics.readingTop, 92 * scale)
    expectPx(metrics.readingHeight, 72 * scale)
    expectPx(metrics.readingInset, 16 * scale)
    expectPx(metrics.numberSize, 48 * scale)
    expectPx(metrics.padding, 24 * scale)
    expectPx(metrics.trackHeight, 12 * scale)
    expectPx(metrics.trackBottom, 24 * scale)
  })

  it('极简胶囊的进度条夹在图标右侧与读数左侧之间', () => {
    const scale = 250 / 300
    const metrics = computeLevelOsdPreviewMetrics('minimal', 300, 64)

    expect(metrics.scale).toBeCloseTo(scale, 4)
    expectPx(metrics.width, 250)
    expectPx(metrics.height, 64 * scale)
    expectPx(metrics.radius, 32 * scale)
    expectPx(metrics.padding, 20 * scale)
    expectPx(metrics.iconSize, 24 * scale)
    expectPx(metrics.readingWidth, 68 * scale)
    expectPx(metrics.numberSize, 20 * scale)
    expectPx(metrics.trackHeight, 6 * scale)
    expectPx(metrics.trackLeft, (20 + 24 + 12) * scale)
    expectPx(metrics.trackRight, (20 + 68 + 10) * scale)
  })

  it('自定义尺寸按实机比例系数缩放并夹在 0.55–1.6', () => {
    const small = computeLevelOsdPreviewMetrics('classic', 120, 100)
    expect(small.unit).toBeCloseTo(0.86 * 0.55, 2)
    expectPx(small.padding, 20 * 0.86 * 0.55)
    expectPx(small.iconSize, 28 * 0.86 * 0.55)

    const largeScale = Math.min(0.86, 250 / 480, 190 / 420)
    const large = computeLevelOsdPreviewMetrics('expressive', 480, 420)
    expect(large.unit).toBeCloseTo(largeScale * 1.6, 2)
    expectPx(large.circleSize, 56 * largeScale * 1.6)
    expectPx(large.numberSize, 48 * largeScale * 1.6)
  })

  it('圆角使用自定义值并夹到短边一半，极简预设取高度一半', () => {
    expectPx(computeLevelOsdPreviewMetrics('classic', 260, 120, 80).radius, 60 * 0.86)
    expectPx(computeLevelOsdPreviewMetrics('classic', 260, 120, 12).radius, 12 * 0.86)
    expectPx(computeLevelOsdPreviewMetrics('minimal', 300, 64).radius, 32 * (250 / 300))
  })

  it('三种造型使用统一的字族', () => {
    for (const style of ['classic', 'expressive', 'minimal']) {
      expect(computeLevelOsdPreviewMetrics(style, 300, 200).fontFamily).toBe(
        '"Segoe UI", "Microsoft YaHei", sans-serif'
      )
    }
  })
})
