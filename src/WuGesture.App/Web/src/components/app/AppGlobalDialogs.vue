<script setup>
import { computed } from 'vue'
import BaseDialog from '@/components/dialog/BaseDialog.vue'
import ConfirmDialog from '@/components/dialog/ConfirmDialog.vue'
import HelpDialog from '@/components/dialog/HelpDialog.vue'
import QuickSearchDialog from '@/components/dialog/QuickSearchDialog.vue'
import UpdateDialog from '@/components/dialog/UpdateDialog.vue'
import WelcomeDialog from '@/components/dialog/WelcomeDialog.vue'
import GestureRuleDialog from '@/components/gesture/GestureRuleDialog.vue'
import ProgramPickerDialog from '@/components/scope/ProgramPickerDialog.vue'
import ScopeCreateDialog from '@/components/scope/ScopeCreateDialog.vue'
import AppIcon from '@/components/ui/AppIcon.vue'
import { useGestureEditorContext } from '@/gestureEditor/context/gestureEditorContext'
import { useGestureEditorOverlayStore } from '@/gestureEditor/stores/useGestureEditorOverlayStore'

const props = defineProps({
  quickSearch: { type: Object, required: true },
  helpOpen: { type: Boolean, default: false },
  welcomeOpen: { type: Boolean, default: false },
  showExistingProgramOption: { type: Boolean, default: false },
  existingProgramPickerOpen: { type: Boolean, default: false },
  existingPrograms: { type: Array, default: () => [] },
  existingProgramDisabledNames: { type: Array, default: () => [] },
  existingProgramDisabledLabel: { type: String, default: '已添加' },
  categoryDraft: { type: String, default: '' },
  categoryDialogOpen: { type: Boolean, default: false },
  categoryRenameDraft: { type: String, default: '' },
  categoryRenameDialogOpen: { type: Boolean, default: false },
  appRenameDraft: { type: String, default: '' },
  appRenameDialogOpen: { type: Boolean, default: false }
})

const emit = defineEmits([
  'close-application-picker',
  'open-existing-program-picker',
  'close-existing-program-picker',
  'select-existing-program',
  'complete-welcome',
  'close-help',
  'replay-welcome',
  'close-category-dialog',
  'confirm-category',
  'close-category-rename-dialog',
  'confirm-category-rename',
  'close-app-rename-dialog',
  'confirm-app-rename',
  'update:category-draft',
  'update:category-rename-draft',
  'update:app-rename-draft'
])

// 两个 store 都只做状态读取和转发，重复调用不会产生独立实例，上下文状态本身是模块级单例。
const editor = useGestureEditorContext()
const overlay = useGestureEditorOverlayStore()

const applicationPickerTitle = computed(() =>
  overlay.applicationPickerTarget === 'exclusion'
    ? '添加排除项'
    : overlay.applicationPickerTarget === 'program'
      ? '选择文件或程序'
      : '添加程序'
)
const pendingActionRemovalMessage = computed(() => {
  const pending = overlay.pendingActionRemoval

  if (!pending) {
    return ''
  }

  return `手势已删除，动作「${pending.actionName || '该动作'}」已没有其它引用，是否一并从动作库删除？`
})

const categoryDraftModel = computed({
  get: () => props.categoryDraft,
  set: value => emit('update:category-draft', value)
})
const categoryRenameDraftModel = computed({
  get: () => props.categoryRenameDraft,
  set: value => emit('update:category-rename-draft', value)
})
const appRenameDraftModel = computed({
  get: () => props.appRenameDraft,
  set: value => emit('update:app-rename-draft', value)
})
</script>

<template>
  <BaseDialog
    :open="overlay.applicationPickerOpen"
    :title="applicationPickerTitle"
    title-id="application-picker-title"
    :show-close="true"
    :show-actions="false"
    backdrop-class="application-picker-backdrop"
    @close="emit('close-application-picker')"
  >
    <div class="picker-options">
      <button
        type="button"
        class="picker-option"
        @pointerdown.prevent="overlay.pickApplicationWindow()"
        @click.prevent
      >
        <AppIcon
          name="crosshair"
          class="picker-option__icon"
          aria-hidden="true"
        />
        <span class="picker-option__text">
          <strong>拖动选择窗口</strong>
          <span>拖动鼠标到目标窗口后松开</span>
        </span>
      </button>

      <button
        type="button"
        class="picker-option"
        @click="overlay.selectApplication()"
      >
        <AppIcon
          name="folder"
          class="picker-option__icon"
          aria-hidden="true"
        />
        <span class="picker-option__text">
          <strong>浏览文件或程序</strong>
          <span>使用文件资源管理器选择</span>
        </span>
      </button>

      <button
        v-if="showExistingProgramOption"
        type="button"
        class="picker-option picker-option--nav"
        @click="emit('open-existing-program-picker')"
      >
        <AppIcon
          name="app-window"
          class="picker-option__icon"
          aria-hidden="true"
        />
        <span class="picker-option__text">
          <strong>选择已有程序</strong>
          <span>从已添加的程序中快速选择</span>
        </span>
        <AppIcon
          name="chevron-right"
          class="picker-option__chevron"
          aria-hidden="true"
        />
      </button>
    </div>
  </BaseDialog>

  <ProgramPickerDialog
    :open="existingProgramPickerOpen"
    :programs="existingPrograms"
    :disabled-names="existingProgramDisabledNames"
    :disabled-label="existingProgramDisabledLabel"
    @close="emit('close-existing-program-picker')"
    @select="program => emit('select-existing-program', program)"
  />

  <ConfirmDialog
    :open="Boolean(overlay.pendingActionRemoval)"
    title="从动作库删除动作？"
    :message="pendingActionRemovalMessage"
    confirm-text="删除动作"
    cancel-text="保留"
    tone="danger"
    @close="overlay.dismissPendingActionRemoval"
    @confirm="overlay.confirmPendingActionRemoval"
  />

  <WelcomeDialog
    :open="welcomeOpen"
    @complete="emit('complete-welcome')"
  />

  <HelpDialog
    :open="helpOpen"
    @close="emit('close-help')"
    @replay="emit('replay-welcome')"
  />

  <GestureRuleDialog
    :open="overlay.gestureEditorOpen"
    :draft="overlay.gestureDraft"
    :message="overlay.gestureRecognitionMessage"
    :is-recording-gesture="overlay.gestureRecordingActive"
    :key-display-names="editor.keyDisplayNames"
    :actions="editor.state.actions"
    :action-usage-count="editor.getActionUsageCount(overlay.gestureDraft.actionId)"
    @close="overlay.closeGestureEditor"
    @persist="overlay.persistGestureEditor"
    @record="overlay.startGestureRecording"
  />

  <QuickSearchDialog
    :open="quickSearch.isOpen"
    :items="quickSearch.searchItems"
    @close="quickSearch.close"
    @select="quickSearch.select"
  />

  <ScopeCreateDialog
    v-model="categoryDraftModel"
    :open="categoryDialogOpen"
    title="新增分类"
    description="输入一个分类名称，创建后会出现在左侧菜单。"
    label="分类名称"
    placeholder="例如：浏览器"
    @close="emit('close-category-dialog')"
    @confirm="emit('confirm-category')"
  />

  <ScopeCreateDialog
    v-model="categoryRenameDraftModel"
    :open="categoryRenameDialogOpen"
    title="重命名分类"
    description="输入新的分类名称，失焦或按回车后保存。"
    label="分类名称"
    placeholder="输入分类名称"
    @close="emit('close-category-rename-dialog')"
    @confirm="emit('confirm-category-rename')"
  />

  <ScopeCreateDialog
    v-model="appRenameDraftModel"
    :open="appRenameDialogOpen"
    title="重命名程序"
    description="输入新的程序名称，失焦或按回车后保存。"
    label="程序名称"
    placeholder="输入程序名称"
    @close="emit('close-app-rename-dialog')"
    @confirm="emit('confirm-app-rename')"
  />

  <UpdateDialog
    :open="editor.state.updateDialogOpen"
    :status="editor.state.updateStatus"
    :info="editor.state.updateInfo"
    :progress="editor.state.updateProgress"
    :phase="editor.state.updatePhase"
    :error="editor.state.updateError"
    @close="editor.dismissUpdate()"
    @update="editor.startUpdate()"
    @cancel="editor.cancelUpdate()"
    @retry="editor.retryUpdate()"
    @open-release-page="editor.openReleasePage()"
  />
</template>

<style scoped lang="scss">
.picker-options {
  display: grid;
  gap: var(--wg-dialog-option-gap);
}

.picker-option {
  display: flex;
  align-items: center;
  gap: var(--md-sys-spacing-md);
  width: 100%;
  min-height: var(--wg-dialog-option-min-height);
  padding: var(--wg-dialog-option-padding-block) var(--wg-dialog-option-padding-inline);
  text-align: left;
  border: 0;
  border-radius: var(--wg-dialog-option-radius);
  background: var(--wg-dialog-option-surface);
  color: var(--md-sys-color-on-surface);
  transition: background-color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard);

  &:hover {
    background: var(--wg-dialog-option-hover-surface);
  }

  &:active {
    /* MD3 pressed 10%：在实色 hover 表面上叠加等值淡色。 */
    background: color-mix(in srgb, var(--md-sys-color-on-surface) 10%, var(--wg-dialog-option-hover-surface));
  }

  &:focus-visible {
    outline: var(--wg-focus-ring-width) solid var(--wg-focus-ring-color);
    outline-offset: var(--wg-focus-ring-offset);
  }

  &__icon {
    flex: 0 0 auto;
    width: var(--wg-icon-size-lg);
    height: var(--wg-icon-size-lg);
    color: var(--md-sys-color-primary);
  }

  &__text {
    display: grid;
    gap: var(--md-sys-spacing-xs);
    min-width: 0;
  }

  &__text > span {
    color: var(--md-sys-color-on-surface-variant);
    font-size: var(--md-sys-typescale-body-medium-size);
    line-height: var(--md-sys-typescale-body-medium-line-height);
  }

  &__chevron {
    flex: 0 0 auto;
    width: var(--wg-icon-size-md);
    height: var(--wg-icon-size-md);
    margin-left: auto;
    color: var(--md-sys-color-on-surface-variant);
  }
}
</style>
