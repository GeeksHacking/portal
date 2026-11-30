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
      class="g-stat h-full gap-0 p-5"
      :class="{ 'g-stat--highlight border-gh-highlight-edge bg-gh-highlight': highlight }"
    >
      <div class="g-stat__top">
        <span class="g-stat__label">{{ label }}</span>
        <Icon
          v-if="icon"
          :name="icon"
          class="g-stat__icon"
          aria-hidden="true"
        />
      </div>
      <template v-if="loading">
        <Skeleton class="g-stat__skeleton-value" />
        <Skeleton
          class="g-stat__skeleton-line h-[0.9em] rounded-[4px]"
        />
        <span class="sr-only">Loading {{ label }}</span>
      </template>
      <template v-else>
        <p class="g-stat__value">
          {{ formatted }}<span
            v-if="unit"
            class="g-stat__unit"
          > {{ unit }}</span>
        </p>
        <p
          v-if="change"
          class="g-stat__change"
        >
          <Icon
            :name="trendIcon"
            class="g-stat__trend"
            aria-hidden="true"
          />
          <span>{{ change }}</span>
        </p>
        <p
          v-if="hint"
          class="g-stat__hint"
        >
          {{ hint }}
        </p>
      </template>
    </Card>
  </component>
</template>

<style scoped>
.g-stat__top {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 8px;
}
.g-stat__label {
  font-family: var(--font-body);
  font-size: 12px;
  font-weight: 600;
  line-height: 1.3;
  letter-spacing: 0.12em;
  text-transform: uppercase;
  color: var(--gh-text-muted);
}
.g-stat__icon {
  flex: none;
  width: 18px;
  height: 18px;
  color: var(--gh-text-muted);
}
.g-stat__value {
  margin: 8px 0 0;
  font-family: var(--font-display);
  font-size: 40px;
  font-weight: 700;
  line-height: 1.05;
  font-variant-numeric: tabular-nums;
  color: var(--gh-text);
}
.g-stat--highlight .g-stat__value {
  color: var(--gh-highlight-ink);
}
.g-stat__unit {
  font-family: var(--font-body);
  font-size: 15px;
  font-weight: 600;
  color: var(--gh-text-muted);
}
.g-stat__change {
  display: flex;
  align-items: center;
  gap: 4px;
  margin: 6px 0 0;
  font-size: 13px;
  font-weight: 600;
  color: var(--gh-text-muted);
}
.g-stat__trend {
  width: 15px;
  height: 15px;
}
.g-stat__hint {
  margin: 4px 0 0;
  font-size: 13px;
  color: var(--gh-text-muted);
}
.g-stat__skeleton-value {
  width: 55%;
  height: 40px;
  margin-top: 10px;
}
.g-stat__skeleton-line {
  width: 40%;
  margin-top: 10px;
}
</style>
