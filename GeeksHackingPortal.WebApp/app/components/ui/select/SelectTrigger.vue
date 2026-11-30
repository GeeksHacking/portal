<script setup lang="ts">
import type { SelectTriggerProps } from "reka-ui"
import type { HTMLAttributes } from "vue"
import { reactiveOmit } from "@vueuse/core"
import { cn } from "@/lib/utils"
import { SelectIcon, SelectTrigger, useForwardProps } from "reka-ui"

const props = withDefaults(
  defineProps<SelectTriggerProps & { class?: HTMLAttributes["class"], size?: "sm" | "default" }>(),
  { size: "default" },
)

const delegatedProps = reactiveOmit(props, "class", "size")
const forwardedProps = useForwardProps(delegatedProps)
</script>

<template>
  <SelectTrigger
    data-slot="select-trigger"
    :data-size="size"
    v-bind="forwardedProps"
    :class="cn(
      `gh-field flex w-full cursor-pointer items-center justify-between gap-2 text-left whitespace-nowrap data-[size=default]:min-h-11 data-[size=default]:px-3.5 data-[size=default]:text-[15px] data-[size=sm]:min-h-[34px] data-[size=sm]:px-2.5 data-[size=sm]:text-[13px] *:data-[slot=select-value]:line-clamp-1 *:data-[slot=select-value]:flex *:data-[slot=select-value]:flex-1 *:data-[slot=select-value]:items-center *:data-[slot=select-value]:gap-2 [&_.iconify]:size-[1.1em] [&_.iconify]:shrink-0 [&_.iconify]:text-gh-muted disabled:[&_.iconify]:text-gh-disabled`,
      props.class,
    )"
  >
    <slot />
    <SelectIcon as-child>
      <Icon name="material-symbols:keyboard-arrow-down-rounded" class="transition-transform duration-(--gh-dur-fast) [[data-state=open]>&]:rotate-180" />
    </SelectIcon>
  </SelectTrigger>
</template>
