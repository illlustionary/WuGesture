import { describe, expect, it } from 'vitest'
import {
  describeBrightnessDdcOutcome,
  describeBrightnessWmiOutcome,
  formatBrightnessLevel,
  getBrightnessChannelLabel,
  getBrightnessDisplaySubtitle,
  getBrightnessDisplayTitle,
  getBrightnessStatusLabel,
  normalizeBrightnessDiagnostics
} from './brightnessDiagnostics'

describe('normalizeBrightnessDiagnostics', () => {
  it('整理宿主返回的成功结果并收敛非法字段', () => {
    const result = normalizeBrightnessDiagnostics({
      type: 'brightness-diagnostic',
      ok: true,
      displays: [
        {
          deviceName: ' \\\\.\\DISPLAY1 ',
          deviceId: '\\\\?\\DISPLAY#LEN9053#5&13f44d0d&1&UID256#{GUID}',
          modelId: 'len9053',
          displayName: 'Lenovo ThinkPad X1 Carbon',
          isPrimary: true,
          isWmiMatched: true,
          wmiOutcome: 'Writable',
          ddcOutcome: 'unusable',
          channel: 'WMI',
          currentBrightness: 79.6,
          supported: true,
          reason: 'WMI 自检通过。'
        },
        {
          deviceName: '\\\\.\\DISPLAY2',
          channel: 'unknown-channel',
          ddcOutcome: 'weird',
          wmiOutcome: 'weird',
          currentBrightness: 140,
          supported: false
        },
        null
      ]
    })

    expect(result.ok).toBe(true)
    expect(result.error).toBe('')
    expect(result.displays).toEqual([
      {
        deviceName: '\\\\.\\DISPLAY1',
        deviceId: '\\\\?\\DISPLAY#LEN9053#5&13f44d0d&1&UID256#{GUID}',
        modelId: 'len9053',
        displayName: 'Lenovo ThinkPad X1 Carbon',
        isPrimary: true,
        isWmiMatched: true,
        wmiOutcome: 'writable',
        ddcOutcome: 'unusable',
        channel: 'wmi',
        currentBrightness: 80,
        supported: true,
        reason: 'WMI 自检通过。'
      },
      {
        deviceName: '\\\\.\\DISPLAY2',
        deviceId: '',
        modelId: '',
        displayName: '',
        isPrimary: false,
        isWmiMatched: false,
        wmiOutcome: 'unmatched',
        ddcOutcome: 'unusable',
        channel: 'unsupported',
        currentBrightness: null,
        supported: false,
        reason: ''
      }
    ])
  })

  it('宿主返回失败时保留错误说明并清空列表', () => {
    expect(
      normalizeBrightnessDiagnostics({
        type: 'brightness-diagnostic',
        ok: false,
        error: '亮度检测失败：WMI 不可用',
        displays: [{ modelId: 'SHOULD-BE-DROPPED' }]
      })
    ).toEqual({
      ok: false,
      error: '亮度检测失败：WMI 不可用',
      displays: []
    })

    expect(normalizeBrightnessDiagnostics({ ok: false, error: '  ' })).toEqual({
      ok: false,
      error: '亮度检测失败，请查看日志了解详情。',
      displays: []
    })
  })

  it('消息缺少 ok 或畸形时按失败处理', () => {
    expect(normalizeBrightnessDiagnostics(null)).toMatchObject({ ok: false, displays: [] })
    expect(normalizeBrightnessDiagnostics({ type: 'brightness-diagnostic' }).ok).toBe(false)
    expect(normalizeBrightnessDiagnostics({ ok: true, displays: 'bad' }).displays).toEqual([])
  })
})

describe('brightnessDiagnostics display helpers', () => {
  it('标题优先型号，其次可读名称与设备名；副标题补充可读名称与设备名', () => {
    const lenovo = {
      modelId: 'LEN9053',
      displayName: 'Lenovo ThinkPad X1 Carbon',
      deviceName: '\\\\.\\DISPLAY1',
      channel: 'wmi',
      supported: true,
      currentBrightness: 80,
      isWmiMatched: true,
      wmiOutcome: 'writable',
      ddcOutcome: 'unusable'
    }

    expect(getBrightnessDisplayTitle(lenovo)).toBe('LEN9053')
    expect(getBrightnessDisplaySubtitle(lenovo)).toBe('Lenovo ThinkPad X1 Carbon · \\\\.\\DISPLAY1')
    expect(getBrightnessDisplayTitle({ modelId: '', displayName: 'AUO1234', deviceName: '\\\\.\\DISPLAY2' })).toBe(
      'AUO1234'
    )
    expect(getBrightnessDisplayTitle({})).toBe('未知显示器')
    expect(
      getBrightnessDisplaySubtitle({ modelId: 'DEL4098', displayName: 'DEL4098', deviceName: '\\\\.\\DISPLAY3' })
    ).toBe('\\\\.\\DISPLAY3')
  })

  it('通道、状态、亮度和自检文案保持一致', () => {
    expect(getBrightnessChannelLabel('wmi')).toBe('WMI')
    expect(getBrightnessChannelLabel('ddc')).toBe('DDC/CI')
    expect(getBrightnessChannelLabel('unsupported')).toBe('不支持')
    expect(getBrightnessChannelLabel('other')).toBe('不支持')

    expect(getBrightnessStatusLabel({ supported: true })).toBe('正常')
    expect(getBrightnessStatusLabel({ supported: false })).toBe('不支持')

    expect(formatBrightnessLevel(80)).toBe('80%')
    expect(formatBrightnessLevel(79.6)).toBe('80%')
    expect(formatBrightnessLevel(null)).toBe('不可用')
    expect(formatBrightnessLevel(Number.NaN)).toBe('不可用')

    expect(describeBrightnessDdcOutcome('writable')).toBe('DDC/CI 自检：可写')
    expect(describeBrightnessDdcOutcome('readonly')).toBe('DDC/CI 自检：只读')
    expect(describeBrightnessDdcOutcome('unusable')).toBe('DDC/CI 自检：不可用')

    expect(describeBrightnessWmiOutcome({ isWmiMatched: false, wmiOutcome: 'unmatched' })).toBe('WMI：实例不匹配内置屏')
    expect(describeBrightnessWmiOutcome({ isWmiMatched: true, wmiOutcome: 'writable' })).toBe('WMI：可写')
    expect(describeBrightnessWmiOutcome({ isWmiMatched: true, wmiOutcome: 'write-failed' })).toBe('WMI：写入校验失败')
    expect(describeBrightnessWmiOutcome({ isWmiMatched: true, wmiOutcome: 'unreadable' })).toBe('WMI：读取失败')
  })
})
