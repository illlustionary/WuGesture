<script setup>
import { computed } from 'vue'
import AppButton from '@/components/ui/AppButton.vue'
import AppIcon from '@/components/ui/AppIcon.vue'
import ToggleCheckbox from '@/components/form/ToggleCheckbox.vue'
import GestureHintPreview from '@/components/overlay/GestureHintPreview.vue'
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
  previewStyle: { type: Object, required: true },
  positioningTarget: { type: String, default: '' }
})

const emit = defineEmits(['queue-persist', 'flush-persist', 'position', 'customize'])

const style = computed(() => {
  const resolved = resolveOverlayCardStyle(props.draft.gestureHint.appearanceTheme, props.draft.appearance.uiStyle)
  // 极简分段与环形进度仅用于音量/亮度 OSD，手势提示回退经典单行造型。
  return resolved === 'segmented' || resolved === 'ring' ? 'classic' : resolved
})
const styleLabel = computed(() => getOverlayStyleLabel('gestureHint', style.value))

function commit() {
  emit('queue-persist')
  emit('flush-persist')
}
</script>

<template>
  <SettingsSectionCard title="手势提示">
    <SettingsToggleRow>
      <ToggleCheckbox
        v-model="draft.gestureHint.enabled"
        label="显示触发提示"
        note="关闭后不再显示手势触发后的弹窗。"
        @change="commit"
      />
    </SettingsToggleRow>

    <SettingsToggleRow>
      <ToggleCheckbox
        v-model="draft.gestureHint.easterEggEnabled"
        label="启用彩蛋"
        @change="commit"
      />
    </SettingsToggleRow>

    <SettingsToggleRow>
      <ToggleCheckbox
        v-model="draft.gestureHint.easterEggSoundEnabled"
        label="彩蛋音效"
        @change="commit"
      />
    </SettingsToggleRow>

    <div class="gesture-hint-preview">
      <GestureHintPreview
        :style-key="style"
        :preview-style="props.previewStyle"
        :show-gesture-path="draft.gestureHint.showGesturePath"
      />
      <p class="gesture-hint-preview__tip">
        当前造型：{{ styleLabel }}；{{
          draft.gestureHint.showGesturePath
            ? '开启「显示手势路径」后，经典与 Fluent 造型在标题右侧以小字显示手势方向，Expressive 造型显示路径徽章；极简胶囊仅显示标题。'
            : '已关闭「显示手势路径」，只显示动作名称；极简胶囊仅显示标题。'
        }}方向由实际手势提供。
      </p>
    </div>

    <SettingsFormGrid>
      <SettingsField
        label="外观与内容"
        note="颜色、尺寸、圆角、透明度、字体、路径显隐、时长"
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

    <div class="overlay-position-single">
      <OverlayOffsetControls
        title="手势提示位置"
        position-target="gestureHint"
        :positioning="props.positioningTarget === 'gestureHint'"
        :offset-x="draft.gestureHint.offsetX"
        :offset-y="draft.gestureHint.offsetY"
        :min="GESTURE_EDITOR_LIMITS.hintOffset.min"
        :max="GESTURE_EDITOR_LIMITS.hintOffset.max"
        @update:offset-x="draft.gestureHint.offsetX = $event"
        @update:offset-y="draft.gestureHint.offsetY = $event"
        @queue-persist="emit('queue-persist')"
        @flush-persist="emit('flush-persist')"
        @locate="emit('position', 'gestureHint')"
      />
    </div>
  </SettingsSectionCard>
</template>

<style scoped lang="scss">
.gesture-hint-preview {
  display: grid;
  gap: var(--md-sys-spacing-sm);
  margin-bottom: var(--md-sys-spacing-lg);
  padding: var(--md-sys-spacing-lg);
  overflow: hidden;
  border: 1px solid var(--md-sys-color-outline-variant);
  border-radius: var(--md-sys-shape-corner-medium);
  background: var(--md-sys-color-surface-container);
}

.gesture-hint-preview__tip {
  margin: 0;
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-body-small-size);
  text-align: center;
}

.overlay-customize-button {
  justify-self: start;
}

.overlay-position-single {
  margin-top: var(--md-sys-spacing-lg);
}
</style>
