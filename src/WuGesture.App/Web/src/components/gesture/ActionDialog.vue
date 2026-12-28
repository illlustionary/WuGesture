<script setup>
import { computed } from 'vue'
import BaseDialog from '@/components/dialog/BaseDialog.vue'
import AppButton from '@/components/ui/AppButton.vue'
import AppIcon from '@/components/ui/AppIcon.vue'
import GestureRuleCommandFields from '@/components/gesture/rule-dialog/fields/GestureRuleCommandFields.vue'
import GestureRuleField from '@/components/gesture/rule-dialog/fields/GestureRuleField.vue'
import GestureRuleProgramFields from '@/components/gesture/rule-dialog/fields/GestureRuleProgramFields.vue'
import { ACTION_TYPES } from '@/constants/gestureEditorOptions'
import { useGestureEditorContext } from '@/gestureEditor/context/gestureEditorContext'
import { useGestureEditorNavigation } from '@/gestureEditor/modules/useGestureEditorNavigation'
import {
  findExtension,
  formatExtensionActionLabel,
  getExtensionDisplayName,
  getExtensionUnavailableReason
} from '@/utils/extensions'
import { normalizeActionType } from '@/utils/normalizers'

const props = defineProps({
  open: { type: Boolean, required: true },
  draft: { type: Object, required: true },
  keyDisplayNames: { type: Object, default: () => ({}) },
  windowOperations: { type: Array, default: () => [] },
  volumeOperations: { type: Array, default: () => [] },
  brightnessOperations: { type: Array, default: () => [] },
  usageCount: { type: Number, default: 0 },
  isRecordingHotkey: { type: Function, default: null }
})

const emit = defineEmits(['close', 'save', 'record-hotkey', 'select-program', 'open-application-folder'])

const editor = useGestureEditorContext()
const navigation = useGestureEditorNavigation()

const title = computed(() => (props.draft.id ? '编辑动作' : '新增动作'))
const isExtensionAction = computed(() => normalizeActionType(props.draft.actionType) === ACTION_TYPES.extension)
const extensionSource = computed(() =>
  isExtensionAction.value ? findExtension(editor.state.extensions, props.draft.extensionId) : null
)
const extensionAction = computed(
  () =>
    extensionSource.value?.actions?.find(action => action.id === String(props.draft.extensionActionId ?? '').trim()) ??
    null
)
const extensionSourceTitle = computed(() => {
  if (extensionSource.value) {
    return getExtensionDisplayName(extensionSource.value)
  }

  return String(props.draft.extensionId ?? '').trim() || '未知扩展'
})
const extensionSourceDetail = computed(() => {
  if (extensionSource.value) {
    const version = String(extensionSource.value.version ?? '').trim()
    return version ? `${extensionSource.value.id} · v${version}` : extensionSource.value.id
  }

  return `扩展标识：${String(props.draft.extensionId ?? '').trim() || '未指定'}`
})
const extensionActionTitle = computed(
  () =>
    extensionAction.value?.displayName ||
    String(props.draft.name ?? '').trim() ||
    formatExtensionActionLabel(props.draft.extensionId, props.draft.extensionActionId)
)
const extensionActionDescription = computed(() => extensionAction.value?.description || '')
const extensionNotice = computed(() => {
  if (extensionSource.value) {
    return getExtensionUnavailableReason(extensionSource.value)
  }

  return '未找到该扩展，可能已被移除或尚未加载。'
})

function openExtensionsSettings() {
  navigation.navigateToExtensions()
  emit('close')
}
</script>

<template>
  <BaseDialog
    :open="open"
    :title="title"
    description="动作库中的命令可以被任意手势或边缘操作复用。"
    title-id="action-dialog-title"
    :show-close="true"
    confirm-text="保存"
    panel-class="action-dialog"
    @close="emit('close')"
    @confirm="emit('save')"
  >
    <div class="action-dialog__form">
      <GestureRuleField
        label="名称"
        note="留空则根据命令自动生成，例如“亮度+2”、“快捷键：Alt + Up”。"
      >
        <input
          v-model.trim="draft.name"
          class="scope-input"
          placeholder="留空自动生成"
        />
        <span
          v-if="usageCount > 0"
          class="action-dialog__hint"
          >{{
            isExtensionAction
              ? `该动作已被 ${usageCount} 处引用，保存后所有引用都会使用新的名称。`
              : `该动作已被 ${usageCount} 处引用，保存后所有引用都会使用新的命令。`
          }}</span
        >
      </GestureRuleField>

      <div
        v-if="isExtensionAction"
        class="action-dialog__extension"
      >
        <GestureRuleField label="来源扩展">
          <div class="action-dialog__readonly">
            <span class="action-dialog__readonly-title">{{ extensionSourceTitle }}</span>
            <span class="action-dialog__readonly-detail">{{ extensionSourceDetail }}</span>
          </div>
        </GestureRuleField>

        <GestureRuleField label="扩展动作">
          <div class="action-dialog__readonly">
            <span class="action-dialog__readonly-title">{{ extensionActionTitle }}</span>
            <span
              v-if="extensionActionDescription"
              class="action-dialog__readonly-detail"
              >{{ extensionActionDescription }}</span
            >
          </div>
        </GestureRuleField>

        <p
          v-if="extensionNotice"
          class="action-dialog__notice"
          role="status"
        >
          {{ extensionNotice }}
        </p>

        <div>
          <AppButton
            variant="outlined"
            @click="openExtensionsSettings"
          >
            <template #leading>
              <AppIcon name="briefcase" />
            </template>
            前往扩展设置
          </AppButton>
        </div>
      </div>

      <template v-else>
        <GestureRuleProgramFields
          v-if="draft.actionType === ACTION_TYPES.program"
          :draft="draft"
          :show-picker="false"
          :show-arguments="false"
          @open-application-folder="emit('open-application-folder', $event)"
        />

        <GestureRuleCommandFields
          :draft="draft"
          :is-recording-hotkey="isRecordingHotkey?.(draft)"
          :key-display-names="keyDisplayNames"
          :window-operations="windowOperations"
          :volume-operations="volumeOperations"
          :brightness-operations="brightnessOperations"
          @record-hotkey="emit('record-hotkey', draft)"
        />

        <GestureRuleProgramFields
          v-if="draft.actionType === ACTION_TYPES.program"
          :draft="draft"
          :show-program="false"
          :show-picker="true"
          :show-arguments="false"
          @select-program="emit('select-program')"
        />

        <GestureRuleProgramFields
          v-if="draft.actionType === ACTION_TYPES.program"
          :draft="draft"
          :show-program="false"
          :show-picker="false"
          :show-arguments="true"
        />
      </template>
    </div>
  </BaseDialog>
</template>

<style scoped lang="scss">
:deep(.action-dialog) {
  width: min(720px, calc(100vw - 36px));
}

.action-dialog__form {
  display: grid;
  gap: var(--md-sys-spacing-lg);
}

.action-dialog__hint {
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-body-small-size);
  line-height: var(--md-sys-typescale-body-small-line-height);
  font-weight: var(--md-sys-typescale-body-small-weight);
}

.action-dialog__extension {
  display: grid;
  gap: var(--md-sys-spacing-lg);
}

.action-dialog__readonly {
  display: grid;
  gap: 2px;
  padding: var(--md-sys-spacing-sm) var(--md-sys-spacing-md);
  border-radius: var(--md-sys-shape-corner-small);
  background: var(--md-sys-color-surface-container-high);
}

.action-dialog__readonly-title {
  color: var(--md-sys-color-on-surface);
  font-size: var(--md-sys-typescale-body-medium-size);
  line-height: var(--md-sys-typescale-body-medium-line-height);
  font-weight: var(--md-sys-typescale-label-large-weight);
}

.action-dialog__readonly-detail {
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-body-small-size);
  line-height: var(--md-sys-typescale-body-small-line-height);
}

.action-dialog__notice {
  margin: 0;
  color: var(--md-sys-color-warning);
  font-size: var(--md-sys-typescale-body-small-size);
  line-height: var(--md-sys-typescale-body-small-line-height);
}
</style>
