import type { ExtensionCatalogEntry, ExtensionSnapshot } from './types'

/** 扩展相关测试共用的已安装扩展夹具；各测试只覆盖与自身场景相关的字段。 */
export function createExtension(overrides: Partial<ExtensionSnapshot> = {}): ExtensionSnapshot {
  return {
    id: 'wugesture.taskbar-control',
    name: '任务栏控制',
    version: '1.0.0',
    author: 'tester',
    description: '完全隐藏任务栏，并在需要时恢复；这是一段只应在详情页出现的完整描述。',
    license: 'MIT',
    keywords: ['taskbar', 'windows', 'productivity', 'fourth-keyword'],
    status: 'loaded',
    enabled: true,
    apiVersion: 1,
    minHostVersion: '1.18.0',
    error: null,
    directory: '',
    actions: [
      { id: 'hide', displayName: '隐藏任务栏', description: '完全隐藏任务栏' },
      { id: 'show', displayName: '显示任务栏', description: null }
    ],
    ...overrides
  }
}

/** 扩展相关测试共用的插件索引条目夹具。 */
export function createCatalogEntry(overrides: Partial<ExtensionCatalogEntry> = {}): ExtensionCatalogEntry {
  return {
    id: 'wugesture.volume-wheel',
    name: '滚轮音量',
    version: '2.1.0',
    author: 'catalog-author',
    description: '通过滚轮调节系统音量；这是一段只应在详情页出现的完整描述。',
    license: 'Apache-2.0',
    homepage: 'https://example.com/volume-wheel',
    keywords: ['volume', 'wheel', 'audio', 'extra-catalog-keyword'],
    minHostVersion: '1.18.0',
    apiVersion: 1,
    size: 20480,
    ...overrides
  }
}
