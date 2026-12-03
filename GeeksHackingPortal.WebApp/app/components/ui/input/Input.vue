<script setup lang="ts">
import type { HTMLAttributes } from 'vue'
import { useVModel } from '@vueuse/core'
import { cn } from '@/lib/utils'

const props = defineProps<{
  defaultValue?: string | number
  modelValue?: string | number | null
  class?: HTMLAttributes['class']
}>()

const emits = defineEmits<{
  (e: 'update:modelValue', payload: string | number): void
}>()

const modelValue = useVModel(props, 'modelValue', emits, {
  passive: true,
  defaultValue: props.defaultValue,
})
</script>

<template>
  <input
    v-model="modelValue"
    data-slot="input"
    :class="cn(
      'gh-field w-full min-w-0 min-h-11 px-3.5 text-[15px] file:mr-3 file:h-7 file:border-0 file:bg-transparent file:text-sm file:font-semibold file:text-foreground selection:bg-primary selection:text-primary-foreground',
      props.class,
    )"
  >
</template>
