<script setup lang="ts">
import { toast } from 'vue-sonner'
import type {
  GeeksHackingPortalApiEndpointsOrganizersHackathonParticipantsListParticipantItem,
  GeeksHackingPortalApiEndpointsParticipantsHackathonRegistrationQuestionsListQuestionDto,
} from '@geekshacking/portal-sdk'
import type { TabItem } from '~/utils/tabs'
import type { GTableColumn } from '~/utils/g-table'
import type { ReviewState } from '~/utils/participant-review'
import {
  useGeeksHackingPortalApiEndpointsOrganizersHackathonParticipantsGetEndpoint,
  useGeeksHackingPortalApiEndpointsOrganizersHackathonParticipantsListEndpoint,
  useGeeksHackingPortalApiEndpointsParticipantsHackathonRegistrationQuestionsListEndpoint,
} from '@geekshacking/portal-sdk/hooks'
import { useVirtualList } from '@vueuse/core'
import { registrationPageConfig } from '~/config/registration-pages'
import {
  applicationTimeOf,
  formatOrganizerDateTime,
  isReviewOverdue,
  REVIEW_OVERDUE_DAYS,
  reviewPriorityOf,
  reviewStateBadge,
  reviewStateOf,
  waitedFor,
} from '~/utils/participant-review'

/**
 * Hackathon participants: the organisers' review queue. Filter by state (with counts), search,
 * sort; pick someone to read their answers and approve or reject them in the side panel (a
 * dialog on narrow screens). The table view shows every answer in columns.
 */
type ParticipantItem = GeeksHackingPortalApiEndpointsOrganizersHackathonParticipantsListParticipantItem
type RegistrationQuestion = GeeksHackingPortalApiEndpointsParticipantsHackathonRegistrationQuestionsListQuestionDto
type FilterStatus = 'all' | ReviewState
type SortKey = 'applicationTime' | 'name' | 'team' | 'status'
type ViewMode = 'list' | 'table'

const props = withDefaults(defineProps<{
  hackathonId?: string
}>(), {
  hackathonId: '',
})
const route = useRoute()
const hackathonId = computed(() => props.hackathonId || (route.params.hackathonId as string | undefined) || '')


const {
  data: participantsData,
  isLoading: isLoadingParticipants,
  error: participantsError,
} = useGeeksHackingPortalApiEndpointsOrganizersHackathonParticipantsListEndpoint({ path: computed(() => ({ hackathonId: hackathonId.value })) })
const participants = computed<ParticipantItem[]>(() => participantsData.value?.participants ?? [])

// ---- filters, search, sort ----
const activeFilter = ref<FilterStatus>('all')
const searchQuery = ref('')
const sortKey = ref<SortKey>('applicationTime')
const sortDirection = ref<'asc' | 'desc'>('desc')
const viewMode = ref<ViewMode>('list')

const counts = computed(() => {
  const result = { all: 0, pending: 0, approved: 0, rejected: 0, incomplete: 0 }
  for (const participant of participants.value) {
    const state = reviewStateOf(participant)
    result[state]++
    if (state !== 'incomplete')
      result.all++
  }
  return result
})

const filterTabs = computed<TabItem[]>(() => [
  { value: 'all', label: `All submitted · ${counts.value.all}` },
  { value: 'pending', label: `To review · ${counts.value.pending}` },
  { value: 'approved', label: `Approved · ${counts.value.approved}` },
  { value: 'rejected', label: `Rejected · ${counts.value.rejected}` },
  { value: 'incomplete', label: `Incomplete · ${counts.value.incomplete}` },
])
const filterModel = computed({
  get: () => activeFilter.value,
  set: (value: string) => { activeFilter.value = value as FilterStatus },
})

const sortOptions = [
  { label: 'Applied', value: 'applicationTime' },
  { label: 'Name', value: 'name' },
  { label: 'Team', value: 'team' },
  { label: 'Status', value: 'status' },
]
const sortModel = computed({
  get: () => sortKey.value,
  set: (value) => { sortKey.value = value as SortKey },
})

const viewTabs: TabItem[] = [
  { value: 'list', label: 'Queue', icon: 'material-symbols:view-list-rounded' },
  { value: 'table', label: 'Table', icon: 'material-symbols:table-rows-rounded' },
]
const viewModel = computed({
  get: () => viewMode.value,
  set: (value: string) => {
    viewMode.value = value as ViewMode
    // the table opens people in a dialog: don't pop one up just for switching views
    selectedId.value = null
  },
})

function matchesFilter(participant: ParticipantItem, filter: FilterStatus) {
  const state = reviewStateOf(participant)
  return filter === 'all' ? state !== 'incomplete' : state === filter
}

function matchesSearch(participant: ParticipantItem, query: string) {
  const id = (participant.id ?? '').toLowerCase()
  const compactQuery = query.replace(/[^a-z0-9]/g, '')
  if (id.includes(query) || (compactQuery && id.replace(/[^a-z0-9]/g, '').includes(compactQuery)))
    return true
  if ([participant.name, participant.teamName, participant.email].filter(Boolean).join(' ').toLowerCase().includes(query))
    return true
  return (participant.registrationSubmissions ?? []).some(submission =>
    [submission.questionText, submission.value, submission.followUpValue].filter(Boolean).join(' ').toLowerCase().includes(query))
}

function compareStrings(a?: string | null, b?: string | null) {
  return (a ?? '').localeCompare(b ?? '', undefined, { sensitivity: 'base' })
}

const statusOrder: Record<ReviewState, number> = { pending: 1, approved: 2, rejected: 3, incomplete: 4 }

const visibleParticipants = computed(() => {
  const query = searchQuery.value.trim().toLowerCase()
  const direction = sortDirection.value === 'asc' ? 1 : -1
  return participants.value
    .filter(p => matchesFilter(p, activeFilter.value))
    .filter(p => !query || matchesSearch(p, query))
    .sort((a, b) => {
      // overdue and waiting applications always come first
      const priority = reviewPriorityOf(a) - reviewPriorityOf(b)
      if (priority !== 0)
        return priority
      let result = 0
      if (sortKey.value === 'team')
        result = compareStrings(a.teamName, b.teamName)
      else if (sortKey.value === 'applicationTime')
        result = applicationTimeOf(a) - applicationTimeOf(b)
      else if (sortKey.value === 'status')
        result = statusOrder[reviewStateOf(a)] - statusOrder[reviewStateOf(b)]
      else
        result = compareStrings(a.name, b.name)
      return (result || compareStrings(a.name, b.name)) * direction
    })
})

const hasFilters = computed(() => !!searchQuery.value.trim() || activeFilter.value !== 'all')

function clearFilters() {
  searchQuery.value = ''
  activeFilter.value = 'all'
}

// ---- the queue: oldest waiting first ----
const pendingQueue = computed(() => participants.value
  .filter(p => reviewStateOf(p) === 'pending')
  .sort((a, b) => (reviewPriorityOf(a) - reviewPriorityOf(b)) || (applicationTimeOf(a) - applicationTimeOf(b))))
const overdueCount = computed(() => pendingQueue.value.filter(p => isReviewOverdue(p)).length)

// ---- selection + detail ----
const selectedId = ref<string | null>(null)
const detailOpen = computed({
  get: () => !!selectedId.value,
  set: (value) => {
    if (!value)
      selectedId.value = null
  },
})
const selected = computed(() => participants.value.find(p => p.id === selectedId.value) ?? null)

const { data: participantDetail, isLoading: isLoadingDetail } = useGeeksHackingPortalApiEndpointsOrganizersHackathonParticipantsGetEndpoint(
  { path: computed(() => ({ hackathonId: hackathonId.value, userId: selectedId.value ?? '' })) },
  { query: { enabled: computed(() => !!hackathonId.value && !!selectedId.value) } },
)

const nextInQueue = computed(() => pendingQueue.value.find(p => p.id !== selectedId.value) ?? null)

const {
  list: virtualRows,
  containerProps,
  wrapperProps,
  scrollTo,
} = useVirtualList(visibleParticipants, { itemHeight: 76, overscan: 8 })

// ?participant=<id> (e.g. from a team's member list) opens that person once the list loads
watch([participants, () => route.query.participant], ([list, wanted]) => {
  if (typeof wanted !== 'string' || !wanted || selectedId.value === wanted)
    return
  const person = list.find(p => p.id === wanted)
  if (!person)
    return
  if (!matchesFilter(person, activeFilter.value))
    activeFilter.value = reviewStateOf(person)
  selectedId.value = wanted
  nextTick(() => {
    const index = visibleParticipants.value.findIndex(p => p.id === wanted)
    if (index >= 0)
      scrollTo(index)
  })
}, { immediate: true })

function select(id: string | undefined) {
  if (id)
    selectedId.value = id
}

function reviewNext() {
  const next = nextInQueue.value
  if (!next?.id)
    return
  // make sure they're in the list being shown
  if (!matchesFilter(next, activeFilter.value))
    activeFilter.value = 'pending'
  if (searchQuery.value.trim() && !matchesSearch(next, searchQuery.value.trim().toLowerCase()))
    searchQuery.value = ''
  selectedId.value = next.id
  nextTick(() => {
    const index = visibleParticipants.value.findIndex(p => p.id === next.id)
    if (index >= 0 && viewMode.value === 'list')
      scrollTo(index)
  })
}

function onReviewed(decision: 'accept' | 'reject') {
  const name = selected.value?.name || 'Participant'
  const next = nextInQueue.value
  toast.success(decision === 'accept' ? `Approved ${name}` : `Rejected ${name}`, { description: next ? `${pendingQueue.value.length} left to review.` : 'Nobody else is waiting for review.', action: next ? { label: 'Review next', onClick: reviewNext } : undefined })
}

// ---- answers in the form's question order ----
const { data: questionsData } = useGeeksHackingPortalApiEndpointsParticipantsHackathonRegistrationQuestionsListEndpoint({ path: computed(() => ({ hackathonId: hackathonId.value })) })

const orderedQuestions = computed<RegistrationQuestion[]>(() => {
  const categories = questionsData.value?.categories ?? []
  const ordered: RegistrationQuestion[] = []
  const seen = new Set<string>()
  const add = (question: RegistrationQuestion) => {
    if (question.id && !seen.has(question.id)) {
      ordered.push(question)
      seen.add(question.id)
    }
  }
  for (const categoryName of registrationPageConfig.flatMap(page => [...page.categories]))
    categories.find(c => c.name === categoryName)?.questions?.forEach(add)
  for (const category of categories)
    category.questions?.forEach(add)
  return ordered
})

const questionOrder = computed(() => new Map(orderedQuestions.value.map((q, index) => [q.id ?? '', index])))

const selectedAnswers = computed(() => {
  const order = questionOrder.value
  return [...(selected.value?.registrationSubmissions ?? [])].sort((a, b) =>
    (order.get(a.questionId ?? '') ?? Number.MAX_SAFE_INTEGER) - (order.get(b.questionId ?? '') ?? Number.MAX_SAFE_INTEGER))
})

// ---- table view ----
function answerText(value?: string | null, followUp?: string | null) {
  const main = (value ?? '').trim()
  const extra = (followUp ?? '').trim()
  if (main && extra)
    return `${main}\nFollow-up: ${extra}`
  return main || (extra ? `Follow-up: ${extra}` : '')
}

type TableRow = Record<string, string | number | boolean | undefined> & { id: string }

const tableRows = computed<TableRow[]>(() => visibleParticipants.value.map((p) => {
  const row: TableRow = {
    id: p.id ?? '',
    name: p.name || 'Unnamed participant',
    teamName: p.teamName || '—',
    state: reviewStateOf(p),
    overdue: isReviewOverdue(p),
    applied: formatOrganizerDateTime(applicationTimeOf(p)),
  }
  for (const submission of p.registrationSubmissions ?? []) {
    if (submission.questionId)
      row[`q_${submission.questionId}`] = answerText(submission.value, submission.followUpValue)
  }
  return row
}))

const tableColumns = computed<GTableColumn<TableRow>[]>(() => [
  { accessorKey: 'name', header: 'Participant', meta: { class: { th: 'min-w-[12rem]' } } },
  { accessorKey: 'teamName', header: 'Team', meta: { class: { th: 'min-w-[10rem]' } } },
  { id: 'status', accessorKey: 'state', header: 'Status', meta: { class: { th: 'w-[9rem]' } } },
  { accessorKey: 'applied', header: 'Applied', meta: { class: { th: 'min-w-[11rem]', td: 'whitespace-nowrap' } } },
  ...orderedQuestions.value.map(question => ({
    id: `q_${question.id}`,
    accessorKey: `q_${question.id}`,
    header: question.questionText ?? 'Question',
    meta: { class: { th: 'min-w-[14rem] max-w-[22rem] whitespace-normal', td: 'min-w-[14rem] max-w-[22rem] align-top whitespace-pre-line text-sm' } },
  })),
])
</script>

<template>
  <GPanel id="participants">
    <template #header>
      <GPanelHeader title="Participants">
        <template #right>
          <Button
            :disabled="!nextInQueue"
            @click="reviewNext"
          >
            <Icon name="material-symbols:fact-check-rounded" aria-hidden="true" />
            {{ pendingQueue.length ? `Review next · ${pendingQueue.length}` : 'Nobody to review' }}
          </Button>
        </template>
      </GPanelHeader>
    </template>

    <template #body>
      <div class="mx-auto flex w-full max-w-352 flex-col gap-4">
        <Alert
          v-if="participantsError && !participants.length"
          variant="destructive"
        >
          <Icon name="material-symbols:error-rounded" aria-hidden="true" />
          <AlertTitle>Couldn't load participants</AlertTitle>
          <AlertDescription>{{ getApiErrorMessage(participantsError, 'Refresh the page to try again.') }}</AlertDescription>
        </Alert>

        <Alert
          v-if="overdueCount"
          variant="attention"
        >
          <Icon name="material-symbols:warning-rounded" aria-hidden="true" />
          <AlertTitle>{{ overdueCount === 1 ? `1 application has waited ${REVIEW_OVERDUE_DAYS}+ days` : `${overdueCount} applications have waited ${REVIEW_OVERDUE_DAYS}+ days` }}</AlertTitle>
          <AlertDescription>They're at the top of the list. Review next starts with the oldest.</AlertDescription>
        </Alert>

        <!-- toolbar -->
        <div class="flex flex-col gap-3">
          <Tabs v-model="filterModel" :unmount-on-hide="false">
            <TabsList
              size="sm"
              aria-label="Show participants"
              class="max-w-full overflow-x-auto"
            >
              <TabsTrigger
                v-for="item in filterTabs"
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
            <InputGroup class="flex-[1_1_18rem]">
              <InputGroupInput
                v-model="searchQuery"
                type="search"
                placeholder="Search names, teams, emails, answers"
                aria-label="Search participants"
              />
              <InputGroupAddon>
                <Icon name="material-symbols:search-rounded" aria-hidden="true" />
              </InputGroupAddon>
            </InputGroup>
            <div class="flex items-center gap-1">
              <Select v-model="sortModel">
                <SelectTrigger aria-label="Sort by" class="w-36">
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
              <Button
                variant="ghost"
                size="icon"
                :aria-label="sortDirection === 'asc' ? 'Sorted oldest or A first. Switch to newest or Z first' : 'Sorted newest or Z first. Switch to oldest or A first'"
                :title="sortDirection === 'asc' ? 'Ascending' : 'Descending'"
                @click="sortDirection = sortDirection === 'asc' ? 'desc' : 'asc'"
              >
                <Icon :name="sortDirection === 'asc' ? 'material-symbols:arrow-upward-rounded' : 'material-symbols:arrow-downward-rounded'" aria-hidden="true" />
              </Button>
            </div>
            <Tabs v-model="viewModel" :unmount-on-hide="false">
              <TabsList size="sm" aria-label="View">
                <TabsTrigger
                  v-for="item in viewTabs"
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

        <OrganizersListDetail
          v-model:open="detailOpen"
          :label="selected ? `Application: ${selected.name || 'participant'}` : 'Application'"
          :dock="viewMode === 'list'"
        >
          <template #list>
            <div
              v-if="isLoadingParticipants"
              class="flex flex-col gap-2 rounded-gh-lg border-gh border-gh-line bg-gh-surface p-3"
              aria-busy="true"
            >
              <Skeleton
                v-for="i in 6"
                :key="i"
                class="block h-[52px]"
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
                <EmptyDescription>People who sign up for this hackathon show up here.</EmptyDescription>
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
                <EmptyTitle>{{ searchQuery.trim() ? `No one matches “${searchQuery.trim()}”` : 'No one here' }}</EmptyTitle>
                <EmptyDescription>{{ activeFilter === 'pending' ? 'Nobody is waiting for review.' : 'Try another search or filter.' }}</EmptyDescription>
              </EmptyHeader>
              <EmptyContent v-if="hasFilters">
                <Button
                  variant="secondary"
                  @click="clearFilters"
                >
                  Show all submitted
                </Button>
              </EmptyContent>
            </Empty>

            <!-- queue: virtualised; rows are a fixed 76px -->
            <div
              v-else-if="viewMode === 'list'"
              v-bind="containerProps"
              class="max-h-[min(70vh,42rem)] overflow-y-auto rounded-gh-lg border-gh border-gh-line bg-gh-surface lg:max-h-[calc(100dvh-8.5rem)]"
            >
              <ul
                v-bind="wrapperProps"
                class="m-0 list-none p-0 *:h-[76px] *:border-gh-t *:border-gh-line-soft *:first:border-t-0"
                :aria-label="`${visibleParticipants.length} participants`"
              >
                <!-- picked: the highlight surface + edge (pale yellow in light, yellow edge in dark) -->
                <li
                  v-for="{ data: p, index } in virtualRows"
                  :key="p.id ?? index"
                >
                  <button
                    type="button"
                    class="flex h-full w-full cursor-pointer items-center justify-between gap-3 border-0 border-l-4 border-transparent bg-transparent px-4 text-left text-inherit transition-[background-color] duration-(--gh-dur-fast) ease-gh hover:bg-gh-ghost-hover focus-visible:outline-2 focus-visible:-outline-offset-2 focus-visible:outline-gh-focus aria-[current=true]:border-l-gh-highlight-edge aria-[current=true]:bg-gh-highlight aria-[current=true]:text-gh-highlight-ink"
                    :aria-current="p.id === selectedId ? 'true' : undefined"
                    @click="select(p.id)"
                  >
                    <span class="flex min-w-0 flex-col gap-0.5">
                      <span class="truncate font-bold">{{ p.name || 'Unnamed participant' }}</span>
                      <span class="truncate text-sm text-gh-muted in-aria-[current=true]:text-inherit">
                        {{ p.teamName || 'No team' }}
                        <template v-if="applicationTimeOf(p)">
                          · applied {{ waitedFor(applicationTimeOf(p)) }}
                        </template>
                      </span>
                    </span>
                    <span class="flex shrink-0 items-center gap-1">
                      <Badge
                        v-if="isReviewOverdue(p)"
                        variant="destructive"
                        size="sm"
                        :title="`Waiting ${REVIEW_OVERDUE_DAYS}+ days`"
                      >
                        <Icon name="material-symbols:schedule-rounded" aria-hidden="true" />
                        {{ `${REVIEW_OVERDUE_DAYS}d+` }}
                      </Badge>
                      <Badge
                        :variant="badgeVariant(reviewStateBadge[reviewStateOf(p)].tone, reviewStateOf(p) === 'pending' ? 'solid' : 'soft')"
                        size="sm"
                      >
                        {{ reviewStateBadge[reviewStateOf(p)].label }}
                      </Badge>
                    </span>
                  </button>
                </li>
              </ul>
            </div>

            <!-- table: every answer in a column -->
            <GTable
              v-else
              :data="tableRows"
              :columns="tableColumns"
              row-key="id"
              manual-sort
              :virtualize="{ estimateSize: 64, overscan: 12 }"
              caption="Participants and their registration answers"
              class="max-h-[calc(100dvh-12rem)]"
            >
              <template #name-cell="{ row }">
                <button
                  type="button"
                  class="cursor-pointer border-0 bg-transparent p-0 text-left font-bold text-inherit underline underline-offset-3 focus-visible:rounded-[2px] focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-gh-focus"
                  @click="select(row.original.id)"
                >
                  {{ row.original.name }}
                </button>
              </template>
              <template #status-cell="{ row }">
                <span class="flex shrink-0 items-center gap-1">
                  <Badge
                    :variant="badgeVariant(reviewStateBadge[row.original.state as ReviewState].tone, row.original.state === 'pending' ? 'solid' : 'soft')"
                    size="sm"
                  >
                    {{ reviewStateBadge[row.original.state as ReviewState].label }}
                  </Badge>
                  <Badge
                    v-if="row.original.overdue"
                    variant="destructive"
                    size="sm"
                    :title="`Waiting ${REVIEW_OVERDUE_DAYS}+ days`"
                  >
                    {{ `${REVIEW_OVERDUE_DAYS}d+` }}
                  </Badge>
                </span>
              </template>
            </GTable>
          </template>

          <template #detail="{ close }">
            <OrganizersParticipantReview
              v-if="selected"
              :hackathon-id="hackathonId"
              :participant="selected"
              :answers="selectedAnswers"
              :emails="participantDetail?.emailDeliveries ?? []"
              :loading-emails="isLoadingDetail"
              :next-name="nextInQueue?.name || (nextInQueue ? 'next applicant' : null)"
              @close="close"
              @reviewed="onReviewed"
              @next="reviewNext"
            />
          </template>

          <template #placeholder>
            <Empty>
              <EmptyHeader>
                <EmptyMedia variant="icon">
                  <Icon name="material-symbols:fact-check-rounded" aria-hidden="true" />
                </EmptyMedia>
                <EmptyTitle>{{ pendingQueue.length ? 'Pick an application' : 'All caught up' }}</EmptyTitle>
                <EmptyDescription>{{ pendingQueue.length ? `${pendingQueue.length} waiting for review. Choose one from the list, or press Review next.` : 'Nobody is waiting for review. Pick anyone to see their answers.' }}</EmptyDescription>
              </EmptyHeader>
            </Empty>
          </template>
        </OrganizersListDetail>
      </div>
    </template>
  </GPanel>
</template>

