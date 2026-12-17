export interface OverlayEditorEscapeEvent {
  preventDefault: () => void
  stopPropagation: () => void
}

/**
 * 全屏外观编辑器独占 Esc：阻止事件继续传播（参考 CustomSelect 的 Esc 处理），
 * 避免同一次按键关闭外层弹窗或触发路由/全局快捷键。
 * 编辑器内的「恢复默认」确认弹窗打开时不拦截 Esc，让确认弹窗自己关闭。
 */
export function consumeOverlayEditorEscape(
  event: OverlayEditorEscapeEvent,
  options: { confirmOpen?: boolean } = {}
): boolean {
  if (options.confirmOpen) {
    return false
  }

  event.preventDefault()
  event.stopPropagation()
  return true
}
