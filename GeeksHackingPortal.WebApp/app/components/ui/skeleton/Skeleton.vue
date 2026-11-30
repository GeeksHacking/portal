<script setup lang="ts">
import type { HTMLAttributes } from "vue"
import { cn } from "@/lib/utils"

interface SkeletonProps {
  class?: HTMLAttributes["class"]
}

const props = defineProps<SkeletonProps>()
</script>

<template>
  <div
    data-slot="skeleton"
    :class="cn('block animate-pulse rounded-gh-sm bg-gh-line-soft motion-reduce:animate-none motion-reduce:opacity-70', props.class)"
  />
</template>
