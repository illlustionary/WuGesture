import { computed, onBeforeUnmount, reactive, watch } from 'vue'
import { applyOverlayPositionOffsets, cloneUiSettings } from '@/utils/normalizers'
import { resolveEffectiveLevelOsdCard } from '@/utils/overlayAppearance'
import {
  buildGestureHintPreviewStyle,
  buildLevelOsdPreviewStyle,
  hexToRgba,
  resolveOverlayPreviewPalette
} from '@/utils/overlayPreview'

export function useUiSettingsDraft(editor) {
  const draft = reactive(createDraft(editor.getUiSettingsSnapshot()))
  let persistTimer = 0
  let hasPendingPersist = false
  let lastLocalPersistAt = 0

  const trailPreviewStyle = computed(() => ({
    opacity: draft.mouseTrail.enabled ? 1 : 0.42,
    '--trail-inactive-color': draft.mouseTrail.inactiveColor,
    '--trail-inactive-stroke': hexToRgba(draft.mouseTrail.inactiveColor, draft.mouseTrail.inactiveOpacity / 100),
    '--trail-inactive-width': `${draft.mouseTrail.inactiveThickness}px`,
    '--trail-active-color': draft.mouseTrail.activeColor,
    '--trail-active-stroke': hexToRgba(draft.mouseTrail.activeColor, draft.mouseTrail.activeOpacity / 100),
    '--trail-active-width': `${draft.mouseTrail.activeThickness}px`
  }))

  const overlayPalette = computed(() => resolveOverlayPreviewPalette(draft.appearance))

  const hintPreviewStyle = computed(() =>
    buildGestureHintPreviewStyle(draft.gestureHint, {
      uiStyle: draft.appearance.uiStyle,
      palette: overlayPalette.value
    })
  )

  const volumePreviewStyle = computed(() =>
    buildLevelOsdPreviewStyle(draft.levelOsd.volume, {
      uiStyle: draft.appearance.uiStyle,
      palette: overlayPalette.value,
      kind: 'volume'
    })
  )

  const brightnessPreviewStyle = computed(() =>
    buildLevelOsdPreviewStyle(
      resolveEffectiveLevelOsdCard(
        draft.levelOsd.volume,
        draft.levelOsd.brightness,
        'brightness',
        draft.levelOsd.shareConfig
      ),
      {
        uiStyle: draft.appearance.uiStyle,
        palette: overlayPalette.value,
        kind: 'brightness'
      }
    )
  )

  watch(
    () => editor.state.uiSettings,
    () => {
      const nextDraft = createDraft(editor.getUiSettingsSnapshot())
      if (hasPendingPersist || persistTimer || Date.now() - lastLocalPersistAt < 600) {
        if (
          getExclusionSignature(draft.appBehavior.excludedApplications) !==
          getExclusionSignature(nextDraft.appBehavior.excludedApplications)
        ) {
          draft.appBehavior.excludedApplications = nextDraft.appBehavior.excludedApplications
        }
        return
      }

      Object.assign(draft, nextDraft)
    },
    { deep: true, immediate: true }
  )

  // 全屏拖拽定位期间直接同步偏移到草稿，避免被“本地刚保存，忽略外部更新”的保护窗口吞掉。
  watch(
    () => editor.state.overlayPositioning,
    positioning => {
      if (!positioning?.target) {
        return
      }
      applyOverlayPositionOffsets(draft, positioning.target, positioning.offsetX, positioning.offsetY)
    },
    { deep: true, immediate: true }
  )

  function persistDraft() {
    lastLocalPersistAt = Date.now()
    editor.saveUiSettings(createDraft(draft))
  }

  function queuePersistDraft() {
    hasPendingPersist = true
    if (persistTimer) {
      clearTimeout(persistTimer)
    }

    persistTimer = window.setTimeout(() => {
      persistTimer = 0
      flushPersistDraft()
    }, 250)
  }

  function flushPersistDraft() {
    if (persistTimer) {
      clearTimeout(persistTimer)
      persistTimer = 0
    }

    if (!hasPendingPersist) {
      return
    }

    hasPendingPersist = false
    persistDraft()
  }

  function discardPendingPersist() {
    if (persistTimer) {
      clearTimeout(persistTimer)
      persistTimer = 0
    }

    hasPendingPersist = false
    lastLocalPersistAt = 0
  }

  function resetSettings() {
    if (persistTimer) {
      clearTimeout(persistTimer)
      persistTimer = 0
    }
    hasPendingPersist = false
    lastLocalPersistAt = 0
    editor.resetUiSettings()
    Object.assign(draft, createDraft(editor.getUiSettingsSnapshot()))
  }

  onBeforeUnmount(() => {
    if (hasPendingPersist) {
      flushPersistDraft()
    }
  })

  return {
    draft,
    trailPreviewStyle,
    hintPreviewStyle,
    volumePreviewStyle,
    brightnessPreviewStyle,
    queuePersistDraft,
    flushPersistDraft,
    discardPendingPersist,
    resetSettings
  }
}

function createDraft(settings) {
  return cloneUiSettings(settings)
}

function getExclusionSignature(applications) {
  return JSON.stringify(
    (Array.isArray(applications) ? applications : []).map(application => ({
      name: String(application.name ?? '')
        .trim()
        .toLowerCase(),
      path: String(application.path ?? '')
        .trim()
        .toLowerCase(),
      disableGestures: Boolean(application.disableGestures ?? true),
      disableEdgeActions: Boolean(application.disableEdgeActions)
    }))
  )
}
