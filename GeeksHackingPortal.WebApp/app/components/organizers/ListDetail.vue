<script setup lang="ts">
import { useElementBounding, useMediaQuery, useWindowSize } from '@vueuse/core'

/**
 * List on the left, the picked item's detail on the right (from 1024px), as in a mail app.
 * Below 1024px, or with `dock: false` (e.g. a full-width table view), the detail opens in a
 * dialog instead. The `detail` slot gets `{ close }`; render an OrganizersDetailPane in it.
 * `open` says whether something is picked; closing the panel or dialog sets it to false.
 */
const props = withDefaults(defineProps<{
  /** Names the side panel and the dialog for screen readers. */
  label: string
  dock?: boolean
}>(), {
  dock: true,
})

const open = defineModel<boolean>('open', { default: false })

const isWide = useMediaQuery('(min-width: 1024px)')
const docked = computed(() => props.dock && isWide.value)

const dialogOpen = computed({
  get: () => open.value && !docked.value,
  set: (value) => {
    if (!value)
      open.value = false
  },
})

// the docked panel fits in what's left of the window below its top edge, so its footer
// (the action) is always in view; it grows as the page scrolls and the panel sticks
const detailEl = ref<HTMLElement | null>(null)
const { top: detailTop } = useElementBounding(detailEl)
const { height: windowHeight } = useWindowSize()
const detailMaxHeight = computed(() => `${Math.max(320, windowHeight.value - Math.max(detailTop.value, 0) - 24)}px`)

function close() {
  open.value = false
}

defineExpose({ docked })
</script>

<template>
  <div
    :class="docked ? 'grid grid-cols-[minmax(20rem,2fr)_minmax(0,3fr)] items-start gap-6' : 'flex min-w-0 flex-col gap-4'"
  >
    <div class="flex min-w-0 flex-col gap-3">
      <slot name="list" />
    </div>
    <aside
      v-if="docked"
      ref="detailEl"
      class="sticky top-0 flex min-h-80 flex-col overflow-hidden rounded-gh-lg border-gh border-gh-line bg-gh-surface"
      :style="{ maxHeight: detailMaxHeight }"
      :aria-label="label"
    >
      <slot
        v-if="open"
        name="detail"
        :close="close"
      />
      <div
        v-else
        class="flex flex-1 items-center justify-center p-6"
      >
        <slot name="placeholder" />
      </div>
    </aside>
  </div>

  <Dialog v-model:open="dialogOpen">
    <DialogContent class="max-w-[760px] gap-0 p-0">
      <DialogTitle class="sr-only">
        {{ label }}
      </DialogTitle>
      <slot
        name="detail"
        :close="close"
      />
    </DialogContent>
  </Dialog>
</template>
