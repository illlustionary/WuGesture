<script setup>
import { computed } from 'vue'
import AppButton from '@/components/ui/AppButton.vue'
import AppIcon from '@/components/ui/AppIcon.vue'
import ToggleCheckbox from '@/components/form/ToggleCheckbox.vue'
import LevelOsdPreview from '@/components/overlay/LevelOsdPreview.vue'
import SettingsField from './SettingsField.vue'
import SettingsFormGrid from './SettingsFormGrid.vue'
import SettingsSectionCard from './SettingsSectionCard.vue'
import SettingsToggleRow from './SettingsToggleRow.vue'
import OverlayOffsetControls from './OverlayOffsetControls.vue'
import { GESTURE_EDITOR_LIMITS } from '@/constants/gestureEditorLimits'
import { resolveOverlayCardStyle } from '@/utils/overlayAppearance'
import { getOverlayStyleLabel } from '@/utils/overlayAppearanceEditor'

const props = defineProps({
  draft: { type: Object, required: true },
  volumePreviewStyle: { type: Object, required: true },
  brightnessPreviewStyle: { type: Object, required: true },
  positioningTarget: { type: String, default: '' }
})

const emit = defineEmits(['queue-persist', 'flush-persist', 'position', 'customize'])

const shareConfig = computed(() => props.draft.levelOsd.shareConfig !== false)
const brightnessCard = computed(() =>
  shareConfig.value ? props.draft.levelOsd.volume : props.draft.levelOsd.brightness
)
const volumeStyle = computed(() =>
  resolveOverlayCardStyle(props.draft.levelOsd.volume.appearanceTheme, props.draft.appearance.uiStyle)
)
const brightnessStyle = computed(() =>
  resolveOverlayCardStyle(brightnessCard.value.appearanceTheme, props.draft.appearance.uiStyle)
)
const volumeStyleLabel = computed(() => getOverlayStyleLabel('volume', volumeStyle.value))
const brightnessStyleLabel = computed(() => getOverlayStyleLabel('brightness', brightnessStyle.value))
const previewTip = computed(() =>
  shareConfig.value
    ? `音量造型：${volumeStyleLabel.value}；亮度沿用音量配置（仅保留亮度强调色）；左右位置与偏移按预览比例示意。`
    : `音量造型：${volumeStyleLabel.value}；亮度造型：${brightnessStyleLabel.value}；左右位置与偏移按预览比例示意。`
)
const customizeNote = computed(() =>
  shareConfig.value
    ? '当前亮度跟随音量配置，仅需编辑音量外观；关闭「亮度跟随音量配置」后可单独编辑亮度外观'
    : '音量提示与亮度提示在编辑器中各自独立编辑：颜色、尺寸、圆角、透明度、时长、行间距、文字与图标大小、阴影与显示内容'
)
const brightnessOffsetNote = computed(() =>
  shareConfig.value ? '亮度提示跟随音量配置，共享音量提示的位置；关闭「亮度跟随音量配置」后可单独调整。' : ''
)

function commit() {
  emit('queue-persist')
  emit('flush-persist')
}
</script>

<template>
  <SettingsSectionCard title="音量&亮度提示">
    <SettingsToggleRow>
      <ToggleCheckbox
        v-model="draft.levelOsd.enabled"
        label="显示音量/亮度提示"
        note="关闭后调节音量或亮度时不再显示提示窗。"
        @change="commit"
      />
    </SettingsToggleRow>
    <SettingsToggleRow>
      <ToggleCheckbox
        v-model="draft.levelOsd.shareConfig"
        label="亮度跟随音量配置"
        note="开启后亮度提示沿用音量的外观、时长与屏幕位置，仅保留亮度自身的强调色；关闭后恢复亮度独立配置。"
        data-level-osd-share-config
        @change="commit"
      />
    </SettingsToggleRow>

    <div class="level-osd-preview">
      <div class="level-osd-preview__stage">
        <LevelOsdPreview
          kind="volume"
          :style-key="volumeStyle"
          :preview-style="props.volumePreviewStyle"
          :hide-icon="draft.levelOsd.volume.hideIcon"
          :hide-text="draft.levelOsd.volume.hideText"
        />
        <LevelOsdPreview
          kind="brightness"
          :style-key="brightnessStyle"
          :preview-style="props.brightnessPreviewStyle"
          :hide-icon="brightnessCard.hideIcon"
          :hide-text="brightnessCard.hideText"
        />
      </div>
      <p class="level-osd-preview__tip">
        {{ previewTip }}
      </p>
    </div>

    <SettingsFormGrid>
      <SettingsField
        label="外观与内容"
        :note="customizeNote"
      >
        <AppButton
          variant="tonal"
          class="overlay-customize-button"
          @click="emit('customize')"
        >
          <template #leading>
            <AppIcon name="sparkle" />
          </template>
          自定义外观…
        </AppButton>
      </SettingsField>
    </SettingsFormGrid>

    <div class="overlay-position-grid">
      <OverlayOffsetControls
        title="音量提示位置"
        position-target="volume"
        :positioning="props.positioningTarget === 'volume'"
        :offset-x="draft.levelOsd.volume.offsetX"
        :offset-y="draft.levelOsd.volume.offsetY"
        :min="GESTURE_EDITOR_LIMITS.levelOsdOffset.min"
        :max="GESTURE_EDITOR_LIMITS.levelOsdOffset.max"
        @update:offset-x="draft.levelOsd.volume.offsetX = $event"
        @update:offset-y="draft.levelOsd.volume.offsetY = $event"
        @queue-persist="emit('queue-persist')"
        @flush-persist="emit('flush-persist')"
        @locate="emit('position', 'volume')"
      />
      <OverlayOffsetControls
        title="亮度提示位置"
        position-target="brightness"
        :positioning="props.positioningTarget === 'brightness'"
        :offset-x="brightnessCard.offsetX"
        :offset-y="brightnessCard.offsetY"
        :min="GESTURE_EDITOR_LIMITS.levelOsdOffset.min"
        :max="GESTURE_EDITOR_LIMITS.levelOsdOffset.max"
        :disabled="shareConfig"
        :note="brightnessOffsetNote"
        @update:offset-x="draft.levelOsd.brightness.offsetX = $event"
        @update:offset-y="draft.levelOsd.brightness.offsetY = $event"
        @queue-persist="emit('queue-persist')"
        @flush-persist="emit('flush-persist')"
        @locate="emit('position', 'brightness')"
      />
    </div>
  </SettingsSectionCard>
</template>

<style scoped lang="scss">
.level-osd-preview {
  display: grid;
  gap: var(--md-sys-spacing-sm);
  margin-bottom: var(--md-sys-spacing-lg);
  padding: var(--md-sys-spacing-lg);
  overflow: hidden;
  border: 1px solid var(--md-sys-color-outline-variant);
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

.level-osd-preview__stage {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  justify-content: center;
  gap: var(--md-sys-spacing-xl);
  min-height: 220px;
}

.level-osd-preview__tip {
  margin: 0;
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-body-small-size);
  text-align: center;
}

.overlay-customize-button {
  justify-self: start;
}

.overlay-position-grid {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: var(--md-sys-spacing-md);
  margin-top: var(--md-sys-spacing-lg);
}

@media (max-width: 960px) {
  .overlay-position-grid {
    grid-template-columns: 1fr;
  }
}
</style>
