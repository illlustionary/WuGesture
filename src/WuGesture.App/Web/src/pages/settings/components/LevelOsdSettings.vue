<script setup>
import { computed } from 'vue'
import CustomSelect from '@/components/form/CustomSelect.vue'
import BaseInput from '@/components/form/BaseInput.vue'
import BaseRange from '@/components/form/BaseRange.vue'
import AppButton from '@/components/ui/AppButton.vue'
import AppIcon from '@/components/ui/AppIcon.vue'
import ToggleCheckbox from '@/components/form/ToggleCheckbox.vue'
import SettingsField from './SettingsField.vue'
import SettingsFormGrid from './SettingsFormGrid.vue'
import SettingsSectionCard from './SettingsSectionCard.vue'
import SettingsToggleRow from './SettingsToggleRow.vue'
import OverlayOffsetControls from './OverlayOffsetControls.vue'
import { GESTURE_EDITOR_LIMITS } from '@/constants/gestureEditorLimits'
import { OVERLAY_APPEARANCE_THEMES } from '@/utils/overlayAppearance'
import { getLevelOsdPreset, isFollowOverlayTheme, resolveOverlayCardStyle } from '@/utils/overlayAppearance'

const props = defineProps({
  draft: { type: Object, required: true },
  previewStyle: { type: Object, required: true },
  positioningTarget: { type: String, default: '' }
})

const emit = defineEmits(['queue-persist', 'flush-persist', 'preview', 'position'])

const style = computed(() =>
  resolveOverlayCardStyle(props.draft.levelOsd.appearanceTheme, props.draft.appearance.uiStyle)
)
const followsTheme = computed(() => isFollowOverlayTheme(props.draft.levelOsd.appearanceTheme))
const preset = computed(() => getLevelOsdPreset(style.value))
const usesPaletteColors = computed(() => followsTheme.value || style.value === 'fluent')
const styleLabel = computed(() =>
  style.value === 'classic'
    ? 'MD3 经典横向卡'
    : style.value === 'expressive'
      ? 'Expressive 圆润卡'
      : style.value === 'fluent'
        ? 'Fluent 轻量横排卡'
        : '极简胶囊'
)

const previewItems = computed(() => {
  const base = props.previewStyle
  return [
    {
      key: 'volume',
      kind: 'volume',
      label: '音量',
      value: 72,
      style: {
        ...base,
        '--osd-accent': base['--osd-volume-accent'],
        '--osd-container': base['--osd-volume-container'],
        '--osd-on-container': base['--osd-volume-on-container'],
        '--preview-offset-x': base['--osd-volume-offset-x'],
        '--preview-offset-y': base['--osd-volume-offset-y']
      }
    },
    {
      key: 'brightness',
      kind: 'brightness',
      label: '亮度',
      value: 62,
      style: {
        ...base,
        '--osd-accent': base['--osd-brightness-accent'],
        '--osd-container': base['--osd-brightness-container'],
        '--osd-on-container': base['--osd-brightness-on-container'],
        '--preview-offset-x': base['--osd-brightness-offset-x'],
        '--preview-offset-y': base['--osd-brightness-offset-y']
      }
    }
  ]
})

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

    <div class="level-osd-preview">
      <div class="level-osd-preview__stage">
        <div
          v-for="item in previewItems"
          :key="item.key"
          class="level-osd-preview__item"
        >
          <div
            class="osd-card"
            :class="`osd-card--${style}`"
            :style="item.style"
          >
            <template v-if="style === 'classic'">
              <div class="osd-classic__row">
                <span class="osd-icon">
                  <svg
                    v-if="item.kind === 'volume'"
                    viewBox="0 0 24 24"
                    aria-hidden="true"
                  >
                    <path
                      d="M4 9h4l5-4v14l-5-4H4z"
                      fill="currentColor"
                    />
                    <path
                      d="M16 8.5a5 5 0 0 1 0 7M18.5 6a8.5 8.5 0 0 1 0 12"
                      fill="none"
                      stroke="currentColor"
                      stroke-width="2"
                      stroke-linecap="round"
                    />
                  </svg>
                  <svg
                    v-else
                    viewBox="0 0 24 24"
                    aria-hidden="true"
                  >
                    <circle
                      cx="12"
                      cy="12"
                      r="4"
                      fill="currentColor"
                    />
                    <path
                      d="M12 2v2M12 20v2M2 12h2M20 12h2M4.9 4.9l1.4 1.4M17.7 17.7l1.4 1.4M19.1 4.9l-1.4 1.4M6.3 17.7l-1.4 1.4"
                      fill="none"
                      stroke="currentColor"
                      stroke-width="2"
                      stroke-linecap="round"
                    />
                  </svg>
                </span>
                <span class="osd-label">{{ item.label }}</span>
                <strong class="osd-number">{{ item.value }}%</strong>
              </div>
              <div class="osd-track">
                <span :style="{ width: `${item.value}%` }" />
              </div>
            </template>

            <template v-else-if="style === 'expressive'">
              <span class="osd-circle">
                <svg
                  v-if="item.kind === 'volume'"
                  viewBox="0 0 24 24"
                  aria-hidden="true"
                >
                  <path
                    d="M4 9h4l5-4v14l-5-4H4z"
                    fill="currentColor"
                  />
                  <path
                    d="M16 8.5a5 5 0 0 1 0 7M18.5 6a8.5 8.5 0 0 1 0 12"
                    fill="none"
                    stroke="currentColor"
                    stroke-width="2"
                    stroke-linecap="round"
                  />
                </svg>
                <svg
                  v-else
                  viewBox="0 0 24 24"
                  aria-hidden="true"
                >
                  <circle
                    cx="12"
                    cy="12"
                    r="4"
                    fill="currentColor"
                  />
                  <path
                    d="M12 2v2M12 20v2M2 12h2M20 12h2M4.9 4.9l1.4 1.4M17.7 17.7l1.4 1.4M19.1 4.9l-1.4 1.4M6.3 17.7l-1.4 1.4"
                    fill="none"
                    stroke="currentColor"
                    stroke-width="2"
                    stroke-linecap="round"
                  />
                </svg>
              </span>
              <strong class="osd-number">{{ item.value }}%</strong>
              <div class="osd-track">
                <span :style="{ width: `${item.value}%` }" />
              </div>
            </template>

            <template v-else-if="style === 'fluent'">
              <span class="osd-icon">
                <svg
                  v-if="item.kind === 'volume'"
                  viewBox="0 0 24 24"
                  aria-hidden="true"
                >
                  <path
                    d="M4 9h4l5-4v14l-5-4H4z"
                    fill="currentColor"
                  />
                  <path
                    d="M16 8.5a5 5 0 0 1 0 7M18.5 6a8.5 8.5 0 0 1 0 12"
                    fill="none"
                    stroke="currentColor"
                    stroke-width="2"
                    stroke-linecap="round"
                  />
                </svg>
                <svg
                  v-else
                  viewBox="0 0 24 24"
                  aria-hidden="true"
                >
                  <circle
                    cx="12"
                    cy="12"
                    r="4"
                    fill="currentColor"
                  />
                  <path
                    d="M12 2v2M12 20v2M2 12h2M20 12h2M4.9 4.9l1.4 1.4M17.7 17.7l1.4 1.4M19.1 4.9l-1.4 1.4M6.3 17.7l-1.4 1.4"
                    fill="none"
                    stroke="currentColor"
                    stroke-width="2"
                    stroke-linecap="round"
                  />
                </svg>
              </span>
              <div class="osd-fluent__middle">
                <span class="osd-label">{{ item.label }}</span>
                <div class="osd-track">
                  <span :style="{ width: `${item.value}%` }" />
                </div>
              </div>
              <strong class="osd-number">{{ item.value }}%</strong>
            </template>

            <template v-else>
              <span class="osd-icon">
                <svg
                  v-if="item.kind === 'volume'"
                  viewBox="0 0 24 24"
                  aria-hidden="true"
                >
                  <path
                    d="M4 9h4l5-4v14l-5-4H4z"
                    fill="currentColor"
                  />
                </svg>
                <svg
                  v-else
                  viewBox="0 0 24 24"
                  aria-hidden="true"
                >
                  <circle
                    cx="12"
                    cy="12"
                    r="4"
                    fill="currentColor"
                  />
                  <path
                    d="M12 3v2M12 19v2M3 12h2M19 12h2M5.6 5.6l1.4 1.4M17 17l1.4 1.4M18.4 5.6L17 7M7 17l-1.4 1.4"
                    fill="none"
                    stroke="currentColor"
                    stroke-width="2"
                    stroke-linecap="round"
                  />
                </svg>
              </span>
              <div class="osd-track">
                <span :style="{ width: `${item.value}%` }" />
              </div>
              <strong class="osd-number">{{ item.value }}%</strong>
            </template>
          </div>
          <span class="level-osd-preview__caption">{{ item.label }}</span>
        </div>
      </div>
      <p class="level-osd-preview__tip">当前造型：{{ styleLabel }}； 左右位置与偏移按预览比例示意。</p>
    </div>

    <SettingsFormGrid>
      <SettingsField
        label="外观主题"
        :note="followsTheme ? '跟随界面风格' : '自定义造型'"
      >
        <CustomSelect
          v-model="draft.levelOsd.appearanceTheme"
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
        <SettingsField label="背景颜色">
          <BaseInput
            v-model="draft.levelOsd.backgroundColor"
            type="color"
            class="settings-color"
            @input="emit('queue-persist')"
            @change="emit('flush-persist')"
          />
        </SettingsField>

        <SettingsField label="文字颜色">
          <BaseInput
            v-model="draft.levelOsd.textColor"
            type="color"
            class="settings-color"
            @input="emit('queue-persist')"
            @change="emit('flush-persist')"
          />
        </SettingsField>

        <SettingsField label="进度条底色">
          <BaseInput
            v-model="draft.levelOsd.trackColor"
            type="color"
            class="settings-color"
            @input="emit('queue-persist')"
            @change="emit('flush-persist')"
          />
        </SettingsField>

        <SettingsField label="音量强调色">
          <BaseInput
            v-model="draft.levelOsd.volumeColor"
            type="color"
            class="settings-color"
            @input="emit('queue-persist')"
            @change="emit('flush-persist')"
          />
        </SettingsField>

        <SettingsField label="亮度强调色">
          <BaseInput
            v-model="draft.levelOsd.brightnessColor"
            type="color"
            class="settings-color"
            @input="emit('queue-persist')"
            @change="emit('flush-persist')"
          />
        </SettingsField>
      </template>

      <SettingsField
        label="背景透明度"
        :note="`${draft.levelOsd.backgroundOpacity}%`"
      >
        <BaseRange
          v-model.number="draft.levelOsd.backgroundOpacity"
          :min="GESTURE_EDITOR_LIMITS.opacityPercent.min"
          :max="GESTURE_EDITOR_LIMITS.opacityPercent.max"
          @input="emit('queue-persist')"
          @change="emit('flush-persist')"
        />
      </SettingsField>

      <SettingsField
        label="显示时长"
        :note="
          draft.levelOsd.displayDurationMs === 0
            ? draft.levelOsd.fadeDurationMs === 0
              ? '立即消失'
              : '立即淡出'
            : `${draft.levelOsd.displayDurationMs} ms`
        "
      >
        <BaseRange
          v-model.number="draft.levelOsd.displayDurationMs"
          :min="GESTURE_EDITOR_LIMITS.levelOsdDisplayDuration.min"
          :max="GESTURE_EDITOR_LIMITS.levelOsdDisplayDuration.max"
          step="100"
          @input="emit('queue-persist')"
          @change="emit('flush-persist')"
        />
      </SettingsField>

      <SettingsField
        label="淡出时长"
        :note="draft.levelOsd.fadeDurationMs === 0 ? '立即消失' : `${draft.levelOsd.fadeDurationMs} ms`"
      >
        <BaseRange
          v-model.number="draft.levelOsd.fadeDurationMs"
          :min="GESTURE_EDITOR_LIMITS.levelOsdFadeDuration.min"
          :max="GESTURE_EDITOR_LIMITS.levelOsdFadeDuration.max"
          step="20"
          @input="emit('queue-persist')"
          @change="emit('flush-persist')"
        />
      </SettingsField>

      <SettingsToggleRow class="settings-grid-span">
        <ToggleCheckbox
          v-model="draft.levelOsd.autoSize"
          label="自动尺寸"
          :note="
            draft.levelOsd.autoSize
              ? `使用当前造型预设 ${preset.width} × ${preset.height} px`
              : '使用下方自定义宽度与高度'
          "
          @change="commit"
        />
      </SettingsToggleRow>

      <SettingsField
        label="宽度"
        :note="draft.levelOsd.autoSize ? `自动（${preset.width} px）` : `${draft.levelOsd.width} px`"
      >
        <BaseRange
          v-model.number="draft.levelOsd.width"
          :min="GESTURE_EDITOR_LIMITS.levelOsdWidth.min"
          :max="GESTURE_EDITOR_LIMITS.levelOsdWidth.max"
          :disabled="draft.levelOsd.autoSize"
          step="10"
          @input="emit('queue-persist')"
          @change="emit('flush-persist')"
        />
      </SettingsField>

      <SettingsField
        label="高度"
        :note="draft.levelOsd.autoSize ? `自动（${preset.height} px）` : `${draft.levelOsd.height} px`"
      >
        <BaseRange
          v-model.number="draft.levelOsd.height"
          :min="GESTURE_EDITOR_LIMITS.levelOsdHeight.min"
          :max="GESTURE_EDITOR_LIMITS.levelOsdHeight.max"
          :disabled="draft.levelOsd.autoSize"
          step="10"
          @input="emit('queue-persist')"
          @change="emit('flush-persist')"
        />
      </SettingsField>

      <SettingsField
        label="圆角"
        :note="
          draft.levelOsd.cornerRadius === 0
            ? `跟随预设（${preset.cornerRadius} px）`
            : `${draft.levelOsd.cornerRadius} px`
        "
      >
        <BaseRange
          v-model.number="draft.levelOsd.cornerRadius"
          :min="GESTURE_EDITOR_LIMITS.levelOsdCornerRadius.min"
          :max="GESTURE_EDITOR_LIMITS.levelOsdCornerRadius.max"
          step="1"
          @input="emit('queue-persist')"
          @change="emit('flush-persist')"
        />
      </SettingsField>
    </SettingsFormGrid>

    <div class="overlay-position-grid">
      <OverlayOffsetControls
        title="音量提示位置"
        position-target="volume"
        :positioning="props.positioningTarget === 'volume'"
        :offset-x="draft.levelOsd.volumeOffsetX"
        :offset-y="draft.levelOsd.volumeOffsetY"
        :min="GESTURE_EDITOR_LIMITS.levelOsdOffset.min"
        :max="GESTURE_EDITOR_LIMITS.levelOsdOffset.max"
        @update:offset-x="draft.levelOsd.volumeOffsetX = $event"
        @update:offset-y="draft.levelOsd.volumeOffsetY = $event"
        @queue-persist="emit('queue-persist')"
        @flush-persist="emit('flush-persist')"
        @locate="emit('position', 'volume')"
      />
      <OverlayOffsetControls
        title="亮度提示位置"
        position-target="brightness"
        :positioning="props.positioningTarget === 'brightness'"
        :offset-x="draft.levelOsd.brightnessOffsetX"
        :offset-y="draft.levelOsd.brightnessOffsetY"
        :min="GESTURE_EDITOR_LIMITS.levelOsdOffset.min"
        :max="GESTURE_EDITOR_LIMITS.levelOsdOffset.max"
        @update:offset-x="draft.levelOsd.brightnessOffsetX = $event"
        @update:offset-y="draft.levelOsd.brightnessOffsetY = $event"
        @queue-persist="emit('queue-persist')"
        @flush-persist="emit('flush-persist')"
        @locate="emit('position', 'brightness')"
      />
    </div>

    <template #footer>
      <AppButton
        variant="outlined"
        @click="emit('preview', 'volume')"
      >
        <template #leading>
          <AppIcon name="test" />
        </template>
        测试音量提示
      </AppButton>
      <AppButton
        variant="outlined"
        @click="emit('preview', 'brightness')"
      >
        <template #leading>
          <AppIcon name="test" />
        </template>
        测试亮度提示
      </AppButton>
    </template>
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

.level-osd-preview__item {
  display: grid;
  justify-items: center;
  gap: var(--md-sys-spacing-xs);
  transform: translate(var(--preview-offset-x, 0), var(--preview-offset-y, 0));
  transition: transform var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard);
}

.level-osd-preview__caption {
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-label-small-size);
}

.level-osd-preview__tip {
  margin: 0;
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-body-small-size);
  text-align: center;
}

.osd-card {
  position: relative;
  width: var(--osd-width);
  height: var(--osd-height);
  box-sizing: border-box;
  color: var(--osd-text);
  background: var(--osd-background);
  box-shadow: var(--md-sys-elevation-level2);
  font-family: var(--osd-font-family, 'Segoe UI', 'Microsoft YaHei', sans-serif);
  transition:
    width var(--md-sys-motion-duration-medium) var(--md-sys-motion-easing-standard),
    height var(--md-sys-motion-duration-medium) var(--md-sys-motion-easing-standard),
    border-radius var(--md-sys-motion-duration-medium) var(--md-sys-motion-easing-standard);
  border-radius: var(--osd-radius);
}

.osd-card svg {
  display: block;
  width: 100%;
  height: 100%;
}

.osd-icon {
  display: grid;
  flex: 0 0 auto;
  place-items: center;
  width: var(--osd-icon-size);
  height: var(--osd-icon-size);
  color: var(--osd-accent);
}

.osd-circle {
  position: absolute;
  top: var(--osd-circle-top);
  left: 50%;
  display: grid;
  place-items: center;
  width: var(--osd-circle-size);
  height: var(--osd-circle-size);
  margin-left: calc(var(--osd-circle-size) / -2);
  color: var(--osd-on-container);
  background: var(--osd-container);
  border-radius: 50%;
}

.osd-circle svg {
  width: 48%;
  height: 48%;
}

.osd-number {
  font-variant-numeric: tabular-nums;
  font-size: var(--osd-number-size);
  font-weight: 700;
  line-height: 1;
}

.osd-label {
  color: var(--osd-muted);
  font-size: var(--osd-label-size);
  font-weight: 700;
  line-height: 1;
}

.osd-track {
  overflow: hidden;
  height: var(--osd-track-height);
  border-radius: calc(var(--osd-track-height) / 2);
  background: var(--osd-track);

  span {
    display: block;
    height: 100%;
    border-radius: inherit;
    background: var(--osd-accent);
  }
}

.osd-card--classic .osd-classic__row {
  position: absolute;
  top: var(--osd-row-top);
  right: var(--osd-padding);
  left: var(--osd-padding);
  display: flex;
  align-items: center;
  height: var(--osd-row-height);
}

.osd-classic__row .osd-icon {
  margin-right: var(--osd-icon-gap);
}

.osd-classic__row .osd-label {
  flex: 1 1 auto;
  min-width: 0;
  overflow: hidden;
  margin-right: var(--osd-label-gap);
  text-overflow: ellipsis;
  white-space: nowrap;
}

.osd-classic__row .osd-number {
  flex: 0 0 var(--osd-reading-width);
  text-align: right;
}

.osd-card--classic .osd-track {
  position: absolute;
  right: var(--osd-padding);
  bottom: var(--osd-track-bottom);
  left: var(--osd-padding);
}

.osd-card--expressive .osd-number {
  position: absolute;
  top: var(--osd-reading-top);
  right: var(--osd-reading-inset);
  left: var(--osd-reading-inset);
  display: flex;
  align-items: center;
  justify-content: center;
  height: var(--osd-reading-height);
  text-align: center;
}

.osd-card--expressive .osd-track {
  position: absolute;
  right: var(--osd-padding);
  bottom: var(--osd-track-bottom);
  left: var(--osd-padding);
}

.osd-card--minimal .osd-icon {
  position: absolute;
  top: 50%;
  left: var(--osd-padding);
  transform: translateY(-50%);
}

.osd-card--minimal .osd-track {
  position: absolute;
  top: 50%;
  right: var(--osd-track-right);
  left: var(--osd-track-left);
  transform: translateY(-50%);
}

.osd-card--minimal .osd-number {
  position: absolute;
  top: 0;
  right: var(--osd-padding);
  display: flex;
  align-items: center;
  justify-content: flex-end;
  width: var(--osd-reading-width);
  height: 100%;
  text-align: right;
}

/* Fluent 轻量：紧凑横排、8px 小圆角、低对比表面弱化阴影、2–3px 细强调色进度条 */
.osd-card--fluent {
  display: flex;
  align-items: center;
  gap: var(--osd-icon-gap);
  padding: 0 var(--osd-padding);
  box-shadow: 0 1px 2px color-mix(in srgb, var(--md-sys-color-shadow) 10%, transparent);
}

.osd-card--fluent .osd-icon {
  color: var(--osd-accent);
}

.osd-fluent__middle {
  display: grid;
  flex: 1 1 auto;
  gap: var(--osd-label-gap);
  min-width: 0;
}

.osd-fluent__middle .osd-label {
  font-weight: 600;
}

.osd-card--fluent .osd-number {
  flex: 0 0 var(--osd-reading-width);
  text-align: right;
}

.settings-inline-note {
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-body-small-size);
  line-height: var(--md-sys-typescale-body-small-line-height);
}

.settings-grid-span {
  grid-column: 1 / -1;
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
