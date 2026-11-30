<script setup lang="ts">
import type { HTMLAttributes } from "vue"
import { cn } from "@/lib/utils"

const props = defineProps<{
  class?: HTMLAttributes["class"]
}>()
</script>

<template>
  <div
    data-slot="card"
    :class="
      cn(
        'flex min-w-0 flex-col gap-5 rounded-gh border-(length:--gh-border-width) border-gh-line bg-card py-5 text-card-foreground',
        props.class,
      )
    "
  >
    <slot />
  </div>
</template>
