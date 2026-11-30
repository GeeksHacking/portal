<script setup lang="ts">
import type { TabsTriggerProps } from "reka-ui"
import type { HTMLAttributes } from "vue"
import { reactiveOmit } from "@vueuse/core"
import { cn } from "@/lib/utils"
import { TabsTrigger, useForwardProps } from "reka-ui"

const props = defineProps<TabsTriggerProps & { class?: HTMLAttributes["class"] }>()

const delegatedProps = reactiveOmit(props, "class")

const forwardedProps = useForwardProps(delegatedProps)
</script>

<template>
  <TabsTrigger
    data-slot="tabs-trigger"
    :class="cn(
      'relative inline-flex cursor-pointer items-center justify-center gap-1.5 bg-transparent font-semibold whitespace-nowrap text-gh-text transition-colors duration-(--gh-dur-fast) gh-focus-visible focus-visible:z-1 disabled:cursor-not-allowed disabled:text-gh-disabled disabled:transition-none [&_.iconify]:size-[1.1em] [&_.iconify]:shrink-0',
      // segmented
      'group-data-[variant=segmented]/tabs-list:rounded-[calc(var(--radius-gh)-4px)] group-data-[variant=segmented]/tabs-list:hover:not-disabled:data-[state=inactive]:bg-(--gh-ghost-hover) group-data-[variant=segmented]/tabs-list:data-[state=active]:bg-primary group-data-[variant=segmented]/tabs-list:data-[state=active]:text-primary-foreground',
      'group-data-[variant=segmented]/tabs-list:group-data-[size=default]/tabs-list:px-3.5 group-data-[variant=segmented]/tabs-list:group-data-[size=default]/tabs-list:py-[7px] group-data-[variant=segmented]/tabs-list:group-data-[size=default]/tabs-list:text-sm',
      'group-data-[variant=segmented]/tabs-list:group-data-[size=sm]/tabs-list:px-2.5 group-data-[variant=segmented]/tabs-list:group-data-[size=sm]/tabs-list:py-1 group-data-[variant=segmented]/tabs-list:group-data-[size=sm]/tabs-list:text-[13px]',
      // underline: the list scrolls sideways, so the focus ring is drawn inside the tab
      'group-data-[variant=underline]/tabs-list:-mb-(--gh-border-width) group-data-[variant=underline]/tabs-list:border-b-3 group-data-[variant=underline]/tabs-list:border-transparent group-data-[variant=underline]/tabs-list:text-gh-muted group-data-[variant=underline]/tabs-list:focus-visible:-outline-offset-3 group-data-[variant=underline]/tabs-list:focus-visible:rounded-t-gh-sm',
      'group-data-[variant=underline]/tabs-list:hover:not-disabled:data-[state=inactive]:bg-(--gh-ghost-hover) group-data-[variant=underline]/tabs-list:hover:not-disabled:text-gh-text group-data-[variant=underline]/tabs-list:data-[state=active]:border-gh-text group-data-[variant=underline]/tabs-list:data-[state=active]:text-gh-text',
      'group-data-[variant=underline]/tabs-list:group-data-[size=default]/tabs-list:px-3.5 group-data-[variant=underline]/tabs-list:group-data-[size=default]/tabs-list:py-2.5 group-data-[variant=underline]/tabs-list:group-data-[size=default]/tabs-list:text-[15px]',
      'group-data-[variant=underline]/tabs-list:group-data-[size=sm]/tabs-list:px-2.5 group-data-[variant=underline]/tabs-list:group-data-[size=sm]/tabs-list:py-1.5 group-data-[variant=underline]/tabs-list:group-data-[size=sm]/tabs-list:text-[13px]',
      props.class,
    )"
    v-bind="forwardedProps"
  >
    <slot />
  </TabsTrigger>
</template>
