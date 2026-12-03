<script setup lang="ts">
import type { HTMLAttributes } from 'vue'
import { cn } from '@/lib/utils'

const props = defineProps<{
  class?: HTMLAttributes['class']
}>()
</script>

<template>
  <Icon
    name="material-symbols:progress-activity"
    role="status"
    aria-label="Loading"
    :class="cn('size-[1.15em] shrink-0 animate-spin motion-reduce:[animation-duration:2.5s]', props.class)"
  />
</template>
