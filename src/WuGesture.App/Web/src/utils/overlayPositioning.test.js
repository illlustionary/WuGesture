import { describe, expect, it } from 'vitest'
import {
  OVERLAY_POSITION_TARGETS,
  applyOverlayPositionOffsets,
  clampOverlayOffset,
  normalizeOverlayPositionTarget,
  resolveOverlayOffsetFields
} from './normalizers/overlay'

describe('浮层拖拽定位偏移工具', () => {
  it('只接受三个已注册的定位目标', () => {
    expect(normalizeOverlayPositionTarget('volume')).toBe('volume')
    expect(normalizeOverlayPositionTarget('brightness')).toBe('brightness')
    expect(normalizeOverlayPositionTarget('gestureHint')).toBe('gestureHint')
    expect(normalizeOverlayPositionTarget('gesture-hint')).toBe('')
    expect(normalizeOverlayPositionTarget('')).toBe('')
    expect(resolveOverlayOffsetFields('unknown')).toBeNull()
  })

  it('按目标写入对应偏移字段并夹紧到契约范围；共享配置开启时亮度写入音量偏移', () => {
    const settings = {
      levelOsd: {
        volume: { offsetX: 0, offsetY: 0 },
        brightness: { offsetX: 0, offsetY: 0 }
      },
      gestureHint: { offsetX: 0, offsetY: 0 }
    }

    expect(applyOverlayPositionOffsets(settings, OVERLAY_POSITION_TARGETS.volume, 120, -80)).toBe(true)
    expect(settings.levelOsd.volume.offsetX).toBe(120)
    expect(settings.levelOsd.volume.offsetY).toBe(-80)
    expect(settings.levelOsd.brightness.offsetX).toBe(0)

    // 缺省/true 视为共享：亮度与音量共用同一偏移。
    expect(applyOverlayPositionOffsets(settings, OVERLAY_POSITION_TARGETS.brightness, 5000, -5000)).toBe(true)
    expect(settings.levelOsd.volume.offsetX).toBe(2000)
    expect(settings.levelOsd.volume.offsetY).toBe(-2000)
    expect(settings.levelOsd.brightness.offsetX).toBe(0)

    expect(applyOverlayPositionOffsets(settings, OVERLAY_POSITION_TARGETS.gestureHint, -12, 34)).toBe(true)
    expect(settings.gestureHint.offsetX).toBe(-12)
    expect(settings.gestureHint.offsetY).toBe(34)
    expect(applyOverlayPositionOffsets(settings, 'unknown', 10, 10)).toBe(false)
  })

  it('关闭共享配置后亮度写入自己的偏移字段，互不影响', () => {
    const settings = {
      levelOsd: {
        shareConfig: false,
        volume: { offsetX: 0, offsetY: 0 },
        brightness: { offsetX: 0, offsetY: 0 }
      },
      gestureHint: { offsetX: 0, offsetY: 0 }
    }

    expect(applyOverlayPositionOffsets(settings, OVERLAY_POSITION_TARGETS.volume, 120, -80)).toBe(true)
    expect(applyOverlayPositionOffsets(settings, OVERLAY_POSITION_TARGETS.brightness, 5000, -5000)).toBe(true)
    expect(settings.levelOsd.volume.offsetX).toBe(120)
    expect(settings.levelOsd.volume.offsetY).toBe(-80)
    expect(settings.levelOsd.brightness.offsetX).toBe(2000)
    expect(settings.levelOsd.brightness.offsetY).toBe(-2000)
  })

  it('偏移夹紧使用对应浮层的边界', () => {
    expect(clampOverlayOffset(3000, OVERLAY_POSITION_TARGETS.volume)).toBe(2000)
    expect(clampOverlayOffset(-3000, OVERLAY_POSITION_TARGETS.brightness)).toBe(-2000)
    expect(clampOverlayOffset('abc', OVERLAY_POSITION_TARGETS.gestureHint)).toBe(0)
  })
})
