<script setup lang="ts">
import { computed, type Component } from 'vue'
import { getAppIcon } from '@/icons/appIcons'
import { resolveCurrentIconVariant, type IconVariantPreference } from '@/theme/iconVariant'

const props = withDefaults(
  defineProps<{
    name: string
    size?: number | string
    /** 图标变体：`auto` 跟随外观设置的图标风格（默认自动随界面风格联动），`line` / `filled` 显式覆盖。 */
    variant?: IconVariantPreference
  }>(),
  {
    size: 20,
    variant: 'auto'
  }
)

const icon = computed<Component>(() => {
  const variant = resolveCurrentIconVariant(props.variant)
  return getAppIcon(props.name, variant) as unknown as Component
})
</script>

<template>
  <component
    :is="icon"
    :width="size"
    :height="size"
    aria-hidden="true"
  />
</template>
