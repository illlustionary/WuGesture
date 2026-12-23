<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import BaseDialog from '@/components/dialog/BaseDialog.vue'
import ConfirmDialog from '@/components/dialog/ConfirmDialog.vue'
import ToggleCheckbox from '@/components/form/ToggleCheckbox.vue'
import AppButton from '@/components/ui/AppButton.vue'
import AppIcon from '@/components/ui/AppIcon.vue'
import EmptyState from '@/components/ui/EmptyState.vue'
import SettingsSectionCard from './SettingsSectionCard.vue'
import {
  findCatalogEntry,
  getBrowsableExtensions,
  getExtensionDisplayName,
  getExtensionStatusLabel,
  getExtensionStatusTone,
  getExtensionUnavailableReason,
  getVisibleExtensionKeywords,
  isExtensionActionAvailable,
  type ExtensionActionResultView,
  type ExtensionCatalogEntry,
  type ExtensionOperationResultView,
  type ExtensionSnapshot
} from '@/utils/extensions'
import type { PendingExtensionOperation } from '@/gestureEditor/modules/useGestureExtensions'
import {
  createExtensionsToolbarActions,
  createExtensionUninstallConfirm,
  getInstallButtonState,
  getUninstallButtonState,
  normalizeExtensionSettingsTab,
  resolveExtensionSettingsDetail,
  type ExtensionSettingsTab
} from './extensionsSettingsModel'

interface PendingExtensionActionProp {
  extensionId: string
  actionId: string
}

interface PendingExtensionToggleProp {
  extensionId: string
  enabled: boolean
}

const props = withDefaults(
  defineProps<{
    extensions?: ExtensionSnapshot[]
    extensionsDirectory?: string
    extensionsLoaded?: boolean
    pendingAction?: PendingExtensionActionProp | null
    pendingToggle?: PendingExtensionToggleProp | null
    actionResult?: ExtensionActionResultView | null
    catalog?: ExtensionCatalogEntry[]
    catalogLoaded?: boolean
    catalogError?: string | null
    catalogLoading?: boolean
    pendingOperation?: PendingExtensionOperation | null
    pendingReload?: boolean
    operationResult?: ExtensionOperationResultView | null
    /** 可选：初始打开的标签页（默认已安装），用于调试与测试渲染可浏览列表。 */
    initialTab?: ExtensionSettingsTab
    /** 可选：初始选中的扩展 id（已安装或可浏览条目），用于调试与测试渲染详情页。 */
    initialSelectedId?: string | null
    /** 可选：初始展开卸载确认区（配合 initialSelectedId），用于测试确认区渲染。 */
    initialUninstallConfirm?: boolean
  }>(),
  {
    extensions: () => [],
    extensionsDirectory: '',
    extensionsLoaded: false,
    pendingAction: null,
    pendingToggle: null,
    actionResult: null,
    catalog: () => [],
    catalogLoaded: false,
    catalogError: null,
    catalogLoading: false,
    pendingOperation: null,
    pendingReload: false,
    operationResult: null,
    initialTab: 'installed',
    initialSelectedId: null,
    initialUninstallConfirm: false
  }
)

const emit = defineEmits<{
  reload: []
  'open-folder': []
  toggle: [extensionId: string, enabled: boolean]
  invoke: [extensionId: string, actionId: string]
  'dismiss-result': []
  'request-catalog': []
  install: [extensionId: string]
  uninstall: [extensionId: string]
  'dismiss-operation-result': []
}>()

// 两级结构：列表页（已安装 / 可浏览）与详情页共用同一份本地视图状态；SSR 初始渲染始终是列表页（除非显式传入 initialSelectedId）。
const activeTab = ref<ExtensionSettingsTab>(normalizeExtensionSettingsTab(props.initialTab))
const initialSelected = String(props.initialSelectedId ?? '').trim()
const selectedId = ref<string | null>(initialSelected || null)

const installedExtensions = computed<ExtensionSnapshot[]>(() => props.extensions ?? [])
const extensionsDirectory = computed(() => String(props.extensionsDirectory ?? '').trim())
const catalogEntries = computed<ExtensionCatalogEntry[]>(() => props.catalog ?? [])
const browsableExtensions = computed<ExtensionCatalogEntry[]>(() =>
  getBrowsableExtensions(catalogEntries.value, installedExtensions.value)
)
const installedCount = computed(() => installedExtensions.value.length)
const browsableCount = computed(() => browsableExtensions.value.length)

const detail = computed(() =>
  resolveExtensionSettingsDetail(selectedId.value, installedExtensions.value, catalogEntries.value)
)
const detailExtension = computed<ExtensionSnapshot | null>(() =>
  detail.value?.kind === 'installed' ? detail.value.extension : null
)
const detailCatalogEntry = computed<ExtensionCatalogEntry | null>(() =>
  detail.value?.kind === 'catalog' ? detail.value.entry : null
)
const detailHomepage = computed<string | null>(() => {
  const raw = detailExtension.value
    ? findCatalogEntry(catalogEntries.value, detailExtension.value.id)?.homepage
    : detailCatalogEntry.value?.homepage
  const text = String(raw ?? '').trim()
  return text || null
})

const showBrowseList = computed(() => browsableCount.value > 0)
const showCatalogError = computed(() => !showBrowseList.value && Boolean(props.catalogError))
const showCatalogLoading = computed(
  () => !showBrowseList.value && !showCatalogError.value && (Boolean(props.catalogLoading) || !props.catalogLoaded)
)
const showCatalogEmpty = computed(() => !showBrowseList.value && !showCatalogError.value && !showCatalogLoading.value)

const uninstallButton = computed(() => getUninstallButtonState(props.pendingOperation, detailExtension.value?.id ?? ''))
const uninstallConfirm = createExtensionUninstallConfirm({
  initialConfirmId: props.initialUninstallConfirm && initialSelected ? initialSelected : null,
  getExtension: () => detailExtension.value,
  isPendingOperation: () => Boolean(props.pendingOperation),
  isPendingUninstall: () => uninstallButton.value.pending,
  emitUninstall: extensionId => emit('uninstall', extensionId)
})
const uninstallConfirmOpen = uninstallConfirm.open
const uninstallConfirmMessage = uninstallConfirm.message
const uninstallConfirmText = computed(() => (uninstallButton.value.pending ? '卸载中…' : '确认卸载'))
const toolbarActions = createExtensionsToolbarActions({
  hasDirectory: () => Boolean(extensionsDirectory.value),
  isReloading: () => Boolean(props.pendingReload),
  emitReload: () => emit('reload'),
  emitOpenFolder: () => emit('open-folder')
})

// 选中项从列表消失（例如卸载成功）时自动回到列表；已安装项被卸载后即使索引里还有同 id 条目也回到列表。
watch(detail, (current, previous) => {
  if (!current || (previous?.kind === 'installed' && current.kind === 'catalog')) {
    closeDetail()
  } else if (previous && current && previous.kind !== current.kind) {
    uninstallConfirm.reset()
  }
})

watch(selectedId, () => {
  uninstallConfirm.reset()
})

const emptyDescription = computed(() => {
  const directory = extensionsDirectory.value
  if (!directory) {
    return '浏览器预览中无法读取扩展目录，请在 WuGesture 桌面应用中管理扩展。'
  }

  return `将扩展文件夹放入 ${directory} 后点击「重载」即可生效。`
})

function isAvailable(extension: ExtensionSnapshot) {
  return isExtensionActionAvailable(extension)
}

function statusLabel(status: string) {
  return getExtensionStatusLabel(status)
}

function statusTone(status: string) {
  return getExtensionStatusTone(status)
}

function versionLabel(item: { version?: string } | null | undefined) {
  const version = String(item?.version ?? '').trim()
  return version ? `v${version}` : '未知版本'
}

function listKeywords(keywords: readonly string[] | null | undefined) {
  return getVisibleExtensionKeywords(keywords)
}

function openDetail(extensionId: string) {
  const target = String(extensionId ?? '').trim()
  if (!target) {
    return
  }

  selectedId.value = target
  uninstallConfirm.reset()
}

function closeDetail() {
  selectedId.value = null
  uninstallConfirm.reset()
}

function selectTab(tab: ExtensionSettingsTab) {
  activeTab.value = normalizeExtensionSettingsTab(tab)
  closeDetail()
}

function requestCatalog() {
  emit('request-catalog')
}

function installDisabled(extensionId: string) {
  return getInstallButtonState(props.pendingOperation, extensionId).disabled
}

function installLabel(extensionId: string) {
  return getInstallButtonState(props.pendingOperation, extensionId).label
}

function requestInstall(entry: ExtensionCatalogEntry) {
  if (props.pendingOperation) {
    return
  }

  emit('install', entry.id)
}

function togglePending(extension: ExtensionSnapshot) {
  return props.pendingToggle?.extensionId === extension.id
}

function displayEnabled(extension: ExtensionSnapshot) {
  return togglePending(extension) ? Boolean(props.pendingToggle?.enabled) : extension.enabled
}

function handleToggle(extension: ExtensionSnapshot, enabled: boolean) {
  emit('toggle', extension.id, enabled)
}

function isActionPending(extensionId: string, actionId: string) {
  return props.pendingAction?.extensionId === extensionId && props.pendingAction?.actionId === actionId
}

function executeDisabled(extension: ExtensionSnapshot, actionId: string) {
  if (!isAvailable(extension)) {
    return true
  }

  return isActionPending(extension.id, actionId) || Boolean(props.pendingAction)
}

function executeTitle(extension: ExtensionSnapshot, action: { id: string; displayName?: string }) {
  if (!isAvailable(extension)) {
    return getExtensionUnavailableReason(extension)
  }

  if (isActionPending(extension.id, action.id)) {
    return '正在执行扩展动作…'
  }

  if (props.pendingAction) {
    return '有扩展动作正在执行，请稍候。'
  }

  const actionName = String(action.displayName ?? '').trim() || action.id
  return `执行「${getExtensionDisplayName(extension)}」的「${actionName}」`
}

function handleInvoke(extension: ExtensionSnapshot, actionId: string) {
  emit('invoke', extension.id, actionId)
}
</script>

<template>
  <div class="extensions-settings page-stack">
    <p
      class="extensions-settings__warning"
      role="note"
      data-extension-safety
    >
      <AppIcon
        name="info"
        class="extensions-settings__warning-icon"
      />
      <span>扩展以完全信任方式在宿主进程内运行，仅安装可信来源。</span>
    </p>

    <SettingsSectionCard title="扩展">
      <div class="extensions-toolbar">
        <div class="extensions-toolbar__directory">
          <span class="extensions-toolbar__directory-label">扩展目录</span>
          <button
            v-if="extensionsDirectory"
            type="button"
            class="extensions-toolbar__path extensions-path"
            :title="extensionsDirectory"
            data-extension-open-folder
            @click="toolbarActions.openFolder"
          >
            {{ extensionsDirectory }}
          </button>
          <span
            v-else
            class="extensions-toolbar__path extensions-toolbar__path--missing"
          >
            浏览器预览中不可用
          </span>
        </div>
        <div class="extensions-toolbar__actions">
          <AppButton
            variant="outlined"
            data-extension-reload
            :disabled="Boolean(props.pendingReload)"
            :aria-busy="props.pendingReload ? 'true' : undefined"
            @click="toolbarActions.reload"
          >
            <template #leading>
              <AppIcon name="refresh-cw" />
            </template>
            {{ props.pendingReload ? '重载中…' : '重载' }}
          </AppButton>
        </div>
      </div>

      <div
        v-if="props.actionResult"
        class="extensions-result"
        :class="props.actionResult.success ? 'extensions-result--success' : 'extensions-result--error'"
        :role="props.actionResult.success ? 'status' : 'alert'"
        :data-extension-result="props.actionResult.success ? 'success' : 'error'"
      >
        <span class="extensions-result__text">{{ props.actionResult.message }}</span>
        <AppButton
          variant="text"
          size="sm"
          @click="emit('dismiss-result')"
        >
          关闭
        </AppButton>
      </div>

      <div
        v-if="props.operationResult"
        class="extensions-result"
        :class="props.operationResult.success ? 'extensions-result--success' : 'extensions-result--error'"
        :role="props.operationResult.success ? 'status' : 'alert'"
        :data-extension-operation-result="props.operationResult.success ? 'success' : 'error'"
      >
        <span class="extensions-result__text">{{ props.operationResult.message }}</span>
        <AppButton
          variant="text"
          size="sm"
          data-extension-operation-result-dismiss
          @click="emit('dismiss-operation-result')"
        >
          关闭
        </AppButton>
      </div>

      <!-- 详情弹窗 -->
      <BaseDialog
        :open="Boolean(detail)"
        title="扩展详情"
        title-id="extension-detail-title"
        :show-close="true"
        :show-actions="false"
        panel-class="extension-detail-dialog"
        @close="closeDetail"
      >
        <div
          v-if="detail"
          class="extension-detail"
          :data-extension-detail-view="detail.kind"
        >
          <!-- 已安装扩展详情 -->
          <template v-if="detailExtension">
            <header class="extension-detail__head">
              <div class="extension-card__title">
                <h4>{{ getExtensionDisplayName(detailExtension) }}</h4>
                <span class="extension-card__version">{{ versionLabel(detailExtension) }}</span>
                <span
                  class="extension-card__status"
                  :class="`extension-card__status--${statusTone(detailExtension.status)}`"
                  data-extension-status-badge
                  >{{ statusLabel(detailExtension.status) }}</span
                >
              </div>
              <div class="extension-card__toggle">
                <ToggleCheckbox
                  :model-value="displayEnabled(detailExtension)"
                  label="启用"
                  :note="togglePending(detailExtension) ? '正在切换…' : ''"
                  :disabled="Boolean(props.pendingToggle)"
                  @change="handleToggle(detailExtension, $event)"
                />
              </div>
            </header>

            <ul
              v-if="detailExtension.keywords.length"
              class="extension-keywords"
              data-extension-keywords
            >
              <li
                v-for="keyword in detailExtension.keywords"
                :key="keyword"
                class="extension-keyword"
                data-extension-keyword
              >
                {{ keyword }}
              </li>
            </ul>

            <p class="extension-card__meta">
              <span>作者：{{ detailExtension.author || '未声明' }}</span>
              <span>许可：{{ detailExtension.license || '未声明' }}</span>
              <span>标识：{{ detailExtension.id }}</span>
              <span
                v-if="detailHomepage"
                data-extension-homepage
                >主页：{{ detailHomepage }}</span
              >
            </p>

            <p
              v-if="detailExtension.description"
              class="extension-card__description"
              data-extension-description
            >
              {{ detailExtension.description }}
            </p>

            <p
              v-if="detailExtension.error"
              class="extension-card__error"
              role="alert"
            >
              {{ detailExtension.error }}
            </p>

            <p
              v-if="!isAvailable(detailExtension)"
              class="extension-card__reason"
              data-extension-reason
            >
              {{ getExtensionUnavailableReason(detailExtension) }}
            </p>

            <section class="extension-card__actions">
              <h5 class="extension-card__actions-title">动作</h5>
              <p
                v-if="detailExtension.actions.length === 0"
                class="extension-card__actions-empty"
              >
                该扩展未提供动作。
              </p>
              <div
                v-else
                class="extension-action-list"
              >
                <div
                  v-for="action in detailExtension.actions"
                  :key="`${detailExtension.id}:${action.id}`"
                  class="extension-action"
                  :data-extension-action="action.id"
                >
                  <div class="extension-action__copy">
                    <strong>{{ action.displayName || action.id }}</strong>
                    <span v-if="action.description">{{ action.description }}</span>
                  </div>
                  <AppButton
                    variant="tonal"
                    size="sm"
                    class="extension-action__button"
                    data-extension-execute
                    :disabled="executeDisabled(detailExtension, action.id)"
                    :title="executeTitle(detailExtension, action)"
                    @click="handleInvoke(detailExtension, action.id)"
                  >
                    {{ isActionPending(detailExtension.id, action.id) ? '执行中…' : '执行' }}
                  </AppButton>
                </div>
              </div>
            </section>

            <footer class="extension-detail__footer">
              <div class="extension-detail__directory">
                <span class="extension-detail__directory-label">扩展目录</span>
                <button
                  v-if="extensionsDirectory"
                  type="button"
                  class="extensions-path extension-detail__path"
                  :title="extensionsDirectory"
                  data-extension-detail-open-folder
                  data-extension-open-folder
                  @click="toolbarActions.openFolder"
                >
                  {{ extensionsDirectory }}
                </button>
                <span
                  v-else
                  class="extension-detail__path extension-detail__path--missing"
                >
                  浏览器预览中不可用
                </span>
              </div>
              <div class="extension-detail__footer-actions">
                <AppButton
                  variant="danger"
                  data-extension-uninstall
                  :disabled="uninstallButton.disabled"
                  @click="uninstallConfirm.request(detailExtension)"
                >
                  {{ uninstallButton.label }}
                </AppButton>
              </div>
            </footer>
          </template>

          <!-- 可浏览条目详情（尚未安装） -->
          <template v-else-if="detailCatalogEntry">
            <header class="extension-detail__head">
              <div class="extension-card__title">
                <h4>{{ detailCatalogEntry.name || detailCatalogEntry.id }}</h4>
                <span class="extension-card__version">{{ versionLabel(detailCatalogEntry) }}</span>
              </div>
            </header>

            <ul
              v-if="detailCatalogEntry.keywords.length"
              class="extension-keywords"
              data-extension-keywords
            >
              <li
                v-for="keyword in detailCatalogEntry.keywords"
                :key="keyword"
                class="extension-keyword"
                data-extension-keyword
              >
                {{ keyword }}
              </li>
            </ul>

            <p class="extension-card__meta">
              <span>作者：{{ detailCatalogEntry.author || '未声明' }}</span>
              <span>许可：{{ detailCatalogEntry.license || '未声明' }}</span>
              <span>标识：{{ detailCatalogEntry.id }}</span>
              <span
                v-if="detailHomepage"
                data-extension-homepage
                >主页：{{ detailHomepage }}</span
              >
            </p>

            <p
              v-if="detailCatalogEntry.description"
              class="extension-card__description"
              data-extension-description
            >
              {{ detailCatalogEntry.description }}
            </p>

            <footer class="extension-detail__footer extension-detail__footer--end">
              <AppButton
                variant="filled"
                data-extension-install
                :disabled="installDisabled(detailCatalogEntry.id)"
                @click="requestInstall(detailCatalogEntry)"
              >
                <template #leading>
                  <AppIcon name="download" />
                </template>
                {{ installLabel(detailCatalogEntry.id) }}
              </AppButton>
            </footer>
          </template>
        </div>
      </BaseDialog>

      <!-- 列表页 -->
      <div
        class="extensions-tabs"
        role="tablist"
        aria-label="扩展视图"
      >
        <button
          type="button"
          role="tab"
          class="extensions-tab"
          :class="{ 'is-active': activeTab === 'installed' }"
          :aria-selected="activeTab === 'installed'"
          data-extension-tab="installed"
          @click="selectTab('installed')"
        >
          已安装 ({{ installedCount }})
        </button>
        <button
          type="button"
          role="tab"
          class="extensions-tab"
          :class="{ 'is-active': activeTab === 'browse' }"
          :aria-selected="activeTab === 'browse'"
          data-extension-tab="browse"
          @click="selectTab('browse')"
        >
          可浏览 ({{ browsableCount }})
        </button>
      </div>

      <!-- 已安装列表 -->
      <template v-if="activeTab === 'installed'">
        <EmptyState
          v-if="installedExtensions.length === 0"
          variant="compact"
          class="extensions-empty"
          :title="props.extensionsLoaded ? '尚未安装扩展' : '正在读取扩展…'"
          :description="props.extensionsLoaded ? emptyDescription : ''"
        />

        <div
          v-else
          class="extensions-list"
          data-extension-list="installed"
        >
          <article
            v-for="extension in installedExtensions"
            :key="extension.id"
            class="extension-card"
            :class="{ 'is-unavailable': !isAvailable(extension) }"
            :data-extension-id="extension.id"
            :data-extension-status="extension.status"
          >
            <div class="extension-card__row">
              <div class="extension-card__main">
                <div class="extension-card__title">
                  <h4>{{ getExtensionDisplayName(extension) }}</h4>
                  <span class="extension-card__version">{{ versionLabel(extension) }}</span>
                  <span
                    class="extension-card__status"
                    :class="`extension-card__status--${statusTone(extension.status)}`"
                    data-extension-status-badge
                    >{{ statusLabel(extension.status) }}</span
                  >
                </div>
                <ul
                  v-if="extension.keywords.length"
                  class="extension-keywords"
                >
                  <li
                    v-for="keyword in listKeywords(extension.keywords)"
                    :key="keyword"
                    class="extension-keyword"
                    data-extension-keyword
                  >
                    {{ keyword }}
                  </li>
                </ul>
              </div>
              <div class="extension-card__controls">
                <AppButton
                  variant="outlined"
                  size="sm"
                  data-extension-detail
                  @click="openDetail(extension.id)"
                >
                  详情
                </AppButton>
              </div>
            </div>
          </article>
        </div>
      </template>

      <!-- 可浏览列表 -->
      <div
        v-else
        class="extensions-browse"
      >
        <div class="extensions-browse__head">
          <p class="extensions-browse__hint">
            {{ props.catalogLoading ? '正在刷新插件索引…' : '从插件索引安装新扩展；安装前请确认来源可信。' }}
          </p>
          <AppButton
            variant="outlined"
            size="sm"
            data-extension-catalog-refresh
            :disabled="Boolean(props.catalogLoading)"
            @click="requestCatalog"
          >
            <template #leading>
              <AppIcon name="refresh-cw" />
            </template>
            刷新索引
          </AppButton>
        </div>

        <p
          v-if="props.catalogError && showBrowseList"
          class="extensions-browse__error"
          role="alert"
          data-extension-catalog-error
        >
          {{ props.catalogError }}
        </p>

        <div
          v-if="showBrowseList"
          class="extensions-list"
          data-extension-list="browse"
        >
          <article
            v-for="entry in browsableExtensions"
            :key="entry.id"
            class="extension-card extension-card--catalog"
            :data-extension-id="entry.id"
            data-extension-catalog-entry
          >
            <div class="extension-card__row">
              <div class="extension-card__main">
                <div class="extension-card__title">
                  <h4>{{ entry.name || entry.id }}</h4>
                  <span class="extension-card__version">{{ versionLabel(entry) }}</span>
                </div>
                <ul
                  v-if="entry.keywords.length"
                  class="extension-keywords"
                >
                  <li
                    v-for="keyword in listKeywords(entry.keywords)"
                    :key="keyword"
                    class="extension-keyword"
                    data-extension-keyword
                  >
                    {{ keyword }}
                  </li>
                </ul>
              </div>
              <div class="extension-card__controls">
                <AppButton
                  variant="outlined"
                  size="sm"
                  data-extension-detail
                  @click="openDetail(entry.id)"
                >
                  详情
                </AppButton>
                <AppButton
                  variant="filled"
                  size="sm"
                  data-extension-install
                  :disabled="installDisabled(entry.id)"
                  @click="requestInstall(entry)"
                >
                  <template #leading>
                    <AppIcon name="download" />
                  </template>
                  {{ installLabel(entry.id) }}
                </AppButton>
              </div>
            </div>
          </article>
        </div>

        <EmptyState
          v-else-if="showCatalogError"
          variant="compact"
          class="extensions-empty"
          title="无法获取插件索引"
          :description="String(props.catalogError ?? '')"
        >
          <template #action>
            <AppButton
              variant="outlined"
              size="sm"
              data-extension-catalog-retry
              @click="requestCatalog"
            >
              刷新索引
            </AppButton>
          </template>
        </EmptyState>

        <EmptyState
          v-else-if="showCatalogLoading"
          variant="compact"
          class="extensions-empty"
          title="正在获取插件索引…"
        />

        <EmptyState
          v-else-if="showCatalogEmpty"
          variant="compact"
          class="extensions-empty"
          title="暂无可浏览的插件"
        />
      </div>
    </SettingsSectionCard>

    <ConfirmDialog
      :open="uninstallConfirmOpen"
      title="卸载扩展"
      :message="uninstallConfirmMessage"
      :confirm-text="uninstallConfirmText"
      cancel-text="取消"
      tone="danger"
      :confirm-disabled="uninstallButton.disabled"
      data-extension-uninstall-confirm
      @close="uninstallConfirm.cancel"
      @confirm="uninstallConfirm.confirm"
    />
  </div>
</template>

<style scoped lang="scss">
.extensions-settings__warning {
  display: flex;
  align-items: flex-start;
  gap: var(--md-sys-spacing-sm);
  margin: 0;
  padding: var(--md-sys-spacing-md) var(--md-sys-spacing-lg);
  border-radius: var(--md-sys-shape-corner-medium);
  background: var(--md-sys-color-warning-container);
  color: var(--md-sys-color-on-warning-container);
  font-size: var(--md-sys-typescale-body-medium-size);
  line-height: var(--md-sys-typescale-body-medium-line-height);
}

.extensions-settings__warning-icon {
  flex: 0 0 auto;
  width: var(--wg-icon-size-md);
  height: var(--wg-icon-size-md);
  margin-top: 2px;
}

.extensions-toolbar {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  justify-content: space-between;
  gap: var(--md-sys-spacing-md);
}

.extensions-toolbar__directory {
  display: grid;
  min-width: 0;
  gap: 2px;
}

.extensions-toolbar__directory-label {
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-label-medium-size);
  line-height: var(--md-sys-typescale-label-medium-line-height);
}

.extensions-path {
  min-width: 0;
  max-width: 100%;
  overflow: hidden;
  padding: 0;
  border: 0;
  background: transparent;
  color: var(--wg-row-link-color, var(--md-sys-color-primary));
  font: inherit;
  text-align: left;
  text-overflow: ellipsis;
  white-space: nowrap;

  &:where(button) {
    cursor: pointer;

    &:hover {
      text-decoration: underline;
    }

    &:focus-visible {
      outline: var(--wg-focus-ring-width) solid var(--wg-focus-ring-color);
      outline-offset: var(--wg-focus-ring-offset);
    }
  }
}

.extensions-toolbar__path {
  overflow: visible;
  overflow-wrap: anywhere;
  color: var(--md-sys-color-on-surface);
  font-family: 'Cascadia Mono', Consolas, monospace;
  font-size: var(--md-sys-typescale-body-small-size);
  line-height: var(--md-sys-typescale-body-small-line-height);
  text-overflow: clip;
  white-space: normal;

  &.extensions-path {
    color: var(--wg-row-link-color, var(--md-sys-color-primary));
  }
}

.extensions-toolbar__path--missing {
  color: var(--md-sys-color-on-surface-variant);
}

.extensions-toolbar__actions {
  display: flex;
  flex-wrap: wrap;
  gap: var(--md-sys-spacing-sm);
}

.extensions-result {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: var(--md-sys-spacing-md);
  padding: var(--md-sys-spacing-sm) var(--md-sys-spacing-md);
  border-radius: var(--md-sys-shape-corner-small);
  font-size: var(--md-sys-typescale-body-medium-size);
  line-height: var(--md-sys-typescale-body-medium-line-height);

  &--success {
    background: var(--md-sys-color-success-container);
    color: var(--md-sys-color-on-success-container);
  }

  &--error {
    background: var(--md-sys-color-error-container);
    color: var(--md-sys-color-on-error-container);
  }
}

.extensions-result__text {
  min-width: 0;
  overflow-wrap: anywhere;
}

.extensions-tabs {
  display: inline-flex;
  align-self: flex-start;
  padding: 2px;
  border-radius: var(--md-sys-shape-corner-full);
  background: var(--md-sys-color-surface-container-highest);
}

.extensions-tab {
  min-height: var(--wg-control-height-sm);
  padding: 0 var(--md-sys-spacing-lg);
  border: 0;
  border-radius: var(--md-sys-shape-corner-full);
  background: transparent;
  color: var(--md-sys-color-on-surface-variant);
  font-family: inherit;
  font-size: var(--md-sys-typescale-label-large-size);
  line-height: var(--md-sys-typescale-label-large-line-height);
  font-weight: var(--md-sys-typescale-label-large-weight);
  cursor: pointer;
  transition:
    background-color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard),
    color var(--md-sys-motion-duration-short) var(--md-sys-motion-easing-standard);

  &.is-active {
    background: var(--md-sys-color-secondary-container);
    color: var(--md-sys-color-on-secondary-container);
  }

  &:focus-visible {
    outline: var(--wg-focus-ring-width) solid var(--wg-focus-ring-color);
    outline-offset: var(--wg-focus-ring-offset);
  }
}

.extensions-list {
  display: grid;
  gap: var(--md-sys-spacing-md);
}

.extension-card {
  display: grid;
  gap: var(--md-sys-spacing-sm);
  padding: var(--md-sys-spacing-md) var(--md-sys-spacing-lg);
  border-radius: var(--md-sys-shape-corner-medium);
  background: var(--md-sys-color-surface-container);
}

.extension-card.is-unavailable {
  background: var(--md-sys-color-surface-container-low);
}

.extension-card__row {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  justify-content: space-between;
  gap: var(--md-sys-spacing-md);
}

.extension-card__main {
  display: grid;
  gap: var(--md-sys-spacing-xs);
  min-width: 0;
}

.extension-card__head {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  justify-content: space-between;
  gap: var(--md-sys-spacing-md);
}

.extension-card__title {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: var(--md-sys-spacing-sm);
  min-width: 0;

  h4 {
    margin: 0;
    color: var(--md-sys-color-on-surface);
    font-size: var(--md-sys-typescale-title-medium-size);
    line-height: var(--md-sys-typescale-title-medium-line-height);
    font-weight: var(--md-sys-typescale-title-medium-weight);
  }
}

.extension-card__version {
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-label-medium-size);
  line-height: var(--md-sys-typescale-label-medium-line-height);
}

.extension-card__status {
  display: inline-flex;
  align-items: center;
  min-height: var(--md-sys-size-chip);
  padding: 0 var(--md-sys-spacing-sm);
  border-radius: var(--md-sys-shape-corner-small);
  font-size: var(--md-sys-typescale-label-small-size);
  line-height: var(--md-sys-typescale-label-small-line-height);
  font-weight: var(--md-sys-typescale-label-medium-weight);

  &--success {
    background: var(--md-sys-color-success-container);
    color: var(--md-sys-color-on-success-container);
  }

  &--neutral {
    background: var(--md-sys-color-surface-container-highest);
    color: var(--md-sys-color-on-surface-variant);
  }

  &--error {
    background: var(--md-sys-color-error-container);
    color: var(--md-sys-color-on-error-container);
  }
}

.extension-keywords {
  display: flex;
  flex-wrap: wrap;
  gap: var(--md-sys-spacing-xs);
  margin: 0;
  padding: 0;
  list-style: none;
}

.extension-keyword {
  display: inline-flex;
  align-items: center;
  min-height: var(--md-sys-size-chip);
  padding: 0 var(--md-sys-spacing-sm);
  border-radius: var(--md-sys-shape-corner-full);
  background: var(--md-sys-color-surface-container-highest);
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-label-small-size);
  line-height: var(--md-sys-typescale-label-small-line-height);
}

.extension-card__controls {
  display: flex;
  flex: 0 0 auto;
  flex-wrap: wrap;
  align-items: center;
  gap: var(--md-sys-spacing-sm);
}

.extension-card__toggle {
  min-width: 172px;
}

.extension-card__meta {
  display: flex;
  flex-wrap: wrap;
  gap: var(--md-sys-spacing-xs) var(--md-sys-spacing-lg);
  margin: 0;
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-body-small-size);
  line-height: var(--md-sys-typescale-body-small-line-height);
}

.extension-card__description {
  margin: 0;
  color: var(--md-sys-color-on-surface);
  font-size: var(--md-sys-typescale-body-medium-size);
  line-height: var(--md-sys-typescale-body-medium-line-height);
}

.extension-card__error {
  margin: 0;
  color: var(--md-sys-color-error);
  font-size: var(--md-sys-typescale-body-small-size);
  line-height: var(--md-sys-typescale-body-small-line-height);
}

.extension-card__reason {
  margin: 0;
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-body-small-size);
  line-height: var(--md-sys-typescale-body-small-line-height);
}

.extension-card__actions {
  display: grid;
  gap: var(--md-sys-spacing-xs);
  padding-top: var(--md-sys-spacing-sm);
  border-top: 1px solid var(--md-sys-color-outline-variant);
}

.extension-card__actions-title {
  margin: 0;
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-label-large-size);
  line-height: var(--md-sys-typescale-label-large-line-height);
  font-weight: var(--md-sys-typescale-label-large-weight);
}

.extension-card__actions-empty {
  margin: 0;
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-body-small-size);
  line-height: var(--md-sys-typescale-body-small-line-height);
}

.extension-action-list {
  display: grid;
  gap: var(--md-sys-spacing-xs);
}

.extension-action {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: var(--md-sys-spacing-md);
  padding: var(--md-sys-spacing-sm) var(--md-sys-spacing-md);
  border-radius: var(--md-sys-shape-corner-small);
  background: var(--md-sys-color-surface-container-high);
}

.extension-action__copy {
  display: grid;
  flex: 1 1 auto;
  min-width: 0;
  gap: 2px;

  strong {
    color: var(--md-sys-color-on-surface);
    font-size: var(--md-sys-typescale-body-medium-size);
    line-height: var(--md-sys-typescale-body-medium-line-height);
    font-weight: var(--md-sys-typescale-label-large-weight);
  }

  span {
    color: var(--md-sys-color-on-surface-variant);
    font-size: var(--md-sys-typescale-body-small-size);
    line-height: var(--md-sys-typescale-body-small-line-height);
  }
}

.extension-action__button {
  flex: 0 0 auto;
  min-width: var(--wg-button-min-width-sm);
}

.extensions-browse {
  display: grid;
  gap: var(--md-sys-spacing-md);
}

.extensions-browse__head {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  justify-content: space-between;
  gap: var(--md-sys-spacing-sm);
}

.extensions-browse__hint {
  margin: 0;
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-body-small-size);
  line-height: var(--md-sys-typescale-body-small-line-height);
}

.extensions-browse__error {
  margin: 0;
  padding: var(--md-sys-spacing-sm) var(--md-sys-spacing-md);
  border-radius: var(--md-sys-shape-corner-small);
  background: var(--md-sys-color-error-container);
  color: var(--md-sys-color-on-error-container);
  font-size: var(--md-sys-typescale-body-small-size);
  line-height: var(--md-sys-typescale-body-small-line-height);
}

:deep(.extension-detail-dialog) {
  width: min(680px, calc(100vw - 36px));
}

.extension-detail {
  display: grid;
  min-width: 0;
  gap: var(--md-sys-spacing-sm);
}

.extension-detail__head {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  justify-content: space-between;
  gap: var(--md-sys-spacing-md);
}

.extension-detail__footer {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  justify-content: space-between;
  gap: var(--md-sys-spacing-md);
  padding-top: var(--md-sys-spacing-md);
  border-top: 1px solid var(--md-sys-color-outline-variant);
}

.extension-detail__footer--end {
  justify-content: flex-end;
}

.extension-detail__directory {
  display: grid;
  flex: 1 1 240px;
  min-width: 0;
  gap: 2px;
}

.extension-detail__directory-label {
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-label-medium-size);
  line-height: var(--md-sys-typescale-label-medium-line-height);
}

.extension-detail__path {
  overflow: visible;
  overflow-wrap: anywhere;
  color: var(--wg-row-link-color, var(--md-sys-color-primary));
  font-family: 'Cascadia Mono', Consolas, monospace;
  font-size: var(--md-sys-typescale-body-small-size);
  line-height: var(--md-sys-typescale-body-small-line-height);
  text-overflow: clip;
  white-space: normal;
}

.extension-detail__path--missing {
  color: var(--md-sys-color-on-surface-variant);
}

.extension-detail__footer-actions {
  display: flex;
  flex: 0 0 auto;
  flex-wrap: wrap;
  align-items: center;
  gap: var(--md-sys-spacing-sm);
}

@media (max-width: 720px) {
  .extension-card__toggle {
    width: 100%;
  }

  .extension-card__controls {
    width: 100%;
  }

  .extension-action {
    flex-direction: column;
    align-items: stretch;
  }

  .extension-action__button {
    align-self: flex-end;
  }

  .extension-detail__footer,
  .extension-detail__footer--end {
    justify-content: stretch;
  }

  .extension-detail__footer-actions {
    justify-content: flex-end;
  }
}
</style>
