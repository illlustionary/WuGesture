import { computed, getCurrentScope, onScopeDispose, reactive, ref, watch } from 'vue'
import {
  OVERLAY_EDITOR_TARGETS,
  applyOverlayEditorSave,
  createOverlayEditorDraft,
  getOverlayStyleLabel,
  normalizeOverlayEditorTarget,
  resetOverlayEditorTarget,
  resolveOverlayEditorSupport,
  type OverlayEditorTarget
} from '@/utils/overlayAppearanceEditor'
import { normalizeOverlayAppearanceTheme, resolveEffectiveLevelOsdCard } from '@/utils/overlayAppearance'
import {
  buildGestureHintPreviewStyle,
  buildLevelOsdPreviewStyle,
  resolveOverlayPreviewPalette
} from '@/utils/overlayPreview'

/** 草稿变化后自动保存的防抖间隔（毫秒）。 */
export const OVERLAY_EDITOR_SAVE_DEBOUNCE_MS = 250

export interface OverlayAppearanceEditorHost {
  state: {
    uiSettings: {
      appearance: unknown
    }
  }
  getUiSettingsSnapshot: () => unknown
  saveUiSettings: (next: unknown) => unknown
}

/**
 * 全屏外观编辑器的草稿、预览与实时保存状态。
 *
 * 打开时从最新 uiSettings 快照复制音量/亮度/手势提示三份独立配置；草稿修改后按 250ms 防抖
 * 通过现有 `editor.saveUiSettings` 链路合并写回完整 uiSettings。关闭、Esc、组件卸载或重置确认
 * 时立即 flush/保存，打开初始化与切换对象不会触发多余保存。
 */
export function useOverlayAppearanceEditor(editor: OverlayAppearanceEditorHost) {
  const draft = reactive(createOverlayEditorDraft(editor.getUiSettingsSnapshot() as never))
  const activeTarget = ref<OverlayEditorTarget>(OVERLAY_EDITOR_TARGETS.volume)
  const resetConfirmOpen = ref(false)

  let active = false
  let suppressSave = false
  let saveTimer: ReturnType<typeof setTimeout> | 0 = 0
  let hasPendingSave = false

  const appearance = computed(() => editor.state.uiSettings.appearance as any)
  const uiStyle = computed(() => appearance.value.uiStyle)
  const palette = computed(() => resolveOverlayPreviewPalette(appearance.value))
  const brightnessShared = computed(() => draft.shareConfig !== false)
  const brightnessLocked = computed(
    () => activeTarget.value === OVERLAY_EDITOR_TARGETS.brightness && brightnessShared.value
  )
  const activeSettings = computed(() => {
    if (activeTarget.value === OVERLAY_EDITOR_TARGETS.brightness && brightnessShared.value) {
      // 共享开启时亮度展示音量配置，但保留亮度自身强调色；控件整体禁用，禁止写回。
      return resolveEffectiveLevelOsdCard(draft.volume, draft.brightness, 'brightness', true)
    }
    return draft[activeTarget.value]
  })
  const support = computed(() =>
    resolveOverlayEditorSupport(activeTarget.value, (activeSettings.value as any).appearanceTheme, uiStyle.value)
  )
  const styleLabel = computed(() => getOverlayStyleLabel(activeTarget.value, support.value.style))
  const volumePreviewStyle = computed(() =>
    buildLevelOsdPreviewStyle(draft.volume, { uiStyle: uiStyle.value, palette: palette.value, kind: 'volume' })
  )
  const brightnessPreviewStyle = computed(() =>
    buildLevelOsdPreviewStyle(
      resolveEffectiveLevelOsdCard(draft.volume, draft.brightness, 'brightness', draft.shareConfig),
      {
        uiStyle: uiStyle.value,
        palette: palette.value,
        kind: 'brightness'
      }
    )
  )
  const gestureHintPreviewStyle = computed(() =>
    buildGestureHintPreviewStyle(draft.gestureHint, { uiStyle: uiStyle.value, palette: palette.value })
  )
  const activeOsdPreviewStyle = computed(() =>
    activeTarget.value === OVERLAY_EDITOR_TARGETS.brightness ? brightnessPreviewStyle.value : volumePreviewStyle.value
  )

  function clearSaveTimer() {
    if (saveTimer) {
      clearTimeout(saveTimer)
      saveTimer = 0
    }
  }

  /** 通过现有 uiSettings 保存链路提交合并后的完整配置。 */
  function persistDraft() {
    const next = applyOverlayEditorSave(editor.getUiSettingsSnapshot(), draft)
    editor.saveUiSettings(next)
    return next
  }

  function scheduleSave() {
    hasPendingSave = true
    clearSaveTimer()
    saveTimer = setTimeout(() => {
      saveTimer = 0
      if (!hasPendingSave) {
        return
      }
      hasPendingSave = false
      persistDraft()
    }, OVERLAY_EDITOR_SAVE_DEBOUNCE_MS)
  }

  /** 若存在尚未落盘的草稿改动，立即保存并返回是否执行了保存。 */
  function flushPendingSave() {
    clearSaveTimer()
    if (!hasPendingSave) {
      return false
    }
    hasPendingSave = false
    persistDraft()
    return true
  }

  watch(
    draft,
    () => {
      if (suppressSave || !active) {
        return
      }
      scheduleSave()
    },
    { deep: true, flush: 'sync' }
  )

  function open(target: string = OVERLAY_EDITOR_TARGETS.volume) {
    flushPendingSave()
    suppressSave = true
    const nextDraft = createOverlayEditorDraft(editor.getUiSettingsSnapshot() as never)
    draft.shareConfig = nextDraft.shareConfig
    Object.assign(draft.volume, nextDraft.volume)
    Object.assign(draft.brightness, nextDraft.brightness)
    Object.assign(draft.gestureHint, nextDraft.gestureHint)
    activeTarget.value = normalizeOverlayEditorTarget(target)
    resetConfirmOpen.value = false
    active = true
    suppressSave = false
  }

  function close() {
    flushPendingSave()
    resetConfirmOpen.value = false
    active = false
    suppressSave = false
  }

  function selectTarget(target: string) {
    activeTarget.value = normalizeOverlayEditorTarget(target)
    resetConfirmOpen.value = false
  }

  function selectAppearanceTheme(theme: string) {
    if (brightnessLocked.value) {
      return
    }
    ;(activeSettings.value as any).appearanceTheme = normalizeOverlayAppearanceTheme(theme)
  }

  function requestReset() {
    resetConfirmOpen.value = true
  }

  function cancelReset() {
    resetConfirmOpen.value = false
  }

  function confirmReset() {
    clearSaveTimer()
    hasPendingSave = false
    suppressSave = true
    resetOverlayEditorTarget(draft, activeTarget.value)
    suppressSave = false
    resetConfirmOpen.value = false
    return persistDraft()
  }

  /** 立即提交当前草稿（保留给显式保存与测试使用）。 */
  function save() {
    clearSaveTimer()
    hasPendingSave = false
    resetConfirmOpen.value = false
    return persistDraft()
  }

  if (getCurrentScope()) {
    onScopeDispose(() => {
      flushPendingSave()
      active = false
    })
  }

  return {
    draft,
    activeTarget,
    resetConfirmOpen,
    appearance,
    uiStyle,
    palette,
    brightnessShared,
    brightnessLocked,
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
    save,
    flushPendingSave
  }
}
