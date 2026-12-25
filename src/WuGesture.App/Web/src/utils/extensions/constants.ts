export const EXTENSION_STATUSES = [
  'loaded',
  'disabled',
  'manifestInvalid',
  'apiUnsupported',
  'hostTooOld',
  'loadFailed',
  'entryNotFound',
  'initFailed'
] as const

export type ExtensionStatus = (typeof EXTENSION_STATUSES)[number]

export type ExtensionStatusTone = 'success' | 'neutral' | 'error' | 'update'

export const EXTENSION_ACTION_TIMEOUT_MS = 15000
export const EXTENSION_TOGGLE_TIMEOUT_MS = 10000
export const EXTENSION_CATALOG_TIMEOUT_MS = 15000
export const EXTENSION_RELOAD_TIMEOUT_MS = 15000
export const EXTENSION_OPERATION_TIMEOUT_MS = 60000
/** 与宿主清单规则一致：keywords 去重后最多保留 8 个。 */
export const EXTENSION_KEYWORDS_LIMIT = 8
/** 列表页每项最多展示的关键词标签数量。 */
export const EXTENSION_LIST_KEYWORDS_LIMIT = 3

export const EXTENSION_STATUS_LABELS: Readonly<Record<ExtensionStatus, string>> = Object.freeze({
  loaded: '已安装',
  disabled: '已禁用',
  manifestInvalid: '清单无效',
  apiUnsupported: '接口版本不兼容',
  hostTooOld: '宿主版本过低',
  loadFailed: '加载失败',
  entryNotFound: '未找到入口',
  initFailed: '初始化失败'
})
