<script setup lang="ts">
import type { LabelProps } from 'reka-ui'
import type { HTMLAttributes } from 'vue'
import { reactiveOmit } from '@vueuse/core'
import { Label } from 'reka-ui'
import { cn } from '@/lib/utils'

const props = defineProps<LabelProps & { class?: HTMLAttributes['class'] }>()

const delegatedProps = reactiveOmit(props, 'class')
</script>

<template>
  <Label
    data-slot="label"
    v-bind="delegatedProps"
    :class="
      cn(
        'flex items-center gap-2 font-body text-sm leading-snug font-semibold tracking-gh text-gh-text select-none group-data-[disabled=true]:text-gh-muted peer-disabled:cursor-not-allowed peer-disabled:text-gh-muted',
        props.class,
      )
    "
  >
    <slot />
  </Label>
</template>
