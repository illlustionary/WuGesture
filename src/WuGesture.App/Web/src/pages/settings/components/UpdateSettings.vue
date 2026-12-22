<script setup>
import CustomSelect from '@/components/form/CustomSelect.vue'
import ToggleCheckbox from '@/components/form/ToggleCheckbox.vue'
import { UPDATE_SOURCE_OPTIONS } from '@/constants/gestureEditorOptions'
import SettingsField from './SettingsField.vue'
import SettingsFormGrid from './SettingsFormGrid.vue'
import SettingsSectionCard from './SettingsSectionCard.vue'

defineProps({
  draft: { type: Object, required: true }
})

const emit = defineEmits(['queue-persist', 'flush-persist'])

const sourceOptions = UPDATE_SOURCE_OPTIONS

function commit() {
  emit('queue-persist')
  emit('flush-persist')
}
</script>

<template>
  <SettingsSectionCard
    title="更新设置"
    note="Gitee 国内访问更稳定；Gitee 查询失败时会自动从 GitHub 降级检查更新。"
  >
    <SettingsFormGrid>
      <SettingsField label="更新源">
        <CustomSelect
          v-model="draft.update.source"
          :options="sourceOptions"
          placeholder="选择更新源"
          @change="commit"
        />
      </SettingsField>
      <div class="update-settings__checks">
        <ToggleCheckbox
          v-model="draft.update.checkForUpdates"
          label="自动检查更新"
          note="启动时检查一次，之后每 24 小时自动检查一次；发现新版本会在配置窗口提示，窗口在后台时通过系统通知提醒，不会自动安装。"
          @change="commit"
        />
        <ToggleCheckbox
          v-model="draft.update.notifyOnUpdateAvailable"
          label="新版本系统通知"
          note="配置窗口隐藏或最小化时，发现新版本会发送 Windows 系统通知；点击通知会打开配置窗口并进入「关于&更新」页。"
          @change="commit"
        />
      </div>
    </SettingsFormGrid>
  </SettingsSectionCard>
</template>

<style scoped lang="scss">
.update-settings__checks {
  display: grid;
  grid-column: 1 / -1;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 12px;
}

@media (max-width: 720px) {
  .update-settings__checks {
    grid-template-columns: 1fr;
  }
}
</style>
