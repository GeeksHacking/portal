<script lang="ts" setup>
import type { CalendarCellTriggerProps } from 'reka-ui'
import type { HTMLAttributes } from 'vue'
import { reactiveOmit } from '@vueuse/core'
import { CalendarCellTrigger, useForwardProps } from 'reka-ui'
import { buttonVariants } from '@/components/ui/button'
import { cn } from '@/lib/utils'

const props = withDefaults(defineProps<CalendarCellTriggerProps & { class?: HTMLAttributes['class'] }>(), {
  as: 'button',
})

const delegatedProps = reactiveOmit(props, 'class')

const forwardedProps = useForwardProps(delegatedProps)
</script>

<template>
  <CalendarCellTrigger
    data-slot="calendar-cell-trigger"
    :class="cn(
      buttonVariants({ variant: 'ghost' }),
      'size-9 p-0 text-sm font-normal cursor-pointer aria-selected:opacity-100',
      '[&[data-today]:not([data-selected])]:border-gh-line [&[data-today]:not([data-selected])]:font-semibold',
      // Selected
      'data-[selected]:border-gh-on-accent data-[selected]:bg-primary data-[selected]:font-semibold data-[selected]:text-primary-foreground [&[data-selected]:hover]:bg-primary',
      // Disabled
      'data-[disabled]:cursor-not-allowed data-[disabled]:text-gh-disabled',
      // Unavailable
      'data-[unavailable]:text-gh-disabled data-[unavailable]:line-through',
      // Outside months
      'data-[outside-view]:text-gh-subtle',
      props.class,
    )"
    v-bind="forwardedProps"
  >
    <slot />
  </CalendarCellTrigger>
</template>
