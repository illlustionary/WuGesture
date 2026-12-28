import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { createCatalogEntry, createExtension } from '@/utils/extensions/testFixtures'
import {
  buttonTagWithAttr,
  buttonTagsByLabel,
  extensionCardHtml,
  installSsrDocumentStubs,
  renderComponent,
  resetSsrDocumentStubs
} from './ExtensionsSettings.testSupport'

beforeEach(installSsrDocumentStubs)
afterEach(resetSsrDocumentStubs)

describe('ExtensionsSettings 扩展库列表', () => {
  it('展示索引全部条目（含已安装项），已安装项显示已安装且无安装按钮，未安装项显示安装按钮；列表行内无详情按钮', async () => {
    const installed = createExtension()
    const installedEntry = createCatalogEntry({ id: installed.id, name: '索引里的任务栏控制', version: '1.0.0' })
    const fresh = createCatalogEntry()
    const html = await renderComponent({
      extensions: [installed],
      extensionsLoaded: true,
      catalog: [installedEntry, fresh],
      catalogLoaded: true,
      initialTab: 'browse'
    })

    expect(html).toContain('data-extension-list="browse"')
    expect(html).toContain('aria-label="扩展库"')
    expect(html).not.toContain('data-extension-list="installed"')
    expect(html).toContain('已安装 (1)')
    expect(html).toContain('扩展库 (2)')

    const installedCard = extensionCardHtml(html, installed.id)
    expect(installedCard).not.toBe('')
    expect(installedCard).toContain('索引里的任务栏控制')
    expect(installedCard).toContain('v1.0.0')
    expect(installedCard).not.toContain('-&gt;')
    expect(installedCard).toContain('data-extension-library-state="installed"')
    expect(installedCard).not.toContain('data-extension-detail')
    expect(buttonTagsByLabel(installedCard, '详情')).toHaveLength(0)
    expect(installedCard).toContain('role="button"')
    expect(installedCard).toContain('tabindex="0"')
    expect(installedCard).toContain('aria-label="查看扩展详情：索引里的任务栏控制"')
    expect(installedCard).not.toContain('data-extension-install')
    expect(installedCard).toContain('已安装')
    expect(installedCard).toContain('data-extension-library-badge="installed"')
    expect(buttonTagWithAttr(installedCard, 'data-extension-library-badge')).toBe('')

    const freshCard = extensionCardHtml(html, 'wugesture.volume-wheel')
    expect(freshCard).toContain('滚轮音量')
    expect(freshCard).toContain('v2.1.0')
    expect(freshCard).not.toContain('-&gt;')
    expect(freshCard).not.toContain('data-extension-detail')
    expect(buttonTagsByLabel(freshCard, '详情')).toHaveLength(0)
    expect(freshCard).toContain('role="button"')
    expect(freshCard).toContain('tabindex="0"')
    expect(freshCard).toContain('data-extension-install')
    expect(freshCard).toContain('安装')
    expect(freshCard).not.toContain('data-extension-library-state="installed"')
    expect(freshCard.match(/data-extension-keyword/g)).toHaveLength(3)
    expect(freshCard).toContain('volume')
    expect(freshCard).not.toContain('extra-catalog-keyword')
    expect(freshCard).not.toContain('这是一段只应在详情页出现的完整描述')
    expect(buttonTagWithAttr(freshCard, 'data-extension-install')).not.toContain('disabled')
  })

  it('安装完成后条目无需刷新即刻显示已安装且不再提供安装按钮（基于 extensions 响应式状态）', async () => {
    const entry = createCatalogEntry()
    const before = await renderComponent({
      extensions: [],
      extensionsLoaded: true,
      catalog: [entry],
      catalogLoaded: true,
      initialTab: 'browse'
    })
    expect(extensionCardHtml(before, entry.id)).toContain('data-extension-install')
    expect(extensionCardHtml(before, entry.id)).not.toContain('data-extension-library-state="installed"')

    const after = await renderComponent({
      extensions: [createExtension({ id: entry.id, name: entry.name, version: entry.version })],
      extensionsLoaded: true,
      catalog: [entry],
      catalogLoaded: true,
      initialTab: 'browse'
    })
    const afterCard = extensionCardHtml(after, entry.id)
    expect(afterCard).toContain('data-extension-library-state="installed"')
    expect(afterCard).toContain('已安装')
    expect(afterCard).not.toContain('data-extension-install')
  })

  it('扩展库中已安装且可更新的条目行内不显示徽标，只保留更新按钮并显示 v旧版本 -> v新版本；未安装条目保持安装按钮', async () => {
    const installed = createExtension({ version: '1.1.2' })
    const updatableEntry = createCatalogEntry({ id: installed.id, name: '索引里的任务栏控制', version: '1.1.3' })
    const fresh = createCatalogEntry({ id: 'ext.fresh', name: '全新插件', version: '1.0.0' })
    const html = await renderComponent({
      extensions: [installed],
      extensionsLoaded: true,
      catalog: [updatableEntry, fresh],
      catalogLoaded: true,
      initialTab: 'browse'
    })

    const installedCard = extensionCardHtml(html, installed.id)
    expect(installedCard).toContain('data-extension-library-state="installed"')
    expect(installedCard).not.toContain('data-extension-library-badge')
    expect(installedCard).not.toContain('extension-card__installed--update')
    expect(installedCard).not.toContain('可更新')
    expect(installedCard).not.toContain('data-extension-install')
    expect(installedCard).toContain('v1.1.2 -&gt; v1.1.3')
    expect(installedCard).toContain('role="button"')
    expect(installedCard).toContain('tabindex="0"')
    expect(installedCard).toContain('aria-label="查看扩展详情：索引里的任务栏控制"')
    const updateButton = buttonTagWithAttr(installedCard, 'data-extension-update')
    expect(updateButton).not.toBe('')
    expect(updateButton).not.toContain('disabled')
    expect(installedCard).toContain('更新')

    const freshCard = extensionCardHtml(html, 'ext.fresh')
    expect(freshCard).toContain('data-extension-install')
    expect(freshCard).not.toContain('data-extension-update')
    expect(freshCard).not.toContain('data-extension-library-badge')
    expect(freshCard).toContain('v1.0.0')
    expect(freshCard).not.toContain('-&gt;')
  })

  it('安装中的条目显示安装中…并禁用，任意操作进行中时其它安装按钮也禁用', async () => {
    const html = await renderComponent({
      extensions: [],
      extensionsLoaded: true,
      catalog: [
        createCatalogEntry({ id: 'ext.first', name: '插件一' }),
        createCatalogEntry({ id: 'ext.second', name: '插件二' })
      ],
      catalogLoaded: true,
      initialTab: 'browse',
      pendingOperation: { extensionId: 'ext.first', operation: 'install' }
    })

    const firstCard = extensionCardHtml(html, 'ext.first')
    const secondCard = extensionCardHtml(html, 'ext.second')
    expect(firstCard).toContain('安装中…')
    expect(buttonTagWithAttr(firstCard, 'data-extension-install')).toContain('disabled')
    expect(secondCard).not.toContain('安装中…')
    expect(secondCard).toContain('安装')
    expect(buttonTagWithAttr(secondCard, 'data-extension-install')).toContain('disabled')
  })

  it('卸载进行中时安装按钮同样禁用且不显示安装中', async () => {
    const html = await renderComponent({
      extensions: [createExtension({ id: 'ext.installed' })],
      extensionsLoaded: true,
      catalog: [createCatalogEntry({ id: 'ext.fresh', name: '新插件' })],
      catalogLoaded: true,
      initialTab: 'browse',
      pendingOperation: { extensionId: 'ext.installed', operation: 'uninstall' }
    })

    const card = extensionCardHtml(html, 'ext.fresh')
    expect(card).not.toContain('安装中…')
    expect(buttonTagWithAttr(card, 'data-extension-install')).toContain('disabled')
  })

  it('未加载时显示正在获取扩展索引…并显示刷新索引按钮', async () => {
    const html = await renderComponent({
      initialTab: 'browse',
      catalogLoaded: false,
      catalogLoading: true
    })

    expect(html).toContain('正在获取扩展索引…')
    expect(html).toContain('data-extension-catalog-refresh')
    expect(html).toContain('刷新索引')
    expect(html).not.toContain('扩展库暂无条目')
  })

  it('索引出错时展示错误文案与刷新索引按钮（含浏览器预览文案）', async () => {
    const errorText = '浏览器预览中无法获取扩展索引，请在 WuGesture 桌面应用中打开扩展库。'
    const html = await renderComponent({
      initialTab: 'browse',
      catalog: [],
      catalogLoaded: true,
      catalogError: errorText
    })

    expect(html).toContain(errorText)
    expect(html).toContain('data-extension-catalog-retry')
    expect(html).toContain('刷新索引')
    expect(html).not.toContain('扩展库暂无条目')
  })

  it('索引为空时显示扩展库暂无条目；全部已安装时仍展示全部条目并计数不变', async () => {
    const emptyHtml = await renderComponent({
      initialTab: 'browse',
      catalog: [],
      catalogLoaded: true
    })
    expect(emptyHtml).toContain('扩展库暂无条目')
    expect(emptyHtml).not.toContain('暂无可浏览的插件')

    const allInstalledHtml = await renderComponent({
      extensions: [createExtension()],
      extensionsLoaded: true,
      catalog: [createCatalogEntry({ id: 'wugesture.taskbar-control', name: '索引里的任务栏控制', version: '1.0.0' })],
      catalogLoaded: true,
      initialTab: 'browse'
    })
    expect(allInstalledHtml).not.toContain('扩展库暂无条目')
    expect(allInstalledHtml).toContain('扩展库 (1)')
    expect(allInstalledHtml).toContain('索引里的任务栏控制')
    const card = extensionCardHtml(allInstalledHtml, 'wugesture.taskbar-control')
    expect(card).toContain('data-extension-library-state="installed"')
    expect(card).toContain('已安装')
    expect(card).not.toContain('data-extension-install')
  })
})
