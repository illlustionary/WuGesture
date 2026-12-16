import { computed, onBeforeUnmount, reactive, watch } from 'vue'
import { applyOverlayPositionOffsets, cloneUiSettings } from '@/utils/gestureEditorNormalizers'
import { resolveAppearance } from '@/theme/applyScheme'
import { normalizeThemeMode } from '@/theme/scheme'
import {
  computeLevelOsdPreviewMetrics,
  getGestureHintPreset,
  getLevelOsdPreset,
  isFollowOverlayTheme,
  resolveOverlayCardStyle
} from '@/utils/overlayAppearance'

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

  const overlayScheme = computed(() => resolveAppearance(draft.appearance))
  const isDarkOverlayPreview = computed(() => {
    const mode = normalizeThemeMode(draft.appearance.theme)
    if (mode === 'dark') {
      return true
    }
    if (mode === 'light') {
      return false
    }
    return (
      typeof window !== 'undefined' &&
      typeof window.matchMedia === 'function' &&
      window.matchMedia('(prefers-color-scheme: dark)').matches
    )
  })
  const overlayPalette = computed(() =>
    isDarkOverlayPreview.value ? overlayScheme.value.overlayPalette.dark : overlayScheme.value.overlayPalette.light
  )

  const hintPreviewStyle = computed(() => {
    const hint = draft.gestureHint
    const style = resolveOverlayCardStyle(hint.appearanceTheme, draft.appearance.uiStyle)
    const preset = getGestureHintPreset(style)
    const follow = isFollowOverlayTheme(hint.appearanceTheme)
    const fluent = style === 'fluent'
    // Fluent 造型（含显式选择与跟随界面风格）优先使用主题色板，与宿主 OverlayThemePalette 一致。
    const usesPalette = follow || fluent
    const palette = overlayPalette.value
    const previewHeight = Math.max(preset.height, Math.min(160, hint.heightPercent * 6))
    const paletteSurface = fluent ? mixHexColors(palette.surface, palette.surfaceContainerHigh, 0.42) : palette.surface
    const background = usesPalette ? paletteSurface : hint.backgroundColor
    const text = usesPalette ? palette.onSurface : hint.textColor
    const muted = usesPalette ? palette.onSurfaceVariant : hexToRgba(hint.textColor, 0.72)
    const badgeBackground = usesPalette ? palette.secondaryContainer : hexToRgba(text, 0.12)
    const badgeColor = usesPalette ? palette.onSecondaryContainer : text
    const baseRadius = hint.cornerRadius > 0 ? hint.cornerRadius : preset.cornerRadius
    const radius = style === 'minimal' ? previewHeight / 2 : Math.min(baseRadius, previewHeight / 2)

    return {
      opacity: hint.enabled ? 1 : 0.42,
      width: hint.autoWidth ? 'fit-content' : `${hint.widthPercent}%`,
      maxWidth: '100%',
      '--hint-background': hexToRgba(background, hint.backgroundOpacity / 100),
      '--hint-color': text,
      '--hint-muted': muted,
      '--hint-badge-bg': badgeBackground,
      '--hint-badge-fg': badgeColor,
      '--hint-font-size': `${hint.fontSize}px`,
      '--hint-radius': `${radius}px`,
      '--hint-min-height': `${previewHeight}px`,
      '--hint-offset-x': `${clampNumber(-72, 72, hint.offsetX / 10)}px`,
      '--hint-offset-y': `${clampNumber(-48, 48, hint.offsetY / 10)}px`
    }
  })

  const levelOsdPreviewStyle = computed(() => {
    const osd = draft.levelOsd
    const style = resolveOverlayCardStyle(osd.appearanceTheme, draft.appearance.uiStyle)
    const preset = getLevelOsdPreset(style)
    const width = Number(osd.autoSize ? preset.width : osd.width) || preset.width
    const height = Number(osd.autoSize ? preset.height : osd.height) || preset.height
    const metrics = computeLevelOsdPreviewMetrics(style, width, height, osd.cornerRadius)
    const follow = isFollowOverlayTheme(osd.appearanceTheme)
    const fluent = style === 'fluent'
    // Fluent 造型（含显式选择与跟随界面风格）优先使用主题色板，与宿主 OverlayThemePalette 一致。
    const usesPalette = follow || fluent
    const palette = overlayPalette.value
    const fluentSurface = mixHexColors(palette.surface, palette.surfaceContainerHigh, 0.42)
    const fluentTrack = mixHexColors(palette.surfaceContainerHigh, palette.onSurfaceVariant, 0.18)
    const background = usesPalette ? (fluent ? fluentSurface : palette.surface) : osd.backgroundColor
    const text = usesPalette ? palette.onSurface : osd.textColor
    const muted = usesPalette ? palette.onSurfaceVariant : hexToRgba(osd.textColor, 0.72)
    const track = usesPalette ? (fluent ? fluentTrack : palette.surfaceContainerHigh) : osd.trackColor
    const volumeAccent = usesPalette ? palette.primary : osd.volumeColor
    const brightnessAccent = usesPalette ? palette.tertiary : osd.brightnessColor
    const volumeContainer = usesPalette
      ? fluent
        ? mixHexColors(fluentSurface, palette.primary, 0.22)
        : palette.primaryContainer
      : hexToRgba(osd.volumeColor, 0.24)
    const brightnessContainer = usesPalette
      ? fluent
        ? mixHexColors(fluentSurface, palette.tertiary, 0.22)
        : palette.tertiaryContainer
      : hexToRgba(osd.brightnessColor, 0.24)
    const volumeOnContainer = usesPalette ? (fluent ? palette.onSurface : palette.onPrimaryContainer) : osd.volumeColor
    const brightnessOnContainer = usesPalette
      ? fluent
        ? palette.onSurface
        : palette.onTertiaryContainer
      : osd.brightnessColor

    return {
      opacity: osd.enabled ? 1 : 0.42,
      '--osd-width': `${metrics.width}px`,
      '--osd-height': `${metrics.height}px`,
      '--osd-radius': `${metrics.radius}px`,
      '--osd-font-family': metrics.fontFamily,
      '--osd-background': hexToRgba(background, osd.backgroundOpacity / 100),
      '--osd-text': text,
      '--osd-muted': muted,
      '--osd-track': track,
      '--osd-volume-accent': volumeAccent,
      '--osd-volume-container': volumeContainer,
      '--osd-volume-on-container': volumeOnContainer,
      '--osd-brightness-accent': brightnessAccent,
      '--osd-brightness-container': brightnessContainer,
      '--osd-brightness-on-container': brightnessOnContainer,
      '--osd-padding': `${metrics.padding}px`,
      '--osd-icon-size': `${metrics.iconSize}px`,
      '--osd-icon-gap': `${metrics.iconGap}px`,
      '--osd-label-gap': `${metrics.labelGap}px`,
      '--osd-label-size': `${metrics.labelSize}px`,
      '--osd-number-size': `${metrics.numberSize}px`,
      '--osd-row-top': `${metrics.rowTop}px`,
      '--osd-row-height': `${metrics.rowHeight}px`,
      '--osd-reading-width': `${metrics.readingWidth}px`,
      '--osd-reading-top': `${metrics.readingTop}px`,
      '--osd-reading-height': `${metrics.readingHeight}px`,
      '--osd-reading-inset': `${metrics.readingInset}px`,
      '--osd-circle-size': `${metrics.circleSize}px`,
      '--osd-circle-top': `${metrics.circleTop}px`,
      '--osd-track-height': `${metrics.trackHeight}px`,
      '--osd-track-bottom': `${metrics.trackBottom}px`,
      '--osd-track-left': `${metrics.trackLeft}px`,
      '--osd-track-right': `${metrics.trackRight}px`,
      '--osd-volume-offset-x': `${clampNumber(-84, 84, osd.volumeOffsetX / 12)}px`,
      '--osd-volume-offset-y': `${clampNumber(-50, 50, osd.volumeOffsetY / 12)}px`,
      '--osd-brightness-offset-x': `${clampNumber(-84, 84, osd.brightnessOffsetX / 12)}px`,
      '--osd-brightness-offset-y': `${clampNumber(-50, 50, osd.brightnessOffsetY / 12)}px`
    }
  })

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
    levelOsdPreviewStyle,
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
      disableEdgeActions: Boolean(application.disableEdgeActions)
    }))
  )
}

function clampNumber(min, max, value) {
  return Math.max(min, Math.min(max, Number(value) || 0))
}

function hexToRgba(hex, alpha = 1) {
  const normalized = String(hex ?? '')
    .trim()
    .replace('#', '')
  const expanded =
    normalized.length === 3
      ? normalized
          .split('')
          .map(char => `${char}${char}`)
          .join('')
      : normalized

  if (!/^[0-9a-fA-F]{6}$/.test(expanded)) {
    return `rgba(0, 0, 0, ${alpha})`
  }

  const red = Number.parseInt(expanded.slice(0, 2), 16)
  const green = Number.parseInt(expanded.slice(2, 4), 16)
  const blue = Number.parseInt(expanded.slice(4, 6), 16)
  return `rgba(${red}, ${green}, ${blue}, ${Math.max(0, Math.min(1, alpha))})`
}

/** 按比例把两个十六进制颜色混向目标色（与宿主 OverlayColor.Mix 一致），非法输入回退原色。 */
function mixHexColors(from, to, amount) {
  const start = parseHexColor(from)
  const end = parseHexColor(to)
  if (!start || !end) {
    return from
  }

  const ratio = Math.max(0, Math.min(1, Number(amount) || 0))
  const mixed = start.map((channel, index) => Math.round(channel + (end[index] - channel) * ratio))
  return `#${mixed.map(channel => channel.toString(16).padStart(2, '0')).join('')}`
}

function parseHexColor(value) {
  const normalized = String(value ?? '')
    .trim()
    .replace('#', '')
  const expanded =
    normalized.length === 3
      ? normalized
          .split('')
          .map(char => `${char}${char}`)
          .join('')
      : normalized

  if (!/^[0-9a-fA-F]{6}$/.test(expanded)) {
    return null
  }

  return [
    Number.parseInt(expanded.slice(0, 2), 16),
    Number.parseInt(expanded.slice(2, 4), 16),
    Number.parseInt(expanded.slice(4, 6), 16)
  ]
}
