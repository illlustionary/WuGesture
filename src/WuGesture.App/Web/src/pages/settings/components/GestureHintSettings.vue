<script setup>
import { computed } from 'vue'
import CustomSelect from '@/components/form/CustomSelect.vue'
import SettingsField from './SettingsField.vue'
import SettingsFormGrid from './SettingsFormGrid.vue'
import SettingsSectionCard from './SettingsSectionCard.vue'
import SettingsToggleRow from './SettingsToggleRow.vue'
import BaseInput from '@/components/form/BaseInput.vue'
import BaseRange from '@/components/form/BaseRange.vue'
import ToggleCheckbox from '@/components/form/ToggleCheckbox.vue'
import OverlayOffsetControls from './OverlayOffsetControls.vue'
import { GESTURE_EDITOR_LIMITS } from '@/constants/gestureEditorLimits'
import {
  OVERLAY_APPEARANCE_THEMES,
  getGestureHintPreset,
  isFollowOverlayTheme,
  resolveOverlayCardStyle
} from '@/utils/overlayAppearance'

const props = defineProps({
  draft: { type: Object, required: true },
  previewStyle: { type: Object, required: true },
  positioningTarget: { type: String, default: '' }
})

const emit = defineEmits(['queue-persist', 'flush-persist', 'position'])

const style = computed(() =>
  resolveOverlayCardStyle(props.draft.gestureHint.appearanceTheme, props.draft.appearance.uiStyle)
)
const followsTheme = computed(() => isFollowOverlayTheme(props.draft.gestureHint.appearanceTheme))
const preset = computed(() => getGestureHintPreset(style.value))
const usesPaletteColors = computed(() => followsTheme.value || style.value === 'fluent')
const styleLabel = computed(() =>
  style.value === 'classic'
    ? 'MD3 经典轻量卡'
    : style.value === 'expressive'
      ? 'Expressive 圆角卡'
      : style.value === 'fluent'
        ? 'Fluent 轻量卡片'
        : '极简胶囊'
)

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
        v-model="draft.gestureHint.showGesturePath"
        label="显示手势路径"
        note="在提示窗右侧显示本次识别到的手势方向；关闭后只显示动作名称。"
        @change="commit"
      />
    </SettingsToggleRow>

    <div class="gesture-hint-preview">
      <div
        class="gesture-hint-preview__bubble"
        :class="`gesture-hint-preview__bubble--${style}`"
        :style="previewStyle"
      >
        <template v-if="style === 'classic'">
          <strong class="gesture-hint-preview__title">触发的规则</strong>
          <span
            v-if="draft.gestureHint.showGesturePath"
            class="gesture-hint-preview__path"
            >↗</span
          >
        </template>
        <template v-else-if="style === 'expressive'">
          <strong class="gesture-hint-preview__title">触发的规则</strong>
          <span
            v-if="draft.gestureHint.showGesturePath"
            class="gesture-hint-preview__badge"
            >↗</span
          >
        </template>
        <template v-else-if="style === 'fluent'">
          <strong class="gesture-hint-preview__title">触发的规则</strong>
          <span
            v-if="draft.gestureHint.showGesturePath"
            class="gesture-hint-preview__path"
            >↗</span
          >
        </template>
        <template v-else>
          <strong class="gesture-hint-preview__title">触发的规则</strong>
        </template>
      </div>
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
        label="外观主题"
        :note="followsTheme ? '跟随界面风格' : '自定义造型'"
      >
        <CustomSelect
          v-model="draft.gestureHint.appearanceTheme"
          :options="OVERLAY_APPEARANCE_THEMES"
          placeholder="选择外观主题"
          @change="commit"
        />
      </SettingsField>

      <SettingsField
        v-if="usesPaletteColors"
        label="颜色"
        :note="followsTheme ? '跟随界面主题色板（自动）' : 'Fluent 造型自动取用界面色板'"
      >
        <span class="settings-inline-note">
          颜色随当前界面配色与浅/深色自动切换；选择其它外观主题后可自定义颜色。
        </span>
      </SettingsField>

      <template v-else>
        <SettingsField label="字体颜色">
          <BaseInput
            v-model="draft.gestureHint.textColor"
            type="color"
            class="settings-color"
            @input="emit('queue-persist')"
            @change="emit('flush-persist')"
          />
        </SettingsField>
        <SettingsField label="背景颜色">
          <BaseInput
            v-model="draft.gestureHint.backgroundColor"
            type="color"
            class="settings-color"
            @input="emit('queue-persist')"
            @change="emit('flush-persist')"
          />
        </SettingsField>
      </template>

      <SettingsField
        label="背景透明度"
        :note="`${draft.gestureHint.backgroundOpacity}%`"
      >
        <BaseRange
          v-model.number="draft.gestureHint.backgroundOpacity"
          :min="GESTURE_EDITOR_LIMITS.opacityPercent.min"
          :max="GESTURE_EDITOR_LIMITS.opacityPercent.max"
          @input="emit('queue-persist')"
          @change="emit('flush-persist')"
        />
      </SettingsField>

      <SettingsField
        label="显示时长"
        :note="
          draft.gestureHint.displayDurationMs === 0
            ? draft.gestureHint.fadeDurationMs === 0
              ? '立即消失'
              : '立即淡出'
            : `${draft.gestureHint.displayDurationMs} ms`
        "
      >
        <BaseRange
          v-model.number="draft.gestureHint.displayDurationMs"
          :min="GESTURE_EDITOR_LIMITS.hintDisplayDuration.min"
          :max="GESTURE_EDITOR_LIMITS.hintDisplayDuration.max"
          step="100"
          @input="emit('queue-persist')"
          @change="emit('flush-persist')"
        />
      </SettingsField>
      <SettingsField
        label="淡出时长"
        :note="draft.gestureHint.fadeDurationMs === 0 ? '立即消失' : `${draft.gestureHint.fadeDurationMs} ms`"
      >
        <BaseRange
          v-model.number="draft.gestureHint.fadeDurationMs"
          :min="GESTURE_EDITOR_LIMITS.hintFadeDuration.min"
          :max="GESTURE_EDITOR_LIMITS.hintFadeDuration.max"
          step="20"
          @input="emit('queue-persist')"
          @change="emit('flush-persist')"
        />
      </SettingsField>
      <SettingsField
        label="字体大小"
        :note="`${draft.gestureHint.fontSize} px`"
      >
        <BaseRange
          v-model.number="draft.gestureHint.fontSize"
          :min="GESTURE_EDITOR_LIMITS.hintFontSize.min"
          :max="GESTURE_EDITOR_LIMITS.hintFontSize.max"
          @input="emit('queue-persist')"
          @change="emit('flush-persist')"
        />
      </SettingsField>
      <SettingsField
        label="宽度"
        :note="draft.gestureHint.autoWidth ? '自适应' : `${draft.gestureHint.widthPercent}%`"
      >
        <BaseRange
          v-model.number="draft.gestureHint.widthPercent"
          :min="GESTURE_EDITOR_LIMITS.hintWidthPercent.min"
          :max="GESTURE_EDITOR_LIMITS.hintWidthPercent.max"
          :disabled="draft.gestureHint.autoWidth"
          @input="emit('queue-persist')"
          @change="emit('flush-persist')"
        />
      </SettingsField>
      <SettingsToggleRow>
        <ToggleCheckbox
          v-model="draft.gestureHint.autoWidth"
          label="自动适应内容宽度"
          @change="commit"
        />
      </SettingsToggleRow>
      <SettingsField
        label="高度"
        :note="`${draft.gestureHint.heightPercent}%（造型预设高度 ${preset.height} px）`"
      >
        <BaseRange
          v-model.number="draft.gestureHint.heightPercent"
          :min="GESTURE_EDITOR_LIMITS.hintHeightPercent.min"
          :max="GESTURE_EDITOR_LIMITS.hintHeightPercent.max"
          @input="emit('queue-persist')"
          @change="emit('flush-persist')"
        />
      </SettingsField>
      <SettingsField
        label="圆角"
        :note="
          draft.gestureHint.cornerRadius === 0
            ? `跟随预设（${preset.cornerRadius} px）`
            : `${draft.gestureHint.cornerRadius} px`
        "
      >
        <BaseRange
          v-model.number="draft.gestureHint.cornerRadius"
          :min="GESTURE_EDITOR_LIMITS.hintCornerRadius.min"
          :max="GESTURE_EDITOR_LIMITS.hintCornerRadius.max"
          @input="emit('queue-persist')"
          @change="emit('flush-persist')"
        />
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

.gesture-hint-preview__bubble {
  display: flex;
  align-items: center;
  justify-self: center;
  justify-content: center;
  gap: 10px;
  box-sizing: border-box;
  min-height: var(--hint-min-height);
  max-width: 100%;
  margin: 28px 0 44px;
  padding: 0 20px;
  border-radius: var(--hint-radius);
  color: var(--hint-color);
  background: var(--hint-background);
  box-shadow: var(--md-sys-elevation-level2);
  transform: translate(var(--hint-offset-x, 0), var(--hint-offset-y, 0));
  transition:
    transform var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard),
    border-radius var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard),
    min-height var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard);
}

.gesture-hint-preview__bubble--classic {
  padding: 0 22px;
}

.gesture-hint-preview__bubble--expressive {
  gap: 8px;
  padding: 0 20px 0 18px;
}

.gesture-hint-preview__bubble--minimal {
  gap: 8px;
  padding: 0 16px;
}

/* Fluent 轻量：8px 小圆角、紧凑单行、次级色小字路径，无徽章 */
.gesture-hint-preview__bubble--fluent {
  gap: 8px;
  padding: 0 16px;
  box-shadow: 0 1px 2px color-mix(in srgb, var(--md-sys-color-shadow) 10%, transparent);
}

.gesture-hint-preview__title {
  overflow: hidden;
  font-size: var(--hint-font-size);
  font-weight: 700;
  line-height: 1.15;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.gesture-hint-preview__path {
  color: var(--hint-muted);
  font-size: calc(var(--hint-font-size) * 0.68);
  font-weight: 600;
}

.gesture-hint-preview__badge {
  display: grid;
  flex: 0 0 auto;
  place-items: center;
  min-width: 26px;
  height: 24px;
  padding: 0 6px;
  color: var(--hint-badge-fg);
  background: var(--hint-badge-bg);
  border-radius: var(--md-sys-shape-corner-full);
  font-size: 13px;
  font-weight: 700;
}

.gesture-hint-preview__tip {
  margin: 0;
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-body-small-size);
  text-align: center;
}

.settings-inline-note {
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-body-small-size);
  line-height: var(--md-sys-typescale-body-small-line-height);
}

.overlay-position-single {
  margin-top: var(--md-sys-spacing-lg);
}
</style>
