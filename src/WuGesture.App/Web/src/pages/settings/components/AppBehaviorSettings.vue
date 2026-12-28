<script setup>
import { computed } from 'vue'
import BaseInput from '@/components/form/BaseInput.vue'
import CustomSelect from '@/components/form/CustomSelect.vue'
import ToggleCheckbox from '@/components/form/ToggleCheckbox.vue'
import SettingsField from './SettingsField.vue'
import SettingsFormGrid from './SettingsFormGrid.vue'
import SettingsSectionCard from './SettingsSectionCard.vue'
import {
  APP_START_MODE_OPTIONS,
  CLOSE_BUTTON_BEHAVIOR_OPTIONS,
  WEB_VIEW_RELEASE_MODES,
  WEB_VIEW_RELEASE_OPTIONS,
  WINDOW_TARGET_MODE_OPTIONS
} from '@/constants/gestureEditorOptions'

const props = defineProps({
  draft: { type: Object, required: true }
})

const emit = defineEmits(['queue-persist', 'flush-persist'])

const closeButtonOptions = CLOSE_BUTTON_BEHAVIOR_OPTIONS
const targetWindowModeOptions = WINDOW_TARGET_MODE_OPTIONS
const startModeOptions = APP_START_MODE_OPTIONS
const webViewReleaseOptions = WEB_VIEW_RELEASE_OPTIONS
const isCustomRelease = computed(() => props.draft.appBehavior.webViewRelease === WEB_VIEW_RELEASE_MODES.custom)

function commit() {
  emit('queue-persist')
  emit('flush-persist')
}
</script>

<template>
  <SettingsSectionCard title="应用行为">
    <SettingsFormGrid>
      <div class="app-behavior-settings__checks">
        <ToggleCheckbox
          v-model="draft.appBehavior.launchAtStartup"
          label="开机自启动"
          @change="commit"
        />
        <ToggleCheckbox
          v-model="draft.appBehavior.showConfigWindowOnLaunch"
          label="启动时显示配置窗口"
          note="关闭后会在后台启动，可从托盘打开配置。"
          @change="commit"
        />
        <ToggleCheckbox
          v-model="draft.appBehavior.disableGesturesInFullscreen"
          label="全屏时禁用鼠标手势"
          @change="commit"
        />
        <ToggleCheckbox
          v-model="draft.appBehavior.disableGesturesOnDesktop"
          label="在桌面禁用鼠标手势"
          @change="commit"
        />
        <ToggleCheckbox
          v-model="draft.appBehavior.disableEdgeActionsInFullscreen"
          label="全屏时禁用边缘操作"
          @change="commit"
        />
      </div>
      <SettingsField
        label="启动模式"
        note="保存后下次启动时生效"
      >
        <CustomSelect
          v-model="draft.appBehavior.startMode"
          :options="startModeOptions"
          placeholder="选择启动模式"
          @change="commit"
        />
        <p class="app-behavior-settings__hint">
          “跳过 UAC”会在首次启用时创建一个最高权限计划任务，之后启动不再弹出 UAC。
        </p>
      </SettingsField>
      <SettingsField label="关闭按钮">
        <CustomSelect
          v-model="draft.appBehavior.closeButtonBehavior"
          :options="closeButtonOptions"
          placeholder="选择关闭行为"
          @change="commit"
        />
      </SettingsField>
      <SettingsField label="目标窗口">
        <CustomSelect
          v-model="draft.appBehavior.targetWindowMode"
          :options="targetWindowModeOptions"
          placeholder="选择目标窗口"
          @change="commit"
        />
        <p class="app-behavior-settings__hint">
          手势动作作用在哪个窗口：“起始窗口”是开始手势时鼠标所在的窗口；“当前窗口”是手势结束时的前台窗口。
        </p>
      </SettingsField>
      <SettingsField
        label="托盘隐藏后的配置界面"
        note="隐藏到托盘后保留配置界面，再次打开时无需重新加载。"
      >
        <CustomSelect
          v-model="draft.appBehavior.webViewRelease"
          :options="webViewReleaseOptions"
          placeholder="选择释放策略"
          @change="commit"
        />
        <div
          v-if="isCustomRelease"
          class="app-behavior-settings__custom"
        >
          <BaseInput
            v-model.number="draft.appBehavior.webViewReleaseMinutes"
            type="number"
            min="1"
            max="1440"
            @change="commit"
          />
          <span class="app-behavior-settings__suffix">分钟</span>
        </div>
        <p class="app-behavior-settings__hint">
          “立即释放”最省内存，但每次从托盘打开都要重新加载界面；“永不释放”打开最快，额外增加约150MB内存。
        </p>
      </SettingsField>
    </SettingsFormGrid>
  </SettingsSectionCard>
</template>

<style scoped lang="scss">
.app-behavior-settings__checks {
  display: grid;
  grid-column: 1 / -1;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 12px;
}

.app-behavior-settings__hint {
  margin: 0;
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-body-small-size);
  line-height: var(--md-sys-typescale-body-small-line-height);
}

.app-behavior-settings__custom {
  display: flex;
  align-items: center;
  gap: 8px;
  margin-top: 8px;
}

.app-behavior-settings__suffix {
  flex: 0 0 auto;
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-body-medium-size);
}

@media (max-width: 720px) {
  .app-behavior-settings__checks {
    grid-template-columns: 1fr;
  }
}
</style>
