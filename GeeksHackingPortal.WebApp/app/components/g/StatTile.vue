<script setup lang="ts">
import type { RouteLocationRaw } from 'vue-router'

/**
 * GStatTile: one headline number (KPI) with its label.
 *
 * - `highlight` marks the single number that matters most in a view (one per view at most).
 * - `change` is a short comparison such as "+12 since yesterday"; `trend` picks the arrow. It stays
 *   neutral grey: more isn't always good, so it doesn't borrow the green/red status colours.
 * - `loading` swaps the value for skeletons and sets aria-busy.
 * - `to` makes the whole tile a link to the detail view; it lifts on hover like a button.
 */
const props = withDefaults(defineProps<{
  label: string
  value?: string | number | null
  unit?: string
  hint?: string
  icon?: string
  change?: string
  trend?: 'up' | 'down' | 'flat'
  highlight?: boolean
  loading?: boolean
  to?: RouteLocationRaw
}>(), {
  trend: 'flat',
})

const NuxtLink = resolveComponent('NuxtLink')

const formatted = computed(() => {
  if (props.value === null || props.value === undefined || props.value === '')
    return '–'
  return typeof props.value === 'number' ? props.value.toLocaleString() : props.value
})

const trendIcon = computed(() => ({
  up: 'material-symbols:north-east-rounded',
  down: 'material-symbols:south-east-rounded',
  flat: 'material-symbols:arrow-forward-rounded',
})[props.trend])
</script>

<template>
  <component
    :is="to ? NuxtLink : 'div'"
    :to="to"
    class="block min-w-0 rounded-gh"
    :class="to && 'cursor-pointer transition-[transform,box-shadow] duration-(--gh-dur-press) ease-(--ease-gh) gh-focus-visible focus-visible:outline-offset-3 hover:-translate-0.5 hover:shadow-gh-md active:translate-0 active:shadow-none'"
    :aria-busy="loading || undefined"
  >
    <Card
      class="h-full gap-0 p-5"
      :class="{ 'border-gh-highlight-edge bg-gh-highlight': highlight }"
    >
      <div class="flex items-center justify-between gap-2">
        <span class="font-body text-xs leading-[1.3] font-semibold tracking-gh-label text-gh-muted uppercase">{{ label }}</span>
        <Icon
          v-if="icon"
          :name="icon"
          class="size-[18px] flex-none text-gh-muted"
          aria-hidden="true"
        />
      </div>
      <template v-if="loading">
        <Skeleton class="mt-2.5 h-10 w-[55%]" />
        <Skeleton
          class="mt-2.5 h-[0.9em] w-2/5 rounded-[4px]"
        />
        <span class="sr-only">Loading {{ label }}</span>
      </template>
      <template v-else>
        <p
          class="mt-2 mb-0 font-display text-gh-stat leading-[1.05] font-bold tabular-nums"
          :class="highlight ? 'text-gh-highlight-ink' : 'text-gh-text'"
        >
          {{ formatted }}<span
            v-if="unit"
            class="font-body text-gh-md font-semibold text-gh-muted"
          > {{ unit }}</span>
        </p>
        <p
          v-if="change"
          class="mt-1.5 mb-0 flex items-center gap-1 text-gh-sm font-semibold text-gh-muted"
        >
          <Icon
            :name="trendIcon"
            class="size-[15px]"
            aria-hidden="true"
          />
          <span>{{ change }}</span>
        </p>
        <p
          v-if="hint"
          class="mt-1 mb-0 text-gh-sm text-gh-muted"
        >
          {{ hint }}
        </p>
      </template>
    </Card>
  </component>
</template>

