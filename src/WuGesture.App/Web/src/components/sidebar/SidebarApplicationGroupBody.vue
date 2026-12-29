<script setup>
import { computed, ref } from 'vue'
import { RouterLink } from 'vue-router'
import { useGestureEditorContext } from '@/gestureEditor/context/gestureEditorContext'
import AppIcon from '@/components/ui/AppIcon.vue'
import HoverBubble from '@/components/ui/HoverBubble.vue'
import IconActionButton from '@/components/ui/IconActionButton.vue'

const emit = defineEmits(['open-picker', 'open-rename', 'delete'])
const rulesStore = useGestureEditorContext()
const searchValue = ref('')
const items = computed(() => rulesStore.appItems)
const filteredItems = computed(() => {
  const query = searchValue.value.trim().toLowerCase()
  return query
    ? items.value.filter(item => [item.displayName, item.name, item.path].join(' ').toLowerCase().includes(query))
    : items.value
})

function label(item) {
  return item.displayName || item.name || item.path
}

function meta(item) {
  return item.displayName && item.name !== item.displayName ? item.name : ''
}
</script>

<template>
  <div class="sidebar-group__body">
    <div class="sidebar-group__toolbar">
      <div class="sidebar-group__search">
        <AppIcon
          name="search"
          aria-hidden="true"
        /><input
          v-model="searchValue"
          type="search"
          aria-label="搜索程序"
          placeholder="搜索程序"
        />
      </div>
      <HoverBubble text="新增"
        ><IconActionButton
          icon="add"
          label="新增"
          size="compact"
          :show-tooltip="false"
          class="sidebar-group__action"
          @click="emit('open-picker')"
      /></HoverBubble>
    </div>
    <div
      v-if="items.length"
      class="sidebar-group__children"
    >
      <template v-if="filteredItems.length">
        <div
          v-for="item in filteredItems"
          :key="item.name"
          class="sidebar-child"
          @dblclick.prevent="emit('open-rename', item)"
        >
          <RouterLink
            :to="{ name: 'app-scope', params: { name: item.name } }"
            class="sidebar-child__link"
            exact-active-class="is-active"
            title="双击重命名"
          >
            <img
              v-if="item.icon"
              :src="item.icon"
              class="sidebar-child__icon app-icon"
              alt=""
            />
            <span
              v-else
              class="sidebar-child__icon sidebar-child__icon--fallback"
              aria-hidden="true"
              >{{ label(item).slice(0, 1).toUpperCase() }}</span
            >
            <span class="sidebar-child__copy"
              ><span class="sidebar-child__label">{{ label(item) }}</span
              ><span
                v-if="meta(item)"
                class="sidebar-child__meta"
                >{{ meta(item) }}</span
              ></span
            >
          </RouterLink>
          <IconActionButton
            icon="delete"
            label="删除程序"
            size="compact"
            class="sidebar-child__delete"
            @click="emit('delete', item.name)"
          />
        </div>
      </template>
      <span
        v-else
        class="sidebar-group__empty"
        >没有匹配项</span
      >
    </div>
    <span
      v-else
      class="sidebar-group__empty"
      >暂无程序</span
    >
  </div>
</template>
