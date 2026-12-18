import { nextTick, ref } from 'vue'
import { describe, expect, it, vi } from 'vitest'
import { usePickerList } from './usePickerList'

function createItems(...entries) {
  return entries.map(([name, disabled = false]) => ({ name, disabled }))
}

describe('usePickerList', () => {
  it('方向键移动高亮时循环并用 isDisabled 跳过禁用项', () => {
    const open = ref(true)
    const items = ref(createItems(['a'], ['b', true], ['c']))
    const { highlightedIndex, moveHighlight } = usePickerList({
      open: () => open.value,
      items,
      isDisabled: item => item.disabled,
      idPrefix: 'test-option'
    })

    expect(highlightedIndex.value).toBe(0)

    moveHighlight(1)
    expect(highlightedIndex.value).toBe(2)

    moveHighlight(1)
    expect(highlightedIndex.value).toBe(0)

    moveHighlight(-1)
    expect(highlightedIndex.value).toBe(2)
  })

  it('搜索词变化后按 getSearchText 过滤并重置高亮', async () => {
    const open = ref(true)
    const items = ref(createItems(['alpha'], ['beta'], ['gamma']))
    const { query, results, highlightedIndex } = usePickerList({
      open: () => open.value,
      items,
      getSearchText: item => item.name,
      queryResetIndex: () => 0,
      idPrefix: 'test-option'
    })

    query.value = 'BET'
    await nextTick()

    expect(results.value.map(item => item.name)).toEqual(['beta'])
    expect(highlightedIndex.value).toBe(0)
  })

  it('不传 getSearchText 时 results 原样返回 items', () => {
    const open = ref(true)
    const items = ref(createItems(['a'], ['b']))
    const { query, results } = usePickerList({
      open: () => open.value,
      items,
      idPrefix: 'test-option'
    })

    query.value = 'anything'
    expect(results.value).toEqual(items.value)
  })

  it('方向键和回车调用 preventDefault，并选中当前高亮项', () => {
    const open = ref(true)
    const target = { id: 'picker-input', focus: () => {} }
    const onChoose = vi.fn()
    const items = ref(createItems(['a'], ['b']))
    const { handleKeydown, highlightedIndex } = usePickerList({
      open: () => open.value,
      items,
      idPrefix: 'test-option',
      getInputEl: () => target,
      onChoose
    })

    const downEvent = { key: 'ArrowDown', isComposing: false, target, preventDefault: vi.fn() }
    handleKeydown(downEvent)
    expect(downEvent.preventDefault).toHaveBeenCalled()
    expect(highlightedIndex.value).toBe(1)

    const enterEvent = { key: 'Enter', isComposing: false, target, preventDefault: vi.fn() }
    handleKeydown(enterEvent)
    expect(enterEvent.preventDefault).toHaveBeenCalled()
    expect(onChoose).toHaveBeenCalledWith(items.value[1])
  })

  it('输入法组词、事件目标不是输入框或当前项禁用时不触发选中', () => {
    const open = ref(true)
    const target = { id: 'picker-input', focus: () => {} }
    const onChoose = vi.fn()
    const items = ref(createItems(['a'], ['b', true]))
    const { handleKeydown } = usePickerList({
      open: () => open.value,
      items,
      isDisabled: item => item.disabled,
      idPrefix: 'test-option',
      getInputEl: () => target,
      onChoose
    })

    handleKeydown({ key: 'Enter', isComposing: true, target, preventDefault: vi.fn() })
    handleKeydown({ key: 'ArrowDown', isComposing: true, target, preventDefault: vi.fn() })
    handleKeydown({ key: 'Enter', isComposing: false, target: {}, preventDefault: vi.fn() })
    expect(onChoose).not.toHaveBeenCalled()

    // 列表首项可用，第二项禁用：回车落在首项时仍可选中。
    handleKeydown({ key: 'Enter', isComposing: false, target, preventDefault: vi.fn() })
    expect(onChoose).toHaveBeenCalledWith(items.value[0])
  })

  it('点击高亮忽略越界、当前项与禁用项', () => {
    const open = ref(true)
    const items = ref(createItems(['a'], ['b', true], ['c']))
    const { highlightAt, highlightedIndex } = usePickerList({
      open: () => open.value,
      items,
      isDisabled: item => item.disabled,
      idPrefix: 'test-option'
    })

    highlightAt(1)
    expect(highlightedIndex.value).toBe(0)

    highlightAt(-1)
    expect(highlightedIndex.value).toBe(0)

    highlightAt(5)
    expect(highlightedIndex.value).toBe(0)

    highlightAt(2)
    expect(highlightedIndex.value).toBe(2)

    highlightAt(2)
    expect(highlightedIndex.value).toBe(2)
  })

  it('关闭时清空搜索词和高亮，重新打开按 initialIndex 定位', async () => {
    const open = ref(false)
    const items = ref(createItems(['a'], ['b']))
    const refreshOnOpen = vi.fn()
    const { query, highlightedIndex } = usePickerList({
      open: () => open.value,
      items,
      idPrefix: 'test-option',
      initialIndex: () => 1,
      queryResetIndex: value => (value ? 1 : 0),
      refreshOnOpen
    })

    open.value = true
    await nextTick()
    expect(highlightedIndex.value).toBe(1)
    expect(refreshOnOpen).toHaveBeenCalledTimes(1)

    query.value = 'a'
    open.value = false
    await nextTick()
    expect(query.value).toBe('')
    expect(highlightedIndex.value).toBe(0)
  })

  it('打开时按 scrollOnOpen 把定位项居中滚动，搜索词变化时不触发', async () => {
    const open = ref(false)
    const items = ref(createItems(['a'], ['b'], ['c'], ['d'], ['e']))
    const element = { getBoundingClientRect: () => ({ top: 300, bottom: 340, height: 40 }) }
    const container = {
      scrollTop: 0,
      clientHeight: 200,
      scrollHeight: 1000,
      getBoundingClientRect: () => ({ top: 100, bottom: 300 }),
      querySelector: vi.fn(selector => (selector === '#test-option-3' ? element : null))
    }
    const scrollOnOpen = vi.fn(index => (index === 3 ? 'center' : null))
    const { query } = usePickerList({
      open: () => open.value,
      items,
      idPrefix: 'test-option',
      initialIndex: () => 3,
      scrollOnOpen,
      getResultsEl: () => container
    })

    open.value = true
    await nextTick()
    await nextTick()

    expect(scrollOnOpen).toHaveBeenCalledWith(3, items.value)
    expect(container.querySelector).toHaveBeenCalledWith('#test-option-3')
    expect(container.scrollTop).toBe(120)

    scrollOnOpen.mockClear()
    query.value = 'a'
    await nextTick()
    expect(scrollOnOpen).not.toHaveBeenCalled()
    expect(container.scrollTop).toBe(120)
  })

  it('optionId 与 activeDescendant 使用同一个索引前缀', () => {
    const open = ref(true)
    const items = ref(createItems(['a'], ['b']))
    const { optionId, activeDescendant } = usePickerList({
      open: () => open.value,
      items,
      idPrefix: 'custom-option'
    })

    expect(optionId(1)).toBe('custom-option-1')
    expect(activeDescendant.value).toBe('custom-option-0')
  })
})
