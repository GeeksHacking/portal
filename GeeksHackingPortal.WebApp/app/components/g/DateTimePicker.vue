<script setup lang="ts">
import type { DateValue } from '@internationalized/date'
import { CalendarDate, CalendarDateTime, getLocalTimeZone, parseDateTime, today } from '@internationalized/date'
import { DateFieldInput, DateFieldRoot } from 'reka-ui'

/**
 * GDateTimePicker: a date and time, typed or picked from a calendar, in the portal's style.
 *
 * - `v-model` is a local date-time string `YYYY-MM-DDTHH:mm` (what `<input type="datetime-local">`
 *   gives, so it drops in for one), or '' when empty. No time zone: the forms treat it as SGT.
 * - The box has a segment per part (day, month, year, hour, minute) that you type into or change
 *   with the arrow keys; the calendar button opens a month grid plus the time.
 * - Built from reka's DateField (the typed segments; shadcn has none) plus shadcn's Popover,
 *   Calendar, Select and Button for the pop-up.
 * - Inside a <Field>, pass `id`, `invalid`, `required`, `disabled` and `aria-describedby` like any
 *   control; the label (`for` = id) names the group of segments.
 * - `min` / `max` (same string format) grey out days outside the range.
 */
defineOptions({ inheritAttrs: false })

const props = withDefaults(defineProps<{
  invalid?: boolean
  disabled?: boolean
  required?: boolean
  id?: string
  min?: string
  max?: string
  /** formatting and day order; the portal's events are in Singapore */
  locale?: string
}>(), {
  locale: 'en-SG',
})

const model = defineModel<string | null>()

const attrs = useAttrs()
// segments only say "day", "month"…: name the group after the <label for="id"> (or aria-label)
const groupLabel = ref<string>()
onMounted(() => {
  if (!attrs['aria-label'] && props.id)
    groupLabel.value = document.querySelector(`label[for="${props.id}"]`)?.textContent?.replace(/\s*\*$/, '').trim() || undefined
})

function toDate(value: string | null | undefined): CalendarDateTime | undefined {
  if (!value)
    return undefined
  try {
    return parseDateTime(value.slice(0, 16))
  }
  catch {
    return undefined
  }
}

function toString(value: DateValue | null | undefined) {
  if (!value)
    return ''
  const dt = 'hour' in value ? value : new CalendarDateTime(value.year, value.month, value.day)
  return dt.toString().slice(0, 16)
}

const value = computed<DateValue | undefined>({
  get: () => toDate(model.value),
  set: (next) => {
    // a day picked before any time is set lands at 09:00 rather than midnight
    if (next && !model.value && 'hour' in next && next.hour === 0 && next.minute === 0)
      next = (next as CalendarDateTime).set({ hour: 9 })
    model.value = toString(next)
  },
})
// ---- the pop-up's time dropdowns (12-hour clock, minutes in 5s) ---------------------------------
function setTime(hour: number, minute: number) {
  const current = value.value
  if (current && 'hour' in current)
    value.value = current.set({ hour, minute })
}
const hour24 = computed(() => (value.value && 'hour' in value.value ? value.value.hour : 9))
const currentMinute = computed(() => (value.value && 'minute' in value.value ? value.value.minute : 0))

const hour12 = computed<number>({
  get: () => hour24.value % 12 || 12,
  set: h => setTime((h % 12) + (period.value === 'PM' ? 12 : 0), currentMinute.value),
})
const minute = computed<number>({
  get: () => currentMinute.value,
  set: m => setTime(hour24.value, m),
})
const period = computed<'AM' | 'PM'>({
  get: () => (hour24.value < 12 ? 'AM' : 'PM'),
  set: p => setTime((hour24.value % 12) + (p === 'PM' ? 12 : 0), currentMinute.value),
})

const hourItems = Array.from({ length: 12 }, (_, i) => ({ label: String(i + 1), value: i + 1 }))
const periodItems = [{ label: 'AM', value: 'AM' }, { label: 'PM', value: 'PM' }]
// every 5 minutes, plus the saved minute when it's off that grid (e.g. 9:47)
const minuteItems = computed(() => {
  const steps = Array.from({ length: 12 }, (_, i) => i * 5)
  if (!steps.includes(currentMinute.value))
    steps.push(currentMinute.value)
  return steps.sort((a, b) => a - b).map(m => ({ label: String(m).padStart(2, '0'), value: m }))
})

const minValue = computed(() => toDate(props.min))
const maxValue = computed(() => toDate(props.max))
// the month the calendar shows: set each time it opens (see openingMonth)
function todayAtNine() {
  const t = today(getLocalTimeZone())
  return new CalendarDateTime(t.year, t.month, t.day, 9, 0)
}
const placeholder = ref<DateValue>(todayAtNine())
/** Open on the chosen date's month; when empty, on the earliest allowed date if that's later
 * than today (an end time opens on its start's month), else today. */
function openingMonth(): DateValue {
  if (value.value)
    return value.value
  const now = todayAtNine()
  return minValue.value && minValue.value.compare(now) > 0 ? minValue.value : now
}

// the calendar works in whole days; picking one keeps the time already set (or 09:00)
const calendarDay = computed<DateValue | undefined>({
  get: () => value.value ? new CalendarDate(value.value.year, value.value.month, value.value.day) : undefined,
  set: (day) => {
    if (!day)
      return
    const current = value.value && 'hour' in value.value ? value.value : undefined
    value.value = new CalendarDateTime(day.year, day.month, day.day, current?.hour ?? 9, current?.minute ?? 0)
  },
})
const calendarPlaceholder = ref<DateValue>(new CalendarDate(placeholder.value.year, placeholder.value.month, 1))
const asDay = (d?: DateValue) => d ? new CalendarDate(d.year, d.month, d.day) : undefined

const open = ref(false)
const root = ref<HTMLElement | null>(null)
watch(open, (isOpen) => {
  if (isOpen) {
    placeholder.value = openingMonth()
    calendarPlaceholder.value = asDay(placeholder.value)!
    makeRoomBelow()
  }
})

/**
 * The calendar opens centred under the field, and flips above it when there isn't room below.
 * To keep it below where possible, scroll the form up just enough before it opens (never so far
 * that the field itself leaves the top). Near the end of a page that can't scroll further it
 * still flips, which keeps it on screen. Runs before the calendar is placed, so it doesn't jump.
 */
const CALENDAR_ROOM = 440 // calendar ≈ 410px tall + offset + edge padding
function scrollParentOf(el: HTMLElement): HTMLElement | null {
  for (let node = el.parentElement; node; node = node.parentElement) {
    const { overflowY } = getComputedStyle(node)
    if ((overflowY === 'auto' || overflowY === 'scroll') && node.scrollHeight > node.clientHeight)
      return node
  }
  return null
}
function makeRoomBelow() {
  const el = root.value
  if (!el || typeof window === 'undefined')
    return
  const scroller = scrollParentOf(el)
  const area = scroller?.getBoundingClientRect()
  const rect = el.getBoundingClientRect()
  const bottomEdge = Math.min(window.innerHeight, area?.bottom ?? window.innerHeight)
  const topEdge = Math.max(0, area?.top ?? 0)
  const lack = CALENDAR_ROOM - (bottomEdge - rect.bottom)
  if (lack <= 0)
    return
  const by = Math.min(lack, rect.top - topEdge - 8)
  if (by > 0)
    (scroller ?? document.scrollingElement)?.scrollBy({ top: by })
}

const wrapperAttrs = computed(() => ({ class: attrs.class, style: attrs.style }))
const fieldAttrs = computed(() => {
  const { class: _class, style: _style, ...rest } = attrs
  return rest
})
</script>

<template>
  <Popover v-model:open="open">
    <div
      ref="root"
      class="w-full"
      v-bind="wrapperAttrs"
    >
      <!-- the calendar opens centred under the whole field, not beside the small calendar button -->
      <PopoverAnchor as-child>
        <DateFieldRoot
          :id="id"
          v-slot="{ segments }"
          v-model="value"
          v-model:placeholder="placeholder"
          granularity="minute"
          :locale="locale"
          :min-value="minValue"
          :max-value="maxValue"
          :disabled="disabled"
          :required="required"
          class="gh-field flex min-h-11 w-full items-center gap-2 py-0 pr-1.5 pl-3.5 text-[15px] tabular-nums"
          role="group"
          :aria-label="groupLabel"
          :aria-invalid="invalid || undefined"
          :data-disabled="disabled || undefined"
          v-bind="fieldAttrs"
        >
          <div class="g-dtp__segments">
            <template
              v-for="item in segments"
              :key="item.part"
            >
              <DateFieldInput
                v-if="item.part === 'literal'"
                :part="item.part"
                class="g-dtp__literal"
              >
                {{ item.value }}
              </DateFieldInput>
              <DateFieldInput
                v-else
                :part="item.part"
                class="g-dtp__segment"
                :class="{ 'g-dtp__segment--empty': !value }"
              >
                {{ item.value }}
              </DateFieldInput>
            </template>
          </div>
          <PopoverTrigger as-child>
            <Button
              variant="ghost"
              size="icon-sm"
              class="text-gh-muted hover:text-gh-text [&_.iconify]:size-5"
              aria-label="Choose date and time"
              :disabled="disabled"
            >
              <Icon name="material-symbols:calendar-month-rounded" aria-hidden="true" />
            </Button>
          </PopoverTrigger>
        </DateFieldRoot>
      </PopoverAnchor>
    </div>

    <PopoverContent
      class="w-auto p-0"
      side="bottom"
      :side-offset="6"
      align="center"
      :collision-padding="12"
    >
      <Calendar
        v-model="calendarDay"
        v-model:placeholder="calendarPlaceholder"
        :locale="locale"
        :min-value="asDay(minValue)"
        :max-value="asDay(maxValue)"
        :disabled="disabled"
        fixed-weeks
      />
      <div class="flex flex-wrap items-center gap-2 border-t-(length:--gh-border-width) border-gh-line-soft px-3 py-2.5">
        <span
          :id="`${id ?? 'g-dtp'}-time-label`"
          class="text-sm font-semibold"
        >Time</span>
        <div
          class="flex items-center gap-1"
          role="group"
          :aria-labelledby="`${id ?? 'g-dtp'}-time-label`"
        >
          <Select
            v-model="hour12"
            :disabled="disabled || !value"
          >
            <SelectTrigger
              size="sm"
              aria-label="Hour"
              class="w-[4.25rem]"
            >
              <SelectValue />
            </SelectTrigger>
            <SelectContent>
              <SelectItem
                v-for="item in hourItems"
                :key="item.value"
                :value="item.value"
              >
                {{ item.label }}
              </SelectItem>
            </SelectContent>
          </Select>
          <span
            class="font-bold"
            aria-hidden="true"
          >:</span>
          <Select
            v-model="minute"
            :disabled="disabled || !value"
          >
            <SelectTrigger
              size="sm"
              aria-label="Minute"
              class="w-[4.25rem]"
            >
              <SelectValue />
            </SelectTrigger>
            <SelectContent>
              <SelectItem
                v-for="item in minuteItems"
                :key="item.value"
                :value="item.value"
              >
                {{ item.label }}
              </SelectItem>
            </SelectContent>
          </Select>
          <Select
            v-model="period"
            :disabled="disabled || !value"
          >
            <SelectTrigger
              size="sm"
              aria-label="AM or PM"
              class="ml-1 w-[4.75rem]"
            >
              <SelectValue />
            </SelectTrigger>
            <SelectContent>
              <SelectItem
                v-for="item in periodItems"
                :key="item.value"
                :value="item.value"
              >
                {{ item.label }}
              </SelectItem>
            </SelectContent>
          </Select>
        </div>
        <Button
          size="sm"
          class="ml-auto"
          @click="open = false"
        >
          Done
        </Button>
      </div>
    </PopoverContent>
  </Popover>
</template>

<style>
/* the typed segments: one per part (day, month, year, hour, minute) */
.g-dtp__segments {
  display: flex;
  flex: 1;
  flex-wrap: wrap;
  align-items: center;
  min-width: 0;
}
.g-dtp__segment {
  padding: 2px 1px;
  border-radius: 4px;
  outline: none;
  caret-color: transparent;
}
.g-dtp__segment[data-placeholder],
.g-dtp__segment--empty {
  color: var(--gh-text-subtle);
}
/* the part being typed into: the brand's yellow */
.g-dtp__segment:focus {
  background: var(--gh-accent);
  color: var(--gh-on-accent);
}
.g-dtp__literal {
  padding: 0;
  white-space: pre;
  color: var(--gh-text-muted);
}
</style>
