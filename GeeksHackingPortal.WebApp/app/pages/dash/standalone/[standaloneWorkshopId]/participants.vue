<script setup lang="ts">
import { toast } from 'vue-sonner'
import type {
  GeeksHackingPortalApiEndpointsOrganizersStandaloneWorkshopsParticipantsListParticipantItem,
} from '@geekshacking/portal-sdk'
import type { TabItem } from '~/utils/tabs'
import {
  geeksHackingPortalApiEndpointsOrganizersStandaloneWorkshopsParticipantsGetEndpointQueryKey,
  geeksHackingPortalApiEndpointsOrganizersStandaloneWorkshopsParticipantsListEndpointQueryKey,
  useGeeksHackingPortalApiEndpointsOrganizersStandaloneWorkshopsListEndpoint,
  useGeeksHackingPortalApiEndpointsOrganizersStandaloneWorkshopsParticipantsGetEndpoint,
  useGeeksHackingPortalApiEndpointsOrganizersStandaloneWorkshopsParticipantsListEndpoint,
  useGeeksHackingPortalApiEndpointsOrganizersStandaloneWorkshopsParticipantsWithdrawEndpoint,
} from '@geekshacking/portal-sdk/hooks'
import { useQueryClient } from '@tanstack/vue-query'
import { formatOrganizerDateTime, waitedFor } from '~/utils/participant-review'

/**
 * Workshop participants: everyone who registered, with search and Registered / Withdrawn
 * filters. Pick someone to see their answers and check-ins, and withdraw them if needed.
 */
type ParticipantItem = GeeksHackingPortalApiEndpointsOrganizersStandaloneWorkshopsParticipantsListParticipantItem
type FilterStatus = 'all' | 'active' | 'withdrawn'

const route = useRoute()
const queryClient = useQueryClient()

const standaloneWorkshopId = computed(() => (route.params.standaloneWorkshopId as string | undefined) ?? '')
const searchQuery = ref('')
const activeFilter = ref<FilterStatus>('all')
const selectedUserId = ref<string | null>(null)

const { data: eventsData } = useGeeksHackingPortalApiEndpointsOrganizersStandaloneWorkshopsListEndpoint()
const {
  data: participantsData,
  isLoading,
  error: participantsError,
} = useGeeksHackingPortalApiEndpointsOrganizersStandaloneWorkshopsParticipantsListEndpoint({ path: computed(() => ({ standaloneWorkshopId: standaloneWorkshopId.value })) })
const withdrawMutation = useGeeksHackingPortalApiEndpointsOrganizersStandaloneWorkshopsParticipantsWithdrawEndpoint()

const event = computed(() => eventsData.value?.standaloneWorkshops?.find(item => item.id === standaloneWorkshopId.value))
const participants = computed<ParticipantItem[]>(() => participantsData.value?.participants ?? [])

const { data: participantDetail, isLoading: isLoadingDetail } = useGeeksHackingPortalApiEndpointsOrganizersStandaloneWorkshopsParticipantsGetEndpoint(
  { path: computed(() => ({ standaloneWorkshopId: standaloneWorkshopId.value, userId: selectedUserId.value ?? '' })) },
  { query: { enabled: computed(() => !!standaloneWorkshopId.value && !!selectedUserId.value) } },
)

const counts = computed(() => ({
  all: participants.value.length,
  active: participants.value.filter(p => !p.withdrawnAt).length,
  withdrawn: participants.value.filter(p => !!p.withdrawnAt).length,
  answered: participants.value.filter(p => (p.registrationSubmissions?.length ?? 0) > 0).length,
}))

const filterTabs = computed<TabItem[]>(() => [
  { value: 'all', label: `All · ${counts.value.all}` },
  { value: 'active', label: `Registered · ${counts.value.active}` },
  { value: 'withdrawn', label: `Withdrawn · ${counts.value.withdrawn}` },
])
const filterModel = computed({
  get: () => activeFilter.value,
  set: (value: string) => { activeFilter.value = value as FilterStatus },
})

const visibleParticipants = computed(() => {
  const query = searchQuery.value.trim().toLowerCase()
  return participants.value
    .filter((p) => {
      if (activeFilter.value === 'active')
        return !p.withdrawnAt
      if (activeFilter.value === 'withdrawn')
        return !!p.withdrawnAt
      return true
    })
    .filter((p) => {
      if (!query)
        return true
      if ([p.name, p.email, p.status, p.userId].filter(Boolean).join(' ').toLowerCase().includes(query))
        return true
      return (p.registrationSubmissions ?? []).some(s =>
        [s.questionText, s.value, s.followUpValue].filter(Boolean).join(' ').toLowerCase().includes(query))
    })
    .sort((a, b) => new Date(b.registeredAt ?? 0).getTime() - new Date(a.registeredAt ?? 0).getTime())
})

function displayName(p: { name?: string, email?: string, userId?: string } | null | undefined) {
  return p?.name || p?.email || 'Participant'
}

// ---- selection ----
const detailOpen = computed({
  get: () => !!selectedUserId.value,
  set: (value) => {
    if (!value)
      selectedUserId.value = null
  },
})
// list data first (instant), the detail call adds the check-ins
const selected = computed(() => participants.value.find(p => p.userId === selectedUserId.value) ?? null)
const selectedName = computed(() => displayName(participantDetail.value ?? selected.value))
const selectedAnswers = computed(() => participantDetail.value?.registrationSubmissions ?? selected.value?.registrationSubmissions ?? [])
const checkIns = computed(() => [...(participantDetail.value?.venueCheckIns ?? [])].sort((a, b) =>
  new Date(b.checkInTime ?? 0).getTime() - new Date(a.checkInTime ?? 0).getTime()))

const confirmingWithdraw = ref(false)
const withdrawError = ref('')

watch(selectedUserId, () => {
  confirmingWithdraw.value = false
  withdrawError.value = ''
})

function select(userId: string | undefined) {
  if (userId)
    selectedUserId.value = userId
}

async function withdraw() {
  const participant = selected.value
  if (!standaloneWorkshopId.value || !participant?.userId || participant.withdrawnAt)
    return
  withdrawError.value = ''
  try {
    await withdrawMutation.mutateAsync({
      path: { standaloneWorkshopId: standaloneWorkshopId.value, userId: participant.userId },
    })
    await Promise.all([
      queryClient.invalidateQueries({
        queryKey: geeksHackingPortalApiEndpointsOrganizersStandaloneWorkshopsParticipantsListEndpointQueryKey({ path: { standaloneWorkshopId: standaloneWorkshopId.value } }),
      }),
      queryClient.invalidateQueries({
        queryKey: geeksHackingPortalApiEndpointsOrganizersStandaloneWorkshopsParticipantsGetEndpointQueryKey({ path: { standaloneWorkshopId: standaloneWorkshopId.value, userId: participant.userId } }),
      }),
    ])
    confirmingWithdraw.value = false
    toast.success(`Withdrew ${displayName(participant)}`)
  }
  catch (error) {
    withdrawError.value = getApiErrorMessage(error, 'They weren\'t withdrawn. Try again.')
  }
}
</script>

<template>
  <GPanel id="standalone-participants">
    <template #header>
      <GPanelHeader title="Participants" />
    </template>

    <template #body>
      <div class="mx-auto flex w-full max-w-352 flex-col gap-4">
        <div class="flex flex-wrap items-start justify-between gap-3">
          <div class="flex min-w-0 flex-col items-start gap-1.5">
            <GLabelStrip
              label="Workshop"
              size="sm"
            />
            <p class="m-0 font-display text-[26px] leading-[1.2] font-bold wrap-anywhere">
              {{ event?.title ?? 'Workshop' }}
            </p>
            <p
              v-if="participants.length"
              class="m-0 text-gh-muted"
            >
              {{ counts.active }} registered · {{ counts.withdrawn }} withdrawn · {{ counts.answered }} answered the questions
            </p>
          </div>
          <Badge
            v-if="event"
            :variant="badgeVariant(event.isPublished ? 'ok' : 'neutral')"
          >
            <Icon :name="event.isPublished ? 'material-symbols:public' : 'material-symbols:draft-rounded'" aria-hidden="true" />
            {{ event.isPublished ? 'Published' : 'Draft' }}
          </Badge>
        </div>

        <Alert
          v-if="participantsError && !participants.length"
          variant="destructive"
        >
          <Icon name="material-symbols:error-rounded" aria-hidden="true" />
          <AlertTitle>Couldn't load participants</AlertTitle>
          <AlertDescription>{{ getApiErrorMessage(participantsError, 'Refresh the page to try again.') }}</AlertDescription>
        </Alert>

        <div class="flex flex-wrap items-center gap-x-3 gap-y-2">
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
          <InputGroup class="flex-[1_1_18rem]">
            <InputGroupInput
              v-model="searchQuery"
              type="search"
              placeholder="Search names, emails, answers"
              aria-label="Search participants"
            />
            <InputGroupAddon>
              <Icon name="material-symbols:search-rounded" aria-hidden="true" />
            </InputGroupAddon>
          </InputGroup>
        </div>

        <OrganizersListDetail
          v-model:open="detailOpen"
          :label="`Participant: ${selectedName}`"
        >
          <template #list>
            <div
              v-if="isLoading"
              class="flex flex-col gap-2 rounded-gh-lg border-gh border-gh-line bg-gh-surface p-3"
              aria-busy="true"
            >
              <Skeleton
                v-for="i in 5"
                :key="i"
                class="block h-12"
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
                <EmptyTitle>No one has registered yet</EmptyTitle>
                <EmptyDescription>{{ event?.isPublished ? 'People who register show up here.' : 'Publish the workshop so people can register.' }}</EmptyDescription>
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
                <EmptyDescription>Try another search or filter.</EmptyDescription>
              </EmptyHeader>
              <EmptyContent>
                  <Button
                    variant="secondary"
                    @click="searchQuery = ''; activeFilter = 'all'"
                  >
                    Show everyone
                  </Button>
              </EmptyContent>
            </Empty>
            <ul
              v-else
              class="m-0 list-none overflow-hidden rounded-gh-lg border-gh border-gh-line bg-gh-surface p-0 *:border-gh-t *:border-gh-line-soft *:first:border-t-0 lg:max-h-[calc(100dvh-8.5rem)] lg:overflow-y-auto"
              :aria-label="`${visibleParticipants.length} participants`"
            >
              <li
                v-for="(p, index) in visibleParticipants"
                :key="p.userId ?? p.registrationId ?? index"
              >
                <button
                  type="button"
                  class="flex min-h-[68px] w-full cursor-pointer items-center justify-between gap-3 border-0 border-l-4 border-transparent bg-transparent px-4 py-2.5 text-left text-inherit transition-[background-color] duration-(--gh-dur-fast) ease-gh hover:bg-gh-ghost-hover focus-visible:outline-2 focus-visible:-outline-offset-2 focus-visible:outline-gh-focus aria-[current=true]:border-l-gh-highlight-edge aria-[current=true]:bg-gh-highlight aria-[current=true]:text-gh-highlight-ink"
                  :aria-current="p.userId === selectedUserId ? 'true' : undefined"
                  @click="select(p.userId)"
                >
                  <span class="flex min-w-0 flex-col gap-0.5">
                    <span class="font-bold wrap-anywhere">{{ displayName(p) }}</span>
                    <span class="text-sm wrap-anywhere text-gh-muted in-aria-[current=true]:text-inherit">
                      <template v-if="p.name && p.email">{{ p.email }} · </template>registered {{ waitedFor(new Date(p.registeredAt ?? 0).getTime()) || '—' }}
                    </span>
                  </span>
                  <Badge
                    v-if="p.withdrawnAt"
                    size="sm"
                  >
                    <Icon name="material-symbols:person-off-rounded" aria-hidden="true" />
                    Withdrawn
                  </Badge>
                </button>
              </li>
            </ul>
          </template>

          <template #detail="{ close }">
            <OrganizersDetailPane
              v-if="selected"
              :title="selectedName"
              close-label="Close participant"
              @close="close"
            >
              <template #meta>
                <Badge
                  v-if="selected.withdrawnAt"
                >
                  <Icon name="material-symbols:person-off-rounded" aria-hidden="true" />
                  Withdrawn
                </Badge>
                <Badge
                  v-else
                  variant="success"
                >
                  <Icon name="material-symbols:how-to-reg-rounded" aria-hidden="true" />
                  {{ selected.status || 'Registered' }}
                </Badge>
              </template>

              <dl class="m-0 grid grid-cols-[repeat(auto-fit,minmax(12rem,1fr))] gap-x-6 gap-y-3 [&_dd]:mt-0.5 [&_dd]:mb-0 [&_dd]:wrap-anywhere [&_dt]:text-xs [&_dt]:font-bold [&_dt]:tracking-gh-caps [&_dt]:text-gh-muted [&_dt]:uppercase">
                <div>
                  <dt>Email</dt>
                  <dd>
                    <a
                      v-if="selected.email"
                      :href="`mailto:${selected.email}`"
                      class="text-inherit underline underline-offset-3"
                    >{{ selected.email }}</a>
                    <template v-else>
                      —
                    </template>
                  </dd>
                </div>
                <div>
                  <dt>Registered</dt>
                  <dd>{{ formatOrganizerDateTime(selected.registeredAt) }}</dd>
                </div>
                <div v-if="selected.withdrawnAt">
                  <dt>Withdrew</dt>
                  <dd>{{ formatOrganizerDateTime(selected.withdrawnAt) }}</dd>
                </div>
              </dl>

              <section
                class="flex flex-col gap-3"
                aria-labelledby="wp-answers"
              >
                <h3
                  id="wp-answers"
                  class="m-0 text-base font-bold"
                >
                  Answers
                </h3>
                <OrganizersAnswerList
                  :answers="selectedAnswers"
                  empty-text="No answers. The workshop may not ask any questions."
                />
              </section>

              <section
                class="flex flex-col gap-3"
                aria-labelledby="wp-checkins"
              >
                <h3
                  id="wp-checkins"
                  class="m-0 text-base font-bold"
                >
                  Check-ins
                </h3>
                <Skeleton
                  v-if="isLoadingDetail"
                  class="block h-12"
                />
                <ol
                  v-else-if="checkIns.length"
                  class="m-0 flex list-none flex-col gap-2 p-0 *:flex *:flex-wrap *:gap-x-3 *:gap-y-1 *:border-l-3 *:border-gh-line-soft *:pl-3 *:text-sm *:tabular-nums"
                >
                  <li
                    v-for="(checkIn, index) in checkIns"
                    :key="checkIn.id ?? index"
                  >
                    <span>In {{ formatOrganizerDateTime(checkIn.checkInTime) }}</span>
                    <span class="m-0 text-gh-muted">
                      {{ checkIn.checkOutTime ? `Out ${formatOrganizerDateTime(checkIn.checkOutTime)}` : checkIn.isCheckedIn ? 'Still checked in' : 'No check-out recorded' }}
                    </span>
                  </li>
                </ol>
                <p
                  v-else
                  class="m-0 text-gh-muted"
                >
                  Not checked in yet.
                </p>
              </section>

              <template
                v-if="!selected.withdrawnAt"
                #footer
              >
                <div
                  v-if="!confirmingWithdraw"
                  class="flex flex-wrap justify-end gap-2"
                >
                  <Button
                    variant="destructive"
                    @click="confirmingWithdraw = true"
                  >
                    <Icon name="material-symbols:person-remove-rounded" aria-hidden="true" />
                    Withdraw from workshop
                  </Button>
                </div>
                <div
                  v-else
                  class="flex flex-col gap-3"
                  role="group"
                  aria-labelledby="wp-confirm-text"
                >
                  <p
                    id="wp-confirm-text"
                    class="m-0"
                  >
                    Withdraw <strong>{{ selectedName }}</strong> from this workshop?
                  </p>
                  <Alert
                    v-if="withdrawError"
                    variant="destructive"
                  >
                    <Icon name="material-symbols:error-rounded" aria-hidden="true" />
                    <AlertTitle>Not withdrawn</AlertTitle>
                    <AlertDescription>{{ withdrawError }}</AlertDescription>
                  </Alert>
                  <div class="flex flex-wrap justify-end gap-2">
                    <Button
                      variant="ghost"
                      :disabled="withdrawMutation.isPending.value"
                      @click="confirmingWithdraw = false; withdrawError = ''"
                    >
                      Keep them
                    </Button>
                    <Button
                      variant="destructive"
                      :disabled="withdrawMutation.isPending.value"
                      @click="withdraw"
                    >
                      <Spinner v-if="withdrawMutation.isPending.value" aria-label="Withdrawing" />
                      {{ `Withdraw ${selectedName}` }}
                    </Button>
                  </div>
                </div>
              </template>
            </OrganizersDetailPane>
          </template>

          <template #placeholder>
            <Empty>
              <EmptyHeader>
                <EmptyMedia variant="icon">
                  <Icon name="material-symbols:person-rounded" aria-hidden="true" />
                </EmptyMedia>
                <EmptyTitle>Pick a participant</EmptyTitle>
                <EmptyDescription>Their answers and check-ins show here.</EmptyDescription>
              </EmptyHeader>
            </Empty>
          </template>
        </OrganizersListDetail>
      </div>
    </template>
  </GPanel>
</template>

