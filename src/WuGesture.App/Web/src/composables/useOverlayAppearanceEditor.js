import { computed, reactive, ref } from 'vue'
import {
  OVERLAY_EDITOR_TARGETS,
  applyOverlayEditorSave,
  createOverlayEditorDraft,
  getOverlayStyleLabel,
  normalizeOverlayEditorTarget,
  resetOverlayEditorTarget,
  resolveOverlayEditorSupport
} from '@/utils/overlayAppearanceEditor'
import { normalizeOverlayAppearanceTheme } from '@/utils/overlayAppearance'
import {
  buildGestureHintPreviewStyle,
  buildLevelOsdPreviewStyle,
  resolveOverlayPreviewPalette
} from '@/utils/overlayPreview'

/**
 * 全屏外观编辑器的草稿与预览状态。
 *
 * 草稿只在编辑器内部存在：打开时从最新 uiSettings 快照复制音量/亮度/手势提示三份独立配置，
 * 保存时通过现有 `editor.saveUiSettings` 链路合并写回；取消/Esc 直接丢弃草稿。
 */
export function useOverlayAppearanceEditor(editor) {
  const draft = reactive(createOverlayEditorDraft(editor.getUiSettingsSnapshot()))
  const activeTarget = ref(OVERLAY_EDITOR_TARGETS.levelOsd)
  const resetConfirmOpen = ref(false)

  const appearance = computed(() => editor.state.uiSettings.appearance)
  const uiStyle = computed(() => appearance.value.uiStyle)
  const palette = computed(() => resolveOverlayPreviewPalette(appearance.value))
  const activeSettings = computed(() => draft[activeTarget.value])
  const support = computed(() =>
    resolveOverlayEditorSupport(activeTarget.value, activeSettings.value.appearanceTheme, uiStyle.value)
  )
  const styleLabel = computed(() => getOverlayStyleLabel(activeTarget.value, support.value.style))
  const volumePreviewStyle = computed(() =>
    buildLevelOsdPreviewStyle(draft.volume, { uiStyle: uiStyle.value, palette: palette.value, kind: 'volume' })
  )
  const brightnessPreviewStyle = computed(() =>
    buildLevelOsdPreviewStyle(draft.brightness, {
      uiStyle: uiStyle.value,
      palette: palette.value,
      kind: 'brightness'
    })
  )
  const gestureHintPreviewStyle = computed(() =>
    buildGestureHintPreviewStyle(draft.gestureHint, { uiStyle: uiStyle.value, palette: palette.value })
  )
  const activeOsdPreviewStyle = computed(() =>
    activeTarget.value === OVERLAY_EDITOR_TARGETS.brightness ? brightnessPreviewStyle.value : volumePreviewStyle.value
  )

  function open(target = OVERLAY_EDITOR_TARGETS.volume) {
    const nextDraft = createOverlayEditorDraft(editor.getUiSettingsSnapshot())
    Object.assign(draft.volume, nextDraft.volume)
    Object.assign(draft.brightness, nextDraft.brightness)
    Object.assign(draft.gestureHint, nextDraft.gestureHint)
    activeTarget.value = normalizeOverlayEditorTarget(target)
    resetConfirmOpen.value = false
  }

  function close() {
    resetConfirmOpen.value = false
  }

  function selectTarget(target) {
    activeTarget.value = normalizeOverlayEditorTarget(target)
    resetConfirmOpen.value = false
  }

  function selectAppearanceTheme(theme) {
    activeSettings.value.appearanceTheme = normalizeOverlayAppearanceTheme(theme)
  }

  function requestReset() {
    resetConfirmOpen.value = true
  }

  function cancelReset() {
    resetConfirmOpen.value = false
  }

  function confirmReset() {
    resetOverlayEditorTarget(draft, activeTarget.value)
    resetConfirmOpen.value = false
  }

  /** 通过现有 uiSettings 保存链路提交：写入 state.uiSettings 并触发持久化。 */
  function save() {
    const next = applyOverlayEditorSave(editor.getUiSettingsSnapshot(), draft)
    editor.saveUiSettings(next)
    resetConfirmOpen.value = false
    return next
  }

  return {
    draft,
    activeTarget,
    resetConfirmOpen,
    appearance,
    uiStyle,
    palette,
    activeSettings,
    support,
    styleLabel,
    volumePreviewStyle,
    brightnessPreviewStyle,
    gestureHintPreviewStyle,
    activeOsdPreviewStyle,
    open,
    close,
    selectTarget,
    selectAppearanceTheme,
    requestReset,
    cancelReset,
    confirmReset,
    save
  }
}
