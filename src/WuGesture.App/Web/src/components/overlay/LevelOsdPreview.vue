<script setup>
import { computed } from 'vue'

const SEGMENTED_SEGMENT_COUNT = 16
const RING_RADIUS = 64
const RING_CIRCUMFERENCE = 2 * Math.PI * RING_RADIUS

const props = defineProps({
  kind: { type: String, default: 'volume' },
  styleKey: { type: String, required: true },
  previewStyle: { type: Object, required: true },
  hideIcon: { type: Boolean, default: false },
  hideText: { type: Boolean, default: false }
})

const isVolume = computed(() => props.kind !== 'brightness')
const label = computed(() => (isVolume.value ? '音量' : '亮度'))
const value = computed(() => (isVolume.value ? 72 : 62))
const activeSegments = computed(() => {
  const ratio = Math.min(1, Math.max(0, value.value / 100))
  return Math.round(ratio * SEGMENTED_SEGMENT_COUNT)
})
const ringOffset = computed(() => RING_CIRCUMFERENCE * (1 - value.value / 100))
</script>

<template>
  <div
    class="level-osd-preview__item"
    :style="props.previewStyle"
    :data-osd-preview-kind="isVolume ? 'volume' : 'brightness'"
  >
    <div
      class="osd-card"
      :class="[
        `osd-card--${props.styleKey}`,
        {
          'is-icon-hidden': props.hideIcon,
          'is-text-hidden': props.hideText && props.styleKey !== 'segmented'
        }
      ]"
    >
      <template v-if="props.styleKey === 'classic'">
        <div
          v-if="!props.hideIcon || !props.hideText"
          class="osd-classic__row"
        >
          <span
            v-if="!props.hideIcon"
            class="osd-icon"
          >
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
                d="M12 3v2M12 19v2M3 12h2M19 12h2M5.6 5.6l1.4 1.4M17 17l1.4 1.4M18.4 5.6L17 7M7 17l-1.4 1.4"
                fill="none"
                stroke="currentColor"
                stroke-width="2"
                stroke-linecap="round"
              />
            </svg>
          </span>
          <span
            v-if="!props.hideText"
            class="osd-label"
            >{{ label }}</span
          >
          <strong
            v-if="!props.hideText"
            class="osd-number"
            >{{ value }}%</strong
          >
        </div>
        <div class="osd-track">
          <span :style="{ width: `${value}%` }" />
        </div>
      </template>

      <template v-else-if="props.styleKey === 'expressive'">
        <div
          v-if="!props.hideIcon || !props.hideText"
          class="osd-expressive__head"
        >
          <span
            v-if="!props.hideIcon"
            class="osd-icon"
          >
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
          <span
            v-if="!props.hideText"
            class="osd-expressive__reading"
            :aria-label="`${value}%`"
          >
            <strong class="osd-number">{{ value }}</strong>
            <span class="osd-expressive__unit">%</span>
          </span>
        </div>
        <div class="osd-expressive__track">
          <div class="osd-expressive__rail">
            <span
              class="osd-expressive__fill"
              :style="{ width: `${value}%` }"
            />
            <span class="osd-expressive__stop" />
            <span
              class="osd-expressive__handle"
              :style="{ left: `${value}%` }"
            >
              <span class="osd-expressive__handle-bar" />
            </span>
          </div>
        </div>
      </template>

      <template v-else-if="props.styleKey === 'fluent'">
        <span
          v-if="!props.hideIcon"
          class="osd-icon"
        >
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
        <div class="osd-track osd-fluent__track">
          <span :style="{ width: `${value}%` }" />
        </div>
        <strong
          v-if="!props.hideText"
          class="osd-number osd-fluent__number"
          >{{ value }}%</strong
        >
      </template>

      <template v-else-if="props.styleKey === 'minimal'">
        <span
          v-if="!props.hideIcon"
          class="osd-minimal__badge"
          :class="{ 'is-brightness': !isVolume }"
        >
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
        </span>
        <div class="osd-track osd-minimal__track">
          <span :style="{ width: `${value}%` }" />
        </div>
        <strong
          v-if="!props.hideText"
          class="osd-number osd-minimal__number"
          >{{ value }}%</strong
        >
      </template>

      <template v-else-if="props.styleKey === 'segmented'">
        <span
          v-if="!props.hideIcon"
          class="osd-icon osd-segmented__icon"
        >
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
        <div
          class="osd-segmented__segments"
          role="img"
          :aria-label="`${label} ${value}%`"
        >
          <span
            v-for="index in SEGMENTED_SEGMENT_COUNT"
            :key="index"
            class="osd-segmented__segment"
            :class="{ 'is-active': index <= activeSegments }"
          />
        </div>
      </template>

      <template v-else>
        <svg
          class="osd-ring__svg"
          viewBox="0 0 168 168"
          preserveAspectRatio="xMidYMid meet"
          aria-hidden="true"
        >
          <circle
            class="osd-ring__track"
            cx="84"
            cy="84"
            r="64"
          />
          <circle
            class="osd-ring__fill"
            cx="84"
            cy="84"
            r="64"
            :stroke-dasharray="RING_CIRCUMFERENCE"
            :stroke-dashoffset="ringOffset"
            transform="rotate(-90 84 84)"
          />
        </svg>
        <div
          class="osd-ring__content"
          role="img"
          :aria-label="`${label} ${value}%`"
        >
          <span
            v-if="!props.hideIcon"
            class="osd-icon osd-ring__icon"
          >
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
          <span
            v-if="!props.hideText"
            class="osd-ring__reading"
            >{{ value }}%</span
          >
        </div>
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
  box-shadow: var(--osd-shadow, none);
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

/* 隐藏任一侧时，classic 行内剩余内容水平居中。 */
.osd-card--classic.is-icon-hidden .osd-classic__row,
.osd-card--classic.is-text-hidden .osd-classic__row {
  justify-content: center;
}

.osd-card--classic.is-text-hidden .osd-classic__row .osd-icon {
  margin-right: 0;
}

.osd-card--classic.is-icon-hidden .osd-classic__row .osd-label {
  flex: 0 1 auto;
  margin-right: 0;
}

.osd-card--classic.is-icon-hidden .osd-classic__row .osd-number {
  flex: 0 0 auto;
  text-align: center;
}

.osd-card--classic.is-icon-hidden .osd-classic__row {
  gap: calc(var(--osd-unit) * 12);
}

.osd-card--classic .osd-track {
  position: absolute;
  top: var(--osd-track-top);
  right: var(--osd-padding);
  left: var(--osd-padding);
}

/* Material 3 Expressive 粗轨：图标左、读数右分居两侧，下方 16px 轨道 + 44px 竖向手柄与端点圆点 */
.osd-expressive__head {
  position: absolute;
  top: var(--osd-row-top);
  right: var(--osd-padding);
  left: var(--osd-padding);
  display: flex;
  align-items: center;
  justify-content: space-between;
  height: var(--osd-row-height);
}

.osd-card--expressive.is-icon-hidden .osd-expressive__head,
.osd-card--expressive.is-text-hidden .osd-expressive__head {
  justify-content: center;
}

.osd-expressive__reading {
  display: flex;
  align-items: baseline;
  gap: calc(var(--osd-unit) * 2);
  font-variant-numeric: tabular-nums;
  line-height: 1;
}

.osd-expressive__reading .osd-number {
  font-weight: 400;
}

.osd-expressive__unit {
  color: var(--osd-muted);
  font-size: var(--osd-label-size);
  font-weight: 400;
  line-height: 1;
}

.osd-expressive__track {
  position: absolute;
  right: var(--osd-track-right);
  bottom: var(--osd-track-bottom);
  left: var(--osd-track-left);
  height: var(--osd-track-height);
}

.osd-expressive__rail {
  position: absolute;
  top: calc(var(--osd-unit) * 14);
  right: calc(var(--osd-unit) * 8);
  left: calc(var(--osd-unit) * 8);
  height: var(--osd-rail-height);
  border-radius: calc(var(--osd-rail-height) / 2);
  background: color-mix(in srgb, var(--osd-accent) 22%, var(--osd-background));
}

.osd-expressive__fill {
  position: absolute;
  top: 0;
  bottom: 0;
  left: 0;
  border-radius: inherit;
  background: var(--osd-accent);
}

.osd-expressive__stop {
  position: absolute;
  top: 50%;
  right: calc(var(--osd-unit) * 1);
  width: calc(var(--osd-unit) * 4);
  height: calc(var(--osd-unit) * 4);
  border-radius: 50%;
  background: color-mix(in srgb, var(--osd-text) 38%, transparent);
  transform: translateY(-50%);
}

.osd-expressive__handle {
  position: absolute;
  top: 50%;
  width: calc(var(--osd-unit) * 16);
  height: var(--osd-track-height);
  background: var(--osd-background);
  transform: translate(-50%, -50%);
}

.osd-expressive__handle-bar {
  position: absolute;
  top: 0;
  bottom: 0;
  left: 50%;
  width: var(--osd-handle-width);
  border-radius: calc(var(--osd-handle-width) / 2);
  background: var(--osd-accent);
  transform: translateX(-50%);
}

/* Fluent 2 原生卡片：320×64、14px 圆角、纯色表面、6px 纯色进度条 */
.osd-card--fluent {
  display: flex;
  align-items: center;
  gap: var(--osd-icon-gap);
  padding: 0 var(--osd-padding);
}

.osd-fluent__track {
  flex: 1 1 auto;
  min-width: 0;
}

.osd-fluent__track span {
  background: var(--osd-accent);
}

.osd-fluent__number {
  flex: 0 0 var(--osd-reading-width);
  color: var(--osd-text);
  font-weight: 600;
  text-align: right;
}

/* 隐藏图标或文字后：剩余内容在顶部内容区居中，进度条作为底部细条保留。 */
.osd-card--fluent.is-icon-hidden .osd-fluent__track,
.osd-card--fluent.is-text-hidden .osd-fluent__track {
  position: absolute;
  right: var(--osd-padding);
  bottom: calc(var(--osd-unit) * 10);
  left: var(--osd-padding);
  width: auto;
  flex: none;
}

.osd-card--fluent.is-icon-hidden .osd-fluent__number {
  position: absolute;
  top: 0;
  right: var(--osd-padding);
  bottom: calc(var(--osd-unit) * 14 + var(--osd-track-height));
  left: var(--osd-padding);
  display: flex;
  align-items: center;
  justify-content: center;
  width: auto;
  flex: none;
  text-align: center;
}

.osd-card--fluent.is-text-hidden .osd-icon {
  position: absolute;
  top: 0;
  right: 0;
  bottom: calc(var(--osd-unit) * 14 + var(--osd-track-height));
  left: 0;
  margin: auto;
}

.osd-card--fluent.is-icon-hidden.is-text-hidden .osd-fluent__track {
  top: 50%;
  bottom: auto;
  transform: translateY(-50%);
}

/* Liquid Glass 胶囊：上下渐变玻璃表面 + 圆形渐变徽章 + 渐变进度条 */
.osd-card--minimal {
  background-image: linear-gradient(
    180deg,
    rgba(255, 255, 255, 0.34),
    rgba(255, 255, 255, 0.06) 48%,
    rgba(0, 0, 0, 0.05)
  );
}

.osd-minimal__badge {
  position: absolute;
  top: 50%;
  left: var(--osd-badge-inset);
  display: grid;
  place-items: center;
  width: var(--osd-badge-size);
  height: var(--osd-badge-size);
  color: #ffffff;
  background: linear-gradient(135deg, color-mix(in srgb, var(--osd-accent) 68%, white), var(--osd-accent));
  border-radius: 50%;
  transform: translateY(-50%);
}

.osd-minimal__badge.is-brightness {
  color: #3a2b00;
}

.osd-minimal__badge .osd-icon {
  width: var(--osd-icon-size);
  height: var(--osd-icon-size);
  color: inherit;
}

.osd-minimal__track {
  position: absolute;
  top: 50%;
  right: var(--osd-track-right);
  left: var(--osd-track-left);
  transform: translateY(-50%);
}

.osd-minimal__track span {
  background: linear-gradient(90deg, var(--osd-accent), color-mix(in srgb, var(--osd-accent) 62%, white));
}

.osd-minimal__number {
  position: absolute;
  top: 0;
  right: var(--osd-padding);
  display: flex;
  align-items: center;
  justify-content: flex-end;
  width: var(--osd-reading-width);
  height: 100%;
  font-weight: 600;
  text-align: right;
}

/* 隐藏图标或文字后：剩余内容居中，进度条移到卡片底部保留。 */
.osd-card--minimal.is-icon-hidden .osd-minimal__track,
.osd-card--minimal.is-text-hidden .osd-minimal__track {
  top: auto;
  right: calc(var(--osd-unit) * 16);
  bottom: calc(var(--osd-unit) * 8);
  left: calc(var(--osd-unit) * 16);
  transform: none;
}

.osd-card--minimal.is-icon-hidden .osd-minimal__number {
  top: 0;
  right: calc(var(--osd-unit) * 16);
  bottom: calc(var(--osd-unit) * 12 + var(--osd-track-height));
  left: calc(var(--osd-unit) * 16);
  justify-content: center;
  width: auto;
  height: auto;
  text-align: center;
}

.osd-card--minimal.is-text-hidden .osd-minimal__badge {
  top: 0;
  right: 0;
  bottom: calc(var(--osd-unit) * 12 + var(--osd-track-height));
  left: 0;
  margin: auto;
  transform: none;
}

.osd-card--minimal.is-icon-hidden.is-text-hidden .osd-minimal__track {
  top: 50%;
  bottom: auto;
  transform: translateY(-50%);
}

/* 极简分段：上方 44px 大图标、下方 16 段圆角分段条，无文字 */
.osd-card--segmented {
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  gap: var(--osd-icon-gap);
  padding: 0 var(--osd-padding);
}

.osd-segmented__segments {
  display: flex;
  align-items: center;
  gap: var(--osd-segment-gap);
  width: 100%;
  height: var(--osd-track-height);
}

.osd-segmented__segment {
  flex: 1 1 0;
  min-width: 0;
  height: 100%;
  border-radius: calc(var(--osd-track-height) / 2);
  background: var(--osd-track);
}

.osd-segmented__segment.is-active {
  background: var(--osd-accent);
}

/* 环形进度：12 点方向顺时针圆环，中心 46px 图标 + 小字读数 */
.osd-ring__svg {
  position: absolute;
  inset: 0;
  width: 100%;
  height: 100%;
  pointer-events: none;
}

.osd-ring__track {
  fill: none;
  stroke: var(--osd-track);
  stroke-width: var(--osd-ring-stroke, 9);
}

.osd-ring__fill {
  fill: none;
  stroke: var(--osd-accent);
  stroke-width: var(--osd-ring-stroke, 9);
  stroke-linecap: round;
}

.osd-ring__content {
  position: absolute;
  inset: 0;
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  gap: var(--osd-icon-gap);
}

.osd-ring__reading {
  color: var(--osd-muted);
  font-size: var(--osd-number-size);
  font-weight: 600;
  line-height: 1;
  font-variant-numeric: tabular-nums;
}
</style>
