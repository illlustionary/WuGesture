<script setup>
import { computed, ref } from 'vue'
import ConfirmDialog from '@/components/dialog/ConfirmDialog.vue'
import AppShell from '@/components/layout/AppShell.vue'
import { useGestureEditorContext } from '@/gestureEditor/context/gestureEditorContext'
import AppBehaviorSettings from '@/pages/settings/components/AppBehaviorSettings.vue'
import BrightnessDiagnosticCard from '@/pages/settings/components/BrightnessDiagnosticCard.vue'
import ConfigManagement from '@/pages/settings/components/ConfigManagement.vue'
import GestureHintSettings from '@/pages/settings/components/GestureHintSettings.vue'
import GestureSensitivitySettings from '@/pages/settings/components/GestureSensitivitySettings.vue'
import LevelOsdSettings from '@/pages/settings/components/LevelOsdSettings.vue'
import MouseTrailSettings from '@/pages/settings/components/MouseTrailSettings.vue'
import SidebarSettings from '@/pages/settings/components/SidebarSettings.vue'
import WebDavSettings from '@/pages/settings/components/WebDavSettings.vue'
import { useUiSettingsDraft } from '@/pages/settings/composables/useUiSettingsDraft'

const props = defineProps({
  section: { type: String, default: 'mouse-trail' }
})

const SECTION_TITLES = {
  backup: '备份&恢复',
  'mouse-trail': '轨迹线',
  'gesture-hint': '手势提示',
  'level-osd': '音量&亮度提示',
  sensitivity: '手势灵敏度',
  'app-behavior': '应用行为',
  sidebar: '侧栏'
}
const pageTitle = computed(() => SECTION_TITLES[props.section] ?? '设置')

const settingsStore = useGestureEditorContext()
const {
  draft,
  trailPreviewStyle,
  hintPreviewStyle,
  levelOsdPreviewStyle,
  queuePersistDraft,
  flushPersistDraft,
  discardPendingPersist,
  resetSettings: resetDraftSettings
} = useUiSettingsDraft(settingsStore)
const webDavDraftSignature = computed(() => settingsStore.getWebDavSignature(draft.webDav))
const webDavReady = computed(
  () => Boolean(draft.webDav.address) && settingsStore.state.webDavTestedSignature === webDavDraftSignature.value
)
const restoreConfirmOpen = ref(false)
const resetConfirmOpen = ref(false)

function exportConfig() {
  flushPersistDraft()
  settingsStore.exportConfigToLocal()
}

function importConfig() {
  discardPendingPersist()
  settingsStore.importConfigFromLocal()
}

function resetSettings() {
  resetDraftSettings()
  resetConfirmOpen.value = false
}

function saveToWebDav() {
  flushPersistDraft()
  settingsStore.saveConfigToWebDav()
}

function requestRestoreFromWebDav() {
  restoreConfirmOpen.value = true
}

function restoreFromWebDav() {
  flushPersistDraft()
  settingsStore.restoreConfigFromWebDav()
  restoreConfirmOpen.value = false
}

function testWebDav() {
  flushPersistDraft()
  settingsStore.testWebDavConnection()
}

const overlayPositioningTarget = computed(() => {
  const positioning = settingsStore.state.overlayPositioning
  return positioning && (positioning.phase === 'started' || positioning.phase === 'moved') ? positioning.target : ''
})

function positionOverlay(target) {
  if (overlayPositioningTarget.value === target) {
    settingsStore.stopOverlayPositioning()
    return
  }

  // 先落盘当前草稿，宿主开始拖拽时使用最新偏移作为起点。
  flushPersistDraft()
  settingsStore.startOverlayPositioning(target)
}

function previewLevelOsd(kind) {
  flushPersistDraft()
  settingsStore.previewLevelOsd(kind)
}

function diagnoseBrightness() {
  settingsStore.diagnoseBrightness()
}
</script>

<template>
  <AppShell
    :title="pageTitle"
    layout-class="page-shell__grid--single page-shell__grid--settings"
  >
    <template #right>
      <section class="page-stack">
        <template v-if="props.section === 'backup'">
          <ConfigManagement
            @export="exportConfig"
            @import="importConfig"
            @reset="resetConfirmOpen = true"
          />
          <WebDavSettings
            :draft="draft"
            :ready="webDavReady"
            :test-state="settingsStore.state.webDavTestState"
            :operation="settingsStore.state.webDavOperation"
            @queue-persist="queuePersistDraft"
            @flush-persist="flushPersistDraft"
            @test="testWebDav"
            @restore="requestRestoreFromWebDav"
            @save="saveToWebDav"
          />
        </template>
        <MouseTrailSettings
          v-else-if="props.section === 'mouse-trail'"
          :draft="draft"
          :preview-style="trailPreviewStyle"
          @queue-persist="queuePersistDraft"
          @flush-persist="flushPersistDraft"
        />
        <LevelOsdSettings
          v-else-if="props.section === 'level-osd'"
          :draft="draft"
          :preview-style="levelOsdPreviewStyle"
          :positioning-target="overlayPositioningTarget"
          @queue-persist="queuePersistDraft"
          @flush-persist="flushPersistDraft"
          @preview="previewLevelOsd"
          @position="positionOverlay"
        />
        <BrightnessDiagnosticCard
          v-if="props.section === 'level-osd'"
          :diagnostics="settingsStore.state.brightnessDiagnostics"
          :diagnosing="settingsStore.state.brightnessDiagnosing"
          @diagnose="diagnoseBrightness"
        />
        <GestureHintSettings
          v-else-if="props.section === 'gesture-hint'"
          :draft="draft"
          :preview-style="hintPreviewStyle"
          :positioning-target="overlayPositioningTarget"
          @queue-persist="queuePersistDraft"
          @flush-persist="flushPersistDraft"
          @position="positionOverlay"
        />
        <GestureSensitivitySettings
          v-else-if="props.section === 'sensitivity'"
          :draft="draft"
          @queue-persist="queuePersistDraft"
          @flush-persist="flushPersistDraft"
        />
        <AppBehaviorSettings
          v-else-if="props.section === 'app-behavior'"
          :draft="draft"
          @queue-persist="queuePersistDraft"
          @flush-persist="flushPersistDraft"
          class="app-behavior-card"
        />
        <SidebarSettings
          v-else-if="props.section === 'sidebar'"
          :draft="draft"
          @queue-persist="queuePersistDraft"
          @flush-persist="flushPersistDraft"
        />
      </section>
    </template>
  </AppShell>
  <ConfirmDialog
    :open="restoreConfirmOpen"
    title="从 WebDAV 恢复配置"
    message="这会使用 WebDAV 中的备份覆盖本地配置，当前本地更改将丢失。"
    confirm-text="确认恢复"
    cancel-text="取消"
    tone="danger"
    @close="restoreConfirmOpen = false"
    @confirm="restoreFromWebDav"
  />
  <ConfirmDialog
    :open="resetConfirmOpen"
    title="恢复默认设置"
    message="这会恢复轨迹线、底部提示窗、应用行为、排除项、WebDAV 和更新设置。手势规则、分类、程序和边缘操作不会改变。"
    confirm-text="恢复默认"
    cancel-text="取消"
    tone="danger"
    @close="resetConfirmOpen = false"
    @confirm="resetSettings"
  />
</template>

<style lang="scss">
:deep(.settings-color) {
  width: 100%;
  min-height: var(--wg-field-height);
  padding: 4px;
  border: 1px solid var(--wg-field-border-color);
  border-radius: var(--wg-field-radius);
  background: var(--wg-field-surface);
}
</style>
