import { computed, nextTick, onBeforeUnmount, onMounted, proxyRefs, ref } from 'vue'
import { SCOPE_KINDS } from '@/constants/gestureEditorOptions'
import { useGestureEditorContext } from '@/gestureEditor/context/gestureEditorContext'
import { useGestureEditorNavigation } from '@/gestureEditor/modules/useGestureEditorNavigation'
import { getGestureMnemonic } from '@/utils/gestureEditorFormatters'
import { getApplicationKey } from '@/utils/gestureEditorCollections'

export function useQuickSearch() {
  const editor = useGestureEditorContext()
  const navigation = useGestureEditorNavigation()
  const isOpen = ref(false)
  const searchItems = computed(() => {
    const rules = editor.state.rules.map(rule => ({
      id: `rule:${rule.id}`,
      type: 'rule',
      group: '手势规则',
      title: editor.getActionDisplayName(rule) || editor.getActionLabel(rule),
      detail: [getScopeLabel(rule.scopeKind, rule.scopeName), getGestureMnemonic(rule), editor.getActionLabel(rule)]
        .filter(Boolean)
        .join(' · '),
      searchText: [
        editor.getActionDisplayName(rule),
        rule.actionName,
        rule.patternText,
        getGestureMnemonic(rule),
        editor.getActionLabel(rule),
        rule.scopeName,
        getScopeLabel(rule.scopeKind, rule.scopeName)
      ].join(' '),
      target: rule.id,
      scopeKind: rule.scopeKind,
      scopeName: rule.scopeName
    }))
    const categories = editor.categoryItems.map(item => ({
      id: `category:${item.name}`,
      type: 'category',
      group: '分类',
      title: item.name,
      detail: '分类规则',
      searchText: item.name,
      target: item.name
    }))
    const applications = editor.state.applications.map(application => ({
      id: `app:${application.name}`,
      type: 'app',
      group: '程序',
      title: application.displayName || application.name || application.path,
      detail: application.path || application.name,
      searchText: [application.displayName, application.name, application.path].join(' '),
      target: application.name
    }))
    const exclusions = editor.state.uiSettings.appBehavior.excludedApplications.map((application, index) => ({
      id: `exclusion:${getApplicationKey(application, index)}`,
      type: 'exclusion',
      group: '排除项',
      title: application.displayName || application.name || application.path,
      detail: application.path || application.name,
      searchText: [application.displayName, application.name, application.path].join(' '),
      target: getApplicationKey(application, index)
    }))

    return [...rules, ...categories, ...applications, ...exclusions]
  })

  function open() {
    isOpen.value = true
  }

  function close() {
    isOpen.value = false
  }

  async function select(item) {
    close()

    if (item.type === 'rule') {
      if (item.scopeKind !== SCOPE_KINDS.global) {
        editor.setActiveScope(item.scopeKind)
        editor.selectScope(item.scopeKind, item.scopeName)
      }
      await navigation.navigateToScope(item.scopeKind, item.scopeName)
      await nextTick()
      editor.openEditRule(item.target)
      return
    }

    if (item.type === 'category') {
      editor.setActiveScope(SCOPE_KINDS.category)
      editor.selectScope(SCOPE_KINDS.category, item.target)
      await navigation.navigateToScope(SCOPE_KINDS.category, item.target)
      return
    }

    if (item.type === 'app') {
      editor.setActiveScope(SCOPE_KINDS.app)
      editor.selectScope(SCOPE_KINDS.app, item.target)
      await navigation.navigateToScope(SCOPE_KINDS.app, item.target)
      return
    }

    await navigation.navigateToExclusion(item.target)
  }

  function handleGlobalKeydown(event) {
    if ((event.ctrlKey || event.metaKey) && event.key.toLowerCase() === 'k') {
      event.preventDefault()
      open()
    }
  }

  onMounted(() => window.addEventListener('keydown', handleGlobalKeydown))
  onBeforeUnmount(() => window.removeEventListener('keydown', handleGlobalKeydown))

  return proxyRefs({
    isOpen,
    searchItems,
    open,
    close,
    select
  })
}

function getScopeLabel(scopeKind, scopeName) {
  if (scopeKind === SCOPE_KINDS.category) {
    return `分类：${scopeName}`
  }

  if (scopeKind === SCOPE_KINDS.app) {
    return `程序：${scopeName}`
  }

  return '全局'
}
