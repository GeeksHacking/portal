<script setup lang="ts">
/**
 * GBarList: horizontal bars, one per named row, on one baseline (teams per challenge, team
 * sizes). One series, so one ink colour and no legend: the heading says what's measured.
 * Pass rows in the order to show them: largest first for names, natural order for ordered
 * buckets. `muted` greys a row that's context rather than data (e.g. "No challenge yet").
 * The value sits at the bar's tip; `note` adds a short qualifier after the name.
 */
export interface GBarRow {
  key: string
  label: string
  value: number
  note?: string
  muted?: boolean
}

const props = defineProps<{
  rows: GBarRow[]
  label: string
  /** e.g. (n) => `${n} teams`, for the hover text */
  describe?: (value: number) => string
}>()

const max = computed(() => Math.max(1, ...props.rows.map(row => row.value)))
</script>

<template>
  <ul
    class="m-0 flex list-none flex-col gap-1.5 p-0"
    :aria-label="label"
  >
    <li
      v-for="row in rows"
      :key="row.key"
      class="grid grid-cols-[minmax(0,1fr)] items-center gap-x-3 gap-y-1 rounded-gh px-1 py-[3px] hover:bg-gh-ghost-hover min-[36rem]:grid-cols-[minmax(6rem,11rem)_minmax(0,1fr)]"
      :title="`${row.label}: ${describe ? describe(row.value) : row.value.toLocaleString()}`"
    >
      <span
        class="min-w-0 text-sm wrap-anywhere"
        :class="{ 'text-gh-muted': row.muted }"
      >
        {{ row.label }}
        <span
          v-if="row.note"
          class="ml-1 text-gh-sm text-gh-muted"
        >{{ row.note }}</span>
      </span>
      <!-- pr-12 leaves room for the value at the tip of the longest bar -->
      <span class="flex min-w-0 items-center gap-2 pr-12">
        <span
          class="h-4 flex-none rounded-r-[4px]"
          :class="row.muted ? 'bg-gh-viz-3' : 'bg-gh-viz-1'"
          :style="{ width: row.value ? `max(4px, ${(row.value / max) * 100}%)` : '0' }"
          aria-hidden="true"
        />
        <span class="-mr-12 flex-none text-sm font-bold tabular-nums">{{ row.value.toLocaleString() }}</span>
      </span>
    </li>
  </ul>
</template>

