<script setup lang="ts">
import type {
  GeeksHackingPortalApiEndpointsParticipantsHackathonRegistrationSubmissionsListResponse,
  GeeksHackingPortalApiEndpointsParticipantsHackathonStatusParticipantStatusKey,
  GeeksHackingPortalApiEndpointsParticipantsHackathonStatusResponse,
} from '@geekshacking/portal-sdk'
import type { TabItem } from '~/utils/tabs'
import {
  geeksHackingPortalApiEndpointsParticipantsHackathonListEndpointQueryKey,
  geeksHackingPortalApiEndpointsParticipantsHackathonRegistrationSubmissionsListEndpointQueryOptions,
  geeksHackingPortalApiEndpointsParticipantsHackathonStatusEndpointQueryKey,
  geeksHackingPortalApiEndpointsParticipantsHackathonStatusEndpointQueryOptions,
  useGeeksHackingPortalApiEndpointsAuthWhoAmIEndpoint,
  useGeeksHackingPortalApiEndpointsOrganizersStandaloneWorkshopsListEndpoint,
  useGeeksHackingPortalApiEndpointsParticipantsHackathonJoinEndpoint,
  useGeeksHackingPortalApiEndpointsParticipantsHackathonListEndpoint,
} from '@geekshacking/portal-sdk/hooks'
import { useQueries, useQueryClient } from '@tanstack/vue-query'
import { createReusableTemplate, useLocalStorage } from '@vueuse/core'
import { computed, ref, unref } from 'vue'
import { toast } from 'vue-sonner'
import { formatHackathonDate } from '~/utils/hackathon-date-time'

/**
 * Explore: everyone's dashboard home. Upcoming and ongoing hackathons (with your status in each)
 * and workshops, with search, filters, sorting and a list/card view. The next step for each event
 * is its main button: join, continue registration, view status or open the event portal.
 *
 * Workshops come from the organiser list, so only organisers (and admins) see them here; a
 * participant workshop list needs a new API endpoint.
 */
const queryClient = useQueryClient()
const joinMutation = useGeeksHackingPortalApiEndpointsParticipantsHackathonJoinEndpoint()

const { data: user, isLoading: isLoadingUser } = useGeeksHackingPortalApiEndpointsAuthWhoAmIEndpoint()
const { data: hackathonsData, isLoading: isLoadingHackathons } = useGeeksHackingPortalApiEndpointsParticipantsHackathonListEndpoint()
const { data: standaloneEventsData, isLoading: isLoadingStandaloneEvents } = useGeeksHackingPortalApiEndpointsOrganizersStandaloneWorkshopsListEndpoint({
  query: {
    enabled: computed(() => !!user.value?.id),
  },
})

function hasNotEnded(endTime?: string | null) {
  if (!endTime)
    return false

  return new Date(endTime).getTime() > Date.now()
}

const hackathons = computed(() => (hackathonsData.value?.hackathons ?? []).filter(hackathon => hasNotEnded(hackathon.eventEndDate)))
const publishedStandaloneEvents = computed(() =>
  (standaloneEventsData.value?.standaloneWorkshops ?? []).filter(event => event.isPublished && hasNotEnded(event.endTime)),
)

const statusQueries = useQueries({
  queries: computed(() =>
    hackathons.value.map(hackathon => ({
      ...geeksHackingPortalApiEndpointsParticipantsHackathonStatusEndpointQueryOptions({ path: { hackathonId: hackathon.id ?? '' } }),
      enabled: !!hackathon.id,
    })),
  ),
})

const submissionQueries = useQueries({
  queries: computed(() =>
    hackathons.value.map((hackathon, index) => {
      const status = statusQueries.value[index]?.data as GeeksHackingPortalApiEndpointsParticipantsHackathonStatusResponse | undefined
      return {
        ...geeksHackingPortalApiEndpointsParticipantsHackathonRegistrationSubmissionsListEndpointQueryOptions({ path: { hackathonId: hackathon.id ?? '' } }),
        enabled: !!hackathon.id && status?.isParticipant === true,
      }
    }),
  ),
})

function statusDataForIndex(index: number): GeeksHackingPortalApiEndpointsParticipantsHackathonStatusResponse | undefined {
  return unref(statusQueries.value[index]?.data) as GeeksHackingPortalApiEndpointsParticipantsHackathonStatusResponse | undefined
}

function submissionsDataForIndex(index: number): GeeksHackingPortalApiEndpointsParticipantsHackathonRegistrationSubmissionsListResponse | undefined {
  return unref(submissionQueries.value[index]?.data) as GeeksHackingPortalApiEndpointsParticipantsHackathonRegistrationSubmissionsListResponse | undefined
}

function isRegistrationComplete(index: number) {
  return submissionsDataForIndex(index)?.requiredQuestionsRemaining === 0
}

function formatParticipantStatus(status: GeeksHackingPortalApiEndpointsParticipantsHackathonStatusParticipantStatusKey | null | undefined, isParticipant?: boolean | null) {
  if (!isParticipant)
    return { label: 'Open', tone: 'ok' as const, icon: 'material-symbols:lock-open-right-rounded' }

  switch (status) {
    case 'Accepted':
      return { label: 'Accepted', tone: 'ok' as const, icon: 'material-symbols:check-circle-rounded' }
    case 'Rejected':
      return { label: 'Not accepted', tone: 'err' as const, icon: 'material-symbols:cancel-rounded' }
    default:
      return { label: 'Pending review', tone: 'pending' as const, icon: 'material-symbols:hourglass-top-rounded' }
  }
}

// only the clicked event's button spins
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
    console.error('[DASH] Failed to join hackathon', error)
    toast.error('Couldn\'t join', { description: getApiErrorMessage(error, 'Try again in a moment.'), duration: 8000 })
  }
  finally {
    joiningId.value = null
  }
}

const searchQuery = ref('')
const activeEventType = ref<'all' | 'hackathons' | 'workshops'>('all')
const activeAudience = ref<'all' | 'open' | 'joined'>('all')
const activeSort = ref<'date-asc' | 'date-desc' | 'name' | 'attention'>('attention')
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

// Tabs speak plain strings
const eventTypeModel = computed({
  get: () => activeEventType.value as string,
  set: value => (activeEventType.value = value as typeof activeEventType.value),
})
const viewModeModel = computed({
  get: () => viewMode.value as string,
  set: value => (viewMode.value = value as typeof viewMode.value),
})

const audienceFilters = [
  { label: 'All events', value: 'all' as const },
  { label: 'Open to join', value: 'open' as const },
  { label: 'Joined', value: 'joined' as const },
]

const sortOptions = [
  { label: 'Needs action first', value: 'attention' as const },
  { label: 'Date: soonest first', value: 'date-asc' as const },
  { label: 'Date: latest first', value: 'date-desc' as const },
  { label: 'Name: A to Z', value: 'name' as const },
]

const hackathonCards = computed(() =>
  hackathons.value.map((hackathon, index) => ({
    hackathon,
    index,
    status: statusDataForIndex(index),
    registrationComplete: isRegistrationComplete(index),
  })),
)

interface EventRow {
  key: string
  kind: 'hackathon' | 'workshop'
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
  isOngoing: boolean
  isJoined: boolean
  needsAttention: boolean
  hackathonCard?: typeof hackathonCards.value[number]
}

function toStartMs(start?: string | null) {
  return start ? new Date(start).getTime() : Number.MAX_SAFE_INTEGER
}

const eventRows = computed<EventRow[]>(() => {
  const now = Date.now()
  const rows: EventRow[] = []

  for (const card of hackathonCards.value) {
    const { hackathon, status, registrationComplete } = card
    const startMs = toStartMs(hackathon.eventStartDate)
    rows.push({
      key: `h-${hackathon.id ?? card.index}`,
      kind: 'hackathon',
      name: hackathon.name ?? '',
      description: markdownToPlainText(hackathon.description) || 'Details are being prepared by the organisers.',
      descriptionMarkdown: hackathon.description?.trim() || 'Details are being prepared by the organisers.',
      hasMoreDetails: hasMoreThanExcerpt(hackathon.description),
      location: hackathon.venue ?? '',
      shortCode: hackathon.shortCode ?? '',
      homepageUri: hackathon.homepageUri,
      start: hackathon.eventStartDate,
      end: hackathon.eventEndDate,
      startMs,
      isOngoing: startMs <= now,
      isJoined: !!status?.isParticipant,
      needsAttention: !!status?.isParticipant && !registrationComplete,
      hackathonCard: card,
    })
  }

  for (const event of publishedStandaloneEvents.value) {
    const startMs = toStartMs(event.startTime)
    rows.push({
      key: `w-${event.id}`,
      kind: 'workshop',
      name: event.title ?? '',
      description: markdownToPlainText(event.description) || 'Workshop details are being prepared.',
      descriptionMarkdown: event.description?.trim() || 'Workshop details are being prepared.',
      hasMoreDetails: hasMoreThanExcerpt(event.description),
      location: event.location ?? '',
      shortCode: event.shortCode ?? '',
      homepageUri: event.homepageUri,
      start: event.startTime,
      end: event.endTime,
      startMs,
      isOngoing: startMs <= now,
      isJoined: false,
      needsAttention: false,
    })
  }

  return rows
})

const visibleEvents = computed(() => {
  const query = searchQuery.value.trim().toLowerCase()

  const filtered = eventRows.value.filter((row) => {
    if (activeEventType.value === 'hackathons' && row.kind !== 'hackathon')
      return false
    if (activeEventType.value === 'workshops' && row.kind !== 'workshop')
      return false
    if (activeAudience.value === 'open' && row.isJoined)
      return false
    if (activeAudience.value === 'joined' && !row.isJoined)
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

const isLoadingEvents = computed(() => isLoadingUser.value || isLoadingHackathons.value || (!!user.value?.id && isLoadingStandaloneEvents.value))

const hasActiveFilters = computed(() =>
  !!searchQuery.value.trim() || activeEventType.value !== 'all' || activeAudience.value !== 'all',
)

function resetFilters() {
  searchQuery.value = ''
  activeEventType.value = 'all'
  activeAudience.value = 'all'
}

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
const route = useRoute()
watch(() => route.fullPath, () => {
  detailsKey.value = null
})

// the card's actions, shared by the card and the details dialog
// `details`: also show the Details button (not inside the Details dialog itself)
const [DefineActions, ReuseActions] = createReusableTemplate<{ row: EventRow, details?: boolean }>()

function eventDateRange(start?: string | null, end?: string | null) {
  const from = formatHackathonDate(start)
  const to = formatHackathonDate(end)
  // one-day events (most workshops) show a single date
  return from === to ? from : `${from} to ${to}`
}
</script>

<template>
  <GPanel id="dashboard">
    <template #header>
      <GPanelHeader title="Explore" />
    </template>

    <template #body>
      <DefineActions v-slot="{ row, details }">
        <!-- the next step, then Details and Website. The card's wrapper lays them out:
           a column on the right in list view, a wrapping row on the left in card view -->
        <span class="contents">
          <template v-if="row.hackathonCard">
            <Button
              v-if="!row.hackathonCard.status?.isParticipant"
              size="sm"
              :disabled="(!!joiningId && joiningId !== row.hackathonCard.hackathon.id) || joiningId === row.hackathonCard.hackathon.id"
              :aria-label="`Join ${row.name}`"
              @click="joinHackathon({ id: row.hackathonCard.hackathon.id!, shortCode: row.hackathonCard.hackathon.shortCode! })"
            >
              <Spinner v-if="joiningId === row.hackathonCard.hackathon.id" aria-label="Joining" />
              <Icon v-else name="material-symbols:person-add-rounded" aria-hidden="true" />
              Join event
            </Button>
            <Button
              v-else-if="!row.hackathonCard.registrationComplete"
              as-child
              size="sm"
            >
              <NuxtLink :to="`/${row.shortCode}/registration`">
                <Icon name="material-symbols:edit-note-rounded" aria-hidden="true" />
                Continue registration
              </NuxtLink>
            </Button>
            <Button
              v-else-if="row.hackathonCard.status?.status !== 'Accepted'"
              as-child
              variant="secondary"
              size="sm"
            >
              <NuxtLink :to="`/dash/${row.hackathonCard.hackathon.id}/participant`">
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
          <Button
            v-else-if="row.shortCode"
            as-child
            size="sm"
            :aria-label="`Register for ${row.name}`"
          >
            <NuxtLink :to="`/workshops/${row.shortCode}`">
              <Icon name="material-symbols:edit-note-rounded" aria-hidden="true" />
              Register
            </NuxtLink>
          </Button>
          <Button
            v-if="details && row.hasMoreDetails"
            variant="ghost"
            size="sm"
            :aria-label="`Details for ${row.name}`"
            @click="detailsKey = row.key"
          >
            <Icon name="material-symbols:article-outline-rounded" aria-hidden="true" />
            Details
          </Button>
        </span>

        <Button
          v-if="row.homepageUri"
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
      </DefineActions>

      <div class="mx-auto flex w-full max-w-7xl flex-col gap-6">
        <header class="flex flex-col gap-2">
          <h1 class="m-0 font-display text-[clamp(28px,4.5vw,40px)] leading-[1.1] font-bold wrap-anywhere">
            {{ user?.gitHubLogin ? `Welcome back, ${user.gitHubLogin}` : 'Explore' }}
          </h1>
          <p class="m-0 max-w-[65ch] text-gh-muted">
            Find hackathons and workshops, pick up where you left off, and jump into your events.
          </p>
        </header>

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
            <Select v-model="activeAudience">
              <SelectTrigger aria-label="Filter by whether you've joined" class="lg:flex-[0_0_11rem]">
                <Icon name="material-symbols:person-rounded" aria-hidden="true" />
                <SelectValue placeholder="Select" />
              </SelectTrigger>
              <SelectContent>
                <SelectItem
                  v-for="item in audienceFilters"
                  :key="String(item.value)"
                  :value="item.value"
                >
                  {{ item.label }}
                </SelectItem>
              </SelectContent>
            </Select>
            <Select v-model="activeSort">
              <SelectTrigger aria-label="Sort events" class="lg:flex-[0_0_14rem]">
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

        <template v-else>
          <Alert
            v-if="!user?.id && activeEventType !== 'hackathons'"
          >
            <Icon name="material-symbols:login-rounded" aria-hidden="true" />
            <AlertTitle>Sign in to see workshops</AlertTitle>
            <AlertDescription>Workshops show up here once you're signed in.</AlertDescription>
          </Alert>

          <Empty
            v-if="!visibleEvents.length"
            class="border-dashed"
          >
            <EmptyHeader>
              <EmptyMedia variant="icon">
                <Icon name="material-symbols:search-off-rounded" aria-hidden="true" />
              </EmptyMedia>
              <EmptyTitle>{{ eventRows.length ? 'No events match' : 'Nothing on right now' }}</EmptyTitle>
              <EmptyDescription>{{ eventRows.length ? 'Try a different search, or clear your filters.' : 'New hackathons and workshops will show up here.' }}</EmptyDescription>
            </EmptyHeader>
            <EmptyContent v-if="hasActiveFilters">
              <Button
                variant="secondary"
                @click="resetFilters"
              >
                <Icon name="material-symbols:close-rounded" aria-hidden="true" />
                Clear filters
              </Button>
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
              <!-- registration left unfinished: a yellow edge so it stands out in the list -->
              <article
                class="grid h-full grid-cols-1 gap-4 rounded-gh-lg border-gh border-gh-line bg-gh-surface p-5 max-lg:group-data-[view=list]/list:gap-3 max-lg:group-data-[view=list]/list:rounded-none max-lg:group-data-[view=list]/list:border-0 max-lg:group-data-[view=list]/list:bg-transparent max-lg:group-data-[view=list]/list:px-4 max-lg:group-data-[view=list]/list:py-3.5 group-data-[view=card]/list:grid-rows-[1fr_auto_auto] lg:group-data-[view=list]/list:grid-cols-[minmax(0,2.2fr)_minmax(0,1.3fr)_auto] lg:group-data-[view=list]/list:items-center lg:group-data-[view=list]/list:gap-6"
                :class="{ 'shadow-[inset_6px_0_0_var(--gh-accent)]': row.needsAttention }"
                :aria-labelledby="`ex-${row.key}`"
              >
                <div class="flex min-w-0 flex-col gap-2">
                  <p class="m-0 inline-flex items-center gap-1.5 text-xs font-bold tracking-gh-caps text-gh-muted uppercase [&>*]:size-4 [&>*]:flex-none">
                    <Icon
                      :name="row.kind === 'hackathon' ? 'material-symbols:trophy-rounded' : 'material-symbols:school-rounded'"
                      aria-hidden="true"
                    />
                    {{ row.kind === 'hackathon' ? 'Hackathon' : 'Workshop' }}
                  </p>
                  <h2
                    :id="`ex-${row.key}`"
                    class="m-0 font-display text-xl leading-[1.2] font-bold wrap-anywhere"
                  >
                    {{ row.name }}
                  </h2>
                  <GMarkdown
                    inline
                    :value="row.descriptionMarkdown"
                    class="m-0 line-clamp-3 text-sm text-gh-muted lg:group-data-[view=list]/list:line-clamp-1 max-lg:group-data-[view=list]/list:hidden"
                  />
                  <div class="flex flex-wrap gap-1.5">
                    <Badge
                      v-if="row.hackathonCard"
                      :variant="badgeVariant(formatParticipantStatus(row.hackathonCard.status?.status ?? null, row.hackathonCard.status?.isParticipant).tone)"
                    >
                      <Icon v-if="formatParticipantStatus(row.hackathonCard.status?.status ?? null, row.hackathonCard.status?.isParticipant).icon" :name="formatParticipantStatus(row.hackathonCard.status?.status ?? null, row.hackathonCard.status?.isParticipant).icon" aria-hidden="true" />
                      {{ formatParticipantStatus(row.hackathonCard.status?.status ?? null, row.hackathonCard.status?.isParticipant).label }}
                    </Badge>
                    <Badge
                      v-else
                      variant="success"
                    >
                      <Icon name="material-symbols:lock-open-right-rounded" aria-hidden="true" />
                      Open
                    </Badge>
                    <Badge
                      v-if="row.needsAttention"
                      variant="pending"
                    >
                      <Icon name="material-symbols:error-rounded" aria-hidden="true" />
                      Registration incomplete
                    </Badge>
                    <Badge
                      variant="outline"
                    >
                      {{ row.isOngoing ? 'Happening now' : 'Upcoming' }}
                    </Badge>
                  </div>
                  <Alert
                    v-if="row.hackathonCard?.status?.status === 'Rejected' && row.hackathonCard.status.reviewReason"
                    variant="destructive"
                  >
                    <Icon name="material-symbols:error-rounded" aria-hidden="true" />
                    <AlertTitle>Reason</AlertTitle>
                    <AlertDescription>{{ row.hackathonCard.status.reviewReason }}</AlertDescription>
                  </Alert>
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
        </template>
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
            <p class="m-0 inline-flex items-center gap-1.5 text-xs font-bold tracking-gh-caps text-gh-muted uppercase [&>*]:size-4 [&>*]:flex-none">
              <Icon
                :name="shownDetailsRow.kind === 'hackathon' ? 'material-symbols:trophy-rounded' : 'material-symbols:school-rounded'"
                aria-hidden="true"
              />
              {{ shownDetailsRow.kind === 'hackathon' ? 'Hackathon' : 'Workshop' }}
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
