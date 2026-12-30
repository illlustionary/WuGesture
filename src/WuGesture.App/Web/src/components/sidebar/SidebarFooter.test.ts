import { describe, expect, it } from 'vitest'
import { createSSRApp, h } from 'vue'
import { renderToString } from 'vue/server-renderer'
import SidebarFooter from './SidebarFooter.vue'

async function renderFooter(sidebarMode: 'expanded' | 'rail' | 'collapsed') {
  return renderToString(
    createSSRApp({
      render: () => h(SidebarFooter, { sidebarMode })
    })
  )
}

function collapseButtonHtml(html: string): string {
  return html.match(/<button[^>]*class="app-sidebar__collapse"[^>]*>[\s\S]*?<\/button>/)?.[0] ?? ''
}

describe('SidebarFooter 侧栏模式切换按钮', () => {
  it('不同模式使用对应的提示文案与图标', async () => {
    const [expanded, rail, collapsed] = await Promise.all([
      renderFooter('expanded'),
      renderFooter('rail'),
      renderFooter('collapsed')
    ])

    expect(expanded).toContain('aria-label="切换到仅图标"')
    expect(rail).toContain('aria-label="切换到悬浮展开"')
    expect(collapsed).toContain('aria-label="切换为完整展开"')

    const icons = [expanded, rail, collapsed].map(html => collapseButtonHtml(html))
    expect(icons.every(html => html.includes('<svg'))).toBe(true)
    expect(new Set(icons).size).toBe(3)
  })
})
