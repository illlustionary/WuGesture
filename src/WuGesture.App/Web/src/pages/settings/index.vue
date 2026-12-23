<script setup>
import { computed, ref, watch } from 'vue'
import ConfirmDialog from '@/components/dialog/ConfirmDialog.vue'
import AppShell from '@/components/layout/AppShell.vue'
import { useGestureEditorContext } from '@/gestureEditor/context/gestureEditorContext'
import { useGestureExtensionsStore } from '@/gestureEditor/stores/useGestureExtensionsStore'
import AppBehaviorSettings from '@/pages/settings/components/AppBehaviorSettings.vue'
import BrightnessDiagnosticCard from '@/pages/settings/components/BrightnessDiagnosticCard.vue'
import ConfigManagement from '@/pages/settings/components/ConfigManagement.vue'
import ExtensionsSettings from '@/pages/settings/components/ExtensionsSettings.vue'
import GestureHintSettings from '@/pages/settings/components/GestureHintSettings.vue'
import GestureSensitivitySettings from '@/pages/settings/components/GestureSensitivitySettings.vue'
import LevelOsdSettings from '@/pages/settings/components/LevelOsdSettings.vue'
import MouseTrailSettings from '@/pages/settings/components/MouseTrailSettings.vue'
import PortableModeSettings from '@/pages/settings/components/PortableModeSettings.vue'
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
  'app-behavior': '应用行为',
  sidebar: '侧栏',
  extensions: '扩展'
}
const pageTitle = computed(() => SECTION_TITLES[props.section] ?? '设置')

const settingsStore = useGestureEditorContext()
const extensionsStore = useGestureExtensionsStore()

watch(
  () => props.section,
  section => {
    if (section === 'extensions') {
      extensionsStore.requestExtensions()
      extensionsStore.requestExtensionCatalog()
    }
  },
  { immediate: true }
)
const {
  draft,
  trailPreviewStyle,
  hintPreviewStyle,
  volumePreviewStyle,
  brightnessPreviewStyle,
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
const portableConfirmOpen = ref(false)
const pendingPortableMode = ref(false)
const portableConfirmMessage = computed(() =>
  pendingPortableMode.value
    ? '将把设置文件 wugesture.settings.json（包含配置与窗口位置/大小）迁移到程序目录根目录，并重启 WuGesture 以生效。日志、WebView2 缓存、更新缓存等仍保留在用户目录。'
    : '将把程序目录根目录的 wugesture.settings.json 迁回默认数据目录（%AppData%\\WuGesture），然后重启 WuGesture。'
)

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

/**
 * 打开全屏外观编辑器：先落盘设置页尚未提交的草稿并丢弃本地保护窗口，
 * 让编辑器基于最新配置开始，保存后设置页草稿也会正常同步回来。
 */
function openOverlayAppearanceEditor(target) {
  flushPersistDraft()
  discardPendingPersist()
  settingsStore.openOverlayAppearanceEditor(target)
}

function diagnoseBrightness() {
  settingsStore.diagnoseBrightness()
}

function requestPortableSwitch(enabled) {
  pendingPortableMode.value = Boolean(enabled)
  portableConfirmOpen.value = true
}

function confirmPortableSwitch() {
  portableConfirmOpen.value = false
  settingsStore.setPortableMode(pendingPortableMode.value)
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
          <PortableModeSettings
            :is-portable="settingsStore.state.isPortable"
            :data-directory="settingsStore.state.dataDirectory"
            @open-data-folder="settingsStore.openDataFolder()"
            @request-switch="requestPortableSwitch"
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
          :volume-preview-style="volumePreviewStyle"
          :brightness-preview-style="brightnessPreviewStyle"
          :positioning-target="overlayPositioningTarget"
          @queue-persist="queuePersistDraft"
          @flush-persist="flushPersistDraft"
          @position="positionOverlay"
          @customize="openOverlayAppearanceEditor('volume')"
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
          @customize="openOverlayAppearanceEditor('gestureHint')"
        />
        <template v-else-if="props.section === 'app-behavior'">
          <GestureSensitivitySettings
            :draft="draft"
            @queue-persist="queuePersistDraft"
            @flush-persist="flushPersistDraft"
          />
          <AppBehaviorSettings
            :draft="draft"
            @queue-persist="queuePersistDraft"
            @flush-persist="flushPersistDraft"
            class="app-behavior-card"
          />
        </template>
        <SidebarSettings
          v-else-if="props.section === 'sidebar'"
          :draft="draft"
          @queue-persist="queuePersistDraft"
          @flush-persist="flushPersistDraft"
        />
        <ExtensionsSettings
          v-else-if="props.section === 'extensions'"
          :extensions="extensionsStore.extensions"
          :extensions-directory="extensionsStore.extensionsDirectory"
          :extensions-loaded="extensionsStore.extensionsLoaded"
          :pending-action="extensionsStore.pendingAction"
          :pending-toggle="extensionsStore.pendingToggle"
          :action-result="extensionsStore.actionResult"
          :catalog="extensionsStore.extensionCatalog"
          :catalog-loaded="extensionsStore.extensionCatalogLoaded"
          :catalog-loading="extensionsStore.extensionCatalogLoading"
          :catalog-error="extensionsStore.extensionCatalogError"
          :pending-operation="extensionsStore.pendingOperation"
          :pending-reload="extensionsStore.pendingReload"
          :operation-result="extensionsStore.operationResult"
          @reload="extensionsStore.reloadExtensions()"
          @open-folder="extensionId => extensionsStore.openExtensionsFolder(extensionId)"
          @toggle="(extensionId, enabled) => extensionsStore.setExtensionEnabled(extensionId, enabled)"
          @invoke="(extensionId, actionId) => extensionsStore.invokeExtensionAction(extensionId, actionId)"
          @dismiss-result="extensionsStore.clearExtensionActionResult()"
          @request-catalog="extensionsStore.requestExtensionCatalog()"
          @install="extensionId => extensionsStore.installExtension(extensionId)"
          @uninstall="extensionId => extensionsStore.uninstallExtension(extensionId)"
          @update="extensionId => extensionsStore.updateExtension(extensionId)"
          @dismiss-operation-result="extensionsStore.clearExtensionOperationResult()"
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
    message="这会恢复轨迹线、底部提示窗、手势灵敏度、应用行为、排除项、WebDAV 和更新设置。手势规则、分类、程序和边缘操作不会改变。"
    confirm-text="恢复默认"
    cancel-text="取消"
    tone="danger"
    @close="resetConfirmOpen = false"
    @confirm="resetSettings"
  />
  <ConfirmDialog
    :open="portableConfirmOpen"
    title="切换便携模式"
    :message="portableConfirmMessage"
    confirm-text="切换并重启"
    cancel-text="取消"
    tone="primary"
    @close="portableConfirmOpen = false"
    @confirm="confirmPortableSwitch"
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
