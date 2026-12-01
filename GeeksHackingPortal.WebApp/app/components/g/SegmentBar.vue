<script setup lang="ts">
/**
 * GSegmentBar: one whole split into parts (<= 6), as a thin bar with the figures listed under it.
 *
 * The list is the readable form (name, count, share, optional note) and the bar is a picture of
 * it, so the bar is hidden from screen readers. Pointing at a part of the bar or a row highlights
 * both. Tones: status tones (`ok`, `pending`, `err`) only where the part means that state; the
 * ink ramp (`ink`, `ink-2`, `ink-3`) otherwise, darkest first for ordered parts. Yellow and the
 * lightest grey are faint on the card, which is why the list always names every part.
 */
export interface GSegmentPart {
  key: string
  label: string
  value: number
  tone: 'ok' | 'pending' | 'err' | 'ink' | 'ink-2' | 'ink-3'
  icon?: string
  note?: string
}

const props = defineProps<{
  parts: GSegmentPart[]
  /** names the bar, e.g. "Participants by status" */
  label: string
  /** noun for the counts, e.g. "people" */
  unit?: string
}>()

const TONES: Record<GSegmentPart['tone'], string> = {
  'ok': 'bg-gh-ok',
  'pending': 'bg-gh-accent',
  'err': 'bg-gh-err',
  'ink': 'bg-gh-viz-1',
  'ink-2': 'bg-gh-viz-2',
  'ink-3': 'bg-gh-viz-3',
}

const total = computed(() => props.parts.reduce((sum, part) => sum + Math.max(0, part.value), 0))
const shown = computed(() => props.parts.filter(part => part.value > 0))
const hovered = ref<string | null>(null)

function share(value: number) {
  if (!total.value)
    return '0%'
  const pct = (value / total.value) * 100
  return pct > 0 && pct < 1 ? '<1%' : `${Math.round(pct)}%`
}
</script>

<template>
  <div class="flex flex-col gap-3">
    <div
      class="flex h-3.5 gap-0.5 overflow-hidden rounded-gh-pill border-gh border-gh-line p-0.5"
      :class="total ? 'bg-gh-surface' : 'bg-gh-viz-track'"
      aria-hidden="true"
    >
      <span
        v-for="part in shown"
        :key="part.key"
        class="h-full min-w-[3px] flex-[1_1_0] rounded-gh-pill transition-opacity duration-(--gh-dur-fast) ease-gh"
        :class="[TONES[part.tone], { 'opacity-35': hovered && hovered !== part.key }]"
        :style="{ flexGrow: part.value }"
        :title="`${part.label}: ${part.value.toLocaleString()} (${share(part.value)})`"
        @pointerenter="hovered = part.key"
        @pointerleave="hovered = null"
      />
    </div>
    <ul
      class="m-0 flex list-none flex-col p-0"
      :aria-label="label"
    >
      <li
        v-for="part in parts"
        :key="part.key"
        class="grid items-center gap-2.5 rounded-gh border-gh-t border-gh-line-soft px-1.5 py-[7px] first:border-t-0"
        :class="[
          part.icon ? 'grid-cols-[12px_auto_minmax(0,1fr)_auto_3.25rem]' : 'grid-cols-[12px_minmax(0,1fr)_auto_3.25rem]',
          { 'bg-gh-ghost-hover': hovered === part.key },
        ]"
        @pointerenter="hovered = part.key"
        @pointerleave="hovered = null"
      >
        <span
          class="size-3 rounded-[3px] inset-ring inset-ring-gh-line-soft"
          :class="TONES[part.tone]"
          aria-hidden="true"
        />
        <Icon
          v-if="part.icon"
          :name="part.icon"
          class="size-[18px] text-gh-muted"
          aria-hidden="true"
        />
        <span class="min-w-0 wrap-anywhere">
          {{ part.label }}
          <span
            v-if="part.note"
            class="ml-1.5 text-gh-sm text-gh-muted"
          >{{ part.note }}</span>
        </span>
        <span class="text-right font-bold tabular-nums">{{ part.value.toLocaleString() }}<span class="sr-only"> {{ unit }}</span></span>
        <span class="text-right text-gh-sm text-gh-muted tabular-nums">{{ share(part.value) }}</span>
      </li>
    </ul>
  </div>
</template>

