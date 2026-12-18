import { describe, expect, it, vi } from 'vitest'
import {
  FOCUSABLE_SELECTOR,
  findFirstFocusableElement,
  installStartupFocusGuard,
  isDocumentFirstFocusableElement,
  suppressStartupFocus,
  type FocusGuardDocumentLike,
  type FocusGuardWindowLike
} from './useStartupFocusGuard'

interface FakeElement {
  blur: ReturnType<typeof vi.fn>
  getAttribute(name: string): string | null
  getClientRects(): unknown[]
}

function createElement(options: { hidden?: boolean; ariaHidden?: boolean } = {}): FakeElement {
  const hidden = options.hidden ?? false
  const attributes: Record<string, string> = options.ariaHidden ? { 'aria-hidden': 'true' } : {}

  return {
    blur: vi.fn(),
    getAttribute: (name: string) => attributes[name] ?? null,
    getClientRects: () => (hidden ? [] : [{}])
  }
}

function createDocument(elements: FakeElement[], activeElement: FakeElement | null = null) {
  const doc = {
    activeElement: activeElement as unknown,
    querySelectorAll: vi.fn((selector: string) => (selector === FOCUSABLE_SELECTOR ? elements : []))
  }

  return doc as unknown as FocusGuardDocumentLike & { querySelectorAll: typeof doc.querySelectorAll }
}

interface FakeWindow extends FocusGuardWindowLike {
  listeners: Map<string, Set<(event: Event) => void>>
  emit(type: string, event: Record<string, unknown>): void
}

function createWindow(): FakeWindow {
  const listeners = new Map<string, Set<(event: Event) => void>>()

  return {
    listeners,
    addEventListener(type, listener) {
      const set = listeners.get(type) ?? new Set()
      set.add(listener)
      listeners.set(type, set)
    },
    removeEventListener(type, listener) {
      listeners.get(type)?.delete(listener)
    },
    emit(type, event) {
      for (const listener of [...(listeners.get(type) ?? [])]) {
        listener(event as unknown as Event)
      }
    }
  }
}

describe('findFirstFocusableElement / isDocumentFirstFocusableElement', () => {
  it('跳过 aria-hidden 与不可见元素，返回第一个可 Tab 聚焦的元素', () => {
    const hiddenByAria = createElement({ ariaHidden: true })
    const hiddenByLayout = createElement({ hidden: true })
    const first = createElement()
    const second = createElement()
    const doc = createDocument([hiddenByAria, hiddenByLayout, first, second])

    expect(findFirstFocusableElement(doc)).toBe(first)
    expect(doc.querySelectorAll).toHaveBeenCalledWith(FOCUSABLE_SELECTOR)
    expect(isDocumentFirstFocusableElement(first, doc)).toBe(true)
    expect(isDocumentFirstFocusableElement(second, doc)).toBe(false)
    expect(isDocumentFirstFocusableElement(hiddenByAria, doc)).toBe(false)
    expect(isDocumentFirstFocusableElement(null, doc)).toBe(false)
  })

  it('没有可聚焦元素时返回 null 且不匹配任何目标', () => {
    const doc = createDocument([createElement({ hidden: true })])
    const target = createElement()

    expect(findFirstFocusableElement(doc)).toBeNull()
    expect(isDocumentFirstFocusableElement(target, doc)).toBe(false)
  })
})

describe('suppressStartupFocus', () => {
  it('仅对文档首个可聚焦元素调用 blur', () => {
    const first = createElement()
    const other = createElement()
    const doc = createDocument([first, other])

    expect(suppressStartupFocus(first, doc)).toBe(true)
    expect(first.blur).toHaveBeenCalledTimes(1)

    expect(suppressStartupFocus(other, doc)).toBe(false)
    expect(other.blur).not.toHaveBeenCalled()
    expect(suppressStartupFocus({}, doc)).toBe(false)
    expect(suppressStartupFocus(null, doc)).toBe(false)
  })
})

describe('installStartupFocusGuard', () => {
  it('用户交互前 focusin 命中首个可聚焦元素时 blur，命中其它元素不处理', () => {
    const first = createElement()
    const dialogButton = createElement()
    const doc = createDocument([first, dialogButton])
    const win = createWindow()
    const stop = installStartupFocusGuard(win, doc)

    win.emit('focusin', { target: dialogButton })
    expect(dialogButton.blur).not.toHaveBeenCalled()

    win.emit('focusin', { target: first })
    expect(first.blur).toHaveBeenCalledTimes(1)

    stop()
  })

  it('挂载时若焦点已在首个可聚焦元素上会立即 blur', () => {
    const first = createElement()
    const doc = createDocument([first], first)
    const win = createWindow()

    const stop = installStartupFocusGuard(win, doc)
    expect(first.blur).toHaveBeenCalledTimes(1)

    stop()
  })

  it('pointerdown 后停止抑制并移除全部监听', () => {
    const first = createElement()
    const doc = createDocument([first])
    const win = createWindow()
    const stop = installStartupFocusGuard(win, doc)

    win.emit('pointerdown', {})
    expect(win.listeners.get('pointerdown')?.size).toBe(0)
    expect(win.listeners.get('keydown')?.size).toBe(0)
    expect(win.listeners.get('focusin')?.size).toBe(0)

    win.emit('focusin', { target: first })
    expect(first.blur).not.toHaveBeenCalled()

    stop()
  })

  it('keydown 后停止抑制，后续 Tab 聚焦正常放行', () => {
    const first = createElement()
    const doc = createDocument([first])
    const win = createWindow()
    const stop = installStartupFocusGuard(win, doc)

    win.emit('keydown', { key: 'Tab' })
    win.emit('focusin', { target: first })
    expect(first.blur).not.toHaveBeenCalled()

    stop()
  })

  it('清理函数可重复调用并解除监听', () => {
    const first = createElement()
    const doc = createDocument([first])
    const win = createWindow()
    const stop = installStartupFocusGuard(win, doc)

    expect(win.listeners.get('focusin')?.size).toBe(1)
    stop()
    stop()
    expect(win.listeners.get('pointerdown')?.size).toBe(0)
    expect(win.listeners.get('keydown')?.size).toBe(0)
    expect(win.listeners.get('focusin')?.size).toBe(0)

    win.emit('focusin', { target: first })
    expect(first.blur).not.toHaveBeenCalled()
  })
})
