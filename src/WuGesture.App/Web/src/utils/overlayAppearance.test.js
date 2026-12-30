import { describe, expect, it } from 'vitest'
import {
  computeLevelOsdPreviewMetrics,
  GESTURE_HINT_PRESETS,
  getGestureHintPreset,
  getLevelOsdPreset,
  LEVEL_OSD_PRESETS,
  mapUiStyleToOverlayStyle,
  resolveEffectiveLevelOsdCard,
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
    expect(resolveOverlayCardStyle('segmented', 'expressive')).toBe('segmented')
    expect(resolveOverlayCardStyle('ring', 'expressive')).toBe('ring')
    expect(mapUiStyleToOverlayStyle('fluent')).toBe('fluent')
    expect(mapUiStyleToOverlayStyle(' FLUENT ')).toBe('fluent')
    expect(getGestureHintPreset('unknown')).toEqual(getGestureHintPreset('classic'))
    expect(getLevelOsdPreset('unknown')).toEqual(getLevelOsdPreset('classic'))
  })

  it('各造型预设与宿主 OverlayMetrics 数值一致', () => {
    expect(LEVEL_OSD_PRESETS).toEqual({
      classic: { width: 260, height: 120, cornerRadius: 20 },
      expressive: { width: 292, height: 156, cornerRadius: 28 },
      fluent: { width: 320, height: 64, cornerRadius: 14 },
      minimal: { width: 312, height: 54, cornerRadius: 27 },
      segmented: { width: 184, height: 144, cornerRadius: 28 },
      ring: { width: 168, height: 168, cornerRadius: 40 }
    })
    expect(GESTURE_HINT_PRESETS.fluent).toEqual({ height: 48, cornerRadius: 8 })
    expect(getLevelOsdPreset('fluent')).toEqual({ width: 320, height: 64, cornerRadius: 14 })
    expect(getGestureHintPreset('fluent')).toEqual({ height: 48, cornerRadius: 8 })
    // 极简分段与环形进度仅用于音量/亮度 OSD，手势提示回退经典单行预设。
    expect(getGestureHintPreset('segmented')).toEqual(getGestureHintPreset('classic'))
    expect(getGestureHintPreset('ring')).toEqual(getGestureHintPreset('classic'))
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
    expectPx(metrics.shadowOffsetX, 0)
    expectPx(metrics.shadowOffsetY, 7 * metrics.unit)
    expectPx(metrics.shadowBlur, 29 * metrics.unit)
    expectPx(metrics.shadowSpread, 0)
  })

  it('阴影偏移默认 0/7，按 -32–32 夹紧并按单位缩放', () => {
    const base = computeLevelOsdPreviewMetrics('classic', 260, 120)
    const custom = computeLevelOsdPreviewMetrics('classic', 260, 120, 0, 24, 100, 100, true, -12, 20)
    const max = computeLevelOsdPreviewMetrics('classic', 260, 120, 0, 24, 100, 100, true, 999, -999)
    const missing = computeLevelOsdPreviewMetrics('classic', 260, 120, 0, 24, 100, 100, true, undefined, undefined)

    expectPx(base.shadowOffsetX, 0)
    expectPx(base.shadowOffsetY, 7 * base.unit)
    expectPx(custom.shadowOffsetX, -12 * custom.unit)
    expectPx(custom.shadowOffsetY, 20 * custom.unit)
    expectPx(max.shadowOffsetX, 32 * max.unit)
    expectPx(max.shadowOffsetY, -32 * max.unit)
    expect(missing.shadowOffsetX).toBe(base.shadowOffsetX)
    expect(missing.shadowOffsetY).toBe(base.shadowOffsetY)
  })

  it('阴影模糊默认 29（0–64）与扩散默认 0（0–32）作用于全部造型', () => {
    const base = computeLevelOsdPreviewMetrics('classic', 260, 120)
    const zero = computeLevelOsdPreviewMetrics('classic', 260, 120, 0, 24, 100, 100, true, 0, 7, 0, 0)
    const max = computeLevelOsdPreviewMetrics('classic', 260, 120, 0, 24, 100, 100, true, 0, 7, 64, 32)
    const overflow = computeLevelOsdPreviewMetrics('classic', 260, 120, 0, 24, 100, 100, true, 0, 7, 999, 999)
    const negative = computeLevelOsdPreviewMetrics('classic', 260, 120, 0, 24, 100, 100, true, 0, 7, -5, -5)
    const missing = computeLevelOsdPreviewMetrics(
      'classic',
      260,
      120,
      0,
      24,
      100,
      100,
      true,
      0,
      7,
      undefined,
      undefined
    )

    expectPx(base.shadowBlur, 29 * base.unit)
    expectPx(base.shadowSpread, 0)
    expect(zero.shadowBlur).toBe(0)
    expect(zero.shadowSpread).toBe(0)
    expectPx(max.shadowBlur, 64 * max.unit)
    expectPx(max.shadowSpread, 32 * max.unit)
    expect(max.shadowBlur).toBe(overflow.shadowBlur)
    expect(max.shadowSpread).toBe(overflow.shadowSpread)
    expect(negative.shadowBlur).toBe(0)
    expect(negative.shadowSpread).toBe(0)
    expect(missing.shadowBlur).toBe(base.shadowBlur)
    expect(missing.shadowSpread).toBe(base.shadowSpread)

    for (const style of ['classic', 'expressive', 'fluent', 'minimal', 'segmented', 'ring']) {
      const preset = getLevelOsdPreset(style)
      const metrics = computeLevelOsdPreviewMetrics(
        style,
        preset.width,
        preset.height,
        0,
        24,
        100,
        100,
        true,
        -4,
        6,
        16,
        8
      )
      expectPx(metrics.shadowOffsetX, -4 * metrics.scale)
      expectPx(metrics.shadowOffsetY, 6 * metrics.scale)
      expectPx(metrics.shadowBlur, 16 * metrics.scale)
      expectPx(metrics.shadowSpread, 8 * metrics.scale)
    }
  })

  it('共享配置开启时亮度沿用音量卡片但保留自身强调色，关闭后恢复独立配置', () => {
    const volume = { appearanceTheme: 'classic', width: 260, accentColor: '#64C8FF' }
    const brightness = { appearanceTheme: 'expressive', width: 320, accentColor: '#FFC828' }

    expect(resolveEffectiveLevelOsdCard(volume, brightness, 'volume', true)).toBe(volume)
    expect(resolveEffectiveLevelOsdCard(volume, brightness, 'brightness', true)).toEqual({
      ...volume,
      accentColor: '#FFC828'
    })
    expect(resolveEffectiveLevelOsdCard(volume, brightness, 'brightness', undefined)).toEqual({
      ...volume,
      accentColor: '#FFC828'
    })
    expect(resolveEffectiveLevelOsdCard(volume, brightness, 'brightness', false)).toBe(brightness)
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

    // 其它造型不使用该字段：进度条高度不因 classicRowGap 变化。
    const expressiveDefault = computeLevelOsdPreviewMetrics('expressive', 292, 156, 0, 0)
    const expressiveWide = computeLevelOsdPreviewMetrics('expressive', 292, 156, 0, 48)
    expect(expressiveDefault.trackHeight).toBe(expressiveWide.trackHeight)
  })

  it('Expressive 粗轨：图标左、数字右分居两侧，下方 44u 轨道与 16u 粗轨', () => {
    const scale = 250 / 292
    const metrics = computeLevelOsdPreviewMetrics('expressive', 292, 156)

    expect(metrics.scale).toBeCloseTo(scale, 4)
    expectPx(metrics.width, 250)
    expectPx(metrics.height, 156 * scale)
    expectPx(metrics.radius, 28 * scale)
    expectPx(metrics.padding, 24 * scale)
    expectPx(metrics.rowTop, 20 * scale)
    expectPx(metrics.rowHeight, 44 * scale)
    expectPx(metrics.iconSize, 28 * scale)
    expectPx(metrics.iconGap, 12 * scale)
    expectPx(metrics.numberSize, 40 * scale)
    expectPx(metrics.labelSize, 18 * scale)
    expectPx(metrics.trackHeight, 44 * scale)
    expectPx(metrics.trackBottom, 22 * scale)
    expectPx(metrics.trackLeft, 24 * scale)
    expectPx(metrics.trackRight, 24 * scale)
    expectPx(metrics.railHeight, 16 * scale)
    expectPx(metrics.handleWidth, 4 * scale)
  })

  it('Fluent 轻量横排：320×64、14px 圆角、无标签、6u 进度条按同一单位缩放', () => {
    const scale = 250 / 320
    const metrics = computeLevelOsdPreviewMetrics('fluent', 320, 64)

    expect(metrics.scale).toBeCloseTo(scale, 4)
    expectPx(metrics.width, 250)
    expectPx(metrics.height, 64 * scale)
    expectPx(metrics.radius, 14 * scale)
    expectPx(metrics.padding, 18 * scale)
    expectPx(metrics.iconSize, 24 * scale)
    expectPx(metrics.iconGap, 14 * scale)
    expectPx(metrics.readingWidth, 52 * scale)
    expectPx(metrics.numberSize, 19 * scale)
    expectPx(metrics.trackHeight, 6 * scale)
  })

  it('极简胶囊：圆形渐变徽章与进度条夹在图标右侧与读数左侧之间', () => {
    const scale = 250 / 312
    const metrics = computeLevelOsdPreviewMetrics('minimal', 312, 54)

    expect(metrics.scale).toBeCloseTo(scale, 4)
    expectPx(metrics.width, 250)
    expectPx(metrics.height, 54 * scale)
    expectPx(metrics.radius, 27 * scale)
    expectPx(metrics.padding, 16 * scale)
    expectPx(metrics.badgeInset, 10 * scale)
    expectPx(metrics.badgeSize, 34 * scale)
    expectPx(metrics.iconSize, 18 * scale)
    expectPx(metrics.iconGap, 12 * scale)
    expectPx(metrics.readingWidth, 48 * scale)
    expectPx(metrics.numberSize, 16 * scale)
    expectPx(metrics.trackHeight, 6 * scale)
    expectPx(metrics.trackLeft, (10 + 34 + 12) * scale)
    expectPx(metrics.trackRight, (16 + 48 + 12) * scale)
  })

  it('极简分段：44px 大图标 + 16 段分段条，整体按 0.86 缩放', () => {
    const scale = 0.86
    const metrics = computeLevelOsdPreviewMetrics('segmented', 184, 144)

    expect(metrics.scale).toBeCloseTo(scale, 4)
    expectPx(metrics.width, 184 * scale)
    expectPx(metrics.height, 144 * scale)
    expectPx(metrics.radius, 28 * scale)
    expectPx(metrics.padding, 14 * scale)
    expectPx(metrics.iconSize, 44 * scale)
    expectPx(metrics.iconGap, 16 * scale)
    expectPx(metrics.segmentGap, 4 * scale)
    expectPx(metrics.trackHeight, 7 * scale)
  })

  it('环形进度：168×168、R64 圆环与中心图标读数', () => {
    const scale = 0.86
    const metrics = computeLevelOsdPreviewMetrics('ring', 168, 168)

    expect(metrics.scale).toBeCloseTo(scale, 4)
    expectPx(metrics.width, 168 * scale)
    expectPx(metrics.height, 168 * scale)
    expectPx(metrics.radius, 40 * scale)
    expectPx(metrics.iconSize, 46 * scale)
    expectPx(metrics.iconGap, 6 * scale)
    expectPx(metrics.numberSize, 13 * scale)
    expectPx(metrics.ringRadius, 64 * scale)
    expectPx(metrics.ringStroke, 9 * scale)
  })

  it('文字/图标缩放百分比作用于六种造型，配置 25–400%，渲染实际生效收敛到 25–150%', () => {
    const classic = computeLevelOsdPreviewMetrics('classic', 260, 120, 0, 24, 150, 150)
    expectPx(classic.numberSize, 30 * 1.5 * 0.86)
    expectPx(classic.labelSize, 13 * 1.5 * 0.86)
    expectPx(classic.iconSize, 28 * 1.5 * 0.86)
    expectPx(classic.readingWidth, 96 * 1.5 * 0.86)

    const expressiveScale = 250 / 292
    const expressiveBase = computeLevelOsdPreviewMetrics('expressive', 292, 156)
    const expressive = computeLevelOsdPreviewMetrics('expressive', 292, 156, 0, 24, 150, 150)
    expectPx(expressiveBase.iconSize, 28 * expressiveScale)
    expectPx(expressive.iconSize, 28 * 1.5 * expressiveScale)
    expectPx(expressive.numberSize, 40 * 1.5 * expressiveScale)
    expectPx(expressive.labelSize, 18 * 1.5 * expressiveScale)

    const fluentScale = 250 / 320
    const fluent = computeLevelOsdPreviewMetrics('fluent', 320, 64, 0, 24, 150, 150)
    expectPx(fluent.iconSize, 24 * 1.5 * fluentScale)
    expectPx(fluent.numberSize, 19 * 1.5 * fluentScale)
    expectPx(fluent.readingWidth, 52 * 1.5 * fluentScale)

    const minimalScale = 250 / 312
    const minimal = computeLevelOsdPreviewMetrics('minimal', 312, 54, 0, 24, 150, 150)
    expectPx(minimal.iconSize, 18 * 1.5 * minimalScale)
    expectPx(minimal.numberSize, 16 * 1.5 * minimalScale)
    expectPx(minimal.readingWidth, 48 * 1.5 * minimalScale)
    expectPx(minimal.trackLeft, (10 + 34 + 12) * minimalScale)
    expectPx(minimal.trackRight, (16 + 48 * 1.5 + 12) * minimalScale)

    const segmented = computeLevelOsdPreviewMetrics('segmented', 184, 144, 0, 24, 150, 150)
    expectPx(segmented.iconSize, 44 * 1.5 * 0.86)

    const ring = computeLevelOsdPreviewMetrics('ring', 168, 168, 0, 24, 150, 150)
    expectPx(ring.iconSize, 46 * 1.5 * 0.86)
    expectPx(ring.numberSize, 13 * 1.5 * 0.86)

    // 缩放下限 25%：文字缩小但读数预留宽度不缩小，避免布局抖动。
    const small = computeLevelOsdPreviewMetrics('classic', 260, 120, 0, 24, 25, 25)
    expectPx(small.numberSize, 30 * 0.25 * 0.86)
    expectPx(small.readingWidth, 96 * 0.86)

    // 契约值与滑块允许到 400%，预览渲染安全上限为 150%（与 150 输出一致）。
    const capped = computeLevelOsdPreviewMetrics('classic', 260, 120, 0, 24, 400, 400)
    expect(capped.numberSize).toBe(classic.numberSize)
    expect(capped.iconSize).toBe(classic.iconSize)
  })

  it('自定义尺寸按实机比例系数缩放并夹在 0.55–1.6', () => {
    const small = computeLevelOsdPreviewMetrics('classic', 120, 100)
    expect(small.unit).toBeCloseTo(0.86 * 0.55, 2)
    expectPx(small.padding, 20 * 0.86 * 0.55)
    expectPx(small.iconSize, 28 * 0.86 * 0.55)

    const largeScale = Math.min(0.86, 250 / 480, 190 / 420)
    const large = computeLevelOsdPreviewMetrics('expressive', 480, 420)
    expect(large.unit).toBeCloseTo(largeScale * 1.6, 2)
    expectPx(large.iconSize, 28 * largeScale * 1.6)
    expectPx(large.numberSize, 40 * largeScale * 1.6)
  })

  it('圆角使用自定义值并夹到短边一半，极简预设取高度一半', () => {
    expectPx(computeLevelOsdPreviewMetrics('classic', 260, 120, 80).radius, 60 * 0.86)
    expectPx(computeLevelOsdPreviewMetrics('classic', 260, 120, 12).radius, 12 * 0.86)
    expectPx(computeLevelOsdPreviewMetrics('minimal', 312, 54).radius, 27 * (250 / 312))
  })

  it('六种造型使用统一的字族', () => {
    for (const style of ['classic', 'expressive', 'fluent', 'minimal', 'segmented', 'ring']) {
      expect(computeLevelOsdPreviewMetrics(style, 300, 200).fontFamily).toBe(
        '"Segoe UI", "Microsoft YaHei", sans-serif'
      )
    }
  })
})
