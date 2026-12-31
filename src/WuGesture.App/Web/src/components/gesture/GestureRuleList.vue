<script setup lang="ts">
import { computed, reactive, ref } from 'vue'
import AppIcon from '@/components/ui/AppIcon.vue'
import EmptyState from '@/components/ui/EmptyState.vue'
import IconActionButton from '@/components/ui/IconActionButton.vue'
import ActionCommandLabel from '@/components/gesture/ActionCommandLabel.vue'
import GestureTrajectorySvg from '@/components/gesture/GestureTrajectorySvg.vue'
import GestureTrajectoryPreviewDialog from '@/components/gesture/GestureTrajectoryPreviewDialog.vue'
import { buildGestureSegments } from '@/utils/gestureDirectionSegments'
import { normalizeTrajectory, synthesizePatternTrajectory } from '@/utils/gestureTrajectory'

interface RuleRow {
  id: string | number
  actionName?: string
  patternText?: string
  trajectory?: number[][]
  wheelModifier?: string
  mouseButton?: string
  modifierButtons?: string[]
  keysText?: string
  actionType?: string
  [key: string]: unknown
}

const BUTTON_LABELS: Record<string, string> = {
  left: '左键',
  right: '右键',
  middle: '中键'
}

const props = withDefaults(
  defineProps<{
    rules: RuleRow[]
    getGestureMnemonic?: ((rule: RuleRow) => string) | null
    getActionLabel?: ((rule: RuleRow) => string) | null
    getActionDisplayName?: ((rule: RuleRow) => string) | null
    keyDisplayNames?: Record<string, string>
    emptyTitle?: string
    emptyText?: string
    mouseTrail?: Record<string, unknown> | null
  }>(),
  {
    keyDisplayNames: () => ({}),
    emptyTitle: '还没有手势规则',
    emptyText: '点击右上角的添加按钮创建第一条规则，支持方向手势、方向 + 滚轮修饰、快捷键和窗口控制。',
    mouseTrail: null
  }
)

const emit = defineEmits<{
  remove: [id: string | number]
  edit: [id: string | number]
  rename: [rule: RuleRow, value: string]
}>()

function gestureSegments(rule: RuleRow) {
  return buildGestureSegments(rule?.patternText, rule?.wheelModifier)
}

function mouseButtonLabel(rule: RuleRow): string {
  return BUTTON_LABELS[String(rule?.mouseButton ?? '').toLowerCase()] ?? '右键'
}

function modifierButtonLabels(rule: RuleRow): string[] {
  const trigger = String(rule?.mouseButton ?? '').toLowerCase()
  const values = Array.isArray(rule?.modifierButtons) ? rule.modifierButtons : []
  return values
    .map(button => String(button ?? '').toLowerCase())
    .filter((button, index, list) => button !== trigger && list.indexOf(button) === index)
    .map(button => BUTTON_LABELS[button])
    .filter(Boolean)
}

function emitRename(rule: RuleRow, event: Event) {
  emit('rename', rule, (event.target as HTMLInputElement).value)
}

function resolveRuleTrajectory(rule: RuleRow): number[][] {
  const trajectory = normalizeTrajectory(rule?.trajectory)
  return trajectory.length > 0 ? trajectory : synthesizePatternTrajectory(rule?.patternText)
}

const trajectoryByRuleId = computed(() => {
  const map = new Map<string, number[][]>()
  for (const rule of props.rules ?? []) {
    map.set(String(rule.id), resolveRuleTrajectory(rule))
  }
  return map
})

const activeTrajectoryId = ref<string | null>(null)
const trajectoryReplayKeys = reactive<Record<string, number>>({})
const previewOpen = ref(false)
const previewRule = ref<RuleRow | null>(null)

function ruleTrajectoryPoints(rule: RuleRow): number[][] {
  return trajectoryByRuleId.value.get(String(rule.id)) ?? []
}

function hasRuleTrajectory(rule: RuleRow): boolean {
  return ruleTrajectoryPoints(rule).length > 0
}

function isTrajectoryActive(rule: RuleRow): boolean {
  return activeTrajectoryId.value === String(rule.id)
}

function activateTrajectory(rule: RuleRow) {
  const key = String(rule.id)
  if (activeTrajectoryId.value === key) {
    return
  }

  activeTrajectoryId.value = key
  trajectoryReplayKeys[key] = (trajectoryReplayKeys[key] ?? 0) + 1
}

function deactivateTrajectory(rule: RuleRow) {
  if (activeTrajectoryId.value === String(rule.id)) {
    activeTrajectoryId.value = null
  }
}

function handleTrajectoryFocus(rule: RuleRow, event: FocusEvent) {
  const target = event.currentTarget
  if (!(target instanceof HTMLElement)) {
    return
  }

  try {
    if (target.matches(':focus-visible')) {
      activateTrajectory(rule)
    }
  } catch {
    activateTrajectory(rule)
  }
}

function trajectoryReplayKey(rule: RuleRow): number {
  return trajectoryReplayKeys[String(rule.id)] ?? 0
}

function ruleDisplayName(rule: RuleRow): string {
  return String(props.getActionDisplayName?.(rule) ?? rule?.actionName ?? '').trim()
}

function trajectoryPreviewLabel(rule: RuleRow): string {
  const name = ruleDisplayName(rule)
  return name ? `查看「${name}」的手势轨迹` : '查看手势轨迹预览'
}

function openTrajectoryPreview(rule: RuleRow) {
  previewRule.value = rule
  previewOpen.value = true
}

function closeTrajectoryPreview() {
  previewOpen.value = false
}
</script>

<template>
  <div
    class="gesture-table"
    data-list-table
  >
    <header
      class="gesture-table__head"
      data-list-head
    >
      <span class="gesture-table__head-trajectory">轨迹</span>
      <span class="gesture-table__head-name">名称</span>
      <span class="gesture">手势</span>
      <span class="gesture-table__head-command">命令</span>
      <span class="gesture-table__head-actions" />
    </header>

    <div class="gesture-table__body">
      <div
        v-if="rules.length > 0"
        class="gesture-table__rows"
      >
        <div
          v-for="rule in rules"
          :key="rule.id"
          class="gesture-table__row"
          data-list-row
          @dblclick="emit('edit', rule.id)"
        >
          <div class="gesture-table__trajectory">
            <button
              v-if="hasRuleTrajectory(rule)"
              type="button"
              class="gesture-trajectory-thumb"
              :aria-label="trajectoryPreviewLabel(rule)"
              @click.stop="openTrajectoryPreview(rule)"
              @dblclick.stop
              @mouseenter="activateTrajectory(rule)"
              @mouseleave="deactivateTrajectory(rule)"
              @focus="handleTrajectoryFocus(rule, $event)"
              @blur="deactivateTrajectory(rule)"
            >
              <GestureTrajectorySvg
                :points="ruleTrajectoryPoints(rule)"
                :mouse-trail="mouseTrail"
                :active="isTrajectoryActive(rule)"
                animate
                presentation="thumbnail"
                :replay-key="trajectoryReplayKey(rule)"
              />
            </button>
            <span
              v-else
              class="gesture-trajectory-thumb gesture-trajectory-thumb--placeholder"
              aria-hidden="true"
            >
              —
            </span>
          </div>
          <input
            :value="ruleDisplayName(rule)"
            class="gesture-table__cell--name inline-name-field"
            placeholder="名称"
            spellcheck="false"
            @blur="emitRename(rule, $event)"
          />
          <button
            type="button"
            class="gesture-table__cell gesture-pattern-button gesture"
            @click="emit('edit', rule.id)"
          >
            <span
              v-if="gestureSegments(rule).length > 0"
              class="gesture-pattern-button__keys"
            >
              <span
                class="keycap keycap--subtle keycap--mouse"
                data-gesture-part="trigger"
              >
                {{ mouseButtonLabel(rule) }}
              </span>
              <template v-if="modifierButtonLabels(rule).length > 0">
                <span class="gesture-pattern-button__plus">+</span>
                <span
                  class="keycap keycap--subtle keycap--mouse"
                  data-gesture-part="modifier"
                >
                  {{ modifierButtonLabels(rule).join(' + ') }}
                </span>
              </template>
              <span
                v-for="(segment, index) in gestureSegments(rule)"
                :key="`${rule.id}-${segment.value}-${index}`"
                class="keycap"
                :data-gesture-part="segment.isWheel ? 'wheel' : segment.isDirection ? 'direction' : 'text'"
              >
                <template v-if="segment.isWheel">
                  <span class="gesture-pattern-button__wheel-text">滚轮</span>
                  <AppIcon
                    name="arrow"
                    class="gesture-pattern-button__arrow"
                    :style="{ '--gesture-arrow-rotation': `${segment.rotation}deg` }"
                    aria-hidden="true"
                  />
                  <span class="gesture-pattern-button__screen-reader-text">
                    {{ segment.label }}
                  </span>
                </template>
                <template v-else-if="segment.isDirection">
                  <AppIcon
                    name="arrow"
                    class="gesture-pattern-button__arrow"
                    :style="{ '--gesture-arrow-rotation': `${segment.rotation}deg` }"
                    aria-hidden="true"
                  />
                  <span class="gesture-pattern-button__screen-reader-text">
                    {{ segment.label }}
                  </span>
                </template>
                <template v-else>
                  {{ segment.label }}
                </template>
              </span>
            </span>
            <span
              v-else
              class="gesture-pattern-button__empty"
            >
              {{ getGestureMnemonic?.(rule) || '未录制' }}
            </span>
          </button>
          <button
            type="button"
            class="gesture-table__cell command-button"
            data-list-command
            @click.stop="emit('edit', rule.id)"
          >
            <ActionCommandLabel
              :source="rule"
              :key-display-names="keyDisplayNames"
              :empty-text="getActionLabel?.(rule) || '点击设置'"
            />
          </button>
          <div class="gesture-table__actions">
            <IconActionButton
              icon="delete"
              label="删除规则"
              tone="danger"
              class="gesture-table__remove"
              data-row-action="danger"
              @click="emit('remove', rule.id)"
            />
          </div>
        </div>
      </div>

      <EmptyState
        v-else
        variant="panel"
        class="gesture-table__empty"
        :title="emptyTitle"
        :description="emptyText"
      />
    </div>

    <GestureTrajectoryPreviewDialog
      :open="previewOpen"
      :rule="previewRule"
      :display-name="previewRule ? ruleDisplayName(previewRule) : ''"
      :mouse-trail="mouseTrail"
      @close="closeTrajectoryPreview"
    />
  </div>
</template>

<style scoped lang="scss">
.gesture-table {
  display: flex;
  flex-direction: column;
  gap: 0;
  /* 侧栏展开 + 125%/150% DPI 时内容区可能窄于表格最小宽度，允许横向滚动而不是裁掉操作列。 */
  overflow-x: auto;
  overflow-y: hidden;
  border: var(--wg-list-border-width) solid var(--wg-list-border-color);
  border-radius: var(--wg-list-radius);
  background: var(--wg-list-surface);

  &__body {
    padding: 0;
  }

  &__head,
  &__row {
    margin: 0;
    min-width: var(--wg-list-rule-min-width);
    padding: 0 var(--wg-list-padding-inline);
  }

  &__head,
  &__row {
    display: grid;
    grid-template-columns: var(--wg-list-rule-columns);
    gap: var(--wg-list-column-gap);
    align-items: center;
  }

  &__head {
    text-align: left;
    min-height: var(--wg-list-header-height);
    color: var(--wg-list-header-color);
    font-size: var(--wg-list-header-font-size);
    line-height: var(--wg-list-header-line-height);
    font-weight: var(--wg-list-header-font-weight);
    background: var(--wg-list-header-surface);
    border-bottom: var(--wg-list-border-width) solid var(--wg-list-header-border-color);

    .gesture {
      text-align: center;
    }
  }

  &__head-trajectory {
    padding-inline: 0;
    text-align: center;
  }

  &__head-name,
  &__head-command {
    padding-inline: var(--wg-list-header-padding-inline);
  }

  &__trajectory {
    display: grid;
    place-items: center;
  }

  &__rows {
    display: grid;
    gap: var(--wg-list-row-gap);
  }

  /* List 行：统一行高、hover / focus 状态层、底部 1px 分割线。 */
  &__row {
    min-height: var(--wg-list-row-height);
    padding-block: 0;
    border: 0;
    border-bottom: var(--wg-list-border-width) solid var(--wg-list-row-border-color);
    border-radius: var(--wg-list-row-radius);
    background: var(--wg-list-body-surface);
    transition: background-color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard);

    &:hover {
      background: var(--wg-list-row-hover-surface);
    }

    &:focus-within {
      background: var(--wg-list-row-focus-surface);
    }
  }

  &__row:last-child {
    border-bottom: 0;
  }

  &__cell {
    width: 100%;
    min-height: var(--wg-list-cell-height);
    padding: 0 var(--wg-list-cell-padding-inline);
    border: none;
    border-radius: var(--wg-list-cell-radius);
    background-color: transparent;
  }

  &__cell--name {
    width: 100%;
  }

  &__actions {
    display: flex;
    align-items: center;
    justify-content: flex-end;
  }

  &__empty {
    min-width: var(--wg-list-rule-min-width);
  }
}

.gesture-pattern-button {
  display: flex;
  align-items: center;
  justify-content: center;
  gap: var(--md-sys-spacing-sm);
  min-height: var(--wg-list-cell-height);
  padding: 0 var(--wg-list-cell-padding-inline);
  overflow: hidden;
  border: none;
  appearance: none;
  background: transparent;
  color: inherit;
  text-align: center;
  cursor: pointer;
  transition:
    background-color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard),
    color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard);

  &:hover {
    background: var(--wg-list-row-hover-surface);
  }

  &__keys {
    display: inline-flex;
    align-items: center;
    justify-content: center;
    flex-wrap: wrap;
    gap: var(--wg-keycap-gap);
    min-width: 0;
  }

  &__arrow {
    display: block;
    width: var(--wg-list-arrow-size);
    height: var(--wg-list-arrow-size);
    transform: rotate(var(--gesture-arrow-rotation));
  }

  &__wheel-text {
    font-size: var(--md-sys-typescale-label-small-size);
    font-weight: var(--md-sys-typescale-label-small-weight);
    letter-spacing: 0.02em;
  }

  &__plus {
    color: var(--md-sys-color-on-surface-variant);
    font-size: var(--md-sys-typescale-label-small-size);
    font-weight: var(--md-sys-typescale-label-small-weight);
  }

  &__screen-reader-text {
    position: absolute;
    width: 1px;
    height: 1px;
    margin: -1px;
    overflow: hidden;
    clip: rect(0, 0, 0, 0);
    white-space: nowrap;
  }

  &__empty {
    color: var(--md-sys-color-on-surface-variant);
  }
}

.command-button {
  display: flex;
  align-items: center;
  justify-content: flex-start;
  gap: var(--wg-list-inline-gap);
  overflow: hidden;
  border: none;
  appearance: none;
  background: transparent;
  color: var(--md-sys-color-on-surface);
  text-align: left;
  white-space: normal;
  cursor: pointer;
  transition:
    background-color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard),
    color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard);

  &:hover {
    background: var(--wg-list-row-hover-surface);
  }
}

.gesture-trajectory-thumb {
  display: grid;
  width: var(--wg-list-trajectory-size);
  height: var(--wg-list-trajectory-size);
  padding: 0;
  place-items: center;
  border: 0;
  border-radius: var(--md-sys-shape-corner-small);
  background: transparent;
  color: inherit;
  cursor: pointer;
  transition: background-color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard);

  &:hover {
    background: var(--wg-control-hover-surface);
  }

  &:focus-visible {
    outline: var(--wg-focus-ring-width) solid var(--wg-focus-ring-color);
    outline-offset: var(--wg-focus-ring-offset-inset);
  }

  &--placeholder {
    color: var(--md-sys-color-on-surface-variant);
    cursor: default;
    pointer-events: none;
    user-select: none;
  }
}
</style>
