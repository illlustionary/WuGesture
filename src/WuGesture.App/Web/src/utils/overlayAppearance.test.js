import { describe, expect, it } from 'vitest'
import {
  computeLevelOsdPreviewMetrics,
  GESTURE_HINT_PRESETS,
  getGestureHintPreset,
  getLevelOsdPreset,
  LEVEL_OSD_PRESETS,
  mapUiStyleToOverlayStyle,
  resolveOverlayCardStyle
} from './overlayAppearance'

function expectPx(actual, expected) {
  expect(actual).toBeCloseTo(expected, 1)
}

describe('浮层外观预设', () => {
  it('follow 按界面风格映射造型，未知值回退经典预设', () => {
    expect(resolveOverlayCardStyle('follow', 'default')).toBe('classic')
    expect(resolveOverlayCardStyle('follow', 'expressive')).toBe('expressive')
    expect(resolveOverlayCardStyle('follow', 'fluent')).toBe('fluent')
    expect(resolveOverlayCardStyle('fluent', 'expressive')).toBe('fluent')
    expect(resolveOverlayCardStyle('minimal', 'expressive')).toBe('minimal')
    expect(mapUiStyleToOverlayStyle('fluent')).toBe('fluent')
    expect(mapUiStyleToOverlayStyle(' FLUENT ')).toBe('fluent')
    expect(getGestureHintPreset('unknown')).toEqual(getGestureHintPreset('classic'))
    expect(getLevelOsdPreset('unknown')).toEqual(getLevelOsdPreset('classic'))
  })

  it('Fluent 预设与宿主 OverlayMetrics 数值一致', () => {
    expect(LEVEL_OSD_PRESETS.fluent).toEqual({ width: 300, height: 56, cornerRadius: 8 })
    expect(GESTURE_HINT_PRESETS.fluent).toEqual({ height: 48, cornerRadius: 8 })
    expect(getLevelOsdPreset('fluent')).toEqual({ width: 300, height: 56, cornerRadius: 8 })
    expect(getGestureHintPreset('fluent')).toEqual({ height: 48, cornerRadius: 8 })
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

  it('classic 行间距默认 24 保持原布局，调小/调大按卡片高度收敛', () => {
    const base = computeLevelOsdPreviewMetrics('classic', 260, 120)
    const tight = computeLevelOsdPreviewMetrics('classic', 260, 120, 0, 0)
    const wide = computeLevelOsdPreviewMetrics('classic', 260, 120, 0, 48)
    const clamped = computeLevelOsdPreviewMetrics('classic', 260, 120, 0, 999)

    expectPx(base.trackTop, 92 * 0.86)
    expectPx(base.trackBottom, 24 * 0.86)
    expectPx(tight.trackTop, 68 * 0.86)
    // 预设高度 120u 时行距最大 40u（底部保留 8u），因此 48 与 999 都收敛到 40u。
    expectPx(wide.trackTop, 108 * 0.86)
    expectPx(wide.trackBottom, 8 * 0.86)
    expect(wide.trackTop).toBe(clamped.trackTop)

    // 其它造型不使用该字段：trackTop 不因 classicRowGap 变化（expressive 记录自己的 trackTop）。
    const expressive = computeLevelOsdPreviewMetrics('expressive', 240, 220, 0, 0)
    expectPx(expressive.trackTop, (220 - 24 - 12) * 0.86)
  })

  it('文字/图标缩放百分比作用于四种造型，配置 25–400%，渲染实际生效收敛到 25–150%', () => {
    const classic = computeLevelOsdPreviewMetrics('classic', 260, 120, 0, 24, 150, 150)
    expectPx(classic.numberSize, 30 * 1.5 * 0.86)
    expectPx(classic.labelSize, 13 * 1.5 * 0.86)
    expectPx(classic.iconSize, 28 * 1.5 * 0.86)
    expectPx(classic.readingWidth, 96 * 1.5 * 0.86)

    const expressiveBase = computeLevelOsdPreviewMetrics('expressive', 240, 220)
    const expressive = computeLevelOsdPreviewMetrics('expressive', 240, 220, 0, 24, 150, 150)
    // 圆形图标在 150% 时受纵向可用空间收敛（不强制达到 150%），但必须大于默认且不压到进度条。
    expect(expressive.circleSize).toBeGreaterThan(expressiveBase.circleSize)
    expect(expressive.circleSize).toBeLessThanOrEqual(56 * 1.5 * 0.86)
    expectPx(expressive.numberSize, 48 * 1.5 * 0.86)
    expect(expressive.readingTop).toBeGreaterThan(expressiveBase.readingTop)
    expect(expressive.readingTop + expressive.readingHeight).toBeLessThan(expressive.trackTop)

    const fluent = computeLevelOsdPreviewMetrics('fluent', 300, 56, 0, 24, 150, 150)
    expectPx(fluent.iconSize, 24 * 1.5 * (250 / 300))
    expectPx(fluent.numberSize, 18 * 1.5 * (250 / 300))
    expectPx(fluent.labelSize, 12 * 1.5 * (250 / 300))
    expectPx(fluent.readingWidth, 60 * 1.5 * (250 / 300))

    const minimal = computeLevelOsdPreviewMetrics('minimal', 300, 64, 0, 24, 150, 150)
    expectPx(minimal.iconSize, 24 * 1.5 * (250 / 300))
    expectPx(minimal.numberSize, 20 * 1.5 * (250 / 300))
    expectPx(minimal.readingWidth, 68 * 1.5 * (250 / 300))
    expectPx(minimal.trackLeft, (20 + 24 * 1.5 + 12) * (250 / 300))
    expectPx(minimal.trackRight, (20 + 68 * 1.5 + 10) * (250 / 300))

    // 缩放下限 25%：文字缩小但读数预留宽度不缩小，避免布局抖动。
    const small = computeLevelOsdPreviewMetrics('classic', 260, 120, 0, 24, 25, 25)
    expectPx(small.numberSize, 30 * 0.25 * 0.86)
    expectPx(small.readingWidth, 96 * 0.86)

    // 契约值与滑块允许到 400%，预览渲染安全上限为 150%（与 150 输出一致）。
    const capped = computeLevelOsdPreviewMetrics('classic', 260, 120, 0, 24, 400, 400)
    expect(capped.numberSize).toBe(classic.numberSize)
    expect(capped.iconSize).toBe(classic.iconSize)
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

  it('Fluent 轻量横排：紧凑尺寸、细进度条与 8px 圆角按同一单位缩放', () => {
    const scale = 250 / 300
    const metrics = computeLevelOsdPreviewMetrics('fluent', 300, 56)

    expect(metrics.scale).toBeCloseTo(scale, 4)
    expectPx(metrics.width, 250)
    expectPx(metrics.height, 56 * scale)
    expectPx(metrics.radius, 8 * scale)
    expectPx(metrics.padding, 16 * scale)
    expectPx(metrics.iconSize, 24 * scale)
    expectPx(metrics.iconGap, 12 * scale)
    expectPx(metrics.labelGap, 6 * scale)
    expectPx(metrics.labelSize, 12 * scale)
    expectPx(metrics.readingWidth, 60 * scale)
    expectPx(metrics.numberSize, 18 * scale)
    expectPx(metrics.trackHeight, 3 * scale)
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

  it('四种造型使用统一的字族', () => {
    for (const style of ['classic', 'expressive', 'fluent', 'minimal']) {
      expect(computeLevelOsdPreviewMetrics(style, 300, 200).fontFamily).toBe(
        '"Segoe UI", "Microsoft YaHei", sans-serif'
      )
    }
  })
})
