import { afterEach, describe, expect, it, vi } from 'vitest'
import { applyCachedUiStyle, applyUiStyle, UI_STYLE_CACHE_KEY } from './applyUiStyle'
import { DEFAULT_UI_STYLE } from './uiStyles'

interface FakeStorage {
  getItem(key: string): string | null
  setItem(key: string, value: string): void
  removeItem(key: string): void
  entries(): Record<string, string>
}

function createStorage(initial: Record<string, string> = {}): FakeStorage {
  const store = new Map(Object.entries(initial))
  return {
    getItem: key => store.get(key) ?? null,
    setItem: (key, value) => {
      store.set(key, value)
    },
    removeItem: key => {
      store.delete(key)
    },
    entries: () => Object.fromEntries(store)
  }
}

function installDom(storage: FakeStorage = createStorage()) {
  const dataset: Record<string, string | undefined> = {}
  vi.stubGlobal('document', { documentElement: { dataset } })
  vi.stubGlobal('window', { localStorage: storage })
  return { dataset, storage }
}

afterEach(() => {
  vi.unstubAllGlobals()
})

describe('applyUiStyle', () => {
  it('把风格 id 写入 data-ui-style 并缓存', () => {
    const { dataset, storage } = installDom()

    expect(applyUiStyle('default')).toBe(DEFAULT_UI_STYLE)
    expect(dataset.uiStyle).toBe(DEFAULT_UI_STYLE)
    expect(storage.entries()[UI_STYLE_CACHE_KEY]).toBe(DEFAULT_UI_STYLE)
  })

  it('空白、大小写和未知值归一化后写入', () => {
    const { dataset, storage } = installDom()

    expect(applyUiStyle('  DEFAULT ')).toBe(DEFAULT_UI_STYLE)
    expect(dataset.uiStyle).toBe(DEFAULT_UI_STYLE)

    expect(applyUiStyle('unknown-style')).toBe(DEFAULT_UI_STYLE)
    expect(dataset.uiStyle).toBe(DEFAULT_UI_STYLE)
    expect(storage.entries()[UI_STYLE_CACHE_KEY]).toBe(DEFAULT_UI_STYLE)
  })

  it('cache: false 时只改 DOM 不写缓存', () => {
    const { dataset, storage } = installDom(createStorage({ [UI_STYLE_CACHE_KEY]: 'kept' }))

    expect(applyUiStyle('default', { cache: false })).toBe(DEFAULT_UI_STYLE)
    expect(dataset.uiStyle).toBe(DEFAULT_UI_STYLE)
    expect(storage.entries()[UI_STYLE_CACHE_KEY]).toBe('kept')
  })

  it('缓存读写失败时仍能应用当前风格', () => {
    const dataset: Record<string, string | undefined> = {}
    vi.stubGlobal('document', { documentElement: { dataset } })
    vi.stubGlobal('window', {
      localStorage: {
        getItem: () => {
          throw new Error('blocked')
        },
        setItem: () => {
          throw new Error('blocked')
        },
        removeItem: () => {
          throw new Error('blocked')
        }
      }
    })

    expect(applyUiStyle('default')).toBe(DEFAULT_UI_STYLE)
    expect(dataset.uiStyle).toBe(DEFAULT_UI_STYLE)
  })
})

describe('applyCachedUiStyle', () => {
  it('没有缓存和宿主注入时回落到 default', () => {
    const { dataset } = installDom()

    expect(applyCachedUiStyle()).toBe(DEFAULT_UI_STYLE)
    expect(dataset.uiStyle).toBe(DEFAULT_UI_STYLE)
  })

  it('读取缓存中的风格 id', () => {
    const storage = createStorage({ [UI_STYLE_CACHE_KEY]: DEFAULT_UI_STYLE })
    const { dataset } = installDom(storage)

    expect(applyCachedUiStyle()).toBe(DEFAULT_UI_STYLE)
    expect(dataset.uiStyle).toBe(DEFAULT_UI_STYLE)
  })

  it('非法缓存值回落到 default 并清理缓存', () => {
    const storage = createStorage({ [UI_STYLE_CACHE_KEY]: 'bogus-style' })
    const { dataset } = installDom(storage)

    expect(applyCachedUiStyle()).toBe(DEFAULT_UI_STYLE)
    expect(dataset.uiStyle).toBe(DEFAULT_UI_STYLE)
    expect(storage.entries()[UI_STYLE_CACHE_KEY]).toBeUndefined()
  })

  it('宿主注入的 data-ui-style 优先于本地缓存', () => {
    const storage = createStorage({ [UI_STYLE_CACHE_KEY]: 'bogus-style' })
    const { dataset } = installDom(storage)
    dataset.uiStyle = ' DEFAULT '

    expect(applyCachedUiStyle()).toBe(DEFAULT_UI_STYLE)
    expect(dataset.uiStyle).toBe(DEFAULT_UI_STYLE)
    expect(storage.entries()[UI_STYLE_CACHE_KEY]).toBe('bogus-style')
  })

  it('宿主注入的非法值同样回落 default', () => {
    const { dataset } = installDom()
    dataset.uiStyle = 'Not Valid!'

    expect(applyCachedUiStyle()).toBe(DEFAULT_UI_STYLE)
    expect(dataset.uiStyle).toBe(DEFAULT_UI_STYLE)
  })
})
