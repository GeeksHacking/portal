<script setup lang="ts">
import type { HTMLAttributes } from 'vue'
import { Textarea } from '@/components/ui/textarea'
import { cn } from '@/lib/utils'

const props = defineProps<{
  class?: HTMLAttributes['class']
}>()
</script>

<template>
  <Textarea
    data-slot="input-group-control"
    :class="cn(
      'flex-1 resize-none px-3.5 py-2.5',
      props.class,
    )"
  />
</template>
