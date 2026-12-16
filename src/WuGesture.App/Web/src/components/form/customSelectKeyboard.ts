export interface EscapeKeyEvent {
  preventDefault: () => void
  stopPropagation: () => void
}

/**
 * 下拉菜单展开时由 CustomSelect 独占 Esc：关闭菜单并阻止事件继续冒泡，
 * 避免同一次按键触发外层弹窗（如 BaseDialog 的 `@keydown.esc`）一并关闭。
 * 下拉未展开时返回 false 且不改动事件，让 Esc 照常向外层传播。
 */
export function consumeEscapeForOpenSelect(event: EscapeKeyEvent, isOpen: boolean): boolean {
  if (!isOpen) {
    return false
  }

  event.preventDefault()
  event.stopPropagation()
  return true
}
