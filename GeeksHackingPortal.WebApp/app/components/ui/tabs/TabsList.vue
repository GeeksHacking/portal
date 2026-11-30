<script setup lang="ts">
import type { TabsListProps } from "reka-ui"
import type { HTMLAttributes } from "vue"
import { reactiveOmit } from "@vueuse/core"
import { cn } from "@/lib/utils"
import { TabsList } from "reka-ui"

/**
 * segmented  outlined pill row; the active tab is a yellow fill. For switching views.
 * underline  a rule under the row; the active tab gets a dark underline. Scrolls sideways.
 * The triggers read `variant` and `size` from here, so they're set once on the list.
 */
const props = withDefaults(defineProps<TabsListProps & {
  class?: HTMLAttributes["class"]
  variant?: "segmented" | "underline"
  size?: "sm" | "default"
}>(), {
  variant: "segmented",
  size: "default",
})

const delegatedProps = reactiveOmit(props, "class", "variant", "size")
</script>

<template>
  <TabsList
    data-slot="tabs-list"
    :data-variant="variant"
    :data-size="size"
    v-bind="delegatedProps"
    :class="cn(
      'group/tabs-list flex items-stretch font-body tracking-(--gh-tracking)',
      variant === 'segmented' && 'inline-flex w-fit gap-0.5 rounded-gh border-(length:--gh-border-width) border-gh-line bg-gh-surface p-[3px]',
      variant === 'underline' && 'gap-1 overflow-x-auto border-b-(length:--gh-border-width) border-gh-line-soft',
      props.class,
    )"
  >
    <slot />
  </TabsList>
</template>
