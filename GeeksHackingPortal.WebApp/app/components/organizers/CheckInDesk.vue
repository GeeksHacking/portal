<script setup lang="ts">
import { toast } from 'vue-sonner'
import type { GeeksHackingPortalApiEndpointsOrganizersHackathonVenueOverviewParticipantCheckInDto } from '@geekshacking/portal-sdk'
import {
  geeksHackingPortalApiEndpointsOrganizersHackathonVenueHistoryEndpoint1QueryKey,
  geeksHackingPortalApiEndpointsOrganizersHackathonVenueHistoryEndpoint2QueryKey,
  geeksHackingPortalApiEndpointsOrganizersHackathonVenueOverviewEndpoint1QueryKey,
  geeksHackingPortalApiEndpointsOrganizersHackathonVenueOverviewEndpoint2QueryKey,
  useGeeksHackingPortalApiEndpointsOrganizersHackathonParticipantsGetEndpoint,
  useGeeksHackingPortalApiEndpointsOrganizersHackathonVenueCheckInEndpoint1,
  useGeeksHackingPortalApiEndpointsOrganizersHackathonVenueCheckInEndpoint2,
  useGeeksHackingPortalApiEndpointsOrganizersHackathonVenueCheckOutEndpoint1,
  useGeeksHackingPortalApiEndpointsOrganizersHackathonVenueCheckOutEndpoint2,
  useGeeksHackingPortalApiEndpointsOrganizersHackathonVenueHistoryEndpoint1,
  useGeeksHackingPortalApiEndpointsOrganizersHackathonVenueHistoryEndpoint2,
  useGeeksHackingPortalApiEndpointsOrganizersHackathonVenueOverviewEndpoint1,
  useGeeksHackingPortalApiEndpointsOrganizersHackathonVenueOverviewEndpoint2,
  useGeeksHackingPortalApiEndpointsOrganizersStandaloneWorkshopsParticipantsGetEndpoint,
} from '@geekshacking/portal-sdk/hooks'
import { useQueryClient } from '@tanstack/vue-query'
import { HACKATHON_TIME_ZONE, HACKATHON_TIME_ZONE_LABEL, parseHackathonDateTimeValue } from '~/utils/hackathon-date-time'

/**
 * The check-in desk for one event, shared by hackathons and workshops (only the API endpoints
 * differ). Built for a phone at the door:
 *
 * - "Scan QR code" opens the camera; a scan shows the participant with one big Check in / Check out
 *   button, then "Scan next" goes straight back to the camera.
 * - Counts (here now / left / not arrived) and the participant list refresh every 15 seconds and
 *   after every action. Each row has its own Check in / Check out and a history dialog, so the list
 *   doubles as the manual lookup when someone has no QR code.
 * - Recent activity: the event's audit trail, newest first.
 */
const props = defineProps<{
  kind: 'hackathon' | 'workshop'
  /** the hackathon or workshop id */
  activityId: string
}>()

type Participant = GeeksHackingPortalApiEndpointsOrganizersHackathonVenueOverviewParticipantCheckInDto

const queryClient = useQueryClient()
const isHackathon = computed(() => props.kind === 'hackathon')
const activityId = computed(() => props.activityId)

// ---- data ---------------------------------------------------------------------------------------
// Both endpoint sets are wired up; only the one for this kind is enabled.
const LIVE_REFRESH_MS = 15_000
const overviewPath = computed(() => ({ activityId: activityId.value }))
const overview1 = useGeeksHackingPortalApiEndpointsOrganizersHackathonVenueOverviewEndpoint1({ path: overviewPath }, { query: { enabled: computed(() => isHackathon.value && !!activityId.value), refetchInterval: LIVE_REFRESH_MS } })
const overview2 = useGeeksHackingPortalApiEndpointsOrganizersHackathonVenueOverviewEndpoint2({ path: overviewPath }, { query: { enabled: computed(() => !isHackathon.value && !!activityId.value), refetchInterval: LIVE_REFRESH_MS } })
const overviewQuery = computed(() => isHackathon.value ? overview1 : overview2)
const overview = computed(() => overviewQuery.value.data.value)
const isLoadingOverview = computed(() => overviewQuery.value.isLoading.value)
const isFetchingOverview = computed(() => overviewQuery.value.isFetching.value)
const overviewError = computed(() => overviewQuery.value.error.value)
const updatedAt = computed(() => overviewQuery.value.dataUpdatedAt.value)

const historyUserId = ref('')
const historyPath = computed(() => ({ activityId: activityId.value, participantUserId: historyUserId.value }))
const history1 = useGeeksHackingPortalApiEndpointsOrganizersHackathonVenueHistoryEndpoint1({ path: historyPath }, { query: { enabled: computed(() => isHackathon.value && !!activityId.value && !!historyUserId.value) } })
const history2 = useGeeksHackingPortalApiEndpointsOrganizersHackathonVenueHistoryEndpoint2({ path: historyPath }, { query: { enabled: computed(() => !isHackathon.value && !!activityId.value && !!historyUserId.value) } })
const historyQuery = computed(() => isHackathon.value ? history1 : history2)

const checkIn1 = useGeeksHackingPortalApiEndpointsOrganizersHackathonVenueCheckInEndpoint1()
const checkIn2 = useGeeksHackingPortalApiEndpointsOrganizersHackathonVenueCheckInEndpoint2()
const checkOut1 = useGeeksHackingPortalApiEndpointsOrganizersHackathonVenueCheckOutEndpoint1()
const checkOut2 = useGeeksHackingPortalApiEndpointsOrganizersHackathonVenueCheckOutEndpoint2()

function refresh() {
  const overviewKey = isHackathon.value
    ? geeksHackingPortalApiEndpointsOrganizersHackathonVenueOverviewEndpoint1QueryKey({ path: { activityId: activityId.value } })
    : geeksHackingPortalApiEndpointsOrganizersHackathonVenueOverviewEndpoint2QueryKey({ path: { activityId: activityId.value } })
  queryClient.invalidateQueries({ queryKey: overviewKey })
  if (historyUserId.value) {
    const path = { path: { activityId: activityId.value, participantUserId: historyUserId.value } }
    queryClient.invalidateQueries({
      queryKey: isHackathon.value
        ? geeksHackingPortalApiEndpointsOrganizersHackathonVenueHistoryEndpoint1QueryKey(path)
        : geeksHackingPortalApiEndpointsOrganizersHackathonVenueHistoryEndpoint2QueryKey(path),
    })
  }
}

async function checkIn(userId: string) {
  const path = { activityId: activityId.value, participantUserId: userId }
  const result = isHackathon.value ? await checkIn1.mutateAsync({ path }) : await checkIn2.mutateAsync({ path })
  refresh()
  return result
}

async function checkOut(userId: string) {
  const path = { activityId: activityId.value, participantUserId: userId }
  const result = isHackathon.value ? await checkOut1.mutateAsync({ path }) : await checkOut2.mutateAsync({ path })
  refresh()
  return result
}

// ---- counts and list ----------------------------------------------------------------------------
const participants = computed<Participant[]>(() => overview.value?.participants ?? [])
const auditTrail = computed(() =>
  [...(overview.value?.auditTrail ?? [])].sort((a, b) =>
    (parseHackathonDateTimeValue(b.timestamp)?.getTime() ?? 0) - (parseHackathonDateTimeValue(a.timestamp)?.getTime() ?? 0)),
)

function participantById(userId: string) {
  return participants.value.find(p => p.userId === userId)
}

// a scanned person who isn't in the overview: fetch their name
const scannedUserId = ref('')
const detail1 = useGeeksHackingPortalApiEndpointsOrganizersHackathonParticipantsGetEndpoint({ path: computed(() => ({ hackathonId: activityId.value, userId: scannedUserId.value })) }, { query: { enabled: computed(() => isHackathon.value && !!scannedUserId.value && !participantById(scannedUserId.value)), retry: false } })
const detail2 = useGeeksHackingPortalApiEndpointsOrganizersStandaloneWorkshopsParticipantsGetEndpoint({ path: computed(() => ({ standaloneWorkshopId: activityId.value, userId: scannedUserId.value })) }, { query: { enabled: computed(() => !isHackathon.value && !!scannedUserId.value && !participantById(scannedUserId.value)), retry: false } })
const scannedDetailName = computed(() => (isHackathon.value ? detail1.data.value?.name : detail2.data.value?.name) ?? '')

type Presence = 'here' | 'left' | 'absent'
function presenceOf(p: Participant | undefined): Presence {
  if (p?.isCurrentlyCheckedIn)
    return 'here'
  return p?.totalCheckIns ? 'left' : 'absent'
}

const counts = computed(() => {
  const c = { here: 0, left: 0, absent: 0 }
  for (const p of participants.value)
    c[presenceOf(p)]++
  return c
})

const searchQuery = ref('')
const presenceFilter = ref<'all' | Presence>('all')
const presenceFilters = computed(() => [
  { label: `All ${participants.value.length}`, value: 'all' },
  { label: `Here ${counts.value.here}`, value: 'here' },
  { label: `Left ${counts.value.left}`, value: 'left' },
  { label: `Not arrived ${counts.value.absent}`, value: 'absent' },
])
const presenceFilterModel = computed({
  get: () => presenceFilter.value as string,
  set: value => (presenceFilter.value = value as typeof presenceFilter.value),
})

const visibleParticipants = computed(() => {
  const query = searchQuery.value.trim().toLowerCase()
  const order: Record<Presence, number> = { here: 0, left: 1, absent: 2 }
  return participants.value
    .filter(p => presenceFilter.value === 'all' || presenceOf(p) === presenceFilter.value)
    .filter(p => !query || (p.userName ?? '').toLowerCase().includes(query))
    .sort((a, b) => order[presenceOf(a)] - order[presenceOf(b)]
      || (a.userName ?? '').localeCompare(b.userName ?? '', undefined, { sensitivity: 'base' }))
})

const presenceBadge: Record<Presence, { label: string, tone: 'ok' | 'neutral', icon?: string }> = {
  here: { label: 'Here', tone: 'ok', icon: 'material-symbols:check-circle-rounded' },
  left: { label: 'Left', tone: 'neutral', icon: 'material-symbols:logout-rounded' },
  absent: { label: 'Not arrived', tone: 'neutral' },
}

// event-day times: "Sat 10:32 AM SGT"
const timeFormatter = new Intl.DateTimeFormat(undefined, { weekday: 'short', hour: 'numeric', minute: '2-digit', timeZone: HACKATHON_TIME_ZONE })
function formatTime(value: Date | string | null | undefined) {
  const date = parseHackathonDateTimeValue(value)
  return date ? `${timeFormatter.format(date)} ${HACKATHON_TIME_ZONE_LABEL}` : ''
}
function lastActivity(p: Participant) {
  switch (presenceOf(p)) {
    case 'here': return `In since ${formatTime(p.lastCheckInTime)}`
    case 'left': return `Left ${formatTime(p.lastCheckOutTime)}`
    default: return 'No check-ins yet'
  }
}
const updatedLabel = computed(() => updatedAt.value
  ? new Intl.DateTimeFormat(undefined, { hour: 'numeric', minute: '2-digit', second: '2-digit' }).format(new Date(updatedAt.value))
  : '')

// list actions: only the row being changed shows a spinner
const pendingUserId = ref<string | null>(null)
async function toggleFromList(p: Participant) {
  if (!p.userId || pendingUserId.value)
    return
  pendingUserId.value = p.userId
  const here = p.isCurrentlyCheckedIn
  try {
    if (here)
      await checkOut(p.userId)
    else
      await checkIn(p.userId)
    toast.success(here ? `${p.userName ?? 'Participant'} checked out` : `${p.userName ?? 'Participant'} checked in`)
  }
  catch (error) {
    console.error('Check-in/out from list failed', error)
    toast.error(here ? 'Not checked out' : 'Not checked in', { description: getApiErrorMessage(error, 'Try again in a moment.'), duration: 8000 })
  }
  finally {
    pendingUserId.value = null
  }
}

const auditLimit = ref(15)

// ---- history dialog -----------------------------------------------------------------------------
const isHistoryOpen = ref(false)
const historyName = ref('')

function openHistory(userId: string, name: string) {
  historyUserId.value = userId
  historyName.value = name
  isHistoryOpen.value = true
}

const historyEvents = computed(() => {
  const entries = historyQuery.value.data.value?.history ?? []
  return entries.flatMap((entry) => {
    const events = [{ action: 'Checked in', timestamp: entry.checkInTime }]
    if (entry.checkOutTime)
      events.push({ action: 'Checked out', timestamp: entry.checkOutTime })
    return events
  }).sort((a, b) => (parseHackathonDateTimeValue(b.timestamp)?.getTime() ?? 0) - (parseHackathonDateTimeValue(a.timestamp)?.getTime() ?? 0))
})

// ---- scanner ------------------------------------------------------------------------------------
const isScannerOpen = ref(false)
const scanError = ref('')
const rawQrData = ref('')
const scanAction = ref<{ ok: boolean, title: string, message: string } | null>(null)
const isActing = ref(false)

const scanned = computed(() => participantById(scannedUserId.value))
const scannedName = computed(() => scanned.value?.userName || scannedDetailName.value || 'Participant')
const scannedIsUnknown = computed(() => !!scannedUserId.value && !isLoadingOverview.value && !scanned.value)

function onScan(decodedText: string) {
  rawQrData.value = decodedText
  try {
    scannedUserId.value = readParticipantQr(decodedText, activityId.value, participants.value)
  }
  catch (error) {
    scanError.value = (error as Error).message
  }
}

// clearing the scanned person shows the camera again (OrganizersQrScanner remounts)
function scanNext() {
  scannedUserId.value = ''
  scanAction.value = null
  scanError.value = ''
  rawQrData.value = ''
}

async function actOnScanned() {
  const userId = scannedUserId.value
  if (!userId || isActing.value)
    return
  const leaving = !!scanned.value?.isCurrentlyCheckedIn
  isActing.value = true
  scanAction.value = null
  try {
    const result = leaving ? await checkOut(userId) : await checkIn(userId)
    const at = formatTime(leaving
      ? (result as { checkOutTime?: string | null })?.checkOutTime
      : (result as { checkInTime?: string | null })?.checkInTime)
    scanAction.value = {
      ok: true,
      title: leaving ? `${scannedName.value} checked out` : `${scannedName.value} checked in`,
      message: at ? `At ${at}.` : '',
    }
  }
  catch (error) {
    console.error('Check-in/out from scan failed', error)
    scanAction.value = {
      ok: false,
      title: leaving ? 'Not checked out' : 'Not checked in',
      message: getApiErrorMessage(error, 'Check the code and try again.'),
    }
  }
  finally {
    isActing.value = false
  }
}

function openScanner() {
  scannedUserId.value = ''
  scanAction.value = null
  isScannerOpen.value = true
}

watch(isScannerOpen, (open) => {
  if (!open)
    scanNext()
})
</script>

<template>
  <div class="cd">
    <!-- scan + live status -->
    <div class="cd-top">
      <Button
        size="lg"
        class="cd-top__scan"
        @click="openScanner"
      >
        <Icon name="material-symbols:qr-code-scanner-rounded" aria-hidden="true" />
        Scan QR code
      </Button>
      <div class="cd-top__live">
        <p
          class="cd-top__updated"
          aria-live="polite"
        >
          <span
            class="cd-top__dot"
            :class="{ 'cd-top__dot--busy': isFetchingOverview }"
            aria-hidden="true"
          />
          <template v-if="updatedLabel">
            Live · updated {{ updatedLabel }}
          </template>
          <template v-else>
            Loading…
          </template>
        </p>
        <Button
          variant="ghost"
          size="sm"
          :disabled="isFetchingOverview"
          @click="refresh"
        >
          <Spinner v-if="isFetchingOverview" aria-label="Refreshing" />
          <Icon v-else name="material-symbols:refresh-rounded" aria-hidden="true" />
          Refresh
        </Button>
      </div>
    </div>

    <Alert
      v-if="overviewError && !participants.length"
      variant="destructive"
    >
      <Icon name="material-symbols:error-rounded" aria-hidden="true" />
      <AlertTitle>Couldn't load check-ins</AlertTitle>
      <AlertDescription>{{ getApiErrorMessage(overviewError, 'Refresh to try again.') }}</AlertDescription>
    </Alert>

    <div class="cd-stats">
      <GStatTile
        label="Here now"
        :value="counts.here"
        :hint="participants.length ? `of ${participants.length} participants` : undefined"
        icon="material-symbols:how-to-reg-rounded"
        highlight
        :loading="isLoadingOverview"
      />
      <GStatTile
        label="Left"
        :value="counts.left"
        icon="material-symbols:logout-rounded"
        :loading="isLoadingOverview"
      />
      <GStatTile
        label="Not arrived"
        :value="counts.absent"
        icon="material-symbols:schedule-rounded"
        :loading="isLoadingOverview"
      />
    </div>

    <!-- participants -->
    <section
      class="cd-section"
      aria-labelledby="cd-people-title"
    >
      <h2
        id="cd-people-title"
        class="cd-section__title"
      >
        Participants
      </h2>
      <div class="cd-filters">
        <InputGroup class="cd-filters__search">
          <InputGroupInput
            v-model="searchQuery"
            type="search"
            placeholder="Search by name"
            aria-label="Search participants by name"
          />
          <InputGroupAddon>
            <Icon name="material-symbols:search-rounded" aria-hidden="true" />
          </InputGroupAddon>
        </InputGroup>
        <Tabs v-model="presenceFilterModel" :unmount-on-hide="false">
          <TabsList size="sm" aria-label="Show participants">
            <TabsTrigger
              v-for="item in presenceFilters"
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

      <div
        v-if="isLoadingOverview"
        class="cd-list"
        aria-busy="true"
      >
        <Skeleton
          v-for="i in 5"
          :key="i"
          class="cd-skeleton"
        />
      </div>
      <Empty
        v-else-if="!participants.length"
        class="border-dashed"
      >
        <EmptyHeader>
          <EmptyMedia variant="icon">
            <Icon name="material-symbols:group-off-rounded" aria-hidden="true" />
          </EmptyMedia>
          <EmptyTitle>No participants yet</EmptyTitle>
          <EmptyDescription>{{ kind === 'hackathon' ? 'Accepted participants show up here.' : 'People who register show up here.' }}</EmptyDescription>
        </EmptyHeader>
      </Empty>
      <Empty
        v-else-if="!visibleParticipants.length"
        class="border-dashed"
      >
        <EmptyHeader>
          <EmptyMedia variant="icon">
            <Icon name="material-symbols:search-off-rounded" aria-hidden="true" />
          </EmptyMedia>
          <EmptyTitle>No one matches</EmptyTitle>
          <EmptyDescription>Try another name, or show everyone.</EmptyDescription>
        </EmptyHeader>
        <EmptyContent>
            <Button
              variant="secondary"
              @click="searchQuery = ''; presenceFilter = 'all'"
            >
              Show everyone
            </Button>
        </EmptyContent>
      </Empty>
      <ul
        v-else
        class="cd-list"
      >
        <li
          v-for="(p, index) in visibleParticipants"
          :key="p.userId ?? p.participantId ?? index"
          class="cd-row"
        >
          <div class="cd-row__who">
            <p class="cd-row__name">
              {{ p.userName || 'Unnamed participant' }}
            </p>
            <div class="cd-row__meta">
              <Badge
                :variant="badgeVariant(presenceBadge[presenceOf(p)].tone)"
                size="sm"
              >
                <Icon v-if="presenceBadge[presenceOf(p)].icon" :name="presenceBadge[presenceOf(p)].icon" aria-hidden="true" />
                {{ presenceBadge[presenceOf(p)].label }}
              </Badge>
              <span>{{ lastActivity(p) }}</span>
            </div>
          </div>
          <div class="cd-row__actions">
            <Button
              :variant="p.isCurrentlyCheckedIn ? 'secondary' : 'default'"
              size="sm"
              :disabled="(!p.userId || (!!pendingUserId && pendingUserId !== p.userId)) || pendingUserId === p.userId"
              :aria-label="`${p.isCurrentlyCheckedIn ? 'Check out' : 'Check in'} ${p.userName ?? 'participant'}`"
              @click="toggleFromList(p)"
            >
              <Spinner v-if="pendingUserId === p.userId" />
              <Icon v-else :name="p.isCurrentlyCheckedIn ? 'material-symbols:logout-rounded' : 'material-symbols:login-rounded'" aria-hidden="true" />
              {{ p.isCurrentlyCheckedIn ? 'Check out' : 'Check in' }}
            </Button>
            <Button
              variant="ghost"
              size="icon-sm"
              :disabled="!p.userId"
              :aria-label="`Check-in history for ${p.userName ?? 'participant'}`"
              title="History"
              @click="openHistory(p.userId ?? '', p.userName ?? 'Participant')"
            >
              <Icon name="material-symbols:history-rounded" aria-hidden="true" />
            </Button>
          </div>
        </li>
      </ul>
    </section>

    <!-- activity -->
    <section
      class="cd-section"
      aria-labelledby="cd-activity-title"
    >
      <h2
        id="cd-activity-title"
        class="cd-section__title"
      >
        Recent activity
      </h2>
      <p
        v-if="!auditTrail.length"
        class="cd-muted"
      >
        Check-ins and check-outs show up here as they happen.
      </p>
      <template v-else>
        <ol class="cd-feed">
          <li
            v-for="(event, index) in auditTrail.slice(0, auditLimit)"
            :key="`${event.userId ?? index}-${event.timestamp ?? index}`"
          >
            <span class="cd-feed__time">{{ formatTime(event.timestamp) }}</span>
            <span><strong>{{ event.userName ?? 'Participant' }}</strong> {{ event.action ?? 'updated' }}</span>
          </li>
        </ol>
        <Button
          v-if="auditTrail.length > auditLimit"
          variant="ghost"
          size="sm"
          class="self-start"
          @click="auditLimit = auditTrail.length"
        >
          {{ `Show all ${auditTrail.length}` }}
        </Button>
      </template>
    </section>
  </div>

  <!-- scanner -->
  <Dialog v-model:open="isScannerOpen">
    <DialogContent>
      <DialogHeader>
        <DialogTitle>Scan a QR code</DialogTitle>
        <DialogDescription>{{ scannedUserId || scanError ? undefined : 'Point the camera at the participant\'s QR code.' }}</DialogDescription>
      </DialogHeader>
      <div class="cd-scan">
        <!-- camera (on only while this is shown) -->
        <OrganizersQrScanner
          v-if="!scannedUserId && !scanError"
          @decoded="onScan"
        />

        <!-- unreadable code -->
        <template v-if="scanError">
          <Alert
            variant="destructive"
          >
            <Icon name="material-symbols:error-rounded" aria-hidden="true" />
            <AlertTitle>Can't use this code</AlertTitle>
            <AlertDescription>{{ scanError }}</AlertDescription>
          </Alert>
          <details
            v-if="rawQrData"
            class="cd-scan__raw"
          >
            <summary>Show what the code contains</summary>
            <pre>{{ rawQrData }}</pre>
          </details>
          <Button
            size="lg"
            class="w-full"
            @click="scanNext"
          >
            <Icon name="material-symbols:qr-code-scanner-rounded" aria-hidden="true" />
            Scan again
          </Button>
        </template>

        <!-- the scanned participant -->
        <template v-else-if="scannedUserId">
          <div class="cd-scan__person">
            <p class="cd-scan__name">
              {{ scannedName }}
            </p>
            <div class="cd-row__meta">
              <Badge
                :variant="badgeVariant(presenceBadge[presenceOf(scanned)].tone)"
              >
                <Icon v-if="presenceBadge[presenceOf(scanned)].icon" :name="presenceBadge[presenceOf(scanned)].icon" aria-hidden="true" />
                {{ presenceBadge[presenceOf(scanned)].label }}
              </Badge>
              <span v-if="scanned">{{ lastActivity(scanned) }} · {{ scanned.totalCheckIns ?? 0 }} {{ scanned.totalCheckIns === 1 ? 'check-in' : 'check-ins' }}</span>
            </div>
          </div>

          <Alert
            v-if="scannedIsUnknown && !scanAction"
            variant="attention"
          >
            <Icon name="material-symbols:warning-rounded" aria-hidden="true" />
            <AlertTitle>Not on the participant list</AlertTitle>
            <AlertDescription>{{ kind === 'hackathon' ? 'Only accepted participants can be checked in. Check their status with the team.' : 'They may not be registered for this workshop.' }}</AlertDescription>
          </Alert>

          <Alert
            v-if="scanAction"
            :variant="alertVariant(scanAction.ok ? 'ok' : 'err')"
          >
            <Icon :name="alertIcon[scanAction.ok ? 'ok' : 'err']" aria-hidden="true" />
            <AlertTitle>{{ scanAction.title }}</AlertTitle>
            <AlertDescription>{{ scanAction.message || undefined }}</AlertDescription>
          </Alert>

          <div class="cd-scan__actions">
            <Button
              v-if="!scanAction?.ok"
              :variant="scanned?.isCurrentlyCheckedIn ? 'secondary' : 'default'"
              size="lg"
              :disabled="isActing"
              class="w-full"
              @click="actOnScanned"
            >
              <Spinner v-if="isActing" />
              <Icon v-else :name="scanned?.isCurrentlyCheckedIn ? 'material-symbols:logout-rounded' : 'material-symbols:login-rounded'" aria-hidden="true" />
              {{ scanned?.isCurrentlyCheckedIn ? 'Check out' : 'Check in' }}
            </Button>
            <Button
              :variant="scanAction?.ok ? 'default' : 'ghost'"
              :size="scanAction?.ok ? 'lg' : 'default'"
              class="w-full"
              @click="scanNext"
            >
              <Icon name="material-symbols:qr-code-scanner-rounded" aria-hidden="true" />
              Scan next
            </Button>
            <Button
              variant="ghost"
              class="w-full"
              @click="openHistory(scannedUserId, scannedName)"
            >
              <Icon name="material-symbols:history-rounded" aria-hidden="true" />
              History
            </Button>
          </div>
        </template>
      </div>
    </DialogContent>
  </Dialog>

  <!-- one participant's history -->
  <Dialog v-model:open="isHistoryOpen">
    <DialogContent class="max-w-[420px]">
      <DialogHeader>
        <DialogTitle>{{ historyName || 'Participant' }}</DialogTitle>
        <DialogDescription>Check-in history, newest first.</DialogDescription>
      </DialogHeader>
      <Empty
        v-if="historyQuery.isLoading.value"
        role="status"
        aria-live="polite"
      >
        <EmptyHeader>
          <Spinner class="size-6" aria-hidden="true" />
          <EmptyDescription class="font-semibold">Loading history…</EmptyDescription>
        </EmptyHeader>
      </Empty>
      <Alert
        v-else-if="historyQuery.error.value"
        variant="destructive"
      >
        <Icon name="material-symbols:error-rounded" aria-hidden="true" />
        <AlertTitle>Couldn't load the history</AlertTitle>
        <AlertDescription>{{ getApiErrorMessage(historyQuery.error.value, 'Try again in a moment.') }}</AlertDescription>
      </Alert>
      <ol
        v-else-if="historyEvents.length"
        class="cd-feed"
      >
        <li
          v-for="(event, index) in historyEvents"
          :key="`${event.timestamp}-${index}`"
        >
          <span class="cd-feed__time">{{ formatTime(event.timestamp) }}</span>
          <span>{{ event.action }}</span>
        </li>
      </ol>
      <p
        v-else
        class="cd-muted"
      >
        No check-ins yet.
      </p>
    </DialogContent>
  </Dialog>
</template>

<style scoped>
.cd {
  display: flex;
  flex-direction: column;
  gap: 24px;
  width: 100%;
  max-width: 64rem;
  margin: 0 auto;
}

/* scan button + live status */
.cd-top {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  justify-content: space-between;
  gap: 12px 16px;
}
.cd-top__scan { flex: 1 1 16rem; }
@media (min-width: 640px) {
  .cd-top__scan { flex: 0 0 auto; }
}
.cd-top__live {
  display: flex;
  align-items: center;
  gap: 8px;
}
.cd-top__updated {
  display: inline-flex;
  align-items: center;
  gap: 8px;
  margin: 0;
  font-size: 14px;
  color: var(--gh-text-muted);
  font-variant-numeric: tabular-nums;
}
.cd-top__dot {
  width: 8px;
  height: 8px;
  border-radius: 999px;
  background: var(--gh-ok);
}
.cd-top__dot--busy { animation: cd-pulse 1s ease-in-out infinite; }
@keyframes cd-pulse { 50% { opacity: 0.3; } }
@media (prefers-reduced-motion: reduce) {
  .cd-top__dot--busy { animation: none; }
}

.cd-stats {
  display: grid;
  grid-template-columns: repeat(3, minmax(0, 1fr));
  gap: 12px;
}
@media (max-width: 479px) {
  .cd-stats { grid-template-columns: minmax(0, 1fr) minmax(0, 1fr); }
  .cd-stats > :first-child { grid-column: 1 / -1; }
}

.cd-section {
  display: flex;
  flex-direction: column;
  gap: 12px;
}
.cd-section__title {
  margin: 0;
  font-family: var(--font-display);
  font-size: 22px;
  font-weight: 700;
}
.cd-muted {
  margin: 0;
  color: var(--gh-text-muted);
}
.cd-filters {
  display: flex;
  flex-direction: column;
  gap: 8px;
}
/* the filter tabs scroll sideways on narrow phones rather than wrap */
.cd-filters :deep(.g-tabs) { max-width: 100%; overflow-x: auto; }

.cd-list {
  display: flex;
  flex-direction: column;
  margin: 0;
  padding: 0;
  list-style: none;
  border: var(--gh-border-width) solid var(--gh-line);
  border-radius: var(--radius-gh-lg);
  background: var(--gh-surface);
}
.cd-list[aria-busy] {
  gap: 8px;
  padding: 12px;
}
.cd-skeleton {
  display: block;
  height: 48px;
}
.cd-row {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  justify-content: space-between;
  gap: 8px 16px;
  padding: 12px 16px;
  border-top: var(--gh-border-width) solid var(--gh-line-soft);
}
.cd-row:first-child { border-top: 0; }
.cd-row__who {
  display: flex;
  flex-direction: column;
  gap: 4px;
  min-width: 0;
  flex: 1 1 14rem;
}
.cd-row__name {
  margin: 0;
  font-weight: 700;
  overflow-wrap: anywhere;
}
.cd-row__meta {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 4px 8px;
  font-size: 14px;
  color: var(--gh-text-muted);
}
.cd-row__actions {
  display: flex;
  align-items: center;
  gap: 4px;
}

.cd-feed {
  display: flex;
  flex-direction: column;
  gap: 8px;
  margin: 0;
  padding: 0;
  list-style: none;
}
.cd-feed li {
  display: grid;
  grid-template-columns: 9.5rem minmax(0, 1fr);
  gap: 12px;
  font-size: 14px;
}
.cd-feed__time {
  color: var(--gh-text-muted);
  font-variant-numeric: tabular-nums;
}
@media (max-width: 479px) {
  .cd-feed li { grid-template-columns: minmax(0, 1fr); gap: 0; }
}

/* scanner dialog */
.cd-scan {
  display: flex;
  flex-direction: column;
  gap: 16px;
}
.cd-scan__person {
  display: flex;
  flex-direction: column;
  gap: 6px;
}
.cd-scan__name {
  margin: 0;
  font-family: var(--font-display);
  font-size: 26px;
  font-weight: 700;
  line-height: 1.15;
  overflow-wrap: anywhere;
}
.cd-scan__actions {
  display: flex;
  flex-direction: column;
  gap: 8px;
}
.cd-scan__raw {
  font-size: 14px;
}
.cd-scan__raw summary { cursor: pointer; }
.cd-scan__raw pre {
  margin: 8px 0 0;
  padding: 8px;
  overflow: auto;
  border-radius: var(--radius-gh-sm);
  background: var(--gh-line-soft);
  white-space: pre-wrap;
  word-break: break-all;
}
</style>
