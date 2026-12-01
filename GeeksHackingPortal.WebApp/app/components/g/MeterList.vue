<script setup lang="ts">
/**
 * GMeterList: several ratios, one per named row, each against its own whole
 * ("Finished the form: 31 of 40"). Bars share one width so rows compare.
 * Ink fill on a track from the same ramp; the figures are always printed, so the bar never
 * carries a value alone. A row with no whole (total 0) shows a dash and an empty track.
 */
export interface GMeterRow {
  key: string
  label: string
  value: number
  total: number
  hint?: string
}

defineProps<{
  rows: GMeterRow[]
  label?: string
}>()

function pct(row: GMeterRow) {
  return row.total > 0 ? Math.min(100, (row.value / row.total) * 100) : 0
}
function pctText(row: GMeterRow) {
  if (row.total <= 0)
    return '–'
  const p = (row.value / row.total) * 100
  return p > 0 && p < 1 ? '<1%' : `${Math.round(p)}%`
}
</script>

<template>
  <ul
    class="m-0 flex list-none flex-col gap-3.5 p-0"
    :aria-label="label"
  >
    <li
      v-for="row in rows"
      :key="row.key"
      class="group flex flex-col gap-1.5"
      :title="row.total > 0 ? `${row.label}: ${row.value.toLocaleString()} of ${row.total.toLocaleString()} (${pctText(row)})` : undefined"
    >
      <div class="flex flex-wrap items-baseline justify-between gap-x-3 gap-y-0.5">
        <span class="min-w-0">{{ row.label }}</span>
        <span class="inline-flex items-baseline gap-2 tabular-nums">
          <strong>{{ pctText(row) }}</strong>
          <span class="text-gh-sm text-gh-muted">{{ row.value.toLocaleString() }} of {{ row.total.toLocaleString() }}</span>
        </span>
      </div>
      <div
        class="h-2.5 overflow-hidden rounded-gh-pill bg-gh-viz-track group-hover:outline group-hover:outline-offset-1 group-hover:outline-gh-line"
        aria-hidden="true"
      >
        <span
          class="block h-full rounded-r-[4px] bg-gh-viz-1"
          :style="{ width: `${pct(row)}%` }"
        />
      </div>
      <p
        v-if="row.hint"
        class="m-0 text-gh-sm text-gh-muted"
      >
        {{ row.hint }}
      </p>
    </li>
  </ul>
</template>

