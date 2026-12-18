<script setup lang="ts">
import { computed, type CSSProperties } from 'vue'
import {
  buildTrajectoryPathData,
  buildTrajectoryStyle,
  getTrajectoryLength,
  normalizeTrajectory,
  resolveTrajectoryDurationMs,
  type TrajectoryPresentation
} from '@/utils/gestureTrajectory'

const props = withDefaults(
  defineProps<{
    points: number[][]
    mouseTrail?: Record<string, unknown> | null
    active?: boolean
    animate?: boolean
    presentation?: TrajectoryPresentation
    replayKey?: number | string
  }>(),
  {
    mouseTrail: null,
    active: false,
    animate: false,
    presentation: 'thumbnail',
    replayKey: 0
  }
)

const normalizedPoints = computed(() => normalizeTrajectory(props.points))
const pathData = computed(() => buildTrajectoryPathData(normalizedPoints.value))
const hasPath = computed(() => pathData.value.length > 0)
const lineStyle = computed<CSSProperties>(() => {
  const style = buildTrajectoryStyle(props.mouseTrail, props.active, props.presentation)
  return {
    color: style.color,
    opacity: style.opacity,
    strokeWidth: style.strokeWidth
  }
})
const shouldAnimate = computed(() => Boolean(props.animate && props.active && hasPath.value))
const svgStyle = computed<Record<string, string>>(() => ({
  '--trajectory-length': String(getTrajectoryLength(normalizedPoints.value)),
  '--trajectory-duration': `${resolveTrajectoryDurationMs(normalizedPoints.value)}ms`
}))
// replayKey 或轨迹内容变化时重建 path，让 CSS 描边动画从起点重新播放。
const pathKey = computed(() => `${props.replayKey}:${pathData.value}`)
</script>

<template>
  <svg
    class="gesture-trajectory"
    viewBox="0 0 1000 1000"
    preserveAspectRatio="xMidYMid meet"
    aria-hidden="true"
    :style="svgStyle"
  >
    <path
      v-if="hasPath"
      :key="pathKey"
      class="gesture-trajectory__path"
      :class="{ 'gesture-trajectory__path--animated': shouldAnimate }"
      :d="pathData"
      :style="lineStyle"
      fill="none"
      stroke-linecap="round"
      stroke-linejoin="round"
      vector-effect="non-scaling-stroke"
    />
  </svg>
</template>

<style scoped lang="scss">
.gesture-trajectory {
  display: block;
  width: 100%;
  height: 100%;
}

.gesture-trajectory__path {
  fill: none;
  stroke: currentColor;
  stroke-linecap: round;
  stroke-linejoin: round;
  vector-effect: non-scaling-stroke;
  stroke-dasharray: none;
}

.gesture-trajectory__path--animated {
  stroke-dasharray: var(--trajectory-length);
  stroke-dashoffset: var(--trajectory-length);
  animation: gesture-trajectory-draw var(--trajectory-duration) linear both;
}

@keyframes gesture-trajectory-draw {
  from {
    stroke-dashoffset: var(--trajectory-length);
  }

  to {
    stroke-dashoffset: 0;
  }
}

@media (prefers-reduced-motion: reduce) {
  .gesture-trajectory__path--animated {
    animation: none;
    stroke-dasharray: none;
    stroke-dashoffset: 0;
  }
}
</style>
