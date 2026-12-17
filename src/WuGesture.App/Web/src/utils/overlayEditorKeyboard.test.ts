import { describe, expect, it } from 'vitest'
import { consumeOverlayEditorEscape } from './overlayEditorKeyboard'

function createEvent() {
  const calls = { preventDefault: 0, stopPropagation: 0 }
  return {
    calls,
    event: {
      preventDefault: () => {
        calls.preventDefault += 1
      },
      stopPropagation: () => {
        calls.stopPropagation += 1
      }
    }
  }
}

describe('全屏外观编辑器 Esc 处理', () => {
  it('确认弹窗未打开时拦截 Esc：阻止默认行为与冒泡并返回 true', () => {
    const { event, calls } = createEvent()

    expect(consumeOverlayEditorEscape(event, { confirmOpen: false })).toBe(true)
    expect(calls.preventDefault).toBe(1)
    expect(calls.stopPropagation).toBe(1)
  })

  it('恢复默认确认弹窗打开时不拦截 Esc，让确认弹窗自行关闭', () => {
    const { event, calls } = createEvent()

    expect(consumeOverlayEditorEscape(event, { confirmOpen: true })).toBe(false)
    expect(calls.preventDefault).toBe(0)
    expect(calls.stopPropagation).toBe(0)
  })
})
