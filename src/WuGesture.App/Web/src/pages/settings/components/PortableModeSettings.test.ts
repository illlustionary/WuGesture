import { describe, expect, it } from 'vitest'
import { createSSRApp, h, type Component } from 'vue'
import { renderToString } from 'vue/server-renderer'
import PortableModeSettings from './PortableModeSettings.vue'

interface PortableCardProps {
  isPortable?: boolean
  dataDirectory?: string
}

function renderCard(props: PortableCardProps): Promise<string> {
  const card = PortableModeSettings as unknown as Component
  return renderToString(createSSRApp({ render: () => h(card, props) }))
}

describe('PortableModeSettings', () => {
  it('只展示启用开关与可点击的当前配置目录路径', async () => {
    const html = await renderCard({
      isPortable: false,
      dataDirectory: 'C:/Users/demo/AppData/Roaming/WuGesture'
    })

    expect(html).toContain('启用便携模式')
    expect(html).toContain('C:/Users/demo/AppData/Roaming/WuGesture')
    expect(html).toContain('<button')
    expect(html).not.toContain('打开数据目录')
    expect(html).not.toContain('打开程序目录')
    expect(html).not.toContain('当前为标准模式')
    expect(html).not.toContain('便携模式只搬')
  })

  it('便携模式展示程序根目录配置路径', async () => {
    const html = await renderCard({
      isPortable: true,
      dataDirectory: 'D:/WuGesture'
    })

    expect(html).toContain('启用便携模式')
    expect(html).toContain('D:/WuGesture')
    expect(html).toContain('checked')
  })

  it('浏览器预览没有目录路径时禁用开关与路径按钮', async () => {
    const html = await renderCard({ isPortable: false, dataDirectory: '' })

    expect(html).toContain('浏览器预览中不可用')
    expect(html).toContain('disabled')
  })
})
