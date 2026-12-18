import { computed, nextTick, ref, watch, type ComputedRef, type Ref } from 'vue'

export function normalizePickerQuery(value: string) {
  return String(value ?? '')
    .trim()
    .toLocaleLowerCase()
}

export interface UsePickerListOptions<T> {
  /** 弹窗开关的 getter，例如 `() => props.open` */
  open: () => boolean
  /** 扁平项列表：可直接传 computed/ref，也可以传 getter（分组场景下由调用方现算再拍平） */
  items: (() => T[]) | Ref<T[]> | ComputedRef<T[]>
  /** 外部持有的搜索词 ref；不传时内部新建 */
  query?: Ref<string>
  /** 搜索文本；不传时 `results` 原样返回 `items`（调用方自己完成结构化过滤） */
  getSearchText?: (item: T) => string | readonly string[]
  isDisabled?: (item: T) => boolean
  /** 打开或搜索词变化后的默认高亮项，入参是当前列表 */
  initialIndex?: (items: T[]) => number
  /** 搜索词变化后的高亮项，默认回退到 initialIndex */
  queryResetIndex?: (normalizedQuery: string, items: T[]) => number
  idPrefix: string
  refreshOnOpen?: () => void
  /** 打开时把 `initialIndex` 定位到的项滚动到可视区的策略；返回 null 不滚动 */
  scrollOnOpen?: (index: number, items: T[]) => 'nearest' | 'center' | null
  getInputEl?: () => HTMLInputElement | null
  getResultsEl?: () => HTMLElement | null
  onChoose?: (item: T) => void
}

export interface UsePickerListResult<T> {
  activeDescendant: ComputedRef<string | undefined>
  handleKeydown: (event: KeyboardEvent) => void
  highlightAt: (index: number) => void
  highlightedIndex: Ref<number>
  highlightedItem: ComputedRef<T | null>
  moveHighlight: (step: number) => void
  normalizedQuery: ComputedRef<string>
  optionId: (index: number) => string
  query: Ref<string>
  reset: () => void
  results: ComputedRef<T[]>
  setHighlightedIndex: (index: number) => void
}

/**
 * 选择器弹窗共用逻辑：搜索词、过滤结果、高亮项、键盘导航与滚动跟随。
 *
 * - 分组展示由调用方负责，分组后按展示顺序拍平再传入 `items`。
 * - `isDisabled` 用于在方向键移动时跳过禁用项；不传则所有项都可选。
 */
export function usePickerList<T>({
  open,
  items,
  query: queryRef,
  getSearchText,
  isDisabled = () => false,
  initialIndex = () => 0,
  queryResetIndex,
  idPrefix,
  refreshOnOpen,
  scrollOnOpen,
  getInputEl = () => null,
  getResultsEl = () => null,
  onChoose
}: UsePickerListOptions<T>): UsePickerListResult<T> {
  const query = queryRef ?? ref('')
  const highlightedIndex = ref(0)
  const getItems = typeof items === 'function' ? items : () => items.value

  const normalizedQuery = computed(() => normalizePickerQuery(query.value))

  const results = computed<T[]>(() => {
    const list = getItems() ?? []

    if (!getSearchText || !normalizedQuery.value) {
      return list
    }

    return list.filter(item => {
      const raw = getSearchText(item)
      const texts = Array.isArray(raw) ? raw : [raw]
      return texts.some(text =>
        String(text ?? '')
          .toLocaleLowerCase()
          .includes(normalizedQuery.value)
      )
    })
  })

  const highlightedItem = computed<T | null>(() => results.value[highlightedIndex.value] ?? null)
  const activeDescendant = computed(() => (highlightedItem.value ? optionId(highlightedIndex.value) : undefined))

  watch(
    open,
    isOpen => {
      if (!isOpen) {
        query.value = ''
        highlightedIndex.value = 0
        return
      }

      refreshOnOpen?.()
      highlightedIndex.value = initialIndex(results.value)
      const scrollBlock = scrollOnOpen?.(highlightedIndex.value, results.value) ?? null
      nextTick(() => {
        getInputEl()?.focus()

        if (scrollBlock) {
          scrollOptionIntoView(highlightedIndex.value, scrollBlock)
        }
      })
    },
    { immediate: true }
  )

  watch(normalizedQuery, () => {
    highlightedIndex.value = queryResetIndex
      ? queryResetIndex(normalizedQuery.value, results.value)
      : initialIndex(results.value)
  })

  function optionId(index: number) {
    return `${idPrefix}-${index}`
  }

  function scrollOptionIntoView(index: number, block: 'nearest' | 'center') {
    const container = getResultsEl()
    const element = container?.querySelector<HTMLElement>(`#${optionId(index)}`)

    if (!container || !element) {
      return
    }

    const containerRect = container.getBoundingClientRect()
    const elementRect = element.getBoundingClientRect()

    if (block === 'center') {
      // 只滚动结果容器，避免 scrollIntoView 连带滚动外层页面。
      const maxScrollTop = Math.max(0, container.scrollHeight - container.clientHeight)
      const elementTop = elementRect.top - containerRect.top + container.scrollTop
      const centeredTop = elementTop - (container.clientHeight - elementRect.height) / 2
      container.scrollTop = Math.max(0, Math.min(centeredTop, maxScrollTop))
      return
    }

    if (elementRect.top < containerRect.top) {
      container.scrollTop -= containerRect.top - elementRect.top
    } else if (elementRect.bottom > containerRect.bottom) {
      container.scrollTop += elementRect.bottom - containerRect.bottom
    }
  }

  function setHighlightedIndex(index: number) {
    highlightedIndex.value = index

    nextTick(() => scrollOptionIntoView(index, 'nearest'))
  }

  function moveHighlight(step: number) {
    const list = results.value
    const count = list.length

    if (!count) {
      highlightedIndex.value = -1
      return
    }

    let next = highlightedIndex.value < 0 ? (step > 0 ? -1 : 0) : highlightedIndex.value

    for (let attempt = 0; attempt < count; attempt += 1) {
      next = (next + step + count) % count

      if (!isDisabled(list[next])) {
        setHighlightedIndex(next)
        return
      }
    }
  }

  function highlightAt(index: number) {
    if (index < 0 || index === highlightedIndex.value) {
      return
    }

    const item = results.value[index]

    if (!item || isDisabled(item)) {
      return
    }

    setHighlightedIndex(index)
  }

  function handleKeydown(event: KeyboardEvent) {
    // 输入法组词时方向键和回车交给输入法处理。
    if (event.isComposing || event.target !== getInputEl()) {
      return
    }

    if (event.key === 'ArrowDown') {
      event.preventDefault()
      moveHighlight(1)
      return
    }

    if (event.key === 'ArrowUp') {
      event.preventDefault()
      moveHighlight(-1)
      return
    }

    if (event.key === 'Enter') {
      const item = highlightedItem.value

      if (!item) {
        return
      }

      event.preventDefault()

      if (!isDisabled(item)) {
        onChoose?.(item)
      }
    }
  }

  function reset() {
    query.value = ''
    highlightedIndex.value = 0
  }

  return {
    activeDescendant,
    handleKeydown,
    highlightAt,
    highlightedIndex,
    highlightedItem,
    moveHighlight,
    normalizedQuery,
    optionId,
    query,
    reset,
    results,
    setHighlightedIndex
  }
}
