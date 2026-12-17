<script setup>
import { computed } from 'vue'

const props = defineProps({
  kind: { type: String, default: 'volume' },
  styleKey: { type: String, required: true },
  previewStyle: { type: Object, required: true }
})

const isVolume = computed(() => props.kind !== 'brightness')
const label = computed(() => (isVolume.value ? '音量' : '亮度'))
const value = computed(() => (isVolume.value ? 72 : 62))
</script>

<template>
  <div
    class="level-osd-preview__item"
    :style="props.previewStyle"
    :data-osd-preview-kind="isVolume ? 'volume' : 'brightness'"
  >
    <div
      class="osd-card"
      :class="`osd-card--${props.styleKey}`"
    >
      <template v-if="props.styleKey === 'classic'">
        <div class="osd-classic__row">
          <span class="osd-icon">
            <svg
              v-if="isVolume"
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
          <span class="osd-label">{{ label }}</span>
          <strong class="osd-number">{{ value }}%</strong>
        </div>
        <div class="osd-track">
          <span :style="{ width: `${value}%` }" />
        </div>
      </template>

      <template v-else-if="props.styleKey === 'expressive'">
        <span class="osd-circle">
          <svg
            v-if="isVolume"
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
        <strong class="osd-number">{{ value }}%</strong>
        <div class="osd-track">
          <span :style="{ width: `${value}%` }" />
        </div>
      </template>

      <template v-else-if="props.styleKey === 'fluent'">
        <span class="osd-icon">
          <svg
            v-if="isVolume"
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
          <span class="osd-label">{{ label }}</span>
          <div class="osd-track">
            <span :style="{ width: `${value}%` }" />
          </div>
        </div>
        <strong class="osd-number">{{ value }}%</strong>
      </template>

      <template v-else>
        <span class="osd-icon">
          <svg
            v-if="isVolume"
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
          <span :style="{ width: `${value}%` }" />
        </div>
        <strong class="osd-number">{{ value }}%</strong>
      </template>
    </div>
    <span class="level-osd-preview__caption">{{ label }}</span>
  </div>
</template>

<style scoped lang="scss">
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

.osd-classic__row .osd-number {
  flex: 0 0 var(--osd-reading-width);
  text-align: right;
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

.osd-card--classic .osd-track {
  position: absolute;
  top: var(--osd-track-top);
  right: var(--osd-padding);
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
</style>
