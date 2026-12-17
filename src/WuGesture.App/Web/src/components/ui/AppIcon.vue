<script setup lang="ts">
import { computed, type Component } from 'vue'
import { getAppIcon } from '@/icons/appIcons'
import { resolveCurrentIconVariant, type IconVariantPreference } from '@/theme/iconVariant'

const props = withDefaults(
  defineProps<{
    name: string
    size?: number | string
    /** 图标变体：`auto` / `default` 跟随外观设置的图标风格偏好，`line` / `filled` 显式覆盖（优先级最高）。 */
    variant?: IconVariantPreference
    /** 是否处于选中/激活态（导航当前项、列表当前行等）；默认图标风格下选中项自动使用实心图标。 */
    selected?: boolean
  }>(),
  {
    size: 20,
    variant: 'auto',
    selected: false
  }
)

const icon = computed<Component>(() => {
  const variant = resolveCurrentIconVariant(props.variant, props.selected)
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
