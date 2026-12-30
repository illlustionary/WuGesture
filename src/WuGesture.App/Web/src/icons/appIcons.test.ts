import { describe, expect, it } from 'vitest'
import { APP_ICON_NAMES, appIcons, FALLBACK_APP_ICON, getAppIcon, ICON_VARIANTS } from './appIcons'

/** 图标键的权威清单：新增图标键时需同时补齐两套 Fluent 资源与 NOTICE 对照。 */
const EXPECTED_ICON_NAMES = [
  'add',
  'cloud-download',
  'cloud-upload',
  'check',
  'delete',
  'download',
  'eye',
  'eye-off',
  'link',
  'reset',
  'test',
  'upload',
  'browser',
  'code',
  'media',
  'sparkle',
  'arrow',
  'crosshair',
  'keyboard',
  'record',
  'briefcase',
  'app-window',
  'ban',
  'chevron-right',
  'circle-dashed',
  'close-alt',
  'cloud',
  'corner-down-right',
  'database',
  'folder',
  'frame',
  'gauge',
  'globe',
  'info',
  'message-square',
  'monitor',
  'moon',
  'mouse',
  'move-horizontal',
  'panel-left',
  'panel-left-contract',
  'panel-left-expand',
  'refresh-cw',
  'search',
  'setting',
  'spline',
  'sun',
  'toggle-left',
  'close'
] as const

/** 以源码文本读取两套 Fluent 图标资源，校验文件存在、非空且为 24px 网格 SVG。 */
const rawSvgs = import.meta.glob('../assets/fluent/*/*.svg', {
  query: '?raw',
  import: 'default',
  eager: true
}) as Record<string, string>

type IconEntry = { line: unknown; filled: unknown }

describe('appIcons 注册表', () => {
  it('覆盖全部 49 个既有图标键，顺序与注册表一致', () => {
    expect(APP_ICON_NAMES).toEqual([...EXPECTED_ICON_NAMES])
    expect(APP_ICON_NAMES.length).toBe(49)
    expect(APP_ICON_NAMES).toContain(FALLBACK_APP_ICON)
  })

  it('每个图标键都同时提供有效的 line 与 filled 两套组件', () => {
    expect(ICON_VARIANTS).toEqual(['line', 'filled'])
    const icons = appIcons as unknown as Record<string, IconEntry>
    for (const name of EXPECTED_ICON_NAMES) {
      const entry = icons[name]
      expect(entry, name).toBeDefined()
      expect(entry.line, `${name}.line`).toBeTruthy()
      expect(entry.filled, `${name}.filled`).toBeTruthy()
      expect(entry.line, `${name} 的 line 与 filled 不应是同一组件`).not.toBe(entry.filled)
      expect(['object', 'function'], `${name}.line 应为组件对象或函数`).toContain(typeof entry.line)
      expect(['object', 'function'], `${name}.filled 应为组件对象或函数`).toContain(typeof entry.filled)
      expect(entry.line, `${name}.line 不应为 null`).not.toBeNull()
      expect(entry.filled, `${name}.filled 不应为 null`).not.toBeNull()
    }
  })

  it('未知图标名回退 circle-dashed，未知变体回退线性', () => {
    const icons = appIcons as unknown as Record<string, IconEntry>
    const resolve = getAppIcon as unknown as (name: string, variant?: unknown) => unknown
    expect(getAppIcon('not-exist', 'line')).toBe(icons[FALLBACK_APP_ICON].line)
    expect(getAppIcon('not-exist', 'filled')).toBe(icons[FALLBACK_APP_ICON].filled)
    expect(getAppIcon('add', 'filled')).toBe(icons.add.filled)
    expect(getAppIcon('add')).toBe(icons.add.line)
    expect(resolve('add', 'unknown')).toBe(icons.add.line)
  })
})

describe('Fluent 图标资源', () => {
  it('两套目录各有 49 个 key 命名的 SVG，且路径是 24px 网格', () => {
    const rawPaths = Object.keys(rawSvgs)
    expect(rawPaths.length).toBe(EXPECTED_ICON_NAMES.length * 2)

    const folders = [
      ['line', 'regular'],
      ['filled', 'filled']
    ] as const

    for (const [variant, folder] of folders) {
      for (const name of EXPECTED_ICON_NAMES) {
        const suffix = `assets/fluent/${folder}/${name}.svg`
        const path = rawPaths.find(item => item.endsWith(suffix))
        expect(path, `${variant}:${suffix}`).toBeDefined()
        const source = rawSvgs[path as string]
        expect(typeof source, suffix).toBe('string')
        expect(source.trimStart().startsWith('<svg'), suffix).toBe(true)
        expect(source, suffix).toContain('viewBox="0 0 24 24"')
        expect(source, suffix).toContain('fill="currentColor"')
        expect(source, suffix).not.toMatch(/#[0-9a-f]{3,8}/i)
        expect(source.length, suffix).toBeGreaterThan(80)
      }
    }
  })
})
