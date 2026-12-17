import { describe, expect, it } from 'vitest'
import { isSidebarLinkActive, normalizeSidebarPath } from './sidebarSelection'

const router = {
  resolve(to) {
    if (typeof to === 'string') {
      return { path: to }
    }

    if (to.name === 'category-scope') {
      return { path: `/category/${encodeURIComponent(to.params.name)}` }
    }

    return { path: '/' }
  }
}

describe('侧栏导航选中态判断', () => {
  it('规范化末尾斜杠', () => {
    expect(normalizeSidebarPath('/settings/theme/')).toBe('/settings/theme')
    expect(normalizeSidebarPath('/')).toBe('/')
    expect(normalizeSidebarPath('')).toBe('/')
  })

  it('路径与解析结果一致时激活，不同页面或子路径不激活', () => {
    expect(isSidebarLinkActive({ path: '/global' }, router, '/global')).toBe(true)
    expect(isSidebarLinkActive({ path: '/actions' }, router, '/global')).toBe(false)
    expect(isSidebarLinkActive({ path: '/settings/theme/' }, router, '/settings/theme')).toBe(true)
    expect(isSidebarLinkActive({ path: '/settings/theme' }, router, '/settings/sidebar')).toBe(false)
  })

  it('分类命名路由按参数区分当前项', () => {
    const encoded = encodeURIComponent('购物')
    const route = { path: `/category/${encoded}` }
    expect(isSidebarLinkActive(route, router, { name: 'category-scope', params: { name: '购物' } })).toBe(true)
    expect(isSidebarLinkActive(route, router, { name: 'category-scope', params: { name: '工作' } })).toBe(false)
  })
})
