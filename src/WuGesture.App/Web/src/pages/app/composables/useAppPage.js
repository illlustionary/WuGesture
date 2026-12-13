import { ref } from 'vue'
import { SCOPE_KINDS } from '@/constants/gestureEditorOptions'

export function useAppPage(editor, options = {}) {
  const scopeKind = SCOPE_KINDS.app
  if (options.activate !== false) {
    editor.setActiveScope(scopeKind)
  }

  const appRenameDialogOpen = ref(false)
  const appRenameDraft = ref('')
  const appRenameSource = ref('')

  function getAppFallbackGlyph(item) {
    const text = String(item?.displayName ?? item?.name ?? '').trim()
    if (!text) {
      return '?'
    }

    return text.slice(0, 1).toUpperCase()
  }

  function deleteAppItem(name) {
    editor.selectScope(scopeKind, name)
    editor.deleteSelectedScope(scopeKind)
  }

  function openAppRenameDialog(item) {
    const name = String(item?.name ?? '').trim()
    if (!name) {
      return
    }

    // 双击只负责打开重命名弹窗：不切换选中作用域，也不触发任何路由跳转，
    // 否则路由变化会把刚打开的弹窗当成"页面切换"关掉，表现为一闪而过。
    appRenameSource.value = name
    appRenameDraft.value = name
    appRenameDialogOpen.value = true
  }

  function closeAppRenameDialog() {
    appRenameDialogOpen.value = false
    appRenameDraft.value = ''
    appRenameSource.value = ''
  }

  function confirmAppRenameDialog() {
    const nextName = String(appRenameDraft.value ?? '').trim()
    if (!nextName) {
      return false
    }

    if (nextName === appRenameSource.value) {
      closeAppRenameDialog()
      return true
    }

    if (editor.renameSelectedScope(scopeKind, nextName, appRenameSource.value)) {
      editor.updateApplicationDisplayName(nextName, nextName)
      closeAppRenameDialog()
      return true
    }

    return false
  }

  return {
    scopeKind,
    appRenameDialogOpen,
    appRenameDraft,
    getAppFallbackGlyph,
    deleteAppItem,
    openAppRenameDialog,
    closeAppRenameDialog,
    confirmAppRenameDialog
  }
}
