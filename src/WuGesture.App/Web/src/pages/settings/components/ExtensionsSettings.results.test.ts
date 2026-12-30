import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { createCatalogEntry, createExtension } from '@/utils/extensions/testFixtures'
import {
  captureSetupBindings,
  extensionsSettingsSource,
  installSsrDocumentStubs,
  renderComponent,
  resetSsrDocumentStubs
} from './ExtensionsSettings.testSupport'

beforeEach(installSsrDocumentStubs)
afterEach(resetSsrDocumentStubs)

describe('ExtensionsSettings 动作执行状态与提示', () => {
  it('成功结果为 status 提示，失败结果为 alert 提示', async () => {
    const successHtml = await renderComponent({
      extensions: [createExtension()],
      extensionsLoaded: true,
      actionResult: {
        extensionId: 'wugesture.taskbar-control',
        actionId: 'hide',
        success: true,
        error: null,
        message: '已执行扩展动作「隐藏任务栏」。'
      }
    })

    expect(successHtml).toContain('data-extension-result="success"')
    expect(successHtml).toContain('role="status"')
    expect(successHtml).toContain('已执行扩展动作「隐藏任务栏」。')

    const failureHtml = await renderComponent({
      extensions: [createExtension()],
      extensionsLoaded: true,
      actionResult: {
        extensionId: 'wugesture.taskbar-control',
        actionId: 'hide',
        success: false,
        error: '窗口未找到',
        message: '扩展动作「隐藏任务栏」执行失败：窗口未找到'
      }
    })

    expect(failureHtml).toContain('data-extension-result="error"')
    expect(failureHtml).toContain('role="alert"')
    expect(failureHtml).toContain('扩展动作「隐藏任务栏」执行失败：窗口未找到')
  })

  it('安装/卸载结果横幅展示成功或失败文案并带关闭按钮', async () => {
    const successHtml = await renderComponent({
      extensions: [createExtension()],
      extensionsLoaded: true,
      operationResult: {
        extensionId: 'wugesture.taskbar-control',
        operation: 'uninstall',
        success: true,
        error: null,
        message: '已卸载扩展「任务栏控制」。'
      }
    })

    expect(successHtml).toContain('data-extension-operation-result="success"')
    expect(successHtml).toContain('role="status"')
    expect(successHtml).toContain('已卸载扩展「任务栏控制」。')
    expect(successHtml).toContain('data-extension-operation-result-dismiss')

    const failureHtml = await renderComponent({
      extensions: [],
      extensionsLoaded: true,
      operationResult: {
        extensionId: 'wugesture.volume-wheel',
        operation: 'install',
        success: false,
        error: '下载失败',
        message: '安装扩展失败：下载失败'
      }
    })

    expect(failureHtml).toContain('data-extension-operation-result="error"')
    expect(failureHtml).toContain('role="alert"')
    expect(failureHtml).toContain('安装扩展失败：下载失败')
  })

  it('重载结果不渲染页内横幅，只由全局提示弹窗展示', async () => {
    const successHtml = await renderComponent({
      extensions: [createExtension()],
      extensionsLoaded: true,
      operationResult: {
        extensionId: '',
        operation: 'reload',
        success: true,
        error: null,
        changed: true,
        message: '扩展已重载。'
      }
    })

    expect(successHtml).not.toContain('data-extension-operation-result')
    expect(successHtml).not.toContain('扩展已重载。')

    const failureHtml = await renderComponent({
      extensions: [createExtension()],
      extensionsLoaded: true,
      operationResult: {
        extensionId: '',
        operation: 'reload',
        success: false,
        error: '重载扩展失败：目录不可读',
        changed: false,
        message: '重载扩展失败：目录不可读'
      }
    })

    expect(failureHtml).not.toContain('data-extension-operation-result')
    expect(failureHtml).not.toContain('重载扩展失败：目录不可读')
  })
})

describe('ExtensionsSettings 交互事件与可更新徽标样式', () => {
  it('可更新徽标使用 tertiary 语义色，与已安装绿色徽标区分', () => {
    const updateBlocks = extensionsSettingsSource.match(/&--update\s*\{[^}]*\}/g) ?? []
    expect(updateBlocks.length).toBeGreaterThanOrEqual(2)
    for (const block of updateBlocks) {
      expect(block).toContain('var(--md-sys-color-tertiary-container)')
      expect(block).toContain('var(--md-sys-color-on-tertiary-container)')
    }
  })

  it('更新按钮与详情目录在模板中绑定到对应处理函数', () => {
    expect(extensionsSettingsSource).toContain('@click="requestUpdate(detailExtension.id)"')
    expect(extensionsSettingsSource).toContain('@click.stop="rowActions.updateClick($event, extension.id)"')
    expect(extensionsSettingsSource).toContain('@click.stop="rowActions.updateClick($event, entry.id)"')
    expect(extensionsSettingsSource).toContain('@click="requestUpdate(detailCatalogEntry.id)"')
    expect(extensionsSettingsSource).toContain('@click="openDetailFolder"')
  })

  it('行内更新处理函数阻止冒泡并只触发 update 事件，携带扩展 id', async () => {
    const { bindings, emit } = await captureSetupBindings({
      extensions: [createExtension({ version: '1.0.0' })],
      extensionsLoaded: true,
      extensionsDirectory: 'C:/extensions',
      catalog: [createCatalogEntry({ id: 'wugesture.taskbar-control', version: '2.0.0' })],
      catalogLoaded: true
    })

    const stopPropagation = vi.fn()
    bindings.rowActions.updateClick({ stopPropagation }, 'wugesture.taskbar-control')
    expect(stopPropagation).toHaveBeenCalledTimes(1)
    expect(emit).toHaveBeenCalledTimes(1)
    expect(emit).toHaveBeenCalledWith('update', 'wugesture.taskbar-control')
  })

  it('直接请求更新 emit update；已有操作进行中时不触发', async () => {
    const idle = await captureSetupBindings({
      extensions: [createExtension({ version: '1.0.0' })],
      extensionsLoaded: true,
      extensionsDirectory: 'C:/extensions',
      catalog: [createCatalogEntry({ id: 'wugesture.taskbar-control', version: '2.0.0' })],
      catalogLoaded: true
    })
    idle.bindings.requestUpdate(' wugesture.taskbar-control ')
    expect(idle.emit).toHaveBeenCalledTimes(1)
    expect(idle.emit).toHaveBeenCalledWith('update', 'wugesture.taskbar-control')

    const pending = await captureSetupBindings({
      extensions: [createExtension({ version: '1.0.0' })],
      extensionsLoaded: true,
      extensionsDirectory: 'C:/extensions',
      catalog: [createCatalogEntry({ id: 'wugesture.taskbar-control', version: '2.0.0' })],
      catalogLoaded: true,
      pendingOperation: { extensionId: 'wugesture.taskbar-control', operation: 'update' }
    })
    pending.bindings.requestUpdate('wugesture.taskbar-control')
    expect(pending.emit).not.toHaveBeenCalled()
  })

  it('详情目录为扩展自身目录，点击 emit open-folder 带 extensionId；工具栏 emit open-folder 不带参数', async () => {
    const extension = createExtension({ id: 'wugesture.taskbar-control', directory: 'C:\\custom\\ext.dir' })
    const { bindings, emit } = await captureSetupBindings({
      extensions: [extension],
      extensionsLoaded: true,
      extensionsDirectory: 'C:\\extensions',
      initialSelectedId: extension.id
    })

    expect(bindings.detailDirectory.value).toBe('C:\\custom\\ext.dir')
    bindings.openDetailFolder()
    expect(emit).toHaveBeenCalledTimes(1)
    expect(emit).toHaveBeenLastCalledWith('open-folder', extension.id)

    bindings.toolbarActions.openFolder()
    expect(emit).toHaveBeenCalledTimes(2)
    expect(emit).toHaveBeenLastCalledWith('open-folder')
  })

  it('详情目录在扩展缺少自身目录时回退为扩展根目录与 id 拼接，点击仍携带 extensionId', async () => {
    const extension = createExtension({ id: 'wugesture.taskbar-control', directory: '' })
    const { bindings, emit } = await captureSetupBindings({
      extensions: [extension],
      extensionsLoaded: true,
      extensionsDirectory: 'C:\\extensions\\',
      initialSelectedId: extension.id
    })

    expect(bindings.detailDirectory.value).toBe('C:\\extensions\\wugesture.taskbar-control')
    bindings.openDetailFolder()
    expect(emit).toHaveBeenCalledWith('open-folder', extension.id)
  })

  it('扩展页提供启动时隐藏任务栏开关，切换后触发草稿排期与立即落盘', async () => {
    const html = await renderComponent({
      draft: { extensions: { hideTaskbarOnLaunch: true } },
      extensions: [],
      extensionsLoaded: true
    })

    expect(html).toContain('data-extension-hide-taskbar-on-launch')
    expect(html).toContain('启动时隐藏任务栏')
    expect(html).toContain('仅在应用启动时执行一次，下次启动生效。')
    expect(html).toMatch(/<input[^>]*role="switch"[^>]*checked/)

    const { bindings, emit } = await captureSetupBindings({
      draft: { extensions: { hideTaskbarOnLaunch: false } }
    })
    bindings.handleHideTaskbarOnLaunchChange()
    expect(emit).toHaveBeenCalledTimes(2)
    expect(emit).toHaveBeenCalledWith('queue-persist')
    expect(emit).toHaveBeenCalledWith('flush-persist')
  })

  it('扩展目录路径在工具栏与详情弹窗共用透明无边框样式', () => {
    expect(extensionsSettingsSource).toContain('@mixin extension-path')
    expect(extensionsSettingsSource).toContain('border: 0;')
    expect(extensionsSettingsSource).toContain('background: transparent;')
    expect(extensionsSettingsSource).toMatch(/\.extension-detail__path\s*\{[\s\S]*?@include extension-path;/)
    expect(extensionsSettingsSource).toMatch(/\.extensions-path\s*\{[\s\S]*?@include extension-path;/)
  })
})
