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
      <div class="wp">
        <div class="wp-head">
          <div class="wp-head__text">
            <GLabelStrip
              label="Workshop"
              size="sm"
            />
            <p class="wp-head__title">
              {{ event?.title ?? 'Workshop' }}
            </p>
            <p
              v-if="participants.length"
              class="wp-muted"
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

        <div class="wp-toolbar">
          <Tabs v-model="filterModel" :unmount-on-hide="false">
            <TabsList
              size="sm"
              aria-label="Show participants"
              class="wp-toolbar__filters"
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
          <InputGroup class="wp-toolbar__search">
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
              class="wp-box wp-box--loading"
              aria-busy="true"
            >
              <Skeleton
                v-for="i in 5"
                :key="i"
                class="wp-skeleton"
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
              class="wp-box wp-list"
              :aria-label="`${visibleParticipants.length} participants`"
            >
              <li
                v-for="(p, index) in visibleParticipants"
                :key="p.userId ?? p.registrationId ?? index"
              >
                <button
                  type="button"
                  class="wp-row"
                  :class="{ 'is-selected': p.userId === selectedUserId }"
                  :aria-current="p.userId === selectedUserId ? 'true' : undefined"
                  @click="select(p.userId)"
                >
                  <span class="wp-row__main">
                    <span class="wp-row__name">{{ displayName(p) }}</span>
                    <span class="wp-row__meta">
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

              <dl class="wp-facts">
                <div>
                  <dt>Email</dt>
                  <dd>
                    <a
                      v-if="selected.email"
                      :href="`mailto:${selected.email}`"
                      class="wp-link"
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
                class="wp-section"
                aria-labelledby="wp-answers"
              >
                <h3
                  id="wp-answers"
                  class="wp-section__title"
                >
                  Answers
                </h3>
                <OrganizersAnswerList
                  :answers="selectedAnswers"
                  empty-text="No answers. The workshop may not ask any questions."
                />
              </section>

              <section
                class="wp-section"
                aria-labelledby="wp-checkins"
              >
                <h3
                  id="wp-checkins"
                  class="wp-section__title"
                >
                  Check-ins
                </h3>
                <Skeleton
                  v-if="isLoadingDetail"
                  class="wp-skeleton"
                />
                <ol
                  v-else-if="checkIns.length"
                  class="wp-checkins"
                >
                  <li
                    v-for="(checkIn, index) in checkIns"
                    :key="checkIn.id ?? index"
                  >
                    <span>In {{ formatOrganizerDateTime(checkIn.checkInTime) }}</span>
                    <span class="wp-muted">
                      {{ checkIn.checkOutTime ? `Out ${formatOrganizerDateTime(checkIn.checkOutTime)}` : checkIn.isCheckedIn ? 'Still checked in' : 'No check-out recorded' }}
                    </span>
                  </li>
                </ol>
                <p
                  v-else
                  class="wp-muted"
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
                  class="wp-footer"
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
                  class="wp-confirm"
                  role="group"
                  aria-labelledby="wp-confirm-text"
                >
                  <p
                    id="wp-confirm-text"
                    class="wp-confirm__text"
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
                  <div class="wp-footer">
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

<style scoped>
.wp {
  display: flex;
  flex-direction: column;
  gap: 16px;
  width: 100%;
  max-width: 88rem;
  margin: 0 auto;
}
.wp-muted {
  margin: 0;
  color: var(--gh-text-muted);
}
.wp-head {
  display: flex;
  flex-wrap: wrap;
  align-items: flex-start;
  justify-content: space-between;
  gap: 12px;
}
.wp-head__text {
  display: flex;
  flex-direction: column;
  align-items: flex-start;
  gap: 6px;
  min-width: 0;
}
.wp-head__title {
  margin: 0;
  font-family: var(--font-display);
  font-size: 26px;
  font-weight: 700;
  line-height: 1.2;
  overflow-wrap: anywhere;
}

.wp-toolbar {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 8px 12px;
}
.wp-toolbar__filters { max-width: 100%; overflow-x: auto; }
.wp-toolbar__search { flex: 1 1 18rem; }

.wp-box {
  border: var(--gh-border-width) solid var(--gh-line);
  border-radius: var(--radius-gh-lg);
  background: var(--gh-surface);
}
.wp-box--loading {
  display: flex;
  flex-direction: column;
  gap: 8px;
  padding: 12px;
}
.wp-skeleton {
  display: block;
  height: 48px;
}
.wp-list {
  margin: 0;
  padding: 0;
  list-style: none;
  overflow: hidden;
}
@media (min-width: 1024px) {
  .wp-list {
    max-height: calc(100dvh - 8.5rem);
    overflow-y: auto;
  }
}
.wp-list > li { border-top: var(--gh-border-width) solid var(--gh-line-soft); }
.wp-list > li:first-child { border-top: 0; }
.wp-row {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
  width: 100%;
  min-height: 68px;
  padding: 10px 16px;
  border: 0;
  border-left: 4px solid transparent;
  background: transparent;
  color: inherit;
  font: inherit;
  text-align: left;
  cursor: pointer;
  transition: background-color var(--gh-dur-fast) var(--ease-gh);
}
.wp-row:hover { background: var(--gh-ghost-hover); }
.wp-row:focus-visible {
  outline: 2px solid var(--gh-focus);
  outline-offset: -2px;
}
.wp-row.is-selected {
  border-left-color: var(--gh-highlight-edge);
  background: var(--gh-highlight);
  color: var(--gh-highlight-ink);
}
.wp-row.is-selected .wp-row__meta { color: inherit; }
.wp-row__main {
  display: flex;
  flex-direction: column;
  gap: 2px;
  min-width: 0;
}
.wp-row__name { font-weight: 700; overflow-wrap: anywhere; }
.wp-row__meta {
  font-size: 14px;
  color: var(--gh-text-muted);
  overflow-wrap: anywhere;
}
@media (prefers-reduced-motion: reduce) {
  .wp-row { transition: none; }
}

.wp-facts {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(12rem, 1fr));
  gap: 12px 24px;
  margin: 0;
}
.wp-facts dt {
  font-size: 12px;
  font-weight: 700;
  letter-spacing: 0.08em;
  text-transform: uppercase;
  color: var(--gh-text-muted);
}
.wp-facts dd {
  margin: 2px 0 0;
  overflow-wrap: anywhere;
}
.wp-link {
  color: inherit;
  text-decoration: underline;
  text-underline-offset: 3px;
}
.wp-section {
  display: flex;
  flex-direction: column;
  gap: 12px;
}
.wp-section__title {
  margin: 0;
  font-size: 16px;
  font-weight: 700;
}
.wp-checkins {
  display: flex;
  flex-direction: column;
  gap: 8px;
  margin: 0;
  padding: 0;
  list-style: none;
}
.wp-checkins li {
  display: flex;
  flex-wrap: wrap;
  gap: 4px 12px;
  padding-left: 12px;
  border-left: 3px solid var(--gh-line-soft);
  font-size: 14px;
  font-variant-numeric: tabular-nums;
}
.wp-footer {
  display: flex;
  flex-wrap: wrap;
  justify-content: flex-end;
  gap: 8px;
}
.wp-confirm {
  display: flex;
  flex-direction: column;
  gap: 12px;
}
.wp-confirm__text { margin: 0; }
</style>
