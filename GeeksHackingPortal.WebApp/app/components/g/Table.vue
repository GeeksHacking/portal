<script setup lang="ts" generic="T extends Record<string, any>">
import type { GTableColumn, GTableSort } from '~/utils/g-table'
import { useElementSize, useScroll } from '@vueuse/core'
import { cn } from '@/lib/utils'

/**
 * GTable: a data table for organiser screens. Calm by design: no shadows, thin row dividers,
 * a sticky header in the label style, and a row tint on hover.
 *
 * Drop-in for the old <UTable :data :columns :virtualize>:
 * - columns: `{ accessorKey, header, id?, sortable?, align?, meta: { class: { th, td } } }`
 *   (see utils/g-table.ts). Cells render the raw value unless you fill `#<id>-cell="{ row, value }"`,
 *   where `row.original` is the item, as before. Headers can be replaced with `#<id>-header`.
 * - `virtualize` renders only the rows in view (plus `overscan`), for long lists. Rows should be
 *   roughly `estimateSize` px tall; give the table a max height (class="max-h-[42rem]") so it scrolls.
 * - Sortable columns sort on the client by `accessorKey`; bind `v-model:sort` to read or set it,
 *   or pass `manual-sort` and sort `data` yourself.
 * - `loading` shows skeleton rows and sets aria-busy; `#empty` (or `empty-title`) shows when there's no data.
 * - Pass `caption` (read by screen readers) so the table has a name.
 */
const props = withDefaults(defineProps<{
  data: T[]
  columns: GTableColumn<T>[]
  rowKey?: Extract<keyof T, string> | ((row: T, index: number) => string | number)
  caption?: string
  size?: 'sm' | 'md'
  loading?: boolean
  loadingRows?: number
  emptyTitle?: string
  emptyDescription?: string
  manualSort?: boolean
  virtualize?: boolean | { estimateSize?: number, overscan?: number }
}>(), {
  size: 'md',
  loadingRows: 5,
  emptyTitle: 'Nothing here yet',
})

const sort = defineModel<GTableSort | null>('sort', { default: null })

const sortedData = computed(() => {
  const current = sort.value
  if (!current || props.manualSort)
    return props.data
  const column = props.columns.find(c => gColumnId(c) === current.id)
  if (!column)
    return props.data
  const rows = props.data.map((row, index) => ({ row, index }))
  const isEmpty = (v: unknown) => v === null || v === undefined || v === ''
  rows.sort((a, b) => {
    const va = gCellValue(a.row, column)
    const vb = gCellValue(b.row, column)
    // empty values stay last whichever way we sort; ties keep their original order
    if (isEmpty(va) !== isEmpty(vb))
      return isEmpty(va) ? 1 : -1
    const result = gCompare(va, vb)
    return (current.desc ? -result : result) || a.index - b.index
  })
  return rows.map(r => r.row)
})

function toggleSort(column: GTableColumn<T>) {
  const id = gColumnId(column)
  if (sort.value?.id !== id)
    sort.value = { id, desc: false }
  else if (!sort.value.desc)
    sort.value = { id, desc: true }
  else
    sort.value = null
}

function ariaSort(column: GTableColumn<T>) {
  if (!column.sortable)
    return undefined
  if (sort.value?.id !== gColumnId(column))
    return 'none'
  return sort.value.desc ? 'descending' : 'ascending'
}

function sortIcon(column: GTableColumn<T>) {
  if (sort.value?.id !== gColumnId(column))
    return 'material-symbols:unfold-more-rounded'
  return sort.value.desc ? 'material-symbols:arrow-downward-rounded' : 'material-symbols:arrow-upward-rounded'
}

function keyFor(row: T, index: number) {
  if (typeof props.rowKey === 'function')
    return props.rowKey(row, index)
  if (props.rowKey)
    return row[props.rowKey] as string | number
  return index
}

// ---------- virtualisation: spacer rows above and below the rendered window ----------
const container = ref<HTMLElement | null>(null)
const { y: scrollTop } = useScroll(container)
const { height: viewportHeight } = useElementSize(container)

const virtual = computed(() => {
  if (!props.virtualize)
    return null
  const options = props.virtualize === true ? {} : props.virtualize
  return { estimateSize: options.estimateSize ?? 48, overscan: options.overscan ?? 8 }
})

const windowRange = computed(() => {
  const total = sortedData.value.length
  const v = virtual.value
  if (!v)
    return { start: 0, end: total }
  const height = viewportHeight.value || 600
  const start = Math.max(0, Math.floor(scrollTop.value / v.estimateSize) - v.overscan)
  const end = Math.min(total, Math.ceil((scrollTop.value + height) / v.estimateSize) + v.overscan)
  return { start, end }
})

const visibleRows = computed(() => {
  const { start, end } = windowRange.value
  return sortedData.value.slice(start, end).map((row, i) => ({ row, index: start + i }))
})
const padTop = computed(() => (virtual.value ? windowRange.value.start * virtual.value.estimateSize : 0))
const padBottom = computed(() => (virtual.value ? (sortedData.value.length - windowRange.value.end) * virtual.value.estimateSize : 0))

const colCount = computed(() => Math.max(1, props.columns.length))

// ---------- cell classes; a column's own meta classes win (merged with cn) ----------
const ALIGN = { left: 'text-left', center: 'text-center', right: 'text-right tabular-nums' }
function thClass(column: GTableColumn<T>) {
  return cn(
    'sticky top-0 z-1 border-gh-b border-gh-line bg-gh-sunken text-xs leading-[1.3] font-semibold tracking-gh-label whitespace-nowrap uppercase',
    props.size === 'sm' ? 'px-2.5 py-2' : 'px-3.5 py-2.5',
    sort.value?.id === gColumnId(column) ? 'text-gh-text' : 'text-gh-muted',
    ALIGN[column.align ?? 'left'],
    column.meta?.class?.th,
  )
}
function tdClass(column?: GTableColumn<T>) {
  return cn(
    'border-b border-gh-line-soft align-middle group-last/row:border-b-0 group-hover/row:bg-gh-ghost-hover',
    props.size === 'sm' ? 'px-2.5 py-[7px]' : 'px-3.5 py-3',
    column && ALIGN[column.align ?? 'left'],
    column?.meta?.class?.td,
  )
}

function formatValue(value: unknown) {
  if (value === null || value === undefined || value === '')
    return '–'
  return typeof value === 'number' ? value.toLocaleString() : String(value)
}
</script>

<template>
  <div
    ref="container"
    class="relative w-full overflow-auto font-body tracking-gh text-gh-text"
  >
    <table
      class="w-full border-separate border-spacing-0 leading-[1.4]"
      :class="size === 'sm' ? 'text-gh-sm' : 'text-sm'"
      :aria-busy="loading || undefined"
      :aria-rowcount="virtual ? sortedData.length + 1 : undefined"
    >
      <caption
        v-if="caption"
        class="sr-only"
      >
        {{ caption }}
      </caption>
      <thead>
        <tr :aria-rowindex="virtual ? 1 : undefined">
          <th
            v-for="column in columns"
            :key="gColumnId(column)"
            scope="col"
            :class="thClass(column)"
            :aria-sort="ariaSort(column)"
          >
            <slot
              :name="`${gColumnId(column)}-header`"
              :column="column"
            >
              <button
                v-if="column.sortable"
                type="button"
                class="-mx-1.5 -my-1 inline-flex cursor-pointer items-center gap-1 rounded-gh-sm bg-transparent px-1.5 py-1 tracking-[inherit] text-inherit uppercase hover:bg-gh-ghost-hover hover:text-gh-text focus-visible:outline-3 focus-visible:outline-offset-1 focus-visible:outline-gh-focus"
                @click="toggleSort(column)"
              >
                {{ column.header }}
                <Icon
                  :name="sortIcon(column)"
                  class="size-[15px] flex-none"
                  :class="{ 'opacity-60': sort?.id !== gColumnId(column) }"
                  aria-hidden="true"
                />
              </button>
              <template v-else>
                {{ column.header }}
              </template>
            </slot>
          </th>
        </tr>
      </thead>
      <tbody>
        <template v-if="loading">
          <tr
            v-for="n in loadingRows"
            :key="`loading-${n}`"
            class="group/row"
          >
            <td
              v-for="column in columns"
              :key="gColumnId(column)"
              :class="tdClass()"
            >
              <Skeleton
                class="h-[0.9em] rounded-[4px]"
                :style="{ width: `${50 + ((n * 17 + gColumnId(column).length * 7) % 40)}%` }"
              />
            </td>
          </tr>
        </template>
        <tr v-else-if="!sortedData.length">
          <td
            :colspan="colCount"
            class="p-0"
          >
            <slot name="empty">
              <Empty
                class="gap-2 px-4 py-6"
              >
                <EmptyHeader>
                  <EmptyMedia variant="icon" class="mb-1 size-10 [&_.iconify]:size-[18px]">
                    <Icon name="material-symbols:inbox-rounded" aria-hidden="true" />
                  </EmptyMedia>
                  <EmptyTitle class="text-gh-md">
                    {{ emptyTitle }}
                  </EmptyTitle>
                  <EmptyDescription>{{ emptyDescription }}</EmptyDescription>
                </EmptyHeader>
              </Empty>
            </slot>
          </td>
        </tr>
        <template v-else>
          <tr
            v-if="padTop"
            aria-hidden="true"
            :style="{ height: `${padTop}px` }"
          >
            <td
              :colspan="colCount"
              class="p-0"
            />
          </tr>
          <tr
            v-for="{ row, index } in visibleRows"
            :key="keyFor(row, index)"
            class="group/row"
            :aria-rowindex="virtual ? index + 2 : undefined"
            :style="virtual ? { height: `${virtual.estimateSize}px` } : undefined"
          >
            <td
              v-for="column in columns"
              :key="gColumnId(column)"
              :class="tdClass(column)"
            >
              <slot
                :name="`${gColumnId(column)}-cell`"
                :row="{ original: row, index }"
                :value="gCellValue(row, column)"
              >
                {{ formatValue(gCellValue(row, column)) }}
              </slot>
            </td>
          </tr>
          <tr
            v-if="padBottom"
            aria-hidden="true"
            :style="{ height: `${padBottom}px` }"
          >
            <td
              :colspan="colCount"
              class="p-0"
            />
          </tr>
        </template>
      </tbody>
    </table>
  </div>
</template>
