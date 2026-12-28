import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { createCatalogEntry, createExtension } from '@/utils/extensions/testFixtures'
import {
  buttonTagWithAttr,
  extensionCardHtml,
  installSsrDocumentStubs,
  renderComponent,
  resetSsrDocumentStubs,
  statusBadgeText
} from './ExtensionsSettings.testSupport'

beforeEach(installSsrDocumentStubs)
afterEach(resetSsrDocumentStubs)

describe('ExtensionsSettings 扩展库条目详情', () => {
  it('以弹窗展示条目完整信息与安装按钮，不出现卸载按钮', async () => {
    const entry = createCatalogEntry()
    const html = await renderComponent({
      extensions: [],
      extensionsLoaded: true,
      extensionsDirectory: 'C:/extensions',
      catalog: [entry],
      catalogLoaded: true,
      initialTab: 'browse',
      initialSelectedId: entry.id
    })

    expect(html).toContain('role="dialog"')
    expect(html).toContain('data-extension-detail-view="catalog"')
    expect(html).toContain('data-extension-tab="browse"')
    expect(html).not.toContain('data-extension-back')
    expect(html).toContain('滚轮音量')
    expect(html).toContain('v2.1.0')
    expect(html).toContain('作者：catalog-author')
    expect(html).toContain('许可：Apache-2.0')
    expect(html).toContain('标识：wugesture.volume-wheel')
    expect(html).toContain('主页：https://example.com/volume-wheel')
    expect(html).toContain('extra-catalog-keyword')
    expect(html).toContain('这是一段只应在详情页出现的完整描述')
    expect(html).toContain('data-extension-install')
    expect(html).not.toContain('data-extension-uninstall')
    expect(buttonTagWithAttr(html, 'data-extension-install')).not.toContain('disabled')
  })

  it('安装中的条目详情按钮禁用并显示安装中…', async () => {
    const entry = createCatalogEntry()
    const html = await renderComponent({
      extensions: [],
      extensionsLoaded: true,
      catalog: [entry],
      catalogLoaded: true,
      initialSelectedId: entry.id,
      pendingOperation: { extensionId: entry.id, operation: 'install' }
    })

    expect(html).toContain('安装中…')
    expect(buttonTagWithAttr(html, 'data-extension-install')).toContain('disabled')
  })

  it('同 id 条目已安装时以已安装详情为准，扩展库不出现可点击的安装按钮', async () => {
    const extension = createExtension()
    const html = await renderComponent({
      extensions: [extension],
      extensionsLoaded: true,
      catalog: [createCatalogEntry({ id: extension.id })],
      catalogLoaded: true,
      initialTab: 'browse',
      initialSelectedId: extension.id
    })

    expect(html).toContain('data-extension-tab="browse"')
    expect(html).toContain('data-extension-detail-view="installed"')
    expect(html).toContain('data-extension-uninstall')
    expect(html).not.toContain('data-extension-install')
  })

  it('从扩展库打开同 id 已安装且可更新条目时，详情弹窗仍显示「可更新」徽标与更新按钮（列表行内不显示徽标）', async () => {
    const extension = createExtension({ version: '1.1.2' })
    const html = await renderComponent({
      extensions: [extension],
      extensionsLoaded: true,
      catalog: [createCatalogEntry({ id: extension.id, version: '1.1.3' })],
      catalogLoaded: true,
      initialTab: 'browse',
      initialSelectedId: extension.id
    })

    expect(html).toContain('data-extension-detail-view="installed"')
    expect(statusBadgeText(html)).toBe('可更新')
    expect(html).toContain('extension-card__status--update')
    expect(buttonTagWithAttr(html, 'data-extension-update')).not.toBe('')
    expect(html).toContain('data-extension-uninstall')
    // 详情弹窗中的版本保持原样，列表行内则显示版本变化且不展示徽标。
    expect(html).toContain('v1.1.2')
    expect(html.match(/v1\.1\.2 -&gt; v1\.1\.3/g)).toHaveLength(1)
    const card = extensionCardHtml(html, extension.id)
    expect(card).toContain('v1.1.2 -&gt; v1.1.3')
    expect(card).not.toContain('data-extension-library-badge')
    expect(card).not.toContain('可更新')
  })
})
