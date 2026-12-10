import { describe, expect, it } from 'vitest'
import { formatHotkeyKey, formatHotkeyKeysText, getHotkeyKeyList, splitHotkeyKeys } from '@/utils/hotkeyFormatter'

describe('hotkeyFormatter', () => {
  it('按 + 拆分并 trim、过滤空项', () => {
    expect(splitHotkeyKeys('Control + Shift + Oem6')).toEqual(['Control', 'Shift', 'Oem6'])
    expect(splitHotkeyKeys('  Control++  A  ')).toEqual(['Control', 'A'])
  })

  it('空输入返回空数组和空文本', () => {
    expect(splitHotkeyKeys('')).toEqual([])
    expect(getHotkeyKeyList('')).toEqual([])
    expect(formatHotkeyKeysText('')).toBe('')
  })

  it('按 displayNames 映射并保持未知键原样', () => {
    const displayNames = { Control: 'Ctrl', Oem6: ']', D1: '1' }
    expect(formatHotkeyKey('Control', displayNames)).toBe('Ctrl')
    expect(formatHotkeyKey('Unknown', displayNames)).toBe('Unknown')
    expect(getHotkeyKeyList('Control + D1', displayNames)).toEqual(['Ctrl', '1'])
    expect(formatHotkeyKeysText('Control + Oem6', displayNames)).toBe('Ctrl + ]')
  })

  it('先拆后映射：映射结果里的 + 不会再次参与拆分', () => {
    const displayNames = { Control: 'Ctrl', OemPlus: '+' }
    const keys = getHotkeyKeyList('Control + OemPlus', displayNames)

    expect(keys).toHaveLength(2)
    expect(keys).toEqual(['Ctrl', '+'])
    expect(formatHotkeyKeysText('Control + OemPlus', displayNames)).toBe('Ctrl + +')
  })
})
