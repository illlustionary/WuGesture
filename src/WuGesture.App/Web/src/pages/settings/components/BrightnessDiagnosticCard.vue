<script setup>
import { computed } from 'vue'
import AppButton from '@/components/ui/AppButton.vue'
import AppIcon from '@/components/ui/AppIcon.vue'
import EmptyState from '@/components/ui/EmptyState.vue'
import SettingsSectionCard from './SettingsSectionCard.vue'
import {
  describeBrightnessDdcOutcome,
  describeBrightnessWmiOutcome,
  formatBrightnessLevel,
  getBrightnessChannelLabel,
  getBrightnessDisplaySubtitle,
  getBrightnessDisplayTitle,
  getBrightnessStatusLabel
} from '@/utils/brightnessDiagnostics'

const props = defineProps({
  diagnostics: { type: Object, default: null },
  diagnosing: { type: Boolean, default: false }
})

const emit = defineEmits(['diagnose'])

const displays = computed(() => (props.diagnostics?.ok ? (props.diagnostics.displays ?? []) : []))
const failed = computed(() => Boolean(props.diagnostics && !props.diagnostics.ok))
const errorMessage = computed(() =>
  failed.value ? props.diagnostics.error || '亮度检测失败，请查看日志了解详情。' : ''
)
</script>

<template>
  <SettingsSectionCard
    title="亮度调节检测"
    note="检测只读取当前亮度并写回当前值做回读校验，不会改变亮度，也不会保存配置。"
  >
    <div class="brightness-diagnostic">
      <p
        v-if="failed"
        class="brightness-diagnostic__error"
        role="alert"
      >
        {{ errorMessage }}
      </p>

      <p
        v-else-if="!props.diagnostics"
        class="brightness-diagnostic__hint"
      >
        点击「开始检测」检查所有当前连接的显示器支持哪种系统亮度通道（WMI 或 DDC/CI）。
      </p>

      <EmptyState
        v-else-if="displays.length === 0"
        variant="compact"
        description="未检测到当前连接的活动显示器。"
      />

      <ul
        v-else
        class="brightness-diagnostic__list"
      >
        <li
          v-for="(display, index) in displays"
          :key="display.deviceId || `${display.deviceName}-${index}`"
          class="brightness-diagnostic__row"
        >
          <div class="brightness-diagnostic__head">
            <span class="brightness-diagnostic__name">{{ getBrightnessDisplayTitle(display) }}</span>
            <span
              v-if="display.isPrimary"
              class="brightness-diagnostic__tag brightness-diagnostic__tag--neutral"
            >
              主屏
            </span>
            <span
              class="brightness-diagnostic__tag"
              :class="`brightness-diagnostic__tag--${display.channel}`"
            >
              {{ getBrightnessChannelLabel(display.channel) }}
            </span>
            <span
              class="brightness-diagnostic__tag"
              :class="`brightness-diagnostic__tag--${display.supported ? 'success' : 'muted'}`"
            >
              {{ getBrightnessStatusLabel(display) }}
            </span>
          </div>

          <p
            v-if="getBrightnessDisplaySubtitle(display)"
            class="brightness-diagnostic__subtitle"
          >
            {{ getBrightnessDisplaySubtitle(display) }}
          </p>

          <dl class="brightness-diagnostic__facts">
            <div class="brightness-diagnostic__fact">
              <dt>当前亮度</dt>
              <dd>{{ formatBrightnessLevel(display.currentBrightness) }}</dd>
            </div>
            <div class="brightness-diagnostic__fact">
              <dt>可用通道</dt>
              <dd>{{ getBrightnessChannelLabel(display.channel) }}</dd>
            </div>
            <div class="brightness-diagnostic__fact">
              <dt>DDC/CI 自检</dt>
              <dd>{{ describeBrightnessDdcOutcome(display.ddcOutcome) }}</dd>
            </div>
            <div class="brightness-diagnostic__fact">
              <dt>WMI</dt>
              <dd>{{ describeBrightnessWmiOutcome(display) }}</dd>
            </div>
          </dl>

          <p
            v-if="display.reason"
            class="brightness-diagnostic__reason"
          >
            {{ display.reason }}
          </p>
        </li>
      </ul>
    </div>

    <p class="brightness-diagnostic__explain">
      当前仅支持 <strong>WMI（内置屏）</strong> 与 <strong>DDC/CI（外接显示器）</strong>：外接屏需在显示器菜单中开启
      DDC/CI，并使用支持 DDC/CI 的线材或扩展坞；Gamma 软件调光已移除，不支持时不会用压暗代替亮度。
    </p>

    <template #footer>
      <AppButton
        variant="outlined"
        :disabled="props.diagnosing"
        @click="emit('diagnose')"
      >
        <template #leading>
          <AppIcon name="monitor" />
        </template>
        {{ props.diagnosing ? '检测中…' : '开始检测' }}
      </AppButton>
    </template>
  </SettingsSectionCard>
</template>

<style scoped lang="scss">
.brightness-diagnostic {
  display: grid;
  gap: var(--md-sys-spacing-md);
}

.brightness-diagnostic__hint,
.brightness-diagnostic__explain {
  margin: 0;
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-body-small-size);
  line-height: var(--md-sys-typescale-body-small-line-height);
}

.brightness-diagnostic__explain strong {
  color: var(--md-sys-color-on-surface);
  font-weight: 600;
}

.brightness-diagnostic__error {
  margin: 0;
  padding: var(--md-sys-spacing-sm) var(--md-sys-spacing-md);
  border-radius: var(--md-sys-shape-corner-small);
  background: color-mix(in srgb, var(--md-sys-color-error) 10%, transparent);
  color: var(--md-sys-color-error);
  font-size: var(--md-sys-typescale-body-small-size);
  line-height: var(--md-sys-typescale-body-small-line-height);
}

.brightness-diagnostic__list {
  display: grid;
  gap: var(--md-sys-spacing-sm);
  margin: 0;
  padding: 0;
  list-style: none;
}

.brightness-diagnostic__row {
  display: grid;
  gap: var(--md-sys-spacing-sm);
  padding: var(--md-sys-spacing-md);
  border-radius: var(--md-sys-shape-corner-small);
  background: var(--md-sys-color-surface-container);
}

.brightness-diagnostic__head {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: var(--md-sys-spacing-xs);
}

.brightness-diagnostic__name {
  color: var(--md-sys-color-on-surface);
  font-size: var(--md-sys-typescale-title-small-size);
  line-height: var(--md-sys-typescale-title-small-line-height);
  font-weight: var(--md-sys-typescale-title-small-weight);
}

.brightness-diagnostic__subtitle {
  margin: 0;
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-body-small-size);
  line-height: var(--md-sys-typescale-body-small-line-height);
  word-break: break-all;
}

.brightness-diagnostic__tag {
  display: inline-flex;
  align-items: center;
  padding: 2px var(--md-sys-spacing-sm);
  border-radius: var(--md-sys-shape-corner-full);
  background: var(--md-sys-color-surface-container-highest);
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-label-small-size);
  line-height: var(--md-sys-typescale-label-small-line-height);
  font-weight: 500;

  &.brightness-diagnostic__tag--wmi {
    background: var(--md-sys-color-secondary-container);
    color: var(--md-sys-color-on-secondary-container);
  }

  &.brightness-diagnostic__tag--ddc {
    background: var(--md-sys-color-tertiary-container);
    color: var(--md-sys-color-on-tertiary-container);
  }

  &.brightness-diagnostic__tag--unsupported {
    background: var(--md-sys-color-error-container);
    color: var(--md-sys-color-on-error-container);
  }

  &.brightness-diagnostic__tag--success {
    background: var(--md-sys-color-success-container);
    color: var(--md-sys-color-on-success-container);
  }

  &.brightness-diagnostic__tag--muted {
    background: var(--md-sys-color-surface-container-highest);
    color: var(--md-sys-color-on-surface-variant);
  }
}

.brightness-diagnostic__facts {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(160px, 1fr));
  gap: var(--md-sys-spacing-sm) var(--md-sys-spacing-md);
  margin: 0;
}

.brightness-diagnostic__fact {
  display: grid;
  gap: 2px;
  min-width: 0;

  dt {
    color: var(--md-sys-color-on-surface-variant);
    font-size: var(--md-sys-typescale-label-small-size);
    line-height: var(--md-sys-typescale-label-small-line-height);
  }

  dd {
    margin: 0;
    color: var(--md-sys-color-on-surface);
    font-size: var(--md-sys-typescale-body-small-size);
    line-height: var(--md-sys-typescale-body-small-line-height);
  }
}

.brightness-diagnostic__reason {
  margin: 0;
  color: var(--md-sys-color-on-surface-variant);
  font-size: var(--md-sys-typescale-body-small-size);
  line-height: var(--md-sys-typescale-body-small-line-height);
}
</style>
