import { readonly, ref } from 'vue'

export type AppToastTone = 'success' | 'error' | 'info'

export interface AppToastItem {
  id: number
  message: string
  tone: AppToastTone
}

interface AppToastTimerState {
  handle: ReturnType<typeof setTimeout> | null
  startedAt: number
  remainingMs: number
}

export const APP_TOAST_DURATION_MS = 2400
export const APP_TOAST_MAX_VISIBLE = 3

const toastItems = ref<AppToastItem[]>([])
const toastTimers = new Map<number, AppToastTimerState>()
let nextToastId = 1

function normalizeTone(stateName: unknown): AppToastTone {
  if (stateName === 'success') {
    return 'success'
  }

  if (stateName === 'error') {
    return 'error'
  }

  return 'info'
}

function clearTimer(id: number) {
  const timer = toastTimers.get(id)
  if (!timer) {
    return
  }

  if (timer.handle !== null) {
    clearTimeout(timer.handle)
    timer.handle = null
  }
}

function dismiss(id: number) {
  clearTimer(id)
  toastTimers.delete(id)
  toastItems.value = toastItems.value.filter(item => item.id !== id)
}

function scheduleDismiss(id: number) {
  const timer = toastTimers.get(id)
  if (!timer) {
    return
  }

  if (timer.handle !== null) {
    clearTimeout(timer.handle)
  }

  timer.startedAt = Date.now()
  timer.handle = setTimeout(
    () => {
      timer.handle = null
      dismiss(id)
    },
    Math.max(0, timer.remainingMs)
  )
}

function show(message: unknown, stateName: unknown = 'idle'): number | null {
  const content = String(message ?? '').trim()
  if (!content) {
    return null
  }

  const overflowCount = toastItems.value.length + 1 - APP_TOAST_MAX_VISIBLE
  if (overflowCount > 0) {
    for (const item of toastItems.value.slice(0, overflowCount)) {
      dismiss(item.id)
    }
  }

  const id = nextToastId
  nextToastId += 1
  toastItems.value = [...toastItems.value, { id, message: content, tone: normalizeTone(stateName) }]
  toastTimers.set(id, { handle: null, startedAt: Date.now(), remainingMs: APP_TOAST_DURATION_MS })
  scheduleDismiss(id)
  return id
}

function pause(id: number) {
  const timer = toastTimers.get(id)
  if (!timer || timer.handle === null) {
    return
  }

  clearTimeout(timer.handle)
  timer.handle = null
  const elapsed = Math.max(0, Date.now() - timer.startedAt)
  timer.remainingMs = Math.max(0, timer.remainingMs - elapsed)
}

function resume(id: number) {
  const timer = toastTimers.get(id)
  if (!timer || timer.handle !== null) {
    return
  }

  scheduleDismiss(id)
}

function clear() {
  for (const timer of toastTimers.values()) {
    if (timer.handle !== null) {
      clearTimeout(timer.handle)
    }
  }

  toastTimers.clear()
  toastItems.value = []
  nextToastId = 1
}

const readonlyToasts = readonly(toastItems)

/**
 * 应用级轻提示队列（模块级单例）：取代 vue-toastification，供事件总线的 `notify` 消息驱动，
 * 由 `AppToastHost` 统一渲染。自动消失、悬停暂停（从剩余时间继续）、点击或关闭按钮移除，最多同时展示 3 条。
 */
export function useAppToast() {
  return {
    toasts: readonlyToasts,
    show,
    dismiss,
    pause,
    resume,
    clear
  }
}
