import { describe, expect, it, vi } from 'vitest'
import { consumeEscapeForOpenSelect } from './customSelectKeyboard'

interface FakeKeyboardEvent {
  key: string
  defaultPrevented: boolean
  propagationStopped: boolean
  preventDefault: () => void
  stopPropagation: () => void
}

function createKeyboardEvent(key: string): FakeKeyboardEvent {
  const event: FakeKeyboardEvent = {
    key,
    defaultPrevented: false,
    propagationStopped: false,
    preventDefault: vi.fn(() => {
      event.defaultPrevented = true
    }),
    stopPropagation: vi.fn(() => {
      event.propagationStopped = true
    })
  }

  return event
}

/**
 * 模拟“触发器（CustomSelect）→ 外层弹窗面板（BaseDialog `@keydown.esc.prevent`）”的冒泡链路：
 * 只有事件未被停止传播时，外层监听才会收到 Esc 并关闭父弹窗。
 */
function dispatchEscapeThroughDialog(isOpen: boolean) {
  const event = createKeyboardEvent('Escape')
  const closeSelect = vi.fn()
  const closeParentDialog = vi.fn()

  if (consumeEscapeForOpenSelect(event, isOpen)) {
    closeSelect()
  }

  if (event.key === 'Escape' && !event.propagationStopped) {
    // 相当于 BaseDialog 面板上的 `@keydown.esc.prevent` 收到冒泡上来的 Esc。
    closeParentDialog()
  }

  return { event, closeSelect, closeParentDialog }
}

describe('CustomSelect Escape 处理', () => {
  it('下拉展开时：关闭下拉，阻止默认行为并停止冒泡，不触发外层弹窗', () => {
    const { event, closeSelect, closeParentDialog } = dispatchEscapeThroughDialog(true)

    expect(closeSelect).toHaveBeenCalledTimes(1)
    expect(closeParentDialog).not.toHaveBeenCalled()
    expect(event.defaultPrevented).toBe(true)
    expect(event.propagationStopped).toBe(true)
    expect(event.preventDefault).toHaveBeenCalledTimes(1)
    expect(event.stopPropagation).toHaveBeenCalledTimes(1)
  })

  it('下拉关闭时：不拦截 Esc，让外层弹窗照常关闭', () => {
    const { event, closeSelect, closeParentDialog } = dispatchEscapeThroughDialog(false)

    expect(closeSelect).not.toHaveBeenCalled()
    expect(closeParentDialog).toHaveBeenCalledTimes(1)
    expect(event.preventDefault).not.toHaveBeenCalled()
    expect(event.defaultPrevented).toBe(false)
    expect(event.stopPropagation).not.toHaveBeenCalled()
    expect(event.propagationStopped).toBe(false)
  })

  it('连续按 Esc：第一次只关闭下拉，第二次才关闭外层弹窗', () => {
    let open = true
    const closeSelect = vi.fn(() => {
      open = false
    })
    const closeParentDialog = vi.fn()

    const pressEscape = () => {
      const event = createKeyboardEvent('Escape')

      if (consumeEscapeForOpenSelect(event, open)) {
        closeSelect()
      }

      if (!event.propagationStopped) {
        closeParentDialog()
      }
    }

    pressEscape()
    expect(open).toBe(false)
    expect(closeSelect).toHaveBeenCalledTimes(1)
    expect(closeParentDialog).not.toHaveBeenCalled()

    pressEscape()
    expect(closeSelect).toHaveBeenCalledTimes(1)
    expect(closeParentDialog).toHaveBeenCalledTimes(1)
  })
})
