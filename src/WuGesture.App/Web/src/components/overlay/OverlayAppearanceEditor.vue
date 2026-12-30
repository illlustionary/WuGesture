<script setup>
import { computed, nextTick, onBeforeUnmount, ref, watch } from 'vue'
import AppButton from '@/components/ui/AppButton.vue'
import AppIcon from '@/components/ui/AppIcon.vue'
import ConfirmDialog from '@/components/dialog/ConfirmDialog.vue'
import BaseInput from '@/components/form/BaseInput.vue'
import BaseRange from '@/components/form/BaseRange.vue'
import ToggleCheckbox from '@/components/form/ToggleCheckbox.vue'
import GestureHintPreview from '@/components/overlay/GestureHintPreview.vue'
import LevelOsdPreview from '@/components/overlay/LevelOsdPreview.vue'
import SettingsField from '@/pages/settings/components/SettingsField.vue'
import { useModalFocusTrap } from '@/composables/useModalFocusTrap'
import { useOverlayAppearanceEditor } from '@/composables/useOverlayAppearanceEditor'
import { GESTURE_EDITOR_LIMITS } from '@/constants/gestureEditorLimits'
import { DEFAULT_UI_SETTINGS } from '@/constants/gestureEditorUiDefaults'
import { useGestureEditorContext } from '@/gestureEditor/context/gestureEditorContext'
import { consumeOverlayEditorEscape } from '@/utils/overlayEditorKeyboard'
import { OVERLAY_APPEARANCE_THEMES, getGestureHintPreset, getLevelOsdPreset } from '@/utils/overlayAppearance'
import {
  OVERLAY_EDITOR_TARGETS,
  OVERLAY_EDITOR_TARGET_OPTIONS,
  resolveOverlayOsdEffectiveHeight,
  setOverlayOsdAutoHeight,
  setOverlayOsdAutoWidth
} from '@/utils/overlayAppearanceEditor'
import { computeOverlayPreviewScale } from '@/utils/overlayPreview'

const props = defineProps({
  open: { type: Boolean, default: false },
  initialTarget: { type: String, default: OVERLAY_EDITOR_TARGETS.volume }
})

const emit = defineEmits(['close'])

const editor = useGestureEditorContext()
const {
  activeTarget,
  resetConfirmOpen,
  brightnessShared,
  brightnessLocked,
  activeSettings,
  support,
  styleLabel,
  activeOsdPreviewStyle,
  gestureHintPreviewStyle,
  open: openEditorDraft,
  close: closeEditorDraft,
  selectTarget,
  selectAppearanceTheme,
  requestReset,
  cancelReset,
  confirmReset,
  flushPendingSave: flushEditorSave
} = useOverlayAppearanceEditor(editor)

const rootRef = ref(null)
const viewportRef = ref(null)
const contentRef = ref(null)
const previewScale = ref(1)
let previewObserver = null
const focusTrap = useModalFocusTrap({
  container: rootRef,
  isOpen: () => props.open,
  initialFocus: 'first',
  suspendTabTrap: () => resetConfirmOpen.value,
  onEscape: event => {
    if (consumeOverlayEditorEscape(event, { confirmOpen: resetConfirmOpen.value })) {
      requestCancel()
    }
  },
  afterOpen: () => refreshPreviewObserver()
})

const activeTargetLabel = computed(
  () => OVERLAY_EDITOR_TARGET_OPTIONS.find(option => option.value === activeTarget.value)?.label ?? '音量提示'
)
const isOsd = computed(() => support.value.isOsd)
// 极简分段与环形进度仅用于音量/亮度 OSD；手势提示不显示这两个造型选项。
const appearanceThemeOptions = computed(() =>
  isOsd.value
    ? OVERLAY_APPEARANCE_THEMES
    : OVERLAY_APPEARANCE_THEMES.filter(option => option.value !== 'segmented' && option.value !== 'ring')
)
const osdPreset = computed(() => getLevelOsdPreset(support.value.style))
const osdEffectiveHeight = computed(() =>
  resolveOverlayOsdEffectiveHeight(osdPreset.value.height, activeSettings.value.heightPercent)
)
const hintPreset = computed(() => getGestureHintPreset(support.value.style))
const resetScopeNote = computed(() => (isOsd.value ? '宽度自适应与高度百分比' : '高度百分比、左右内边距与圆角'))
const resetConfirmMessage = computed(
  () =>
    `将把「${activeTargetLabel.value}」的外观与内容参数重置为默认值（含${resetScopeNote.value}，不影响其它对象、启用状态和屏幕位置偏移），确认后立即应用并保存。`
)
const defaultBackgroundOpacity = computed(() =>
  isOsd.value
    ? DEFAULT_UI_SETTINGS.levelOsd.volume.backgroundOpacity
    : DEFAULT_UI_SETTINGS.gestureHint.backgroundOpacity
)
const defaultDisplayDuration = computed(() =>
  isOsd.value
    ? DEFAULT_UI_SETTINGS.levelOsd.volume.displayDurationMs
    : DEFAULT_UI_SETTINGS.gestureHint.displayDurationMs
)
const previewNote = computed(() => {
  if (brightnessLocked.value) {
    return '亮度提示沿用音量配置，外观与位置随音量同步；关闭设置页的「亮度跟随音量配置」后可单独编辑。'
  }
  if (support.value.usesPaletteColors) {
    return '跟随界面风格：颜色随当前界面配色与浅/深色自动切换；选择其它外观造型后可自定义颜色。'
  }
  return '当前使用自定义颜色，可在右侧「颜色」中调整。'
})
const editorDescription = computed(() =>
  brightnessShared.value
    ? '亮度提示当前跟随音量配置，外观与位置沿用音量设置（保留亮度自身强调色），修改后自动保存；关闭设置页的「亮度跟随音量配置」后可单独编辑。'
    : '音量提示、亮度提示与手势提示各自独立编辑，修改后自动保存；启用开关与屏幕位置偏移仍在设置页调整。'
)

function updatePreviewScale() {
  const viewport = viewportRef.value
  const content = contentRef.value
  if (!viewport || !content) {
    previewScale.value = 1
    return
  }

  previewScale.value = computeOverlayPreviewScale({
    viewportWidth: viewport.clientWidth,
    viewportHeight: viewport.clientHeight,
    contentWidth: content.offsetWidth,
    contentHeight: content.offsetHeight
  })
}

function refreshPreviewObserver() {
  updatePreviewScale()
  if (typeof ResizeObserver === 'undefined') {
    return
  }

  if (!previewObserver) {
    previewObserver = new ResizeObserver(() => updatePreviewScale())
  } else {
    previewObserver.disconnect()
  }

  if (viewportRef.value) {
    previewObserver.observe(viewportRef.value)
  }
  if (contentRef.value) {
    previewObserver.observe(contentRef.value)
  }
}

function disconnectPreviewObserver() {
  if (previewObserver) {
    previewObserver.disconnect()
    previewObserver = null
  }
}

function requestCancel() {
  closeEditorDraft()
  emit('close')
}

function previewVolume() {
  editor.previewLevelOsd('volume')
}

function previewBrightness() {
  editor.previewLevelOsd('brightness')
}

function previewGestureHint() {
  editor.previewGestureHint()
}

watch(
  () => props.open,
  isOpen => {
    if (isOpen) {
      openEditorDraft(props.initialTarget)
      if (typeof document !== 'undefined') {
        focusTrap.activate()
      }
      return
    }

    closeEditorDraft()
    if (typeof document !== 'undefined') {
      focusTrap.deactivate()
    }
  },
  { immediate: true }
)

watch([activeTarget, activeOsdPreviewStyle, gestureHintPreviewStyle], () => {
  if (props.open) {
    nextTick(refreshPreviewObserver)
  }
})

onBeforeUnmount(() => {
  flushEditorSave()
  disconnectPreviewObserver()
})
</script>

<template>
  <Transition name="overlay-editor">
    <section
      v-if="props.open"
      ref="rootRef"
      class="overlay-appearance-editor"
      role="dialog"
      aria-modal="true"
      aria-labelledby="overlay-appearance-editor-title"
      tabindex="-1"
      data-overlay-editor
    >
      <header class="overlay-appearance-editor__header">
        <div class="overlay-appearance-editor__heading">
          <h2
            id="overlay-appearance-editor-title"
            class="overlay-appearance-editor__title"
          >
            自定义外观
          </h2>
          <p class="overlay-appearance-editor__description">
            {{ editorDescription }}
          </p>
        </div>
        <div class="overlay-appearance-editor__toolbar">
          <div
            class="overlay-editor__segmented"
            role="group"
            aria-label="编辑对象"
          >
            <button
              v-for="option in OVERLAY_EDITOR_TARGET_OPTIONS"
              :key="option.value"
              type="button"
              class="overlay-editor__segment"
              :class="{ 'is-active': activeTarget === option.value }"
              :aria-pressed="activeTarget === option.value"
              :data-editor-target="option.value"
              @click="selectTarget(option.value)"
            >
              {{ option.label }}
            </button>
          </div>
          <AppButton
            variant="text"
            class="overlay-appearance-editor__close"
            @click="requestCancel"
          >
            <template #leading>
              <AppIcon name="close" />
            </template>
            关闭
          </AppButton>
        </div>
      </header>

      <div class="overlay-appearance-editor__body">
        <section
          class="overlay-appearance-editor__preview"
          aria-label="实时预览"
          data-overlay-editor-preview
        >
          <div class="overlay-appearance-editor__preview-head">
            <span class="overlay-editor__group-label">实时预览</span>
            <span class="overlay-appearance-editor__preview-meta">{{ activeTargetLabel }} · {{ styleLabel }}</span>
          </div>
          <div
            ref="viewportRef"
            class="overlay-editor__preview-viewport"
          >
            <div
              ref="contentRef"
              class="overlay-editor__preview-content"
              :style="{ transform: `scale(${previewScale})` }"
            >
              <div
                v-if="isOsd"
                class="overlay-editor__osd-stage"
              >
                <LevelOsdPreview
                  :kind="activeTarget"
                  :style-key="support.style"
                  :preview-style="activeOsdPreviewStyle"
                  :hide-icon="activeSettings.hideIcon"
                  :hide-text="activeSettings.hideText"
                />
              </div>
              <div
                v-else
                class="overlay-editor__hint-stage"
              >
                <GestureHintPreview
                  :style-key="support.style"
                  :preview-style="gestureHintPreviewStyle"
                  :show-gesture-path="activeSettings.showGesturePath"
                />
              </div>
            </div>
          </div>
          <p class="overlay-appearance-editor__preview-note">{{ previewNote }}</p>
        </section>

        <section
          class="overlay-appearance-editor__controls"
          :class="{ 'is-locked': brightnessLocked }"
          :inert="brightnessLocked ? '' : undefined"
          aria-label="外观参数"
          data-overlay-editor-controls
        >
          <p
            v-if="brightnessLocked"
            class="overlay-editor__lock-note"
            data-editor-lock-note
          >
            亮度提示当前跟随音量配置，参数已锁定；请先在设置页关闭「亮度跟随音量配置」后再单独编辑。
          </p>
          <div class="overlay-editor__style-row">
            <span class="overlay-editor__group-label">外观造型</span>
            <div
              class="overlay-editor__chips"
              role="group"
              aria-label="外观造型"
            >
              <button
                v-for="option in appearanceThemeOptions"
                :key="option.value"
                type="button"
                class="overlay-editor__chip"
                :class="{ 'is-active': activeSettings.appearanceTheme === option.value }"
                :aria-pressed="activeSettings.appearanceTheme === option.value"
                :data-style-option="option.value"
                @click="selectAppearanceTheme(option.value)"
              >
                {{ option.label }}
              </button>
            </div>
          </div>

          <div class="overlay-editor__cards">
            <section
              class="overlay-editor__card overlay-editor__card--wide"
              data-overlay-editor-group="layout"
              aria-label="布局"
            >
              <div class="overlay-editor__card-head">
                <h3 class="overlay-editor__card-title">布局</h3>
                <AppButton
                  variant="outlined"
                  size="sm"
                  data-editor-reset
                  @click="requestReset"
                >
                  重置
                </AppButton>
              </div>
              <div class="overlay-editor__reset-note">
                重置当前「{{ activeTargetLabel }}」的外观与内容参数（含{{
                  resetScopeNote
                }}重置为默认值），不影响其它对象；确认后立即应用并保存。
              </div>
              <div class="overlay-editor__fields">
                <template v-if="isOsd">
                  <SettingsField
                    label="宽度"
                    as="div"
                    :note="
                      activeSettings.autoWidth
                        ? `自适应（预设 ${osdPreset.width} px）`
                        : `${activeSettings.width} px（默认 ${DEFAULT_UI_SETTINGS.levelOsd.volume.width} px）`
                    "
                  >
                    <div class="overlay-editor__range-with-action">
                      <BaseRange
                        v-model.number="activeSettings.width"
                        :min="GESTURE_EDITOR_LIMITS.levelOsdWidth.min"
                        :max="GESTURE_EDITOR_LIMITS.levelOsdWidth.max"
                        :default-value="DEFAULT_UI_SETTINGS.levelOsd.volume.width"
                        step="10"
                        :data-osd-width-range="activeSettings.autoWidth ? 'auto' : 'manual'"
                        @input="setOverlayOsdAutoWidth(activeSettings, false)"
                      />
                      <AppButton
                        variant="outlined"
                        size="sm"
                        data-editor-auto-width
                        :aria-pressed="activeSettings.autoWidth"
                        @click="setOverlayOsdAutoWidth(activeSettings, true)"
                      >
                        自适应宽度
                      </AppButton>
                    </div>
                  </SettingsField>
                  <SettingsField
                    label="高度"
                    as="div"
                    :note="`预设高度 ${osdPreset.height} px × ${activeSettings.heightPercent}% = 实际 ${osdEffectiveHeight} px（默认 ${DEFAULT_UI_SETTINGS.levelOsd.volume.heightPercent}%）`"
                  >
                    <div class="overlay-editor__range-with-action">
                      <BaseRange
                        v-model.number="activeSettings.heightPercent"
                        :min="GESTURE_EDITOR_LIMITS.levelOsdHeightPercent.min"
                        :max="GESTURE_EDITOR_LIMITS.levelOsdHeightPercent.max"
                        :default-value="DEFAULT_UI_SETTINGS.levelOsd.volume.heightPercent"
                        step="1"
                        data-osd-height-percent-range
                      />
                      <AppButton
                        variant="outlined"
                        size="sm"
                        data-editor-auto-height
                        :aria-pressed="
                          activeSettings.heightPercent === DEFAULT_UI_SETTINGS.levelOsd.volume.heightPercent
                        "
                        @click="setOverlayOsdAutoHeight(activeSettings)"
                      >
                        自适应高度
                      </AppButton>
                    </div>
                  </SettingsField>
                  <SettingsField
                    label="圆角"
                    as="div"
                    :note="
                      activeSettings.cornerRadiusFollowPreset
                        ? `跟随预设（${osdPreset.cornerRadius} px）`
                        : `${activeSettings.cornerRadius} px（默认 ${DEFAULT_UI_SETTINGS.levelOsd.volume.cornerRadius} px）`
                    "
                  >
                    <div class="overlay-editor__range-with-toggle">
                      <ToggleCheckbox
                        v-model="activeSettings.cornerRadiusFollowPreset"
                        label="跟随造型预设"
                        class="overlay-editor__toggle"
                      />
                      <BaseRange
                        v-model.number="activeSettings.cornerRadius"
                        :min="GESTURE_EDITOR_LIMITS.levelOsdCornerRadius.min"
                        :max="GESTURE_EDITOR_LIMITS.levelOsdCornerRadius.max"
                        :default-value="DEFAULT_UI_SETTINGS.levelOsd.volume.cornerRadius"
                        :disabled="activeSettings.cornerRadiusFollowPreset"
                        step="1"
                      />
                    </div>
                  </SettingsField>
                  <SettingsField
                    v-if="support.supportsClassicRowGap"
                    label="行间距"
                    :note="`${activeSettings.classicRowGap} DIP（顶部行与进度条之间，默认 ${DEFAULT_UI_SETTINGS.levelOsd.volume.classicRowGap}）`"
                  >
                    <BaseRange
                      v-model.number="activeSettings.classicRowGap"
                      :min="GESTURE_EDITOR_LIMITS.levelOsdClassicRowGap.min"
                      :max="GESTURE_EDITOR_LIMITS.levelOsdClassicRowGap.max"
                      :default-value="DEFAULT_UI_SETTINGS.levelOsd.volume.classicRowGap"
                      step="1"
                    />
                  </SettingsField>
                  <SettingsField
                    label="文字大小"
                    :note="`${activeSettings.textScale}%（25–400%，渲染上限 150%）`"
                  >
                    <BaseRange
                      v-model.number="activeSettings.textScale"
                      :min="GESTURE_EDITOR_LIMITS.levelOsdTextScale.min"
                      :max="GESTURE_EDITOR_LIMITS.levelOsdTextScale.max"
                      :default-value="DEFAULT_UI_SETTINGS.levelOsd.volume.textScale"
                      step="1"
                    />
                  </SettingsField>
                  <SettingsField
                    label="图标大小"
                    :note="`${activeSettings.iconScale}%（25–400%，渲染上限 150%）`"
                  >
                    <BaseRange
                      v-model.number="activeSettings.iconScale"
                      :min="GESTURE_EDITOR_LIMITS.levelOsdIconScale.min"
                      :max="GESTURE_EDITOR_LIMITS.levelOsdIconScale.max"
                      :default-value="DEFAULT_UI_SETTINGS.levelOsd.volume.iconScale"
                      step="1"
                    />
                  </SettingsField>
                  <SettingsField
                    label="阴影偏移 X"
                    :note="`${activeSettings.shadowOffsetX} DIP（-32–32 DIP，默认 ${DEFAULT_UI_SETTINGS.levelOsd.volume.shadowOffsetX}）`"
                  >
                    <BaseRange
                      v-model.number="activeSettings.shadowOffsetX"
                      :min="GESTURE_EDITOR_LIMITS.levelOsdShadowOffsetX.min"
                      :max="GESTURE_EDITOR_LIMITS.levelOsdShadowOffsetX.max"
                      :default-value="DEFAULT_UI_SETTINGS.levelOsd.volume.shadowOffsetX"
                      step="1"
                    />
                  </SettingsField>
                  <SettingsField
                    label="阴影偏移 Y"
                    :note="`${activeSettings.shadowOffsetY} DIP（-32–32 DIP，默认 ${DEFAULT_UI_SETTINGS.levelOsd.volume.shadowOffsetY}）`"
                  >
                    <BaseRange
                      v-model.number="activeSettings.shadowOffsetY"
                      :min="GESTURE_EDITOR_LIMITS.levelOsdShadowOffsetY.min"
                      :max="GESTURE_EDITOR_LIMITS.levelOsdShadowOffsetY.max"
                      :default-value="DEFAULT_UI_SETTINGS.levelOsd.volume.shadowOffsetY"
                      step="1"
                    />
                  </SettingsField>
                  <SettingsField
                    label="阴影模糊"
                    :note="`${activeSettings.shadowBlur} DIP（0–64 DIP，默认 ${DEFAULT_UI_SETTINGS.levelOsd.volume.shadowBlur}，0 为硬边投影）`"
                  >
                    <BaseRange
                      v-model.number="activeSettings.shadowBlur"
                      :min="GESTURE_EDITOR_LIMITS.levelOsdShadowBlur.min"
                      :max="GESTURE_EDITOR_LIMITS.levelOsdShadowBlur.max"
                      :default-value="DEFAULT_UI_SETTINGS.levelOsd.volume.shadowBlur"
                      step="1"
                    />
                  </SettingsField>
                  <SettingsField
                    label="阴影扩散"
                    :note="`${activeSettings.shadowSpread} DIP（0–32 DIP，默认 ${DEFAULT_UI_SETTINGS.levelOsd.volume.shadowSpread}，与模糊同时为 0 时无阴影）`"
                  >
                    <BaseRange
                      v-model.number="activeSettings.shadowSpread"
                      :min="GESTURE_EDITOR_LIMITS.levelOsdShadowSpread.min"
                      :max="GESTURE_EDITOR_LIMITS.levelOsdShadowSpread.max"
                      :default-value="DEFAULT_UI_SETTINGS.levelOsd.volume.shadowSpread"
                      step="1"
                    />
                  </SettingsField>
                </template>

                <template v-else>
                  <SettingsField
                    label="左右内边距"
                    :note="`${activeSettings.horizontalPadding} px（默认 ${DEFAULT_UI_SETTINGS.gestureHint.horizontalPadding} px）`"
                  >
                    <BaseRange
                      v-model.number="activeSettings.horizontalPadding"
                      :min="GESTURE_EDITOR_LIMITS.hintHorizontalPadding.min"
                      :max="GESTURE_EDITOR_LIMITS.hintHorizontalPadding.max"
                      :default-value="DEFAULT_UI_SETTINGS.gestureHint.horizontalPadding"
                      step="1"
                    />
                  </SettingsField>
                  <SettingsField
                    label="高度"
                    :note="`${activeSettings.heightPercent}%（默认 ${DEFAULT_UI_SETTINGS.gestureHint.heightPercent}%，造型预设高度 ${hintPreset.height} px）`"
                  >
                    <BaseRange
                      v-model.number="activeSettings.heightPercent"
                      :min="GESTURE_EDITOR_LIMITS.hintHeightPercent.min"
                      :max="GESTURE_EDITOR_LIMITS.hintHeightPercent.max"
                      :default-value="DEFAULT_UI_SETTINGS.gestureHint.heightPercent"
                    />
                  </SettingsField>
                  <SettingsField
                    label="圆角"
                    as="div"
                    :note="
                      activeSettings.cornerRadiusFollowPreset
                        ? `跟随预设（${hintPreset.cornerRadius} px）`
                        : `${activeSettings.cornerRadius} px（默认 ${DEFAULT_UI_SETTINGS.gestureHint.cornerRadius} px）`
                    "
                  >
                    <div class="overlay-editor__range-with-toggle">
                      <ToggleCheckbox
                        v-model="activeSettings.cornerRadiusFollowPreset"
                        label="跟随造型预设"
                        class="overlay-editor__toggle"
                      />
                      <BaseRange
                        v-model.number="activeSettings.cornerRadius"
                        :min="GESTURE_EDITOR_LIMITS.hintCornerRadius.min"
                        :max="GESTURE_EDITOR_LIMITS.hintCornerRadius.max"
                        :default-value="DEFAULT_UI_SETTINGS.gestureHint.cornerRadius"
                        :disabled="activeSettings.cornerRadiusFollowPreset"
                        step="1"
                      />
                    </div>
                  </SettingsField>
                </template>
              </div>
            </section>

            <section
              class="overlay-editor__card"
              data-overlay-editor-group="colors"
              :data-palette-colors="support.usesPaletteColors ? 'true' : 'false'"
              aria-label="颜色"
            >
              <h3 class="overlay-editor__card-title">颜色</h3>
              <div class="overlay-editor__fields">
                <template v-if="support.supportsCustomColors">
                  <SettingsField
                    v-if="isOsd"
                    label="背景颜色"
                  >
                    <BaseInput
                      v-model="activeSettings.backgroundColor"
                      type="color"
                      class="overlay-editor__color"
                    />
                  </SettingsField>
                  <SettingsField
                    v-else
                    label="背景颜色"
                  >
                    <BaseInput
                      v-model="activeSettings.backgroundColor"
                      type="color"
                      class="overlay-editor__color"
                    />
                  </SettingsField>
                  <SettingsField
                    v-if="isOsd"
                    label="文字颜色"
                  >
                    <BaseInput
                      v-model="activeSettings.textColor"
                      type="color"
                      class="overlay-editor__color"
                    />
                  </SettingsField>
                  <SettingsField
                    v-else
                    label="字体颜色"
                  >
                    <BaseInput
                      v-model="activeSettings.textColor"
                      type="color"
                      class="overlay-editor__color"
                    />
                  </SettingsField>
                  <template v-if="isOsd">
                    <SettingsField label="进度条底色">
                      <BaseInput
                        v-model="activeSettings.trackColor"
                        type="color"
                        class="overlay-editor__color"
                      />
                    </SettingsField>
                    <SettingsField label="强调色">
                      <BaseInput
                        v-model="activeSettings.accentColor"
                        type="color"
                        class="overlay-editor__color"
                      />
                    </SettingsField>
                  </template>
                </template>
                <p
                  v-else
                  class="overlay-editor__palette-note overlay-editor__span"
                >
                  {{ previewNote }}
                </p>
                <SettingsField
                  v-if="isOsd"
                  label="阴影颜色"
                >
                  <BaseInput
                    v-model="activeSettings.shadowColor"
                    type="color"
                    class="overlay-editor__color"
                  />
                </SettingsField>
                <SettingsField
                  v-if="isOsd"
                  label="阴影不透明度"
                  :note="`${activeSettings.shadowOpacity}%（0–100%，默认 ${DEFAULT_UI_SETTINGS.levelOsd.volume.shadowOpacity}%，0 关闭阴影）`"
                >
                  <BaseRange
                    v-model.number="activeSettings.shadowOpacity"
                    :min="GESTURE_EDITOR_LIMITS.levelOsdShadowOpacity.min"
                    :max="GESTURE_EDITOR_LIMITS.levelOsdShadowOpacity.max"
                    :default-value="DEFAULT_UI_SETTINGS.levelOsd.volume.shadowOpacity"
                    step="1"
                  />
                </SettingsField>
                <SettingsField
                  label="背景透明度"
                  :note="`${activeSettings.backgroundOpacity}%（默认 ${defaultBackgroundOpacity}%）`"
                >
                  <BaseRange
                    v-model.number="activeSettings.backgroundOpacity"
                    :min="GESTURE_EDITOR_LIMITS.opacityPercent.min"
                    :max="GESTURE_EDITOR_LIMITS.opacityPercent.max"
                    :default-value="defaultBackgroundOpacity"
                  />
                </SettingsField>
              </div>
            </section>

            <section
              class="overlay-editor__card"
              data-overlay-editor-group="content"
              aria-label="内容"
            >
              <h3 class="overlay-editor__card-title">内容</h3>
              <div class="overlay-editor__fields">
                <template v-if="!isOsd">
                  <div
                    v-if="support.supportsGesturePath"
                    class="overlay-editor__toggle-span"
                  >
                    <ToggleCheckbox
                      v-model="activeSettings.showGesturePath"
                      label="显示手势路径"
                      note="在提示窗右侧显示本次识别到的手势方向；关闭后只显示动作名称。"
                      class="overlay-editor__toggle"
                    />
                  </div>
                  <p
                    v-else
                    class="overlay-editor__palette-note overlay-editor__span"
                  >
                    极简胶囊造型仅显示动作名称，不显示手势路径。
                  </p>
                  <SettingsField
                    label="字体大小"
                    :note="`${activeSettings.fontSize} px（默认 ${DEFAULT_UI_SETTINGS.gestureHint.fontSize} px）`"
                  >
                    <BaseRange
                      v-model.number="activeSettings.fontSize"
                      :min="GESTURE_EDITOR_LIMITS.hintFontSize.min"
                      :max="GESTURE_EDITOR_LIMITS.hintFontSize.max"
                      :default-value="DEFAULT_UI_SETTINGS.gestureHint.fontSize"
                    />
                  </SettingsField>
                </template>
                <template v-if="isOsd">
                  <div class="overlay-editor__toggle-span">
                    <ToggleCheckbox
                      v-model="activeSettings.hideIcon"
                      label="隐藏图标"
                      note="隐藏后文字自动居中，进度条保留。"
                      class="overlay-editor__toggle"
                    />
                  </div>
                  <div
                    v-if="support.style !== 'segmented'"
                    class="overlay-editor__toggle-span"
                  >
                    <ToggleCheckbox
                      v-model="activeSettings.hideText"
                      label="隐藏文字"
                      note="隐藏标签与百分比读数，图标自动居中，进度条保留。"
                      class="overlay-editor__toggle"
                    />
                  </div>
                </template>
                <SettingsField
                  label="显示时长"
                  :note="
                    activeSettings.displayDurationMs === 0
                      ? activeSettings.fadeDurationMs === 0
                        ? '立即消失'
                        : '立即淡出'
                      : `${activeSettings.displayDurationMs} ms（默认 ${defaultDisplayDuration} ms）`
                  "
                >
                  <BaseRange
                    v-model.number="activeSettings.displayDurationMs"
                    :min="
                      isOsd
                        ? GESTURE_EDITOR_LIMITS.levelOsdDisplayDuration.min
                        : GESTURE_EDITOR_LIMITS.hintDisplayDuration.min
                    "
                    :max="
                      isOsd
                        ? GESTURE_EDITOR_LIMITS.levelOsdDisplayDuration.max
                        : GESTURE_EDITOR_LIMITS.hintDisplayDuration.max
                    "
                    :default-value="defaultDisplayDuration"
                    step="100"
                  />
                </SettingsField>
                <SettingsField
                  label="淡出时长"
                  :note="
                    activeSettings.fadeDurationMs === 0
                      ? '立即消失'
                      : `${activeSettings.fadeDurationMs} ms（默认 ${DEFAULT_UI_SETTINGS.gestureHint.fadeDurationMs} ms）`
                  "
                >
                  <BaseRange
                    v-model.number="activeSettings.fadeDurationMs"
                    :min="
                      isOsd
                        ? GESTURE_EDITOR_LIMITS.levelOsdFadeDuration.min
                        : GESTURE_EDITOR_LIMITS.hintFadeDuration.min
                    "
                    :max="
                      isOsd
                        ? GESTURE_EDITOR_LIMITS.levelOsdFadeDuration.max
                        : GESTURE_EDITOR_LIMITS.hintFadeDuration.max
                    "
                    :default-value="DEFAULT_UI_SETTINGS.gestureHint.fadeDurationMs"
                    step="20"
                  />
                </SettingsField>
              </div>
            </section>
          </div>
        </section>
      </div>

      <footer class="overlay-appearance-editor__footer">
        <div class="overlay-appearance-editor__footer-tests">
          <AppButton
            variant="outlined"
            size="sm"
            data-editor-test-volume
            @click="previewVolume"
          >
            <template #leading>
              <AppIcon name="test" />
            </template>
            测试音量提示
          </AppButton>
          <AppButton
            variant="outlined"
            size="sm"
            data-editor-test-brightness
            @click="previewBrightness"
          >
            <template #leading>
              <AppIcon name="test" />
            </template>
            测试亮度提示
          </AppButton>
          <AppButton
            variant="outlined"
            size="sm"
            data-editor-test-gesture-hint
            @click="previewGestureHint"
          >
            <template #leading>
              <AppIcon name="test" />
            </template>
            测试手势提示
          </AppButton>
        </div>
      </footer>

      <ConfirmDialog
        :open="resetConfirmOpen"
        title="重置当前浮层外观"
        :message="resetConfirmMessage"
        confirm-text="重置"
        cancel-text="取消"
        tone="danger"
        @close="cancelReset"
        @confirm="confirmReset"
      />
    </section>
  </Transition>
</template>

<style scoped lang="scss">
.overlay-appearance-editor {
  position: fixed;
  inset: 0;
  z-index: 1000;
  display: flex;
  flex-direction: column;
  min-width: 0;
  background: var(--md-sys-color-surface);
  color: var(--md-sys-color-on-surface);
}

.overlay-appearance-editor__header {
  display: flex;
  flex: 0 0 auto;
  flex-wrap: wrap;
  align-items: center;
  justify-content: space-between;
  gap: var(--md-sys-spacing-md);
  padding: var(--md-sys-spacing-lg) var(--md-sys-spacing-xl);
  border-bottom: 1px solid var(--md-sys-color-outline-variant);
  background: var(--md-sys-color-surface-container-low);
}

.overlay-appearance-editor__heading {
  display: grid;
  min-width: 0;
  gap: var(--md-sys-spacing-xs);
}

.overlay-appearance-editor__title {
  font-size: var(--md-sys-typescale-title-large-size);
  line-height: var(--md-sys-typescale-title-large-line-height);
  font-weight: var(--md-sys-typescale-title-large-weight);
}

.overlay-appearance-editor__description {
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-body-small-size);
  line-height: var(--md-sys-typescale-body-small-line-height);
}

.overlay-appearance-editor__toolbar {
  display: flex;
  flex: 0 0 auto;
  flex-wrap: wrap;
  align-items: center;
  gap: var(--md-sys-spacing-sm);
  margin-left: auto;
}

.overlay-editor__segmented {
  display: inline-flex;
  padding: 2px;
  border-radius: var(--md-sys-shape-corner-full);
  background: var(--md-sys-color-surface-container-highest);
}

.overlay-editor__segment {
  min-height: var(--wg-control-height-sm);
  padding: 0 var(--md-sys-spacing-lg);
  border: 0;
  border-radius: var(--md-sys-shape-corner-full);
  background: transparent;
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-label-large-size);
  line-height: var(--md-sys-typescale-label-large-line-height);
  font-weight: var(--md-sys-typescale-label-large-weight);
  cursor: pointer;
  transition:
    background-color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard),
    color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard);

  &.is-active {
    background: var(--md-sys-color-secondary-container);
    color: var(--md-sys-color-on-secondary-container);
  }
}

.overlay-appearance-editor__body {
  display: grid;
  flex: 1 1 auto;
  grid-template-columns: minmax(0, 2fr) minmax(0, 3fr);
  gap: var(--md-sys-spacing-xl);
  min-height: 0;
  padding: var(--md-sys-spacing-xl);
}

.overlay-appearance-editor__preview {
  display: flex;
  flex-direction: column;
  gap: var(--md-sys-spacing-sm);
  min-width: 0;
  min-height: 0;
  padding: var(--md-sys-spacing-lg);
  overflow: hidden;
  border-radius: var(--md-sys-shape-corner-medium);
  background:
    linear-gradient(color-mix(in srgb, var(--md-sys-color-outline-variant) 60%, transparent) 1px, transparent 1px),
    linear-gradient(
      90deg,
      color-mix(in srgb, var(--md-sys-color-outline-variant) 60%, transparent) 1px,
      transparent 1px
    ),
    var(--md-sys-color-surface-container);
  background-size: 24px 24px;
}

.overlay-appearance-editor__preview-head {
  display: flex;
  flex: 0 0 auto;
  flex-wrap: wrap;
  align-items: baseline;
  justify-content: space-between;
  gap: var(--md-sys-spacing-sm);
}

.overlay-appearance-editor__preview-meta {
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-label-small-size);
}

.overlay-editor__preview-viewport {
  display: grid;
  flex: 1 1 auto;
  place-items: center;
  min-width: 0;
  min-height: 0;
  overflow: hidden;
}

.overlay-editor__preview-content {
  display: grid;
  place-items: center;
  width: 560px;
  height: 360px;
  transform-origin: center center;
  transition: transform var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard);
}

.overlay-editor__osd-stage,
.overlay-editor__hint-stage {
  display: grid;
  place-items: center;
  width: 100%;
  height: 100%;
}

.overlay-appearance-editor__preview-note {
  flex: 0 0 auto;
  margin: 0;
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-body-small-size);
  line-height: var(--md-sys-typescale-body-small-line-height);
}

.overlay-appearance-editor__controls {
  display: flex;
  flex-direction: column;
  gap: var(--md-sys-spacing-lg);
  min-width: 0;
  min-height: 0;
  padding-right: var(--md-sys-spacing-xs);
  overflow-y: auto;
  overscroll-behavior: contain;

  &.is-locked > :not(.overlay-editor__lock-note) {
    opacity: 0.55;
  }
}

.overlay-editor__lock-note {
  margin: 0;
  padding: var(--md-sys-spacing-sm) var(--md-sys-spacing-md);
  border: 1px solid var(--md-sys-color-outline-variant);
  border-radius: var(--md-sys-shape-corner-small);
  background: var(--md-sys-color-surface-container-high);
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-body-small-size);
  line-height: var(--md-sys-typescale-body-small-line-height);
}

.overlay-editor__style-row {
  display: flex;
  flex-direction: column;
  gap: var(--md-sys-spacing-sm);
}

.overlay-editor__group-label {
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-label-large-size);
  line-height: var(--md-sys-typescale-label-large-line-height);
  font-weight: var(--md-sys-typescale-label-large-weight);
}

.overlay-editor__chips {
  display: flex;
  flex-wrap: wrap;
  gap: var(--md-sys-spacing-xs);
}

.overlay-editor__chip {
  min-height: var(--wg-control-height-sm);
  padding: 0 var(--md-sys-spacing-lg);
  border: 0;
  border-radius: var(--md-sys-shape-corner-full);
  background: var(--md-sys-color-surface-container-high);
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-label-medium-size);
  line-height: var(--md-sys-typescale-label-medium-line-height);
  font-weight: var(--md-sys-typescale-label-medium-weight);
  cursor: pointer;
  transition:
    background-color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard),
    color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard);

  &.is-active {
    background: var(--md-sys-color-secondary-container);
    color: var(--md-sys-color-on-secondary-container);
  }
}

.overlay-editor__cards {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: var(--md-sys-spacing-lg);
  align-content: start;
}

.overlay-editor__card {
  display: grid;
  gap: var(--md-sys-spacing-md);
  min-width: 0;
  padding: var(--md-sys-spacing-md);
  border-radius: var(--md-sys-shape-corner-medium);
  background: var(--md-sys-color-surface-container-low);
}

.overlay-editor__card--wide {
  grid-column: 1 / -1;
}

.overlay-editor__card-head {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  justify-content: space-between;
  gap: var(--md-sys-spacing-sm);
}

.overlay-editor__reset-note {
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-body-small-size);
  line-height: var(--md-sys-typescale-body-small-line-height);
}

.overlay-editor__card-title {
  color: var(--md-sys-color-on-surface);
  font-size: var(--md-sys-typescale-title-small-size);
  line-height: var(--md-sys-typescale-title-small-line-height);
  font-weight: var(--md-sys-typescale-title-small-weight);
}

.overlay-editor__fields {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: var(--md-sys-spacing-md);
  align-content: start;
}

.overlay-editor__toggle-span,
.overlay-editor__span {
  grid-column: 1 / -1;
}

.overlay-editor__toggle {
  padding: 0;
}

.overlay-editor__range-with-toggle {
  display: grid;
  align-content: start;
  gap: var(--md-sys-spacing-xs);
  min-width: 0;
}

.overlay-editor__range-with-action {
  display: flex;
  align-items: center;
  gap: var(--md-sys-spacing-sm);
  min-width: 0;

  > :first-child {
    flex: 1 1 auto;
    min-width: 0;
  }

  > :last-child {
    flex: 0 0 auto;
    white-space: nowrap;
  }
}

.overlay-editor__color {
  width: 100%;
}

.overlay-editor__palette-note {
  margin: 0;
  padding: var(--md-sys-spacing-md);
  border-radius: var(--md-sys-shape-corner-small);
  background: var(--md-sys-color-surface-container);
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-body-small-size);
  line-height: var(--md-sys-typescale-body-small-line-height);
}

.overlay-appearance-editor__footer {
  display: flex;
  flex: 0 0 auto;
  flex-wrap: wrap;
  align-items: center;
  justify-content: space-between;
  gap: var(--md-sys-spacing-md);
  padding: var(--md-sys-spacing-md) var(--md-sys-spacing-xl);
  border-top: 1px solid var(--md-sys-color-outline-variant);
  background: var(--md-sys-color-surface-container-low);
}

.overlay-appearance-editor__footer-tests {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: var(--md-sys-spacing-sm);
}

.overlay-editor-enter-active,
.overlay-editor-leave-active {
  transition: opacity var(--md-sys-motion-duration-medium) var(--md-sys-motion-easing-standard);
}

.overlay-editor-enter-from,
.overlay-editor-leave-to {
  opacity: 0;
}

/* 窄屏：不整体缩小 UI；预览压缩到顶部固定区域，参数卡单列滚动，卡内字段双列转单列。 */
@media (max-width: 960px) {
  .overlay-appearance-editor__header {
    padding: var(--md-sys-spacing-md) var(--md-sys-spacing-lg);
  }

  .overlay-appearance-editor__body {
    grid-template-columns: minmax(0, 1fr);
    grid-template-rows: auto minmax(0, 1fr);
    gap: var(--md-sys-spacing-md);
    padding: var(--md-sys-spacing-md) var(--md-sys-spacing-lg);
  }

  .overlay-appearance-editor__preview {
    height: 220px;
    padding: var(--md-sys-spacing-md);
  }

  .overlay-appearance-editor__preview-note {
    display: none;
  }

  .overlay-appearance-editor__controls {
    padding-right: 0;
  }

  .overlay-editor__cards {
    grid-template-columns: minmax(0, 1fr);
  }

  .overlay-editor__fields {
    grid-template-columns: minmax(0, 1fr);
  }

  .overlay-appearance-editor__footer {
    padding: var(--md-sys-spacing-sm) var(--md-sys-spacing-lg);
  }
}
</style>
