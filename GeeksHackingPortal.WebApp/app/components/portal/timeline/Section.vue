<script setup lang="ts">
import { useGeeksHackingPortalApiEndpointsParticipantsHackathonTimelineListEndpoint } from '@geekshacking/portal-sdk/hooks'
import { useIntervalFn, useNow } from '@vueuse/core'
import { computed } from 'vue'
import { day1Items, day2Items } from '~/data/timeline'
import { HACKATHON_TIME_ZONE, HACKATHON_TIME_ZONE_LABEL } from '~/utils/hackathon-date-time'

/**
 * Event schedule, one block per day. Uses the hackathon's timeline from the API; while that is
 * empty it falls back to the fixed HackOMania timetable. During the event the item happening
 * now is marked.
 */
const route = useRoute()
const shortCode = computed(() => (route.params.hackathonId as string) ?? '')

const { data, isLoading, error } = useGeeksHackingPortalApiEndpointsParticipantsHackathonTimelineListEndpoint(
  { path: computed(() => ({ hackathonIdOrShortCode: shortCode.value })) },
  { query: { enabled: computed(() => !!shortCode.value) } },
)

interface ScheduleRow {
  key: string
  time: string
  endTime?: string
  title: string
  description?: string | null
  isNow: boolean
}
// Headed like a calendar page: big date numeral, month strip, weekday heading
interface ScheduleDay {
  key: string
  numeral: string
  month?: string
  title: string
  /** the full date for assistive tech (the numeral is decorative) */
  accessibleName: string
  rows: ScheduleRow[]
}

const now = useNow({ scheduler: update => useIntervalFn(update, 60_000) })

const dayKeyFormatter = new Intl.DateTimeFormat('en-CA', { timeZone: HACKATHON_TIME_ZONE, year: 'numeric', month: '2-digit', day: '2-digit' })
const dayLabelFormatter = new Intl.DateTimeFormat('en-SG', { timeZone: HACKATHON_TIME_ZONE, weekday: 'long', day: 'numeric', month: 'long' })
const dayNumberFormatter = new Intl.DateTimeFormat('en-SG', { timeZone: HACKATHON_TIME_ZONE, day: '2-digit' })
const monthFormatter = new Intl.DateTimeFormat('en-SG', { timeZone: HACKATHON_TIME_ZONE, month: 'long' })
const weekdayFormatter = new Intl.DateTimeFormat('en-SG', { timeZone: HACKATHON_TIME_ZONE, weekday: 'long' })
const timeFormatter = new Intl.DateTimeFormat('en-SG', { timeZone: HACKATHON_TIME_ZONE, hour: 'numeric', minute: '2-digit' })

const apiDays = computed<ScheduleDay[]>(() => {
  const items = [...(data.value?.timelineItems ?? [])]
    .map(item => ({ ...item, start: new Date(item.startTime ?? ''), end: new Date(item.endTime ?? '') }))
    .filter(item => !Number.isNaN(item.start.getTime()))
    .sort((a, b) => a.start.getTime() - b.start.getTime())

  const days = new Map<string, ScheduleDay>()
  for (const item of items) {
    const key = dayKeyFormatter.format(item.start)
    if (!days.has(key)) {
      days.set(key, {
        key,
        numeral: dayNumberFormatter.format(item.start),
        month: monthFormatter.format(item.start),
        title: weekdayFormatter.format(item.start),
        accessibleName: dayLabelFormatter.format(item.start),
        rows: [],
      })
    }
    const hasEnd = !Number.isNaN(item.end.getTime()) && item.end > item.start
    days.get(key)!.rows.push({
      key: item.id ?? `${key}-${item.title}`,
      time: timeFormatter.format(item.start),
      endTime: hasEnd ? timeFormatter.format(item.end) : undefined,
      title: item.title ?? '',
      description: item.description,
      isNow: hasEnd && now.value >= item.start && now.value < item.end,
    })
  }
  return [...days.values()]
})

const fallbackTitles = ['First day', 'Second day']
const fallbackDays: ScheduleDay[] = [day1Items, day2Items].map((items, index) => ({
  key: `fallback-${index}`,
  numeral: String(index + 1).padStart(2, '0'),
  title: fallbackTitles[index] ?? `Day ${index + 1}`,
  accessibleName: fallbackTitles[index] ?? `Day ${index + 1}`,
  rows: items.map((item, i) => ({ key: `${index}-${i}`, time: item.time, title: item.event, isNow: false })),
}))

const days = computed(() => (apiDays.value.length ? apiDays.value : fallbackDays))
</script>

<template>
  <section
    class="flex w-full flex-col gap-4"
    aria-label="Event schedule"
  >
    <Empty
      v-if="isLoading"
      role="status"
      aria-live="polite"
    >
      <EmptyHeader>
        <Spinner class="size-6" aria-hidden="true" />
        <EmptyDescription class="font-semibold">
          Loading the schedule…
        </EmptyDescription>
      </EmptyHeader>
    </Empty>

    <template v-else>
      <Alert
        v-if="error"
        variant="attention"
      >
        <Icon name="material-symbols:warning-rounded" aria-hidden="true" />
        <AlertTitle>We couldn't load the latest schedule</AlertTitle>
        <AlertDescription>This is the standard timetable. Refresh to try again.</AlertDescription>
      </Alert>
      <p class="m-0 text-gh-sm text-gh-muted">
        All times are {{ HACKATHON_TIME_ZONE_LABEL }} (Singapore time).
      </p>

      <div class="grid grid-cols-1 gap-x-8 gap-y-10 lg:grid-cols-2">
        <section
          v-for="day in days"
          :key="day.key"
          class="flex min-w-0 flex-col gap-4"
          :aria-label="day.accessibleName"
        >
          <GSectionHeading
            :numeral="day.numeral"
            :label="day.month"
            :title="day.title"
            :level="2"
          />
          <ol class="m-0 flex list-none flex-col overflow-hidden rounded-gh-lg border-gh border-gh-line bg-gh-surface p-0">
            <li
              v-for="row in day.rows"
              :key="row.key"
              class="grid grid-cols-[7.5rem_1fr] gap-3 px-4 py-3 not-first:border-gh-t not-first:border-gh-line-soft max-[480px]:grid-cols-[5.5rem_1fr]"
              :class="{ 'bg-gh-accent text-gh-on-accent': row.isNow }"
              :aria-current="row.isNow ? 'time' : undefined"
            >
              <span class="flex flex-col font-display text-gh-md font-bold tabular-nums">
                {{ row.time }}<template v-if="row.endTime">
                  <span class="text-xs font-semibold" :class="row.isNow ? 'text-gh-on-accent' : 'text-gh-muted'">– {{ row.endTime }}</span>
                </template>
              </span>
              <span class="flex min-w-0 flex-col gap-0.5">
                <span class="flex flex-wrap items-center gap-2 text-gh-md font-semibold">
                  {{ row.title }}
                  <span
                    v-if="row.isNow"
                    class="rounded-gh-pill bg-gh-ink px-2 py-px text-[11px] font-bold tracking-gh-caps text-gh-yellow uppercase"
                  >Now</span>
                </span>
                <span
                  v-if="row.description"
                  class="text-gh-sm"
                  :class="row.isNow ? 'text-gh-on-accent' : 'text-gh-muted'"
                >{{ row.description }}</span>
              </span>
            </li>
          </ol>
        </section>
      </div>
    </template>
  </section>
</template>
