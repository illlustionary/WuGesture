import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { APP_TOAST_DURATION_MS, APP_TOAST_MAX_VISIBLE, useAppToast } from './useAppToast'

describe('useAppToast', () => {
  beforeEach(() => {
    vi.useFakeTimers()
    vi.setSystemTime(new Date('2026-01-01T00:00:00.000Z'))
    useAppToast().clear()
  })

  afterEach(() => {
    useAppToast().clear()
    vi.useRealTimers()
  })

  it('忽略空白消息并按 success / error / 其它状态归一化类型', () => {
    const toast = useAppToast()

    expect(toast.show('   ', 'success')).toBeNull()
    expect(toast.show(null, 'error')).toBeNull()
    expect(toast.toasts.value).toHaveLength(0)

    toast.show('  已保存。 ', 'success')
    toast.show('保存失败', 'error')
    toast.show('提示', 'idle')

    expect(toast.toasts.value.map(item => ({ message: item.message, tone: item.tone }))).toEqual([
      { message: '已保存。', tone: 'success' },
      { message: '保存失败', tone: 'error' },
      { message: '提示', tone: 'info' }
    ])
  })

  it('到期后自动移除', () => {
    const toast = useAppToast()
    toast.show('已保存。', 'success')

    vi.advanceTimersByTime(APP_TOAST_DURATION_MS - 1)
    expect(toast.toasts.value).toHaveLength(1)

    vi.advanceTimersByTime(1)
    expect(toast.toasts.value).toHaveLength(0)
  })

  it('悬停暂停后按剩余时间继续倒计时', () => {
    const toast = useAppToast()
    const id = toast.show('已保存。', 'success')
    expect(id).not.toBeNull()

    vi.advanceTimersByTime(1000)
    toast.pause(id as number)
    vi.advanceTimersByTime(5000)
    expect(toast.toasts.value).toHaveLength(1)

    toast.resume(id as number)
    vi.advanceTimersByTime(APP_TOAST_DURATION_MS - 1000 - 1)
    expect(toast.toasts.value).toHaveLength(1)

    vi.advanceTimersByTime(1)
    expect(toast.toasts.value).toHaveLength(0)
  })

  it('点击关闭立即移除并清理计时器', () => {
    const toast = useAppToast()
    const id = toast.show('提示', 'info')
    expect(id).not.toBeNull()

    toast.dismiss(id as number)
    expect(toast.toasts.value).toHaveLength(0)

    vi.advanceTimersByTime(APP_TOAST_DURATION_MS)
    expect(toast.toasts.value).toHaveLength(0)
  })

  it(`最多同时保留 ${APP_TOAST_MAX_VISIBLE} 条，超出时移除最早一条`, () => {
    const toast = useAppToast()
    const ids = [1, 2, 3, 4, 5].map(index => toast.show(`提示 ${index}`, 'info'))

    expect(toast.toasts.value).toHaveLength(APP_TOAST_MAX_VISIBLE)
    expect(toast.toasts.value.map(item => item.message)).toEqual(['提示 3', '提示 4', '提示 5'])
    expect(toast.toasts.value.map(item => item.id)).toEqual(ids.slice(-APP_TOAST_MAX_VISIBLE))
  })
})
