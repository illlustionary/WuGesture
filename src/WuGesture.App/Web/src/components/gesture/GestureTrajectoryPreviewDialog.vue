<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import BaseDialog from '@/components/dialog/BaseDialog.vue'
import AppButton from '@/components/ui/AppButton.vue'
import GestureTrajectorySvg from '@/components/gesture/GestureTrajectorySvg.vue'
import { normalizeTrajectory, synthesizePatternTrajectory } from '@/utils/gestureTrajectory'

interface PreviewRule {
  actionName?: string
  patternText?: string
  trajectory?: number[][]
  mouseButton?: string
  modifierButtons?: string[]
  keysText?: string
  wheelModifier?: string
  [key: string]: unknown
}

const props = withDefaults(
  defineProps<{
    open: boolean
    rule?: PreviewRule | null
    displayName?: string
    mouseTrail?: Record<string, unknown> | null
  }>(),
  {
    rule: null,
    displayName: '',
    mouseTrail: null
  }
)

const emit = defineEmits<{
  close: []
}>()

const BUTTON_LABELS: Record<string, string> = {
  left: '左键',
  right: '右键',
  middle: '中键'
}

const replayKey = ref(0)

const points = computed(() => {
  const trajectory = normalizeTrajectory(props.rule?.trajectory)
  return trajectory.length > 0 ? trajectory : synthesizePatternTrajectory(props.rule?.patternText)
})
const hasTrajectory = computed(() => points.value.length > 0)
const title = computed(
  () => String(props.displayName ?? '').trim() || String(props.rule?.actionName ?? '').trim() || '手势轨迹预览'
)
const description = computed(() => {
  const trigger = buildTriggerSummary(props.rule)
  return trigger ? `触发方式：${trigger}` : ''
})

watch(
  () => props.open,
  open => {
    if (open) {
      replayKey.value += 1
    }
  },
  { immediate: true }
)

watch(
  () => props.rule,
  () => {
    if (props.open) {
      replayKey.value += 1
    }
  }
)

function buildTriggerSummary(rule: PreviewRule | null): string {
  if (!rule) {
    return ''
  }

  const patternText = String(rule.patternText ?? '').trim()
  const keysText = String(rule.keysText ?? '').trim()
  const wheelModifier = String(rule.wheelModifier ?? '').trim()
  const trigger = String(rule.mouseButton ?? '').toLowerCase()
  const parts: string[] = []

  if (patternText || wheelModifier) {
    parts.push(BUTTON_LABELS[trigger] ?? '右键')
    const modifiers = (Array.isArray(rule.modifierButtons) ? rule.modifierButtons : [])
      .map(button => String(button ?? '').toLowerCase())
      .filter((button, index, list) => button !== trigger && list.indexOf(button) === index)
      .map(button => BUTTON_LABELS[button])
      .filter(Boolean)

    if (modifiers.length > 0) {
      parts.push(modifiers.join(' + '))
    }
  }

  if (patternText) {
    parts.push(patternText)
  } else if (keysText) {
    parts.push(keysText)
  }

  return parts.join(' · ')
}

function replay() {
  replayKey.value += 1
}
</script>

<template>
  <BaseDialog
    :open="open"
    :title="title"
    :description="description"
    title-id="gesture-trajectory-preview-title"
    :show-close="true"
    :show-actions="false"
    panel-class="gesture-trajectory-dialog"
    @close="emit('close')"
  >
    <div
      v-if="hasTrajectory"
      class="gesture-trajectory-preview__canvas"
    >
      <GestureTrajectorySvg
        :points="points"
        :mouse-trail="mouseTrail"
        active
        animate
        presentation="fullscreen"
        :replay-key="replayKey"
      />
    </div>
    <p
      v-else
      class="gesture-trajectory-preview__empty"
    >
      这条规则还没有可预览的手势轨迹。
    </p>

    <template #actions>
      <AppButton
        variant="text"
        @click="emit('close')"
      >
        关闭
      </AppButton>
      <AppButton
        variant="filled"
        :disabled="!hasTrajectory"
        @click="replay"
      >
        重播
      </AppButton>
    </template>
  </BaseDialog>
</template>

<style scoped lang="scss">
:deep(.gesture-trajectory-dialog) {
  width: min(92vw, 1100px);
  max-width: min(92vw, 1100px);
  height: min(88vh, 820px);
  max-height: min(88vh, 820px);
}

:deep(.gesture-trajectory-dialog .base-dialog__body) {
  display: flex;
  flex: 1 1 auto;
  min-height: 0;
  overflow: hidden;
}

.gesture-trajectory-preview__canvas {
  display: flex;
  flex: 1 1 auto;
  align-items: center;
  justify-content: center;
  width: 100%;
  min-height: 0;
  padding: var(--md-sys-spacing-md);
  border-radius: var(--md-sys-shape-corner-large);
  background: var(--md-sys-color-surface-container);
}

.gesture-trajectory-preview__canvas :deep(.gesture-trajectory) {
  width: 100%;
  height: 100%;
}

.gesture-trajectory-preview__empty {
  display: grid;
  flex: 1 1 auto;
  place-items: center;
  margin: 0;
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-body-medium-size);
  line-height: var(--md-sys-typescale-body-medium-line-height);
  text-align: center;
}
</style>
