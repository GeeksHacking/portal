<script setup lang="ts">
import { toast } from 'vue-sonner'
import type {
  GeeksHackingPortalApiEndpointsOrganizersHackathonResourcesListResponseResponseResource,
  GeeksHackingPortalApiEndpointsOrganizersHackathonResourcesOverviewParticipantResourceRedemptionDto,
} from '@geekshacking/portal-sdk'
import {
  geeksHackingPortalApiEndpointsOrganizersHackathonResourcesHistoryEndpoint1QueryKey,
  geeksHackingPortalApiEndpointsOrganizersHackathonResourcesHistoryEndpoint2QueryKey,
  geeksHackingPortalApiEndpointsOrganizersHackathonResourcesListEndpoint1QueryKey,
  geeksHackingPortalApiEndpointsOrganizersHackathonResourcesListEndpoint2QueryKey,
  geeksHackingPortalApiEndpointsOrganizersHackathonResourcesOverviewEndpoint1QueryKey,
  geeksHackingPortalApiEndpointsOrganizersHackathonResourcesOverviewEndpoint2QueryKey,
  useGeeksHackingPortalApiEndpointsOrganizersHackathonParticipantsGetEndpoint,
  useGeeksHackingPortalApiEndpointsOrganizersHackathonResourcesCreateEndpoint2,
  useGeeksHackingPortalApiEndpointsOrganizersHackathonResourcesDeleteEndpoint2,
  useGeeksHackingPortalApiEndpointsOrganizersHackathonResourcesHistoryEndpoint1,
  useGeeksHackingPortalApiEndpointsOrganizersHackathonResourcesHistoryEndpoint2,
  useGeeksHackingPortalApiEndpointsOrganizersHackathonResourcesListEndpoint1,
  useGeeksHackingPortalApiEndpointsOrganizersHackathonResourcesListEndpoint2,
  useGeeksHackingPortalApiEndpointsOrganizersHackathonResourcesOverviewEndpoint1,
  useGeeksHackingPortalApiEndpointsOrganizersHackathonResourcesOverviewEndpoint2,
  useGeeksHackingPortalApiEndpointsOrganizersHackathonResourcesRedeemEndpoint1,
  useGeeksHackingPortalApiEndpointsOrganizersHackathonResourcesRedeemEndpoint2,
  useGeeksHackingPortalApiEndpointsOrganizersHackathonResourcesUpdateEndpoint2,
  useGeeksHackingPortalApiEndpointsOrganizersStandaloneWorkshopsParticipantsGetEndpoint,
} from '@geekshacking/portal-sdk/hooks'
import { useQueryClient } from '@tanstack/vue-query'
import { HACKATHON_TIME_ZONE, HACKATHON_TIME_ZONE_LABEL, parseHackathonDateTimeValue } from '~/utils/hackathon-date-time'

// ids for label/control wiring
const uid = useId()

/**
 * The resource desk for one event (meal vouchers, swag, …), shared by hackathons and workshops.
 * Same shape as the check-in desk:
 *
 * - Pick a resource; "Scan QR code" opens the camera. A scan shows the participant, warns if they've
 *   already had this resource, shows the resource's redemption note, then one big Redeem button and
 *   "Scan next".
 * - Counts and the participant list (redeem from the list for people without a code) refresh every
 *   15 seconds and after every redemption; recent activity below.
 * - `manage` (workshops) adds Add / Edit / Delete for the resources themselves.
 */
const props = defineProps<{
  kind: 'hackathon' | 'workshop'
  activityId: string
  /** create, edit and delete resources (the API supports it for workshops) */
  manage?: boolean
}>()

type Resource = GeeksHackingPortalApiEndpointsOrganizersHackathonResourcesListResponseResponseResource
type Participant = GeeksHackingPortalApiEndpointsOrganizersHackathonResourcesOverviewParticipantResourceRedemptionDto

const queryClient = useQueryClient()
const isHackathon = computed(() => props.kind === 'hackathon')
const activityId = computed(() => props.activityId)
const LIVE_REFRESH_MS = 15_000

// ---- resources ----------------------------------------------------------------------------------
const listPath = computed(() => ({ activityId: activityId.value }))
const list1 = useGeeksHackingPortalApiEndpointsOrganizersHackathonResourcesListEndpoint1({ path: listPath }, { query: { enabled: computed(() => isHackathon.value && !!activityId.value) } })
const list2 = useGeeksHackingPortalApiEndpointsOrganizersHackathonResourcesListEndpoint2({ path: listPath }, { query: { enabled: computed(() => !isHackathon.value && !!activityId.value) } })
const listQuery = computed(() => isHackathon.value ? list1 : list2)
const resources = computed<Resource[]>(() => listQuery.value.data.value?.resources ?? [])
const isLoadingResources = computed(() => listQuery.value.isLoading.value)

const selectedResourceId = ref('')
watch(resources, (items) => {
  if (selectedResourceId.value && items.some(item => item.id === selectedResourceId.value))
    return
  selectedResourceId.value = items.find(item => item.isPublished)?.id ?? items[0]?.id ?? ''
}, { immediate: true })
const selectedResource = computed(() => resources.value.find(r => r.id === selectedResourceId.value) ?? null)
const canRedeem = computed(() => !!selectedResource.value?.isPublished)

const resourceItems = computed(() => resources.value.map(r => ({
  label: r.isPublished ? (r.name ?? 'Resource') : `${r.name ?? 'Resource'} (unpublished)`,
  value: r.id ?? '',
})))

// ---- overview of the selected resource ----------------------------------------------------------
const overviewPath = computed(() => ({ activityId: activityId.value, resourceId: selectedResourceId.value }))
const overview1 = useGeeksHackingPortalApiEndpointsOrganizersHackathonResourcesOverviewEndpoint1({ path: overviewPath }, { query: { enabled: computed(() => isHackathon.value && !!activityId.value && !!selectedResourceId.value), refetchInterval: LIVE_REFRESH_MS } })
const overview2 = useGeeksHackingPortalApiEndpointsOrganizersHackathonResourcesOverviewEndpoint2({ path: overviewPath }, { query: { enabled: computed(() => !isHackathon.value && !!activityId.value && !!selectedResourceId.value), refetchInterval: LIVE_REFRESH_MS } })
const overviewQuery = computed(() => isHackathon.value ? overview1 : overview2)
const overview = computed(() => overviewQuery.value.data.value)
const isLoadingOverview = computed(() => !!selectedResourceId.value && overviewQuery.value.isLoading.value)
const isFetchingOverview = computed(() => overviewQuery.value.isFetching.value)
const overviewError = computed(() => overviewQuery.value.error.value)
const updatedAt = computed(() => overviewQuery.value.dataUpdatedAt.value)

const participants = computed<Participant[]>(() => overview.value?.participants ?? [])
const auditTrail = computed(() =>
  [...(overview.value?.auditTrail ?? [])].sort((a, b) =>
    (parseHackathonDateTimeValue(b.timestamp)?.getTime() ?? 0) - (parseHackathonDateTimeValue(a.timestamp)?.getTime() ?? 0)),
)
const counts = computed(() => ({
  total: overview.value?.totalRedemptions ?? 0,
  people: overview.value?.uniqueRedeemers ?? 0,
  notYet: participants.value.filter(p => !p.hasRedeemed).length,
}))

function participantById(userId: string) {
  return participants.value.find(p => p.userId === userId)
}

const searchQuery = ref('')
const redeemedFilter = ref<'all' | 'redeemed' | 'not-yet'>('all')
const redeemedFilters = computed(() => [
  { label: `All ${participants.value.length}`, value: 'all' },
  { label: `Redeemed ${counts.value.people}`, value: 'redeemed' },
  { label: `Not yet ${counts.value.notYet}`, value: 'not-yet' },
])
const redeemedFilterModel = computed({
  get: () => redeemedFilter.value as string,
  set: value => (redeemedFilter.value = value as typeof redeemedFilter.value),
})
const visibleParticipants = computed(() => {
  const query = searchQuery.value.trim().toLowerCase()
  return participants.value
    .filter(p => redeemedFilter.value === 'all' || (redeemedFilter.value === 'redeemed') === !!p.hasRedeemed)
    .filter(p => !query || (p.userName ?? '').toLowerCase().includes(query))
    // not yet first: they're the ones still to serve
    .sort((a, b) => Number(!!a.hasRedeemed) - Number(!!b.hasRedeemed)
      || (a.userName ?? '').localeCompare(b.userName ?? '', undefined, { sensitivity: 'base' }))
})

const timeFormatter = new Intl.DateTimeFormat(undefined, { weekday: 'short', hour: 'numeric', minute: '2-digit', timeZone: HACKATHON_TIME_ZONE })
function formatTime(value: Date | string | null | undefined) {
  const date = parseHackathonDateTimeValue(value)
  return date ? `${timeFormatter.format(date)} ${HACKATHON_TIME_ZONE_LABEL}` : ''
}
function times(n: number | undefined) {
  return n === 1 ? 'once' : n === 2 ? 'twice' : `${n ?? 0} times`
}
function redeemedSummary(p: Participant) {
  return p.hasRedeemed ? `Redeemed ${times(p.redemptionCount)} · last ${formatTime(p.lastRedeemedAt)}` : 'Not redeemed yet'
}
const updatedLabel = computed(() => updatedAt.value
  ? new Intl.DateTimeFormat(undefined, { hour: 'numeric', minute: '2-digit', second: '2-digit' }).format(new Date(updatedAt.value))
  : '')

// ---- refresh + redeem ---------------------------------------------------------------------------
const historyUserId = ref('')

function refresh() {
  const path = { path: { activityId: activityId.value, resourceId: selectedResourceId.value } }
  if (selectedResourceId.value) {
    queryClient.invalidateQueries({
      queryKey: isHackathon.value
        ? geeksHackingPortalApiEndpointsOrganizersHackathonResourcesOverviewEndpoint1QueryKey(path)
        : geeksHackingPortalApiEndpointsOrganizersHackathonResourcesOverviewEndpoint2QueryKey(path),
    })
  }
  if (selectedResourceId.value && historyUserId.value) {
    const historyPath = { path: { ...path.path, participantUserId: historyUserId.value } }
    queryClient.invalidateQueries({
      queryKey: isHackathon.value
        ? geeksHackingPortalApiEndpointsOrganizersHackathonResourcesHistoryEndpoint1QueryKey(historyPath)
        : geeksHackingPortalApiEndpointsOrganizersHackathonResourcesHistoryEndpoint2QueryKey(historyPath),
    })
  }
}

function refreshResources() {
  const path = { path: { activityId: activityId.value } }
  queryClient.invalidateQueries({
    queryKey: isHackathon.value
      ? geeksHackingPortalApiEndpointsOrganizersHackathonResourcesListEndpoint1QueryKey(path)
      : geeksHackingPortalApiEndpointsOrganizersHackathonResourcesListEndpoint2QueryKey(path),
  })
  refresh()
}

const redeem1 = useGeeksHackingPortalApiEndpointsOrganizersHackathonResourcesRedeemEndpoint1()
const redeem2 = useGeeksHackingPortalApiEndpointsOrganizersHackathonResourcesRedeemEndpoint2()

async function redeem(userId: string) {
  const path = { activityId: activityId.value, participantUserId: userId, resourceId: selectedResourceId.value }
  const result = isHackathon.value ? await redeem1.mutateAsync({ path }) : await redeem2.mutateAsync({ path })
  refresh()
  return result
}

const pendingUserId = ref<string | null>(null)
async function redeemFromList(p: Participant) {
  if (!p.userId || pendingUserId.value || !canRedeem.value)
    return
  pendingUserId.value = p.userId
  try {
    await redeem(p.userId)
    toast.success(`${selectedResource.value?.name ?? 'Resource'} redeemed`, { description: `For ${p.userName ?? 'participant'}.` })
  }
  catch (error) {
    console.error('Redeem from list failed', error)
    toast.error('Not redeemed', { description: getApiErrorMessage(error, 'Try again in a moment.'), duration: 8000 })
  }
  finally {
    pendingUserId.value = null
  }
}

const auditLimit = ref(15)
watch(selectedResourceId, () => {
  auditLimit.value = 15
  searchQuery.value = ''
  redeemedFilter.value = 'all'
})

// ---- history dialog -----------------------------------------------------------------------------
const isHistoryOpen = ref(false)
const historyName = ref('')
const historyPath = computed(() => ({ activityId: activityId.value, participantUserId: historyUserId.value, resourceId: selectedResourceId.value }))
const history1 = useGeeksHackingPortalApiEndpointsOrganizersHackathonResourcesHistoryEndpoint1({ path: historyPath }, { query: { enabled: computed(() => isHackathon.value && !!historyUserId.value && !!selectedResourceId.value) } })
const history2 = useGeeksHackingPortalApiEndpointsOrganizersHackathonResourcesHistoryEndpoint2({ path: historyPath }, { query: { enabled: computed(() => !isHackathon.value && !!historyUserId.value && !!selectedResourceId.value) } })
const historyQuery = computed(() => isHackathon.value ? history1 : history2)
const historyItems = computed(() =>
  [...(historyQuery.value.data.value?.history ?? [])].sort((a, b) =>
    (parseHackathonDateTimeValue(b.createdAt)?.getTime() ?? 0) - (parseHackathonDateTimeValue(a.createdAt)?.getTime() ?? 0)),
)

function openHistory(userId: string, name: string) {
  historyUserId.value = userId
  historyName.value = name
  isHistoryOpen.value = true
}

// ---- scanner ------------------------------------------------------------------------------------
const isScannerOpen = ref(false)
const scannedUserId = ref('')
const scanError = ref('')
const rawQrData = ref('')
const scanAction = ref<{ ok: boolean, title: string, message: string } | null>(null)
const isActing = ref(false)

const detail1 = useGeeksHackingPortalApiEndpointsOrganizersHackathonParticipantsGetEndpoint({ path: computed(() => ({ hackathonId: activityId.value, userId: scannedUserId.value })) }, { query: { enabled: computed(() => isHackathon.value && !!scannedUserId.value && !participantById(scannedUserId.value)), retry: false } })
const detail2 = useGeeksHackingPortalApiEndpointsOrganizersStandaloneWorkshopsParticipantsGetEndpoint({ path: computed(() => ({ standaloneWorkshopId: activityId.value, userId: scannedUserId.value })) }, { query: { enabled: computed(() => !isHackathon.value && !!scannedUserId.value && !participantById(scannedUserId.value)), retry: false } })

const scanned = computed(() => participantById(scannedUserId.value))
const scannedName = computed(() => scanned.value?.userName || (isHackathon.value ? detail1.data.value?.name : detail2.data.value?.name) || 'Participant')
const scannedIsUnknown = computed(() => !!scannedUserId.value && !isLoadingOverview.value && !scanned.value)

function onScan(text: string) {
  rawQrData.value = text
  try {
    scannedUserId.value = readParticipantQr(text, activityId.value, participants.value)
  }
  catch (error) {
    scanError.value = (error as Error).message
  }
}

function scanNext() {
  scannedUserId.value = ''
  scanAction.value = null
  scanError.value = ''
  rawQrData.value = ''
}

async function redeemScanned() {
  const userId = scannedUserId.value
  if (!userId || isActing.value)
    return
  isActing.value = true
  scanAction.value = null
  try {
    const result = await redeem(userId)
    const at = formatTime((result as { createdAt?: string | null })?.createdAt)
    scanAction.value = { ok: true, title: `${selectedResource.value?.name ?? 'Resource'} redeemed`, message: `For ${scannedName.value}${at ? ` at ${at}` : ''}.` }
  }
  catch (error) {
    console.error('Redeem from scan failed', error)
    scanAction.value = { ok: false, title: 'Not redeemed', message: getApiErrorMessage(error, 'Check the code and try again.') }
  }
  finally {
    isActing.value = false
  }
}

watch(isScannerOpen, (open) => {
  if (!open)
    scanNext()
})

// ---- manage resources (workshops) ---------------------------------------------------------------
const createMutation = useGeeksHackingPortalApiEndpointsOrganizersHackathonResourcesCreateEndpoint2()
const updateMutation = useGeeksHackingPortalApiEndpointsOrganizersHackathonResourcesUpdateEndpoint2()
const deleteMutation = useGeeksHackingPortalApiEndpointsOrganizersHackathonResourcesDeleteEndpoint2()

const isFormOpen = ref(false)
const editingId = ref<string | null>(null)
const form = reactive({ name: '', description: '', redemptionStmt: '', isPublished: true })
const formError = ref('')
const showFormErrors = ref(false)
const nameError = computed(() => showFormErrors.value && !form.name.trim() ? 'Give the resource a name.' : '')
const isSaving = computed(() => createMutation.isPending.value || updateMutation.isPending.value)

function openCreate() {
  editingId.value = null
  Object.assign(form, { name: '', description: '', redemptionStmt: '', isPublished: true })
  formError.value = ''
  showFormErrors.value = false
  isFormOpen.value = true
}

function openEdit(resource: Resource) {
  editingId.value = resource.id ?? null
  Object.assign(form, {
    name: resource.name ?? '',
    description: resource.description ?? '',
    redemptionStmt: resource.redemptionStmt ?? '',
    isPublished: resource.isPublished ?? false,
  })
  formError.value = ''
  showFormErrors.value = false
  isFormOpen.value = true
}

async function saveResource() {
  formError.value = ''
  if (!form.name.trim()) {
    showFormErrors.value = true
    return
  }
  const body = {
    name: form.name.trim(),
    description: form.description.trim() || null,
    redemptionStmt: form.redemptionStmt.trim() || undefined,
    isPublished: form.isPublished,
  }
  try {
    if (editingId.value) {
      await updateMutation.mutateAsync({ path: { activityId: activityId.value, resourceId: editingId.value }, body: { ...body, redemptionStmt: body.redemptionStmt ?? null } })
      toast.success('Resource saved')
    }
    else {
      const created = await createMutation.mutateAsync({ path: { activityId: activityId.value }, body })
      toast.success('Resource added')
      const createdId = (created as { id?: string } | undefined)?.id
      if (createdId)
        selectedResourceId.value = createdId
    }
    isFormOpen.value = false
    refreshResources()
  }
  catch (error) {
    console.error('Failed to save resource', error)
    formError.value = getApiErrorMessage(error, 'The resource wasn\'t saved. Try again.')
  }
}

const isDeleteOpen = ref(false)
const deleteError = ref('')
function openDelete() {
  deleteError.value = ''
  isDeleteOpen.value = true
}
async function deleteResource() {
  const resource = selectedResource.value
  if (!resource?.id)
    return
  deleteError.value = ''
  try {
    await deleteMutation.mutateAsync({ path: { activityId: activityId.value, resourceId: resource.id } })
    isDeleteOpen.value = false
    selectedResourceId.value = ''
    toast.success(`${resource.name ?? 'Resource'} deleted`)
    refreshResources()
  }
  catch (error) {
    console.error('Failed to delete resource', error)
    deleteError.value = getApiErrorMessage(error, 'The resource wasn\'t deleted. Try again.')
  }
}
</script>

<template>
  <div class="rd">
    <Empty
      v-if="isLoadingResources"
      role="status"
      aria-live="polite"
    >
      <EmptyHeader>
        <Spinner class="size-6" aria-hidden="true" />
        <EmptyDescription class="font-semibold">Loading resources…</EmptyDescription>
      </EmptyHeader>
    </Empty>

    <!-- no resources yet -->
    <Empty
      v-else-if="!resources.length"
      class="border-dashed"
    >
      <EmptyHeader>
        <EmptyMedia variant="icon">
          <Icon name="material-symbols:redeem-rounded" aria-hidden="true" />
        </EmptyMedia>
        <EmptyTitle>No resources yet</EmptyTitle>
        <EmptyDescription>{{ manage ? 'Add things to hand out, like meal vouchers or swag, then redeem them by scanning participants\' QR codes.' : 'This hackathon has no resources to hand out yet.' }}</EmptyDescription>
      </EmptyHeader>
      <EmptyContent v-if="manage">
        <Button
          @click="openCreate"
        >
          <Icon name="material-symbols:add-rounded" aria-hidden="true" />
          Add resource
        </Button>
      </EmptyContent>
    </Empty>

    <template v-else>
      <!-- pick + scan -->
      <div class="rd-top">
        <Field class="rd-top__pick">
          <FieldLabel :for="`${uid}-resource`">Resource</FieldLabel>
          <Select v-model="selectedResourceId">
            <SelectTrigger :id="`${uid}-resource`">
              <Icon name="material-symbols:redeem-rounded" aria-hidden="true" />
              <SelectValue placeholder="Select" />
            </SelectTrigger>
            <SelectContent>
              <SelectItem
                v-for="item in resourceItems"
                :key="String(item.value)"
                :value="item.value"
              >
                {{ item.label }}
              </SelectItem>
            </SelectContent>
          </Select>
        </Field>
        <Button
          size="lg"
          :disabled="!canRedeem"
          class="rd-top__scan"
          @click="isScannerOpen = true"
        >
          <Icon name="material-symbols:qr-code-scanner-rounded" aria-hidden="true" />
          Scan QR code
        </Button>
        <Button
          v-if="manage"
          variant="secondary"
          size="lg"
          class="rd-top__add"
          @click="openCreate"
        >
          <Icon name="material-symbols:add-rounded" aria-hidden="true" />
          Add resource
        </Button>
      </div>

      <!-- the selected resource -->
      <section
        v-if="selectedResource"
        class="rd-card"
        aria-labelledby="rd-resource-title"
      >
        <div class="rd-card__head">
          <div class="flex min-w-0 flex-col gap-2">
            <div class="flex flex-wrap items-center gap-2">
              <h2
                id="rd-resource-title"
                class="rd-card__title"
              >
                {{ selectedResource.name }}
              </h2>
              <Badge
                :variant="badgeVariant(selectedResource.isPublished ? 'ok' : 'neutral', selectedResource.isPublished ? 'soft' : 'outline')"
              >
                {{ selectedResource.isPublished ? 'Published' : 'Unpublished' }}
              </Badge>
            </div>
            <p
              v-if="selectedResource.description"
              class="rd-muted"
            >
              {{ selectedResource.description }}
            </p>
          </div>
          <div
            v-if="manage"
            class="rd-card__tools"
          >
            <Button
              variant="ghost"
              size="sm"
              @click="openEdit(selectedResource)"
            >
              <Icon name="material-symbols:edit-rounded" aria-hidden="true" />
              Edit
            </Button>
            <Button
              variant="ghost"
              size="sm"
              @click="openDelete"
            >
              <Icon name="material-symbols:delete-rounded" aria-hidden="true" />
              Delete
            </Button>
          </div>
        </div>
        <p
          v-if="selectedResource.redemptionStmt"
          class="rd-note"
        >
          <span class="rd-note__label">When redeeming</span>
          {{ selectedResource.redemptionStmt }}
        </p>
        <Alert
          v-if="!selectedResource.isPublished"
          variant="attention"
        >
          <Icon name="material-symbols:warning-rounded" aria-hidden="true" />
          <AlertTitle>Unpublished</AlertTitle>
          <AlertDescription>{{ manage ? 'Publish it to start redeeming. You can still look at past redemptions.' : 'It can\'t be redeemed until it\'s published. You can still look at past redemptions.' }}</AlertDescription>
        </Alert>
      </section>

      <div class="rd-live">
        <p
          class="rd-live__updated"
          aria-live="polite"
        >
          <span
            class="rd-live__dot"
            :class="{ 'rd-live__dot--busy': isFetchingOverview }"
            aria-hidden="true"
          />
          {{ updatedLabel ? `Live · updated ${updatedLabel}` : 'Loading…' }}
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

      <Alert
        v-if="overviewError && !participants.length"
        variant="destructive"
      >
        <Icon name="material-symbols:error-rounded" aria-hidden="true" />
        <AlertTitle>Couldn't load redemptions</AlertTitle>
        <AlertDescription>{{ getApiErrorMessage(overviewError, 'Refresh to try again.') }}</AlertDescription>
      </Alert>

      <div class="rd-stats">
        <GStatTile
          label="People served"
          :value="counts.people"
          :hint="participants.length ? `of ${participants.length} participants` : undefined"
          icon="material-symbols:how-to-reg-rounded"
          highlight
          :loading="isLoadingOverview"
        />
        <GStatTile
          label="Not yet"
          :value="counts.notYet"
          icon="material-symbols:schedule-rounded"
          :loading="isLoadingOverview"
        />
        <GStatTile
          label="Redemptions"
          :value="counts.total"
          icon="material-symbols:redeem-rounded"
          :loading="isLoadingOverview"
        />
      </div>

      <!-- participants -->
      <section
        class="rd-section"
        aria-labelledby="rd-people-title"
      >
        <h2
          id="rd-people-title"
          class="rd-section__title"
        >
          Participants
        </h2>
        <InputGroup>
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
        <Tabs v-model="redeemedFilterModel" :unmount-on-hide="false">
          <TabsList
            size="sm"
            aria-label="Show participants"
            class="self-start"
          >
            <TabsTrigger
              v-for="item in redeemedFilters"
              :key="item.value"
              :value="item.value"
              :disabled="item.disabled"
            >
              <Icon v-if="item.icon" :name="item.icon" aria-hidden="true" />
              {{ item.label }}
            </TabsTrigger>
          </TabsList>
        </Tabs>

        <div
          v-if="isLoadingOverview"
          class="rd-list"
          aria-busy="true"
        >
          <Skeleton
            v-for="i in 5"
            :key="i"
            class="rd-skeleton"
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
                @click="searchQuery = ''; redeemedFilter = 'all'"
              >
                Show everyone
              </Button>
          </EmptyContent>
        </Empty>
        <ul
          v-else
          class="rd-list"
        >
          <li
            v-for="(p, index) in visibleParticipants"
            :key="p.userId ?? p.participantId ?? index"
            class="rd-row"
          >
            <div class="rd-row__who">
              <p class="rd-row__name">
                {{ p.userName || 'Unnamed participant' }}
              </p>
              <div class="rd-row__meta">
                <Badge
                  :variant="badgeVariant(p.hasRedeemed ? 'ok' : 'neutral')"
                  size="sm"
                >
                  <Icon v-if="p.hasRedeemed ? 'material-symbols:check-circle-rounded' : undefined" :name="p.hasRedeemed ? 'material-symbols:check-circle-rounded' : undefined" aria-hidden="true" />
                  {{ p.hasRedeemed ? (p.redemptionCount && p.redemptionCount > 1 ? `Redeemed ×${p.redemptionCount}` : 'Redeemed') : 'Not yet' }}
                </Badge>
                <span v-if="p.hasRedeemed">Last {{ formatTime(p.lastRedeemedAt) }}</span>
              </div>
            </div>
            <div class="rd-row__actions">
              <Button
                :variant="p.hasRedeemed ? 'secondary' : 'default'"
                size="sm"
                :disabled="(!canRedeem || !p.userId || (!!pendingUserId && pendingUserId !== p.userId)) || pendingUserId === p.userId"
                :aria-label="`${p.hasRedeemed ? 'Redeem again' : 'Redeem'} ${selectedResource?.name ?? 'resource'} for ${p.userName ?? 'participant'}`"
                @click="redeemFromList(p)"
              >
                <Spinner v-if="pendingUserId === p.userId" aria-label="Redeeming" />
                <Icon v-else name="material-symbols:redeem-rounded" aria-hidden="true" />
                {{ p.hasRedeemed ? 'Redeem again' : 'Redeem' }}
              </Button>
              <Button
                variant="ghost"
                size="icon-sm"
                :disabled="!p.userId"
                :aria-label="`Redemption history for ${p.userName ?? 'participant'}`"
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
        class="rd-section"
        aria-labelledby="rd-activity-title"
      >
        <h2
          id="rd-activity-title"
          class="rd-section__title"
        >
          Recent activity
        </h2>
        <p
          v-if="!auditTrail.length"
          class="rd-muted"
        >
          Redemptions show up here as they happen.
        </p>
        <template v-else>
          <ol class="rd-feed">
            <li
              v-for="(event, index) in auditTrail.slice(0, auditLimit)"
              :key="event.redemptionId ?? index"
            >
              <span class="rd-feed__time">{{ formatTime(event.timestamp) }}</span>
              <span><strong>{{ event.userName ?? 'Participant' }}</strong> redeemed {{ selectedResource?.name ?? 'it' }}</span>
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
    </template>
  </div>

  <!-- scanner -->
  <Dialog v-model:open="isScannerOpen">
    <DialogContent>
      <DialogHeader>
        <DialogTitle>{{ selectedResource?.name ? `Redeem ${selectedResource.name}` : 'Redeem' }}</DialogTitle>
        <DialogDescription>{{ scannedUserId || scanError ? undefined : 'Point the camera at the participant\'s QR code.' }}</DialogDescription>
      </DialogHeader>
      <div class="rd-scan">
        <OrganizersQrScanner
          v-if="!scannedUserId && !scanError"
          @decoded="onScan"
        />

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
            class="rd-scan__raw"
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

        <template v-else-if="scannedUserId">
          <div class="rd-scan__person">
            <p class="rd-scan__name">
              {{ scannedName }}
            </p>
            <p
              v-if="scanned"
              class="rd-row__meta"
            >
              {{ redeemedSummary(scanned) }}
            </p>
          </div>

          <Alert
            v-if="scannedIsUnknown && !scanAction"
            variant="attention"
          >
            <Icon name="material-symbols:warning-rounded" aria-hidden="true" />
            <AlertTitle>Not on the participant list</AlertTitle>
            <AlertDescription>{{ kind === 'hackathon' ? 'Only accepted participants can redeem resources.' : 'They may not be registered for this workshop.' }}</AlertDescription>
          </Alert>
          <Alert
            v-else-if="scanned?.hasRedeemed && !scanAction"
            variant="attention"
          >
            <Icon name="material-symbols:warning-rounded" aria-hidden="true" />
            <AlertTitle>{{ `Already redeemed ${times(scanned.redemptionCount)}` }}</AlertTitle>
            <AlertDescription>{{ `Last at ${formatTime(scanned.lastRedeemedAt)}. Only redeem again if they're allowed more than one.` }}</AlertDescription>
          </Alert>
          <p
            v-if="selectedResource?.redemptionStmt && !scanAction?.ok"
            class="rd-note"
          >
            <span class="rd-note__label">When redeeming</span>
            {{ selectedResource.redemptionStmt }}
          </p>

          <Alert
            v-if="scanAction"
            :variant="alertVariant(scanAction.ok ? 'ok' : 'err')"
          >
            <Icon :name="alertIcon[scanAction.ok ? 'ok' : 'err']" aria-hidden="true" />
            <AlertTitle>{{ scanAction.title }}</AlertTitle>
            <AlertDescription>{{ scanAction.message || undefined }}</AlertDescription>
          </Alert>

          <div class="rd-scan__actions">
            <Button
              v-if="!scanAction?.ok"
              :variant="scanned?.hasRedeemed ? 'secondary' : 'default'"
              size="lg"
              :disabled="!canRedeem || isActing"
              class="w-full"
              @click="redeemScanned"
            >
              <Spinner v-if="isActing" aria-label="Redeeming" />
              <Icon v-else name="material-symbols:redeem-rounded" aria-hidden="true" />
              {{ scanned?.hasRedeemed ? 'Redeem again' : 'Redeem' }}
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

  <!-- one participant's history for this resource -->
  <Dialog v-model:open="isHistoryOpen">
    <DialogContent class="max-w-[420px]">
      <DialogHeader>
        <DialogTitle>{{ historyName || 'Participant' }}</DialogTitle>
        <DialogDescription>{{ selectedResource?.name ? `${selectedResource.name} redemptions, newest first.` : 'Redemptions, newest first.' }}</DialogDescription>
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
        v-else-if="historyItems.length"
        class="rd-feed"
      >
        <li
          v-for="(item, index) in historyItems"
          :key="item.redemptionId ?? index"
        >
          <span class="rd-feed__time">{{ formatTime(item.createdAt) }}</span>
          <span>Redeemed</span>
        </li>
      </ol>
      <p
        v-else
        class="rd-muted"
      >
        Not redeemed yet.
      </p>
    </DialogContent>
  </Dialog>

  <!-- add / edit (workshops) -->
  <Dialog v-if="manage" v-model:open="isFormOpen">
    <DialogContent>
      <DialogHeader>
        <DialogTitle>{{ editingId ? 'Edit resource' : 'Add resource' }}</DialogTitle>
        <DialogDescription>Something you hand out to participants, like a meal voucher or swag.</DialogDescription>
      </DialogHeader>
      <form
        id="rd-resource-form"
        class="flex flex-col gap-4"
        novalidate
        @submit.prevent="saveResource"
      >
        <Field :data-invalid="!!nameError || undefined">
          <FieldLabel :for="`${uid}-name`">Name<span class="text-gh-err" aria-hidden="true"> *</span></FieldLabel>
          <Input
            v-model="form.name"
            placeholder="Lunch voucher"
            required
            :id="`${uid}-name`"
            :aria-describedby="describedBy(nameError && `${uid}-name-error`)"
            :aria-invalid="!!nameError || undefined"
          />
          <FieldError v-if="nameError" :id="`${uid}-name-error`">{{ nameError }}</FieldError>
        </Field>
        <Field>
          <FieldLabel :for="`${uid}-description`">Description</FieldLabel>
          <Textarea
            class="min-h-[calc(2*1.5em+22px)]"
            v-model="form.description"
            :id="`${uid}-description`"
            :aria-describedby="describedBy(`${uid}-description-hint`)"
          />
          <FieldDescription :id="`${uid}-description-hint`">Optional. Shown to organisers on this page.</FieldDescription>
        </Field>
        <Field>
          <FieldLabel :for="`${uid}-note-when-redeeming`">Note when redeeming</FieldLabel>
          <Textarea
            class="min-h-[calc(2*1.5em+22px)]"
            v-model="form.redemptionStmt"
            :id="`${uid}-note-when-redeeming`"
            :aria-describedby="describedBy(`${uid}-note-when-redeeming-hint`)"
          />
          <FieldDescription :id="`${uid}-note-when-redeeming-hint`">Optional. Shown to whoever is redeeming, e.g. “Check their dietary preference”.</FieldDescription>
        </Field>
        <Label class="items-start gap-2.5 text-[15px] font-normal">
          <Switch v-model="form.isPublished" />
          <span class="grid gap-0.5">
            <span>Published</span>
            <span class="text-[13px] text-gh-muted">Only published resources can be redeemed.</span>
          </span>
        </Label>
        <Alert
          v-if="formError"
          variant="destructive"
        >
          <Icon name="material-symbols:error-rounded" aria-hidden="true" />
          <AlertTitle>Not saved</AlertTitle>
          <AlertDescription>{{ formError }}</AlertDescription>
        </Alert>
      </form>

      <DialogFooter>
        <Button
          variant="ghost"
          @click="isFormOpen = false"
        >
          Cancel
        </Button>
        <Button
          :disabled="isSaving"
          type="submit"
          form="rd-resource-form"
        >
          <Spinner v-if="isSaving" aria-label="Saving" />
          {{ editingId ? 'Save' : 'Add resource' }}
        </Button>
      </DialogFooter>
    </DialogContent>
  </Dialog>

  <Dialog v-if="manage" v-model:open="isDeleteOpen">
    <DialogContent class="max-w-[420px]">
      <DialogHeader>
        <DialogTitle>{{ `Delete ${selectedResource?.name ?? 'this resource'}?` }}</DialogTitle>
        <DialogDescription>Its redemption history is deleted too. This can't be undone.</DialogDescription>
      </DialogHeader>
      <Alert
        v-if="deleteError"
        variant="destructive"
      >
        <Icon name="material-symbols:error-rounded" aria-hidden="true" />
        <AlertTitle>Not deleted</AlertTitle>
        <AlertDescription>{{ deleteError }}</AlertDescription>
      </Alert>

      <DialogFooter>
        <Button
          variant="ghost"
          @click="isDeleteOpen = false"
        >
          Keep it
        </Button>
        <Button
          variant="destructive"
          :disabled="deleteMutation.isPending.value"
          @click="deleteResource"
        >
          <Spinner v-if="deleteMutation.isPending.value" aria-label="Deleting" />
          Delete
        </Button>
      </DialogFooter>
    </DialogContent>
  </Dialog>
</template>

<style scoped>
.rd {
  display: flex;
  flex-direction: column;
  gap: 24px;
  width: 100%;
  max-width: 64rem;
  margin: 0 auto;
}
.rd-muted {
  margin: 0;
  color: var(--gh-text-muted);
}

.rd-top {
  display: flex;
  flex-wrap: wrap;
  align-items: flex-end;
  gap: 12px;
}
.rd-top__pick { flex: 1 1 18rem; min-width: 0; }
.rd-top__scan { flex: 1 1 14rem; }
@media (min-width: 640px) {
  .rd-top__scan, .rd-top__add { flex: 0 0 auto; }
}

.rd-card {
  display: flex;
  flex-direction: column;
  gap: 16px;
  padding: 20px;
  border: var(--gh-border-width) solid var(--gh-line);
  border-radius: var(--radius-gh-lg);
  background: var(--gh-surface);
}
.rd-card__head {
  display: flex;
  flex-wrap: wrap;
  align-items: flex-start;
  justify-content: space-between;
  gap: 8px 16px;
}
.rd-card__title {
  margin: 0;
  font-family: var(--font-display);
  font-size: 22px;
  font-weight: 700;
  overflow-wrap: anywhere;
}
.rd-card__tools {
  display: flex;
  gap: 4px;
  margin: -6px -8px 0 0;
}
/* the redemption note: read it before handing anything over */
.rd-note {
  display: flex;
  flex-direction: column;
  gap: 2px;
  margin: 0;
  padding: 10px 14px;
  border: var(--gh-border-width) solid var(--gh-line-soft);
  border-left: 6px solid var(--gh-accent);
  border-radius: var(--radius-gh-sm);
  background: var(--gh-surface-sunken);
  white-space: pre-line;
}
.rd-note__label {
  font-size: 12px;
  font-weight: 700;
  letter-spacing: 0.08em;
  text-transform: uppercase;
  color: var(--gh-text-muted);
}

.rd-live {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  justify-content: flex-end;
  gap: 8px;
  margin-bottom: -12px;
}
.rd-live__updated {
  display: inline-flex;
  align-items: center;
  gap: 8px;
  margin: 0;
  font-size: 14px;
  color: var(--gh-text-muted);
  font-variant-numeric: tabular-nums;
}
.rd-live__dot {
  width: 8px;
  height: 8px;
  border-radius: 999px;
  background: var(--gh-ok);
}
.rd-live__dot--busy { animation: rd-pulse 1s ease-in-out infinite; }
@keyframes rd-pulse { 50% { opacity: 0.3; } }
@media (prefers-reduced-motion: reduce) {
  .rd-live__dot--busy { animation: none; }
}

.rd-stats {
  display: grid;
  grid-template-columns: repeat(3, minmax(0, 1fr));
  gap: 12px;
}
@media (max-width: 479px) {
  .rd-stats { grid-template-columns: minmax(0, 1fr) minmax(0, 1fr); }
  .rd-stats > :first-child { grid-column: 1 / -1; }
}

.rd-section {
  display: flex;
  flex-direction: column;
  gap: 12px;
}
.rd-section__title {
  margin: 0;
  font-family: var(--font-display);
  font-size: 22px;
  font-weight: 700;
}
.rd-section :deep(.g-tabs) { max-width: 100%; overflow-x: auto; }

.rd-list {
  display: flex;
  flex-direction: column;
  margin: 0;
  padding: 0;
  list-style: none;
  border: var(--gh-border-width) solid var(--gh-line);
  border-radius: var(--radius-gh-lg);
  background: var(--gh-surface);
}
.rd-list[aria-busy] {
  gap: 8px;
  padding: 12px;
}
.rd-skeleton {
  display: block;
  height: 48px;
}
.rd-row {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  justify-content: space-between;
  gap: 8px 16px;
  padding: 12px 16px;
  border-top: var(--gh-border-width) solid var(--gh-line-soft);
}
.rd-row:first-child { border-top: 0; }
.rd-row__who {
  display: flex;
  flex-direction: column;
  gap: 4px;
  min-width: 0;
  flex: 1 1 14rem;
}
.rd-row__name {
  margin: 0;
  font-weight: 700;
  overflow-wrap: anywhere;
}
.rd-row__meta {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 4px 8px;
  margin: 0;
  font-size: 14px;
  color: var(--gh-text-muted);
}
.rd-row__actions {
  display: flex;
  align-items: center;
  gap: 4px;
}

.rd-feed {
  display: flex;
  flex-direction: column;
  gap: 8px;
  margin: 0;
  padding: 0;
  list-style: none;
}
.rd-feed li {
  display: grid;
  grid-template-columns: 9.5rem minmax(0, 1fr);
  gap: 12px;
  font-size: 14px;
}
.rd-feed__time {
  color: var(--gh-text-muted);
  font-variant-numeric: tabular-nums;
}
@media (max-width: 479px) {
  .rd-feed li { grid-template-columns: minmax(0, 1fr); gap: 0; }
}

.rd-scan {
  display: flex;
  flex-direction: column;
  gap: 16px;
}
.rd-scan__person {
  display: flex;
  flex-direction: column;
  gap: 6px;
}
.rd-scan__name {
  margin: 0;
  font-family: var(--font-display);
  font-size: 26px;
  font-weight: 700;
  line-height: 1.15;
  overflow-wrap: anywhere;
}
.rd-scan__actions {
  display: flex;
  flex-direction: column;
  gap: 8px;
}
.rd-scan__raw { font-size: 14px; }
.rd-scan__raw summary { cursor: pointer; }
.rd-scan__raw pre {
  margin: 8px 0 0;
  padding: 8px;
  overflow: auto;
  border-radius: var(--radius-gh-sm);
  background: var(--gh-surface-sunken);
  white-space: pre-wrap;
  word-break: break-all;
}
</style>
