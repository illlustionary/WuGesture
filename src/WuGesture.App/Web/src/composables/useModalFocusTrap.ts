import { nextTick, onBeforeUnmount, type Ref } from 'vue'
import { FOCUSABLE_SELECTOR } from '@/composables/useStartupFocusGuard'

// 弹窗可以嵌套（例如手势编辑弹窗里再打开程序选择器），只有最后打开的一层拦截 Tab。
const modalFocusTrapStack: symbol[] = []

export interface ModalFocusTrapOptions {
  /** 弹窗内容容器；Tab 循环限定在其中。 */
  container: Ref<HTMLElement | null>
  isOpen: () => boolean
  /** 打开后的初始焦点：默认聚焦容器本身，`first` 优先聚焦容器内第一个可聚焦元素。 */
  initialFocus?: 'container' | 'first'
  /** 默认聚焦容器时是否阻止滚动；与 `BaseDialog` 行为保持一致。 */
  initialFocusPreventScroll?: boolean
  /** 临时暂停 Tab 循环（例如更内层弹窗已接管焦点）。 */
  suspendTabTrap?: () => boolean
  /** 捕获阶段的 Esc 处理；不传时由调用方自行处理。 */
  onEscape?: (event: KeyboardEvent) => void
  /** 打开并完成初始聚焦后的回调（与旧实现一样在同一 `nextTick` 中执行）。 */
  afterOpen?: () => void
}

function isHTMLElement(value: unknown): value is HTMLElement {
  return typeof HTMLElement !== 'undefined' && value instanceof HTMLElement
}

function isActiveInside(container: HTMLElement | null, active: unknown): active is HTMLElement {
  return Boolean(container && isHTMLElement(active) && container.contains(active))
}

/** 容器内可 Tab 聚焦且可见、未对辅助技术隐藏的元素；过滤规则与启动聚焦守卫一致。 */
export function listFocusableElements(container: HTMLElement): HTMLElement[] {
  return Array.from(container.querySelectorAll<HTMLElement>(FOCUSABLE_SELECTOR)).filter(element => {
    return element.getAttribute('aria-hidden') !== 'true' && element.getClientRects().length > 0
  })
}

/**
 * 模态焦点陷阱：记录并恢复打开前的焦点，打开后把焦点移入容器，
 * 在捕获阶段拦截 Tab 使焦点在容器内循环，并维护嵌套弹窗栈只让最上层处理 Tab。
 */
export function useModalFocusTrap(options: ModalFocusTrapOptions) {
  const trapToken = Symbol('modal-focus-trap')
  let restoreTarget: HTMLElement | null = null
  let trapActive = false

  function isStackTop() {
    return modalFocusTrapStack[modalFocusTrapStack.length - 1] === trapToken
  }

  function focusContent() {
    if (typeof document === 'undefined') {
      return
    }

    const container = options.container.value
    if (!container || !options.isOpen()) {
      return
    }

    const active = document.activeElement
    // 子弹窗可能已经先一步把焦点放进容器，这里不再覆盖。
    if (isActiveInside(container, active)) {
      return
    }

    if (options.initialFocus === 'first') {
      const [first] = listFocusableElements(container)
      ;(first ?? container).focus()
      return
    }

    // 默认只聚焦容器本身，避免程序聚焦落到某个按钮上触发 :focus-visible 焦点环与提示气泡。
    container.focus({ preventScroll: options.initialFocusPreventScroll ?? true })
  }

  function trapTab(event: KeyboardEvent) {
    if (typeof document === 'undefined') {
      return
    }

    const container = options.container.value
    if (!container) {
      return
    }

    const focusable = listFocusableElements(container)
    if (!focusable.length) {
      event.preventDefault()
      container.focus()
      return
    }

    const first = focusable[0]
    const last = focusable[focusable.length - 1]
    const active = document.activeElement

    if (!isActiveInside(container, active)) {
      event.preventDefault()
      ;(event.shiftKey ? last : first).focus()
      return
    }

    if (event.shiftKey) {
      if (active === first || active === container) {
        event.preventDefault()
        last.focus()
      }
      return
    }

    // 焦点还在面板容器本身时，Tab 明确进入面板内首个可聚焦元素。
    if (active === container) {
      event.preventDefault()
      first.focus()
      return
    }

    if (active === last) {
      event.preventDefault()
      first.focus()
    }
  }

  function handleKeydown(event: KeyboardEvent) {
    if (!trapActive || !options.isOpen()) {
      return
    }

    if (event.key === 'Tab') {
      if (options.suspendTabTrap?.() || !isStackTop()) {
        return
      }

      trapTab(event)
      return
    }

    if (event.key === 'Escape') {
      options.onEscape?.(event)
    }
  }

  function attach() {
    if (trapActive || typeof document === 'undefined') {
      return
    }

    trapActive = true
    const active = document.activeElement
    restoreTarget = isHTMLElement(active) ? active : null
    modalFocusTrapStack.push(trapToken)
    document.addEventListener('keydown', handleKeydown, true)
  }

  function detach() {
    if (!trapActive) {
      return
    }

    trapActive = false
    const index = modalFocusTrapStack.lastIndexOf(trapToken)
    if (index >= 0) {
      modalFocusTrapStack.splice(index, 1)
    }

    if (typeof document !== 'undefined') {
      document.removeEventListener('keydown', handleKeydown, true)
    }
  }

  function activate() {
    if (trapActive) {
      return
    }

    attach()
    nextTick(() => {
      if (!trapActive) {
        return
      }

      focusContent()
      options.afterOpen?.()
    })
  }

  function deactivate() {
    detach()

    const target = restoreTarget
    restoreTarget = null

    if (typeof document === 'undefined') {
      return
    }

    nextTick(() => {
      if (!target || !target.isConnected || target === document.body) {
        return
      }

      const active = document.activeElement
      const focusIsFree =
        !active ||
        active === document.body ||
        active === document.documentElement ||
        isActiveInside(options.container.value, active)

      // 关闭过程中如果别的界面已经接管焦点，就不把焦点抢回来。
      if (!focusIsFree) {
        return
      }

      target.focus()
    })
  }

  function dispose() {
    detach()
    restoreTarget = null
  }

  onBeforeUnmount(dispose)

  return { activate, deactivate, dispose }
}
