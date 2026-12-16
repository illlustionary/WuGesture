import { computed, ref } from 'vue'
import { SCOPE_KINDS } from '@/constants/gestureEditorOptions'

export function useExistingProgramPicker({ editor, overlay }) {
  const open = ref(false)

  const programs = computed(() => editor.state.applications)
  const disabledNames = computed(() =>
    overlay.applicationPickerTarget === 'program'
      ? editor.state.applications
          .filter(application => !String(application.path ?? '').trim())
          .map(application => application.name)
      : []
  )
  const hasSelectable = computed(() =>
    editor.state.applications.some(
      application =>
        application.name && (overlay.applicationPickerTarget !== 'program' || String(application.path ?? '').trim())
    )
  )
  // 从侧栏「程序」分组新增程序时是给配置添加新程序，不再提供“选择已有程序”，
  // 避免把已经添加过的程序当成可新增项。分类页把程序加入分类仍保留该入口。
  const showOption = computed(
    () =>
      hasSelectable.value &&
      !(overlay.applicationPickerTarget === 'scope' && overlay.applicationPickerScopeKind === SCOPE_KINDS.app)
  )
  const disabledLabel = computed(() => (overlay.applicationPickerTarget === 'program' ? '缺少路径' : '已添加'))

  function openPicker() {
    open.value = true
  }

  function close() {
    open.value = false
  }

  function select(program) {
    open.value = false
    overlay.selectExistingApplication(program)
  }

  return {
    disabledLabel,
    disabledNames,
    open,
    openPicker,
    close,
    programs,
    select,
    showOption
  }
}
