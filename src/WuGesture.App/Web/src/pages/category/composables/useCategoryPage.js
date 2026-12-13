import { ref } from 'vue'
import { SCOPE_KINDS } from '@/constants/gestureEditorOptions'

export function getCategoryIcon(name) {
  const value = String(name ?? '')
    .trim()
    .toLowerCase()
  if (!value) {
    return 'circle-dashed'
  }

  if (value.includes('浏览') || value.includes('browser') || value.includes('网页')) {
    return 'browser'
  }
  if (value.includes('办公') || value.includes('office')) {
    return 'briefcase'
  }
  if (value.includes('开发') || value.includes('dev') || value.includes('编程')) {
    return 'code'
  }
  if (value.includes('设计') || value.includes('创作')) {
    return 'sparkle'
  }
  if (value.includes('媒体') || value.includes('音乐') || value.includes('视频')) {
    return 'media'
  }

  return 'folder'
}

export function useCategoryPage(editor, options = {}) {
  const scopeKind = SCOPE_KINDS.category
  if (options.activate !== false) {
    editor.setActiveScope(scopeKind)
  }

  const categoryDraft = ref('')
  const categoryDialogOpen = ref(false)
  const categoryRenameDraft = ref('')
  const categoryRenameDialogOpen = ref(false)
  const categoryRenameSource = ref('')

  function openCategoryDialog() {
    categoryDraft.value = ''
    categoryDialogOpen.value = true
  }

  function closeCategoryDialog() {
    categoryDialogOpen.value = false
  }

  function confirmCategoryDialog() {
    if (editor.createScopeTarget(scopeKind, categoryDraft.value)) {
      closeCategoryDialog()
      return true
    }

    return false
  }

  function openCategoryRenameDialog(item) {
    const name = String(item?.name ?? '').trim()
    if (!name) {
      return
    }

    // 双击只负责打开重命名弹窗：不切换选中作用域，也不触发任何路由跳转，
    // 否则路由变化会把刚打开的弹窗当成"页面切换"关掉，表现为一闪而过。
    categoryRenameSource.value = name
    categoryRenameDraft.value = name
    categoryRenameDialogOpen.value = true
  }

  function closeCategoryRenameDialog() {
    categoryRenameDialogOpen.value = false
    categoryRenameDraft.value = ''
    categoryRenameSource.value = ''
  }

  function confirmCategoryRenameDialog() {
    const nextName = String(categoryRenameDraft.value ?? '').trim()
    if (!nextName) {
      return false
    }

    if (nextName === categoryRenameSource.value) {
      closeCategoryRenameDialog()
      return true
    }

    if (editor.renameSelectedScope(scopeKind, nextName, categoryRenameSource.value)) {
      closeCategoryRenameDialog()
      return true
    }

    return false
  }

  function deleteCategoryItem(name) {
    editor.selectScope(scopeKind, name)
    editor.deleteSelectedScope(scopeKind)
  }

  return {
    scopeKind,
    categoryDraft,
    categoryDialogOpen,
    categoryRenameDraft,
    categoryRenameDialogOpen,
    openCategoryDialog,
    closeCategoryDialog,
    confirmCategoryDialog,
    openCategoryRenameDialog,
    closeCategoryRenameDialog,
    confirmCategoryRenameDialog,
    getCategoryIcon,
    deleteCategoryItem
  }
}
