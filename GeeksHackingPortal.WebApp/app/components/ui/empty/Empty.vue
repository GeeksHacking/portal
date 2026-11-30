<script setup lang="ts">
import type { HTMLAttributes } from "vue"
import { cn } from "@/lib/utils"

const props = defineProps<{
  class?: HTMLAttributes["class"]
}>()
</script>

<template>
  <div
    data-slot="empty"
    :class="cn(
      'flex min-w-0 flex-1 flex-col items-center justify-center gap-3 rounded-gh px-6 py-10 text-center font-body tracking-(--gh-tracking) text-gh-text [&.border-dashed]:border-(length:--gh-border-width) [&.border-dashed]:border-gh-subtle',
      props.class,
    )"
  >
    <slot />
  </div>
</template>
