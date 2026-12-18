import { onBeforeUnmount, onMounted } from 'vue'

export const FOCUSABLE_SELECTOR = [
  'a[href]',
  'button:not([disabled])',
  'input:not([disabled]):not([type="hidden"])',
  'select:not([disabled])',
  'textarea:not([disabled])',
  '[contenteditable="true"]',
  '[tabindex]:not([tabindex="-1"])'
].join(',')

export interface FocusGuardElementLike {
  getAttribute?(name: string): string | null
  getClientRects?(): { length: number }
  blur?(): void
}

export interface FocusGuardDocumentLike {
  readonly activeElement: unknown
  querySelectorAll(selectors: string): ArrayLike<FocusGuardElementLike>
}

export interface FocusGuardWindowLike {
  addEventListener(type: string, listener: (event: Event) => void, options?: boolean | AddEventListenerOptions): void
  removeEventListener(type: string, listener: (event: Event) => void, options?: boolean | AddEventListenerOptions): void
}

/** 取文档中第一个可 Tab 聚焦且可见、未对辅助技术隐藏的元素（与 BaseDialog 的焦点循环过滤一致）。 */
export function findFirstFocusableElement(doc: FocusGuardDocumentLike): FocusGuardElementLike | null {
  const candidates = doc.querySelectorAll(FOCUSABLE_SELECTOR)

  for (let index = 0; index < candidates.length; index += 1) {
    const element = candidates[index]

    if (element.getAttribute?.('aria-hidden') === 'true') {
      continue
    }

    if ((element.getClientRects?.().length ?? 0) === 0) {
      continue
    }

    return element
  }

  return null
}

/** 判断聚焦目标是否就是文档第一个可聚焦元素；只有它会被 WebView2 在首次打开时自动聚焦。 */
export function isDocumentFirstFocusableElement(target: unknown, doc: FocusGuardDocumentLike): boolean {
  if (!target) {
    return false
  }

  const first = findFirstFocusableElement(doc)
  return first !== null && first === target
}

/** 目标为文档首个可聚焦元素时 blur 退回 body；返回是否执行了抑制。 */
export function suppressStartupFocus(target: unknown, doc: FocusGuardDocumentLike): boolean {
  if (!isDocumentFirstFocusableElement(target, doc)) {
    return false
  }

  const element = target as FocusGuardElementLike

  if (typeof element.blur !== 'function') {
    return false
  }

  element.blur()
  return true
}

/**
 * 在用户尚未交互前抑制“文档首个可聚焦元素”被程序自动聚焦；用户一旦 pointerdown / keydown
 * 就停止抑制并移除全部监听。返回清理函数。
 */
export function installStartupFocusGuard(win: FocusGuardWindowLike, doc: FocusGuardDocumentLike): () => void {
  let active = true

  const stop = () => {
    if (!active) {
      return
    }

    active = false
    win.removeEventListener('pointerdown', handleInteraction, true)
    win.removeEventListener('keydown', handleInteraction, true)
    win.removeEventListener('focusin', handleFocusIn, true)
  }

  function handleInteraction() {
    stop()
  }

  // capture 阶段先于 HoverBubble 的 @focusin 处理，blur 后不会弹出提示气泡。
  function handleFocusIn(event: Event) {
    if (!active) {
      return
    }

    suppressStartupFocus(event.target, doc)
  }

  win.addEventListener('pointerdown', handleInteraction, true)
  win.addEventListener('keydown', handleInteraction, true)
  win.addEventListener('focusin', handleFocusIn, true)

  // 宿主可能在监听器挂载前就把焦点放到了首个可聚焦元素上。
  suppressStartupFocus(doc.activeElement, doc)

  return stop
}

/** 启动阶段抑制 WebView2 首次自动聚焦，避免侧栏暂停按钮出现焦点环与提示气泡。 */
export function useStartupFocusGuard() {
  let stop: (() => void) | null = null

  onMounted(() => {
    if (typeof window === 'undefined' || typeof document === 'undefined') {
      return
    }

    stop = installStartupFocusGuard(window, document)
  })

  onBeforeUnmount(() => {
    stop?.()
    stop = null
  })
}
