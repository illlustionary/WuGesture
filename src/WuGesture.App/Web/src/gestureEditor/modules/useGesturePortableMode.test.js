import { describe, expect, it, vi } from 'vitest'
import { useGesturePortableMode } from './useGesturePortableMode'

function createHarness(available = true) {
  const webView = {
    isAvailable: () => available,
    post: vi.fn(),
    postSilent: vi.fn()
  }
  return { webView, mode: useGesturePortableMode({ webView }) }
}

describe('useGesturePortableMode', () => {
  it('发送打开配置目录的消息', () => {
    const { mode, webView } = createHarness()

    mode.openDataFolder()

    expect(webView.postSilent).toHaveBeenCalledWith({ type: 'open-data-folder' })
  })

  it('发送便携模式切换请求并带上目标开关状态', () => {
    const { mode, webView } = createHarness()

    mode.setPortableMode(true)
    mode.setPortableMode(false)

    expect(webView.post).toHaveBeenNthCalledWith(1, { type: 'set-portable-mode', enabled: true })
    expect(webView.post).toHaveBeenNthCalledWith(2, { type: 'set-portable-mode', enabled: false })
  })

  it('浏览器预览中不发送任何宿主消息', () => {
    const { mode, webView } = createHarness(false)

    mode.openDataFolder()
    mode.setPortableMode(true)

    expect(webView.postSilent).not.toHaveBeenCalled()
    expect(webView.post).not.toHaveBeenCalled()
  })
})
