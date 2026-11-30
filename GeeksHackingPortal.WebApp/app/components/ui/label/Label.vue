<script setup lang="ts">
import type { LabelProps } from "reka-ui"
import type { HTMLAttributes } from "vue"
import { reactiveOmit } from "@vueuse/core"
import { cn } from "@/lib/utils"
import { Label } from "reka-ui"

const props = defineProps<LabelProps & { class?: HTMLAttributes["class"] }>()

const delegatedProps = reactiveOmit(props, "class")
</script>

<template>
  <Label
    data-slot="label"
    v-bind="delegatedProps"
    :class="
      cn(
        'flex items-center gap-2 font-body text-sm leading-snug font-semibold tracking-(--gh-tracking) text-gh-text select-none group-data-[disabled=true]:text-gh-muted peer-disabled:cursor-not-allowed peer-disabled:text-gh-muted',
        props.class,
      )
    "
  >
    <slot />
  </Label>
</template>
