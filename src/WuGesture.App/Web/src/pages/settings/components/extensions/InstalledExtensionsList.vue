<script setup lang="ts">
import { computed } from 'vue'
import AppButton from '@/components/ui/AppButton.vue'
import AppIcon from '@/components/ui/AppIcon.vue'
import EmptyState from '@/components/ui/EmptyState.vue'
import {
  findCatalogEntry,
  getExtensionDisplayName,
  getExtensionStatusBadge,
  getVisibleExtensionKeywords,
  isExtensionActionAvailable,
  isExtensionUpdateAvailable,
  type ExtensionCatalogEntry,
  type ExtensionSnapshot
} from '@/utils/extensions'
import type { PendingExtensionOperation } from '@/gestureEditor/modules/useGestureExtensions'
import { getUpdateButtonState, type ExtensionRowActions } from '../extensionsSettingsModel'

const props = defineProps<{
  extensions: ExtensionSnapshot[]
  extensionsLoaded: boolean
  extensionsDirectory: string
  catalog: ExtensionCatalogEntry[]
  pendingOperation: PendingExtensionOperation | null
  rowActions: ExtensionRowActions
}>()

const emptyDescription = computed(() => {
  const directory = props.extensionsDirectory
  if (!directory) {
    return '浏览器预览中无法读取扩展目录，请在 WuGesture 桌面应用中管理扩展。'
  }

  return `将扩展文件夹放入 ${directory} 后点击「重载」即可生效。`
})

function isAvailable(extension: ExtensionSnapshot) {
  return isExtensionActionAvailable(extension)
}

function statusBadge(extension: ExtensionSnapshot) {
  const entry = findCatalogEntry(props.catalog, extension.id)
  return getExtensionStatusBadge(extension, isExtensionUpdateAvailable(extension, entry))
}

function isExtensionUpdatable(extension: ExtensionSnapshot) {
  return isExtensionUpdateAvailable(extension, findCatalogEntry(props.catalog, extension.id))
}

function versionLabel(item: { version?: string } | null | undefined) {
  const version = String(item?.version ?? '').trim()
  return version ? `v${version}` : '未知版本'
}

function listKeywords(keywords: readonly string[] | null | undefined) {
  return getVisibleExtensionKeywords(keywords)
}

function updateDisabled(extensionId: string) {
  return getUpdateButtonState(props.pendingOperation, extensionId).disabled
}

function updateLabel(extensionId: string) {
  return getUpdateButtonState(props.pendingOperation, extensionId).label
}
</script>

<template>
  <EmptyState
    v-if="extensions.length === 0"
    variant="compact"
    class="extensions-empty"
    :title="extensionsLoaded ? '尚未安装扩展' : '正在读取扩展…'"
    :description="extensionsLoaded ? emptyDescription : ''"
  />

  <div
    v-else
    class="extensions-list"
    data-extension-list="installed"
    aria-label="已安装扩展"
  >
    <article
      v-for="extension in extensions"
      :key="extension.id"
      class="extension-card extension-card--interactive"
      :class="{ 'is-unavailable': !isAvailable(extension) }"
      :data-extension-id="extension.id"
      :data-extension-status="extension.status"
      role="button"
      tabindex="0"
      :aria-label="`查看扩展详情：${getExtensionDisplayName(extension)}`"
      @click="rowActions.rowClick(extension.id)"
      @keydown="rowActions.rowKeydown($event, extension.id)"
    >
      <div class="extension-card__row">
        <div class="extension-card__main">
          <div class="extension-card__title">
            <h4>{{ getExtensionDisplayName(extension) }}</h4>
            <span class="extension-card__version">{{ versionLabel(extension) }}</span>
            <span
              class="extension-card__status"
              :class="`extension-card__status--${statusBadge(extension).tone}`"
              data-extension-status-badge
              >{{ statusBadge(extension).label }}</span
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
            v-if="isExtensionUpdatable(extension)"
            variant="tonal"
            size="sm"
            data-extension-update
            :disabled="updateDisabled(extension.id)"
            @click.stop="rowActions.updateClick($event, extension.id)"
          >
            <template #leading>
              <AppIcon name="refresh-cw" />
            </template>
            {{ updateLabel(extension.id) }}
          </AppButton>
        </div>
      </div>
    </article>
  </div>
</template>

<style scoped lang="scss">
@use './extensionCards' as *;

@include extension-card-list;
@include extension-card-typography;
@include extension-keywords;

@media (max-width: 720px) {
  .extension-card__controls {
    width: 100%;
  }
}
</style>
