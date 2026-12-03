<script setup lang="ts">
import type {
  GeeksHackingPortalApiEndpointsParticipantsHackathonRegistrationSubmissionsListResponse,
  GeeksHackingPortalApiEndpointsParticipantsHackathonStatusParticipantStatusKey,
  GeeksHackingPortalApiEndpointsParticipantsHackathonStatusResponse,
} from '@geekshacking/portal-sdk'
import type { TabItem } from '~/utils/tabs'
import {
  geeksHackingPortalApiEndpointsOrganizersStandaloneWorkshopsAnalyticsEndpointQueryOptions,
  geeksHackingPortalApiEndpointsParticipantsHackathonListEndpointQueryKey,
  geeksHackingPortalApiEndpointsParticipantsHackathonRegistrationSubmissionsListEndpointQueryOptions,
  geeksHackingPortalApiEndpointsParticipantsHackathonStatusEndpointQueryKey,
  geeksHackingPortalApiEndpointsParticipantsHackathonStatusEndpointQueryOptions,
  useGeeksHackingPortalApiEndpointsAuthWhoAmIEndpoint,
  useGeeksHackingPortalApiEndpointsOrganizersHackathonListEndpoint,
  useGeeksHackingPortalApiEndpointsOrganizersStandaloneWorkshopsListEndpoint,
  useGeeksHackingPortalApiEndpointsParticipantsHackathonJoinEndpoint,
  useGeeksHackingPortalApiEndpointsParticipantsHackathonListEndpoint,
} from '@geekshacking/portal-sdk/hooks'
import { useQueries, useQueryClient } from '@tanstack/vue-query'
import { createReusableTemplate, useLocalStorage } from '@vueuse/core'
import { toast } from 'vue-sonner'
import { formatHackathonDate, parseHackathonDateTimeValue } from '~/utils/hackathon-date-time'

/**
 * Workspace: every hackathon and workshop the organiser can manage (drafts included), past and
 * future, with search, filters, sorting and a list/card view. Each event links to its organiser
 * pages ("Manage") and its public page. Admins also get "New hackathon" / "New workshop" and an
 * Edit link per event; those open the full-page forms under /dash/manage/….
 *
 * Hackathons the person only takes part in still show their next step (join, continue
 * registration, status, event portal), as before.
 */
const queryClient = useQueryClient()
const joinMutation = useGeeksHackingPortalApiEndpointsParticipantsHackathonJoinEndpoint()

interface StandaloneEventAnalytics {
  registeredCount?: number
  capacityUsedPercent?: number
}

const { data: user, isLoading: isLoadingUser } = useGeeksHackingPortalApiEndpointsAuthWhoAmIEndpoint()
const isAdmin = computed(() => !!user.value?.isRoot)

// published hackathons (for everyone) + the ones this person manages (drafts too)
const { data: participantHackathonsData, isLoading: isLoadingParticipantHackathons } = useGeeksHackingPortalApiEndpointsParticipantsHackathonListEndpoint()
const { data: organizerHackathonsData, isLoading: isLoadingOrganizerHackathons } = useGeeksHackingPortalApiEndpointsOrganizersHackathonListEndpoint({
  query: { enabled: computed(() => !!user.value?.id) },
})
const { data: standaloneEventsData, isLoading: isLoadingStandaloneEvents } = useGeeksHackingPortalApiEndpointsOrganizersStandaloneWorkshopsListEndpoint({
  query: { enabled: computed(() => !!user.value?.id) },
})

const isLoadingEvents = computed(() =>
  isLoadingUser.value
  || isLoadingParticipantHackathons.value
  || (!!user.value?.id && (isLoadingOrganizerHackathons.value || isLoadingStandaloneEvents.value)),
)

// organiser copies first (they include drafts), then published ones not already listed
const hackathons = computed(() => {
  const all = [...(organizerHackathonsData.value?.hackathons ?? []), ...(participantHackathonsData.value?.hackathons ?? [])]
  const byId = new Map<string, typeof all[number]>()
  for (const h of all) {
    if (h.id && !byId.has(h.id))
      byId.set(h.id, h)
  }
  return [...byId.values()]
})

const standaloneEvents = computed(() => standaloneEventsData.value?.standaloneWorkshops ?? [])

const analyticsQueries = useQueries({
  queries: computed(() => standaloneEvents.value.map(event => ({
    ...geeksHackingPortalApiEndpointsOrganizersStandaloneWorkshopsAnalyticsEndpointQueryOptions({ path: { standaloneWorkshopId: event.id ?? '' } }),
    enabled: !!event.id,
  }))),
})

function analyticsFor(eventId: string | null | undefined): StandaloneEventAnalytics | undefined {
  const index = standaloneEvents.value.findIndex(event => event.id === eventId)
  return index === -1 ? undefined : unref(analyticsQueries.value[index]?.data) as StandaloneEventAnalytics | undefined
}

const statusQueries = useQueries({
  queries: computed(() => hackathons.value.map(hackathon => ({
    ...geeksHackingPortalApiEndpointsParticipantsHackathonStatusEndpointQueryOptions({ path: { hackathonId: hackathon.id ?? '' } }),
    enabled: !!hackathon.id,
  }))),
})

const submissionQueries = useQueries({
  queries: computed(() => hackathons.value.map((hackathon, index) => {
    const status = unref(statusQueries.value[index]?.data) as GeeksHackingPortalApiEndpointsParticipantsHackathonStatusResponse | undefined
    return {
      ...geeksHackingPortalApiEndpointsParticipantsHackathonRegistrationSubmissionsListEndpointQueryOptions({ path: { hackathonId: hackathon.id ?? '' } }),
      enabled: !!hackathon.id && status?.isParticipant === true,
    }
  })),
})

function statusFor(index: number) {
  return unref(statusQueries.value[index]?.data) as GeeksHackingPortalApiEndpointsParticipantsHackathonStatusResponse | undefined
}

function isRegistrationComplete(index: number) {
  const submissions = unref(submissionQueries.value[index]?.data) as GeeksHackingPortalApiEndpointsParticipantsHackathonRegistrationSubmissionsListResponse | undefined
  return submissions?.requiredQuestionsRemaining === 0
}

// ---- join (for hackathons the person doesn't organise) ------------------------------------------
const joiningId = ref<string | null>(null)

async function joinHackathon(hackathon: { id: string, shortCode: string }) {
  joiningId.value = hackathon.id
  try {
    await joinMutation.mutateAsync({ path: { hackathonId: hackathon.id } })
    await queryClient.invalidateQueries({ queryKey: geeksHackingPortalApiEndpointsParticipantsHackathonStatusEndpointQueryKey({ path: { hackathonId: hackathon.id } }) })
    await queryClient.invalidateQueries({ queryKey: geeksHackingPortalApiEndpointsParticipantsHackathonListEndpointQueryKey() })
    navigateTo(`/${hackathon.shortCode}/registration`)
  }
  catch (error) {
    console.error('[WORKSPACE] Failed to join hackathon', error)
    toast.error('Couldn\'t join', { description: getApiErrorMessage(error, 'Try again in a moment.'), duration: 8000 })
  }
  finally {
    joiningId.value = null
  }
}

function participantStatus(status: GeeksHackingPortalApiEndpointsParticipantsHackathonStatusParticipantStatusKey | null | undefined, isParticipant?: boolean | null) {
  if (!isParticipant)
    return { label: 'Not joined', tone: 'neutral' as const, icon: undefined }
  switch (status) {
    case 'Accepted':
      return { label: 'Accepted', tone: 'ok' as const, icon: 'material-symbols:check-circle-rounded' }
    case 'Rejected':
      return { label: 'Not accepted', tone: 'err' as const, icon: 'material-symbols:cancel-rounded' }
    default:
      return { label: 'Pending review', tone: 'pending' as const, icon: 'material-symbols:hourglass-top-rounded' }
  }
}

// ---- rows ---------------------------------------------------------------------------------------
type Lifecycle = 'upcoming' | 'ongoing' | 'past'
const lifecycleLabel: Record<Lifecycle, string> = { upcoming: 'Upcoming', ongoing: 'Happening now', past: 'Past' }

function getLifecycle(start: string | null | undefined, end: string | null | undefined): Lifecycle {
  const now = Date.now()
  const startMs = parseHackathonDateTimeValue(start)?.getTime()
  const endMs = parseHackathonDateTimeValue(end)?.getTime()
  if (endMs !== undefined && endMs <= now)
    return 'past'
  if (startMs !== undefined && startMs > now)
    return 'upcoming'
  return startMs === undefined && endMs === undefined ? 'upcoming' : 'ongoing'
}

interface EventRow {
  key: string
  kind: 'hackathon' | 'workshop'
  id: string
  name: string
  /** plain text, for search */
  description: string
  /** the Markdown as written, for display */
  descriptionMarkdown: string
  /** more than the card's excerpt can show: offer the details dialog */
  hasMoreDetails: boolean
  location: string
  shortCode: string
  homepageUri: string | null | undefined
  start: string | undefined
  end: string | undefined
  startMs: number
  lifecycle: Lifecycle
  isPublished: boolean
  needsAttention: boolean
  isMine: boolean
  isOrganizing: boolean
  isOpen: boolean
  status?: GeeksHackingPortalApiEndpointsParticipantsHackathonStatusResponse
  registrationComplete?: boolean
  maxParticipants?: number
}

const eventRows = computed<EventRow[]>(() => {
  const rows: EventRow[] = []

  hackathons.value.forEach((hackathon, index) => {
    const status = statusFor(index)
    const registrationComplete = isRegistrationComplete(index)
    rows.push({
      key: `h-${hackathon.id ?? index}`,
      kind: 'hackathon',
      id: hackathon.id ?? '',
      name: hackathon.name ?? '',
      description: markdownToPlainText(hackathon.description),
      descriptionMarkdown: hackathon.description?.trim() ?? '',
      hasMoreDetails: hasMoreThanExcerpt(hackathon.description),
      location: hackathon.venue ?? '',
      shortCode: hackathon.shortCode ?? '',
      homepageUri: hackathon.homepageUri,
      start: hackathon.eventStartDate,
      end: hackathon.eventEndDate,
      startMs: parseHackathonDateTimeValue(hackathon.eventStartDate)?.getTime() ?? Number.MAX_SAFE_INTEGER,
      lifecycle: getLifecycle(hackathon.eventStartDate, hackathon.eventEndDate),
      isPublished: hackathon.isPublished !== false,
      // a draft they run, or a registration they left unfinished
      needsAttention: (hackathon.isPublished === false && (!!status?.isOrganizer || isAdmin.value))
        || (!!status?.isParticipant && !registrationComplete),
      isMine: !!status?.isParticipant || !!status?.isOrganizer || isAdmin.value,
      isOrganizing: !!status?.isOrganizer || isAdmin.value,
      isOpen: !status?.isParticipant && !status?.isOrganizer,
      status,
      registrationComplete,
    })
  })

  for (const event of standaloneEvents.value) {
    rows.push({
      key: `w-${event.id}`,
      kind: 'workshop',
      id: event.id ?? '',
      name: event.title ?? '',
      description: markdownToPlainText(event.description),
      descriptionMarkdown: event.description?.trim() ?? '',
      hasMoreDetails: hasMoreThanExcerpt(event.description),
      location: event.location ?? '',
      shortCode: event.shortCode ?? '',
      homepageUri: event.homepageUri,
      start: event.startTime,
      end: event.endTime,
      startMs: parseHackathonDateTimeValue(event.startTime)?.getTime() ?? Number.MAX_SAFE_INTEGER,
      lifecycle: getLifecycle(event.startTime, event.endTime),
      isPublished: !!event.isPublished,
      needsAttention: !event.isPublished,
      isMine: !!user.value?.id,
      isOrganizing: !!user.value?.id,
      isOpen: !!event.isPublished,
      maxParticipants: event.maxParticipants ?? 0,
    })
  }

  return rows
})

// ---- search, filters, sort, view ----------------------------------------------------------------
const searchQuery = ref('')
const activeEventType = ref<'all' | 'hackathons' | 'workshops'>('all')
const activeInvolvement = ref<'all' | 'open' | 'mine' | 'organizing'>('all')
const activeLifecycle = ref<'all' | Lifecycle>('all')
const activePublishState = ref<'all' | 'published' | 'draft'>('all')
const activeSort = ref<'date-asc' | 'date-desc' | 'name' | 'attention'>('date-asc')
const viewMode = useLocalStorage<'list' | 'card'>('dash-events-view', 'list')

const eventTypeFilters: TabItem[] = [
  { label: 'All', value: 'all' },
  { label: 'Hackathons', value: 'hackathons', icon: 'material-symbols:trophy-rounded' },
  { label: 'Workshops', value: 'workshops', icon: 'material-symbols:school-rounded' },
]
const viewModes: TabItem[] = [
  { label: 'List', value: 'list', icon: 'material-symbols:view-list-rounded' },
  { label: 'Cards', value: 'card', icon: 'material-symbols:grid-view-rounded' },
]
const lifecycleFilters = [
  { label: 'Any time', value: 'all' as const },
  { label: 'Upcoming', value: 'upcoming' as const },
  { label: 'Happening now', value: 'ongoing' as const },
  { label: 'Past', value: 'past' as const },
]
const publishFilters = [
  { label: 'Published or draft', value: 'all' as const },
  { label: 'Published', value: 'published' as const },
  { label: 'Drafts', value: 'draft' as const },
]
const involvementFilters = [
  { label: 'All events', value: 'all' as const },
  { label: 'Open to join', value: 'open' as const },
  { label: 'My events', value: 'mine' as const },
  { label: 'Organising', value: 'organizing' as const },
]
const sortOptions = [
  { label: 'Date: soonest first', value: 'date-asc' as const },
  { label: 'Date: latest first', value: 'date-desc' as const },
  { label: 'Name: A to Z', value: 'name' as const },
  { label: 'Needs attention first', value: 'attention' as const },
]

// Tabs speak plain strings
const eventTypeModel = computed({
  get: () => activeEventType.value as string,
  set: value => (activeEventType.value = value as typeof activeEventType.value),
})
const viewModeModel = computed({
  get: () => viewMode.value as string,
  set: value => (viewMode.value = value as typeof viewMode.value),
})

const visibleEvents = computed(() => {
  const query = searchQuery.value.trim().toLowerCase()
  const filtered = eventRows.value.filter((row) => {
    if (activeEventType.value === 'hackathons' && row.kind !== 'hackathon')
      return false
    if (activeEventType.value === 'workshops' && row.kind !== 'workshop')
      return false
    if (activeLifecycle.value !== 'all' && row.lifecycle !== activeLifecycle.value)
      return false
    if (activePublishState.value === 'published' && !row.isPublished)
      return false
    if (activePublishState.value === 'draft' && row.isPublished)
      return false
    if (activeInvolvement.value === 'open' && !row.isOpen)
      return false
    if (activeInvolvement.value === 'mine' && !row.isMine)
      return false
    if (activeInvolvement.value === 'organizing' && !row.isOrganizing)
      return false
    if (query && ![row.name, row.description, row.location, row.shortCode].join(' ').toLowerCase().includes(query))
      return false
    return true
  })

  return filtered.sort((a, b) => {
    switch (activeSort.value) {
      case 'date-desc':
        return b.startMs - a.startMs
      case 'name':
        return a.name.localeCompare(b.name)
      case 'attention':
        if (a.needsAttention !== b.needsAttention)
          return a.needsAttention ? -1 : 1
        return a.startMs - b.startMs
      default:
        return a.startMs - b.startMs
    }
  })
})

const hasActiveFilters = computed(() =>
  !!searchQuery.value.trim()
  || activeEventType.value !== 'all'
  || activeInvolvement.value !== 'all'
  || activeLifecycle.value !== 'all'
  || activePublishState.value !== 'all',
)

function resetFilters() {
  searchQuery.value = ''
  activeEventType.value = 'all'
  activeInvolvement.value = 'all'
  activeLifecycle.value = 'all'
  activePublishState.value = 'all'
}

const stats = computed(() => {
  const rows = eventRows.value
  return {
    total: rows.length,
    upcoming: rows.filter(r => r.lifecycle === 'upcoming').length,
    ongoing: rows.filter(r => r.lifecycle === 'ongoing').length,
    attention: rows.filter(r => r.needsAttention).length,
  }
})

function showAttention() {
  resetFilters()
  activeSort.value = 'attention'
}

// ---- formatting ---------------------------------------------------------------------------------
// ---- details dialog -----------------------------------------------------------------------
const detailsKey = ref<string | null>(null)
const detailsRow = computed(() => eventRows.value.find(row => row.key === detailsKey.value))
const detailsOpen = computed({
  get: () => !!detailsRow.value,
  set: (open) => {
    if (!open)
      detailsKey.value = null
  },
})
// The dialog fades out after detailsRow clears, so keep showing the last event until it's gone.
const shownDetailsRow = ref<EventRow>()
watch(detailsRow, (row) => {
  if (row)
    shownDetailsRow.value = row
}, { immediate: true })
// close the dialog when one of its actions leaves the page
const detailsRoute = useRoute()
watch(() => detailsRoute.fullPath, () => {
  detailsKey.value = null
})

// no View page once an event has ended (the public workshop page 404s by then)
function hasViewPage(row: EventRow) {
  return !!row.shortCode && row.lifecycle !== 'past'
}

// the card's actions, shared by the card and the details dialog
// `details`: also show the Details button (not inside the Details dialog itself)
const [DefineActions, ReuseActions] = createReusableTemplate<{ row: EventRow, details?: boolean }>()

function eventDateRange(start?: string | null, end?: string | null) {
  const from = formatHackathonDate(start)
  const to = formatHackathonDate(end)
  return from === to ? from : `${from} to ${to}`
}

function capacity(row: EventRow) {
  const analytics = analyticsFor(row.id)
  const max = row.maxParticipants ?? 0
  const registered = analytics?.registeredCount
  const percent = typeof analytics?.capacityUsedPercent === 'number'
    ? analytics.capacityUsedPercent
    : (max > 0 && registered !== undefined ? (registered / max) * 100 : 0)
  return {
    label: registered === undefined ? `${max} places` : `${registered} of ${max} places taken`,
    percent: Math.min(Math.max(Math.round(percent), 0), 100),
    known: registered !== undefined,
  }
}

useHead({ title: 'Workspace' })
</script>

<template>
  <GPanel id="dashboard-management">
    <template #header>
      <GPanelHeader title="Workspace" />
    </template>

    <template #body>
      <DefineActions v-slot="{ row, details }">
        <!-- events this person runs -->
        <template v-if="row.kind === 'workshop' || row.isOrganizing">
          <Button
            v-if="row.id"
            as-child
            size="sm"
            :aria-label="`Manage ${row.name}`"
          >
            <NuxtLink :to="row.kind === 'workshop' ? `/dash/standalone/${row.id}` : `/dash/${row.id}`">
              <Icon name="material-symbols:settings-rounded" aria-hidden="true" />
              Manage
            </NuxtLink>
          </Button>
          <Button
            v-if="isAdmin && row.id"
            as-child
            variant="secondary"
            size="sm"
            :aria-label="`Edit ${row.name}`"
          >
            <NuxtLink :to="`/dash/manage/${row.kind}/${row.id}/edit`">
              <Icon name="material-symbols:edit-rounded" aria-hidden="true" />
              Edit
            </NuxtLink>
          </Button>
        </template>

        <!-- hackathons this person takes part in: their next step -->
        <template v-else>
          <Button
            v-if="!row.status?.isParticipant"
            size="sm"
            :disabled="(!!joiningId && joiningId !== row.id) || joiningId === row.id"
            :aria-label="`Join ${row.name}`"
            @click="joinHackathon({ id: row.id, shortCode: row.shortCode })"
          >
            <Spinner v-if="joiningId === row.id" aria-label="Joining" />
            <Icon v-else name="material-symbols:person-add-rounded" aria-hidden="true" />
            Join event
          </Button>
          <Button
            v-else-if="!row.registrationComplete"
            as-child
            size="sm"
          >
            <NuxtLink :to="`/${row.shortCode}/registration`">
              <Icon name="material-symbols:edit-note-rounded" aria-hidden="true" />
              Continue registration
            </NuxtLink>
          </Button>
          <Button
            v-else-if="row.status?.status !== 'Accepted'"
            as-child
            variant="secondary"
            size="sm"
          >
            <NuxtLink :to="`/dash/${row.id}/participant`">
              <Icon name="material-symbols:fact-check-rounded" aria-hidden="true" />
              View status
            </NuxtLink>
          </Button>
          <Button
            v-else
            as-child
            size="sm"
          >
            <NuxtLink :to="`/${row.shortCode}/team`">
              Open event portal
              <Icon name="material-symbols:arrow-forward-rounded" aria-hidden="true" />
            </NuxtLink>
          </Button>
        </template>

        <!-- quieter links: View page (or Website), then Details. The card's wrapper lays out
           every button: a column on the right in list view, a wrapping row on the left in card view -->
        <span
          v-if="((row.kind === 'workshop' || row.isOrganizing) && (hasViewPage(row) || row.homepageUri)) || (details && row.hasMoreDetails)"
          class="contents"
        >
          <template v-if="row.kind === 'workshop' || row.isOrganizing">
            <Button
              v-if="hasViewPage(row)"
              as-child
              variant="ghost"
              size="sm"
              :aria-label="`View the ${row.name} page`"
            >
              <NuxtLink :to="row.kind === 'workshop' ? `/workshops/${row.shortCode}` : `/${row.shortCode}/team`">
                View page
                <Icon name="material-symbols:arrow-forward-rounded" aria-hidden="true" />
              </NuxtLink>
            </Button>
            <Button
              v-else-if="row.homepageUri"
              as-child
              variant="ghost"
              size="sm"
              :aria-label="`${row.name} website (opens in a new tab)`"
            >
              <NuxtLink :to="row.homepageUri" external target="_blank" rel="noopener noreferrer">
                Website
                <Icon name="material-symbols:open-in-new-rounded" aria-hidden="true" />
              </NuxtLink>
            </Button>
          </template>
          <Button
            v-if="details && row.hasMoreDetails"
            variant="ghost"
            size="sm"
            :aria-label="`Details for ${row.name || 'this event'}`"
            @click="detailsKey = row.key"
          >
            <Icon name="material-symbols:article-outline-rounded" aria-hidden="true" />
            Details
          </Button>
        </span>
      </DefineActions>

      <div class="mx-auto flex w-full max-w-7xl flex-col gap-6">
        <header class="flex flex-wrap items-end justify-between gap-x-6 gap-y-4">
          <div class="flex min-w-0 flex-[1_1_28rem] flex-col gap-2">
            <h1 class="m-0 font-display text-[clamp(28px,4.5vw,40px)] leading-[1.1] font-bold">
              Your events
            </h1>
            <p class="m-0 max-w-[65ch] text-gh-muted">
              Every hackathon and workshop you run, drafts included. Open one to manage participants, check-ins and more.
            </p>
          </div>
          <div
            v-if="isAdmin"
            class="flex flex-wrap gap-2"
          >
            <Button
              as-child
            >
              <NuxtLink to="/dash/manage/hackathon/new">
                <Icon name="material-symbols:add-rounded" aria-hidden="true" />
                New hackathon
              </NuxtLink>
            </Button>
            <Button
              as-child
              variant="secondary"
            >
              <NuxtLink to="/dash/manage/workshop/new">
                <Icon name="material-symbols:add-rounded" aria-hidden="true" />
                New workshop
              </NuxtLink>
            </Button>
          </div>
        </header>

        <div class="grid grid-cols-2 gap-3 lg:grid-cols-4">
          <GStatTile
            label="Events"
            :value="stats.total"
            icon="material-symbols:event-rounded"
            :loading="isLoadingEvents"
          />
          <GStatTile
            label="Upcoming"
            :value="stats.upcoming"
            icon="material-symbols:calendar-clock-rounded"
            :loading="isLoadingEvents"
          />
          <GStatTile
            label="Happening now"
            :value="stats.ongoing"
            icon="material-symbols:radio-button-checked"
            :loading="isLoadingEvents"
          />
          <GStatTile
            label="Need attention"
            :value="stats.attention"
            hint="Drafts and unfinished registrations"
            icon="material-symbols:error-rounded"
            :highlight="stats.attention > 0"
            :loading="isLoadingEvents"
          />
        </div>

        <!-- search, filters, sort, view -->
        <section
          class="flex flex-col gap-3"
          aria-label="Search and filter events"
        >
          <div class="flex flex-col gap-2 lg:flex-row lg:items-center">
            <InputGroup class="lg:flex-[1_1_auto]">
              <InputGroupInput
                v-model="searchQuery"
                type="search"
                placeholder="Search events, venues or short codes"
                aria-label="Search events"
              />
              <InputGroupAddon>
                <Icon name="material-symbols:search-rounded" aria-hidden="true" />
              </InputGroupAddon>
            </InputGroup>
            <Select v-model="activeLifecycle">
              <SelectTrigger aria-label="Filter by time" class="lg:flex-[0_0_12rem]">
                <Icon name="material-symbols:calendar-today-rounded" aria-hidden="true" />
                <SelectValue placeholder="Select" />
              </SelectTrigger>
              <SelectContent>
                <SelectItem
                  v-for="item in lifecycleFilters"
                  :key="String(item.value)"
                  :value="item.value"
                >
                  {{ item.label }}
                </SelectItem>
              </SelectContent>
            </Select>
            <Select v-model="activePublishState">
              <SelectTrigger aria-label="Filter by published or draft" class="lg:flex-[0_0_12rem]">
                <Icon name="material-symbols:public" aria-hidden="true" />
                <SelectValue placeholder="Select" />
              </SelectTrigger>
              <SelectContent>
                <SelectItem
                  v-for="item in publishFilters"
                  :key="String(item.value)"
                  :value="item.value"
                >
                  {{ item.label }}
                </SelectItem>
              </SelectContent>
            </Select>
            <Select v-model="activeInvolvement">
              <SelectTrigger aria-label="Filter by your involvement" class="lg:flex-[0_0_12rem]">
                <Icon name="material-symbols:person-rounded" aria-hidden="true" />
                <SelectValue placeholder="Select" />
              </SelectTrigger>
              <SelectContent>
                <SelectItem
                  v-for="item in involvementFilters"
                  :key="String(item.value)"
                  :value="item.value"
                >
                  {{ item.label }}
                </SelectItem>
              </SelectContent>
            </Select>
          </div>
          <div class="flex flex-wrap items-center justify-between gap-x-4 gap-y-2">
            <Tabs v-model="eventTypeModel" :unmount-on-hide="false">
              <TabsList size="sm" aria-label="Event type">
                <TabsTrigger
                  v-for="item in eventTypeFilters"
                  :key="item.value"
                  :value="item.value"
                  :disabled="item.disabled"
                >
                  <Icon v-if="item.icon" :name="item.icon" aria-hidden="true" />
                  {{ item.label }}
                </TabsTrigger>
              </TabsList>
            </Tabs>
            <div class="flex flex-wrap items-center gap-x-3 gap-y-2">
              <p
                class="m-0 text-sm text-gh-muted tabular-nums"
                aria-live="polite"
              >
                {{ visibleEvents.length }} of {{ eventRows.length }} events
              </p>
              <Button
                v-if="hasActiveFilters"
                variant="ghost"
                size="sm"
                @click="resetFilters"
              >
                <Icon name="material-symbols:close-rounded" aria-hidden="true" />
                Clear filters
              </Button>
              <Select v-model="activeSort">
                <SelectTrigger
                  aria-label="Sort events"
                  class="w-56"
                  size="sm"
                >
                  <Icon name="material-symbols:swap-vert-rounded" aria-hidden="true" />
                  <SelectValue placeholder="Select" />
                </SelectTrigger>
                <SelectContent>
                  <SelectItem
                    v-for="item in sortOptions"
                    :key="String(item.value)"
                    :value="item.value"
                  >
                    {{ item.label }}
                  </SelectItem>
                </SelectContent>
              </Select>
              <Tabs v-model="viewModeModel" :unmount-on-hide="false">
                <TabsList size="sm" aria-label="View">
                  <TabsTrigger
                    v-for="item in viewModes"
                    :key="item.value"
                    :value="item.value"
                    :disabled="item.disabled"
                  >
                    <Icon v-if="item.icon" :name="item.icon" aria-hidden="true" />
                    {{ item.label }}
                  </TabsTrigger>
                </TabsList>
              </Tabs>
            </div>
          </div>
        </section>

        <!-- events -->
        <div
          v-if="isLoadingEvents"
          class="group/list m-0 list-none p-0 *:min-w-0"
          :class="viewMode === 'card' ? 'grid grid-cols-1 gap-4 sm:grid-cols-2 xl:grid-cols-3' : 'flex flex-col gap-3'"
          :data-view="viewMode"
          aria-busy="true"
        >
          <span class="sr-only">Loading events…</span>
          <Skeleton
            v-for="index in 4"
            :key="index"
            class="block h-[120px] rounded-gh-lg group-data-[view=card]/list:h-[260px]"
          />
        </div>

        <Empty
          v-else-if="!visibleEvents.length"
          class="border-dashed"
        >
          <EmptyHeader>
            <EmptyMedia variant="icon">
              <Icon name="material-symbols:search-off-rounded" aria-hidden="true" />
            </EmptyMedia>
            <EmptyTitle>{{ eventRows.length ? 'No events match' : 'No events yet' }}</EmptyTitle>
            <EmptyDescription>{{ eventRows.length ? 'Try a different search, or clear your filters.' : (isAdmin ? 'Create a hackathon or workshop to get started.' : 'Events you organise show up here.') }}</EmptyDescription>
          </EmptyHeader>
          <EmptyContent v-if="hasActiveFilters || (!eventRows.length && isAdmin)">
            <Button
              v-if="hasActiveFilters"
              variant="secondary"
              @click="resetFilters"
            >
              <Icon name="material-symbols:close-rounded" aria-hidden="true" />
              Clear filters
            </Button>
            <template v-else>
              <Button
                as-child
              >
                <NuxtLink to="/dash/manage/hackathon/new">
                  <Icon name="material-symbols:add-rounded" aria-hidden="true" />
                  New hackathon
                </NuxtLink>
              </Button>
              <Button
                as-child
                variant="secondary"
              >
                <NuxtLink to="/dash/manage/workshop/new">
                  <Icon name="material-symbols:add-rounded" aria-hidden="true" />
                  New workshop
                </NuxtLink>
              </Button>
            </template>
          </EmptyContent>
        </Empty>

        <!-- list view below lg: one box of divided rows, tighter and without descriptions, so it differs from the cards -->
        <ul
          v-else
          class="group/list m-0 list-none p-0 *:min-w-0"
          :class="viewMode === 'card' ? 'grid grid-cols-1 gap-4 sm:grid-cols-2 xl:grid-cols-3' : 'flex flex-col gap-3 max-lg:gap-0 max-lg:overflow-hidden max-lg:rounded-gh-lg max-lg:border-gh max-lg:border-gh-line max-lg:bg-gh-surface max-lg:*:border-gh-t max-lg:*:border-gh-line max-lg:*:first:border-t-0'"
          :data-view="viewMode"
        >
          <li
            v-for="row in visibleEvents"
            :key="row.key"
          >
            <!-- drafts and unfinished registrations get a yellow edge -->
            <article
              class="grid h-full grid-cols-1 gap-4 rounded-gh-lg border-gh border-gh-line bg-gh-surface p-5 max-lg:group-data-[view=list]/list:gap-3 max-lg:group-data-[view=list]/list:rounded-none max-lg:group-data-[view=list]/list:border-0 max-lg:group-data-[view=list]/list:bg-transparent max-lg:group-data-[view=list]/list:px-4 max-lg:group-data-[view=list]/list:py-3.5 group-data-[view=card]/list:grid-rows-[1fr_auto_auto] lg:group-data-[view=list]/list:grid-cols-[minmax(0,2.2fr)_minmax(0,1.3fr)_auto] lg:group-data-[view=list]/list:items-center lg:group-data-[view=list]/list:gap-6"
              :class="{ 'shadow-[inset_6px_0_0_var(--gh-accent)]': row.needsAttention }"
              :aria-labelledby="`ws-${row.key}`"
            >
              <div class="flex min-w-0 flex-col gap-2">
                <p class="m-0 inline-flex flex-wrap items-center gap-1.5 text-xs font-bold tracking-gh-caps text-gh-muted uppercase [&>:first-child]:size-4 [&>:first-child]:flex-none">
                  <Icon
                    :name="row.kind === 'hackathon' ? 'material-symbols:trophy-rounded' : 'material-symbols:school-rounded'"
                    aria-hidden="true"
                  />
                  {{ row.kind === 'hackathon' ? 'Hackathon' : 'Workshop' }}
                  <span
                    v-if="row.shortCode"
                    class="font-semibold tracking-normal normal-case"
                  >· {{ row.shortCode }}</span>
                </p>
                <h2
                  :id="`ws-${row.key}`"
                  class="m-0 font-display text-xl leading-[1.2] font-bold wrap-anywhere"
                >
                  {{ row.name || 'Untitled event' }}
                </h2>
                <GMarkdown
                  v-if="row.descriptionMarkdown"
                  inline
                  :value="row.descriptionMarkdown"
                  class="m-0 line-clamp-3 text-sm text-gh-muted lg:group-data-[view=list]/list:line-clamp-1 max-lg:group-data-[view=list]/list:hidden"
                />
                <div class="flex flex-wrap gap-1.5">
                  <Badge
                    :variant="badgeVariant(row.isPublished ? 'ok' : 'pending', row.isPublished ? 'soft' : 'solid')"
                  >
                    <Icon :name="row.isPublished ? 'material-symbols:public' : 'material-symbols:visibility-off-rounded'" aria-hidden="true" />
                    {{ row.isPublished ? 'Published' : 'Draft · not public' }}
                  </Badge>
                  <Badge
                    variant="outline"
                  >
                    {{ lifecycleLabel[row.lifecycle] }}
                  </Badge>
                  <template v-if="row.kind === 'hackathon' && !row.isOrganizing">
                    <Badge
                      :variant="badgeVariant(participantStatus(row.status?.status ?? null, row.status?.isParticipant).tone)"
                    >
                      <Icon v-if="participantStatus(row.status?.status ?? null, row.status?.isParticipant).icon" :name="participantStatus(row.status?.status ?? null, row.status?.isParticipant).icon!" aria-hidden="true" />
                      {{ participantStatus(row.status?.status ?? null, row.status?.isParticipant).label }}
                    </Badge>
                    <Badge
                      v-if="row.needsAttention && row.isPublished"
                      variant="pending"
                    >
                      <Icon name="material-symbols:error-rounded" aria-hidden="true" />
                      Registration incomplete
                    </Badge>
                  </template>
                </div>
              </div>

              <dl class="m-0 flex flex-col gap-1.5 text-sm [&_dd]:m-0 [&_dd]:flex [&_dd]:items-start [&_dd]:gap-2 [&_dd]:wrap-anywhere [&_dd>:first-child]:mt-px [&_dd>:first-child]:size-[18px] [&_dd>:first-child]:flex-none [&_dd>:first-child]:text-gh-muted">
                <div>
                  <dt class="sr-only">
                    When
                  </dt>
                  <dd>
                    <Icon
                      name="material-symbols:calendar-today-rounded"
                      aria-hidden="true"
                    />
                    <span>{{ eventDateRange(row.start, row.end) }}</span>
                  </dd>
                </div>
                <div v-if="row.location">
                  <dt class="sr-only">
                    Where
                  </dt>
                  <dd>
                    <Icon
                      name="material-symbols:location-on-rounded"
                      aria-hidden="true"
                    />
                    <span>{{ row.location }}</span>
                  </dd>
                </div>
                <div v-if="row.kind === 'workshop'">
                  <dt class="sr-only">
                    Places
                  </dt>
                  <dd>
                    <Icon
                      name="material-symbols:group-rounded"
                      aria-hidden="true"
                    />
                    <span class="flex min-w-0 flex-[1_1_auto] flex-col gap-1.5">
                      <span>{{ capacity(row).label }}</span>
                      <span
                        v-if="capacity(row).known"
                        class="block h-1.5 w-full max-w-48 overflow-hidden rounded-full bg-gh-viz-track"
                        role="img"
                        :aria-label="`${capacity(row).percent}% full`"
                      >
                        <span
                          class="block h-full rounded-full bg-gh-viz-1"
                          :style="{ width: `${capacity(row).percent}%` }"
                        />
                      </span>
                    </span>
                  </dd>
                </div>
              </dl>

              <div class="flex flex-wrap items-center justify-start gap-2 lg:group-data-[view=list]/list:flex-col lg:group-data-[view=list]/list:flex-nowrap lg:group-data-[view=list]/list:items-end lg:group-data-[view=list]/list:gap-1.5">
                <ReuseActions
                  :row="row"
                  :details="true"
                />
              </div>
            </article>
          </li>
        </ul>

        <p
          v-if="!isLoadingEvents && stats.attention && activeSort !== 'attention'"
          class="m-0 flex justify-center"
        >
          <Button
            variant="ghost"
            size="sm"
            @click="showAttention"
          >
            <Icon name="material-symbols:error-rounded" aria-hidden="true" />
            {{ `Show the ${stats.attention} that need attention first` }}
          </Button>
        </p>
      </div>
      <Dialog v-model:open="detailsOpen">
        <DialogContent class="max-w-[760px]">
          <DialogHeader>
            <DialogTitle>{{ shownDetailsRow?.name || 'Event details' }}</DialogTitle>
          </DialogHeader>
          <div
            v-if="shownDetailsRow"
            class="flex flex-col gap-3"
          >
            <p class="m-0 inline-flex flex-wrap items-center gap-1.5 text-xs font-bold tracking-gh-caps text-gh-muted uppercase [&>:first-child]:size-4 [&>:first-child]:flex-none">
              <Icon
                :name="shownDetailsRow.kind === 'hackathon' ? 'material-symbols:trophy-rounded' : 'material-symbols:school-rounded'"
                aria-hidden="true"
              />
              {{ shownDetailsRow.kind === 'hackathon' ? 'Hackathon' : 'Workshop' }}
              <span
                v-if="shownDetailsRow.shortCode"
                class="font-semibold tracking-normal normal-case"
              >· {{ shownDetailsRow.shortCode }}</span>
            </p>
            <dl class="m-0 flex flex-col gap-1.5 text-sm [&_dd]:m-0 [&_dd]:flex [&_dd]:items-start [&_dd]:gap-2 [&_dd]:wrap-anywhere [&_dd>:first-child]:mt-px [&_dd>:first-child]:size-[18px] [&_dd>:first-child]:flex-none [&_dd>:first-child]:text-gh-muted">
              <div>
                <dt class="sr-only">
                  When
                </dt>
                <dd>
                  <Icon
                    name="material-symbols:calendar-today-rounded"
                    aria-hidden="true"
                  />
                  <span>{{ eventDateRange(shownDetailsRow.start, shownDetailsRow.end) }}</span>
                </dd>
              </div>
              <div v-if="shownDetailsRow.location">
                <dt class="sr-only">
                  Where
                </dt>
                <dd>
                  <Icon
                    name="material-symbols:location-on-rounded"
                    aria-hidden="true"
                  />
                  <span>{{ shownDetailsRow.location }}</span>
                </dd>
              </div>
            </dl>
            <GMarkdown
              :value="shownDetailsRow.descriptionMarkdown"
              :heading-level="3"
              class="mt-1 border-gh-t border-gh-line-soft pt-4"
            />
          </div>

          <DialogFooter v-if="shownDetailsRow">
            <div class="flex w-full flex-wrap justify-end gap-2">
              <ReuseActions :row="shownDetailsRow" />
            </div>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </template>
  </GPanel>
</template>
