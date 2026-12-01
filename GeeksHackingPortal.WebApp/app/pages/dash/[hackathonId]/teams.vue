<script setup lang="ts">
import type {
  GeeksHackingPortalApiEndpointsOrganizersHackathonParticipantsListParticipantItem,
  GeeksHackingPortalApiEndpointsOrganizersHackathonTeamsListTeamItem,
} from '@geekshacking/portal-sdk'
import type { TabItem } from '~/utils/tabs'
import {
  useGeeksHackingPortalApiEndpointsOrganizersHackathonChallengesListEndpoint,
  useGeeksHackingPortalApiEndpointsOrganizersHackathonParticipantsListEndpoint,
  useGeeksHackingPortalApiEndpointsOrganizersHackathonSubmissionsListEndpoint,
  useGeeksHackingPortalApiEndpointsOrganizersHackathonTeamsListEndpoint,
} from '@geekshacking/portal-sdk/hooks'
import { formatOrganizerDateTime, reviewStateBadge, reviewStateOf } from '~/utils/participant-review'

/**
 * Hackathon teams: search and filter by whether they've picked a challenge; pick a team to see
 * its members (with their review status), challenge and submission in the side panel.
 */
type Team = GeeksHackingPortalApiEndpointsOrganizersHackathonTeamsListTeamItem
type Participant = GeeksHackingPortalApiEndpointsOrganizersHackathonParticipantsListParticipantItem
type FilterStatus = 'all' | 'picked' | 'unpicked' | 'submitted'

const props = withDefaults(defineProps<{
  hackathonId?: string
}>(), {
  hackathonId: '',
})
const route = useRoute()
const hackathonId = computed(() => props.hackathonId || (route.params.hackathonId as string | undefined) || '')
const path = computed(() => ({ hackathonId: hackathonId.value }))

const { data: teamsData, isLoading, error: loadError } = useGeeksHackingPortalApiEndpointsOrganizersHackathonTeamsListEndpoint({ path }, { query: { enabled: computed(() => !!hackathonId.value) } })
const { data: participantsData } = useGeeksHackingPortalApiEndpointsOrganizersHackathonParticipantsListEndpoint({ path })
const { data: challengesData } = useGeeksHackingPortalApiEndpointsOrganizersHackathonChallengesListEndpoint({ path })
const { data: submissionsData } = useGeeksHackingPortalApiEndpointsOrganizersHackathonSubmissionsListEndpoint({ path })

const teams = computed<Team[]>(() => teamsData.value?.teams ?? [])
const challengeTitleById = computed(() => new Map((challengesData.value?.challenges ?? [])
  .filter(c => c.id)
  .map(c => [c.id as string, c.title || 'Untitled challenge'])))
const membersByTeamId = computed(() => {
  const map = new Map<string, Participant[]>()
  for (const participant of participantsData.value?.participants ?? []) {
    if (!participant.teamId)
      continue
    const list = map.get(participant.teamId) ?? []
    list.push(participant)
    map.set(participant.teamId, list)
  }
  return map
})
const submissionByTeamId = computed(() => new Map((submissionsData.value?.submissions ?? [])
  .filter(s => s.teamId)
  .map(s => [s.teamId as string, s])))

function challengeOf(team: Team) {
  return team.challengeId ? (challengeTitleById.value.get(team.challengeId) ?? 'Unknown challenge') : ''
}
function memberLabel(count: number | undefined) {
  const n = count ?? 0
  return n === 1 ? '1 member' : `${n} members`
}

// ---- filters ----
const searchQuery = ref('')
const activeFilter = ref<FilterStatus>('all')
const counts = computed(() => ({
  all: teams.value.length,
  picked: teams.value.filter(t => !!t.challengeId).length,
  unpicked: teams.value.filter(t => !t.challengeId).length,
  submitted: teams.value.filter(t => submissionByTeamId.value.has(t.id ?? '')).length,
}))
const filterTabs = computed<TabItem[]>(() => [
  { value: 'all', label: `All · ${counts.value.all}` },
  { value: 'unpicked', label: `No challenge · ${counts.value.unpicked}` },
  { value: 'picked', label: `Picked a challenge · ${counts.value.picked}` },
  { value: 'submitted', label: `Submitted · ${counts.value.submitted}` },
])
const filterModel = computed({
  get: () => activeFilter.value,
  set: (value: string) => { activeFilter.value = value as FilterStatus },
})

const visibleTeams = computed(() => {
  const query = searchQuery.value.trim().toLowerCase()
  return teams.value
    .filter((team) => {
      if (activeFilter.value === 'picked')
        return !!team.challengeId
      if (activeFilter.value === 'unpicked')
        return !team.challengeId
      if (activeFilter.value === 'submitted')
        return submissionByTeamId.value.has(team.id ?? '')
      return true
    })
    .filter((team) => {
      if (!query)
        return true
      const members = (membersByTeamId.value.get(team.id ?? '') ?? []).map(m => m.name ?? '')
      return [team.name, team.description, challengeOf(team), ...members].join(' ').toLowerCase().includes(query)
    })
    .sort((a, b) => (a.name ?? '').localeCompare(b.name ?? '', undefined, { sensitivity: 'base' }))
})

// ---- selection ----
const selectedId = ref<string | null>(null)
const detailOpen = computed({
  get: () => !!selectedId.value,
  set: (value) => {
    if (!value)
      selectedId.value = null
  },
})
const selected = computed(() => teams.value.find(t => t.id === selectedId.value) ?? null)
const selectedMembers = computed(() => [...(membersByTeamId.value.get(selectedId.value ?? '') ?? [])]
  .sort((a, b) => (a.name ?? '').localeCompare(b.name ?? '')))
const selectedSubmission = computed(() => submissionByTeamId.value.get(selectedId.value ?? ''))

// ?team=<id> (e.g. from a submission) opens that team once the list loads
watch([teams, () => route.query.team], ([items, wanted]) => {
  if (typeof wanted === 'string' && wanted && !selectedId.value && items.some(t => t.id === wanted)) {
    searchQuery.value = ''
    activeFilter.value = 'all'
    selectedId.value = wanted
  }
}, { immediate: true })
</script>

<template>
  <GPanel id="teams">
    <template #header>
      <GPanelHeader title="Teams" />
    </template>

    <template #body>
      <div class="mx-auto flex w-full max-w-352 flex-col gap-4">
        <Alert
          v-if="loadError && !teams.length"
          variant="destructive"
        >
          <Icon name="material-symbols:error-rounded" aria-hidden="true" />
          <AlertTitle>Couldn't load teams</AlertTitle>
          <AlertDescription>{{ getApiErrorMessage(loadError, 'Refresh the page to try again.') }}</AlertDescription>
        </Alert>

        <div class="flex flex-wrap items-center gap-x-3 gap-y-2">
          <Tabs v-model="filterModel" :unmount-on-hide="false">
            <TabsList
              size="sm"
              aria-label="Show teams"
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
              placeholder="Search teams, members, challenges"
              aria-label="Search teams"
            />
            <InputGroupAddon>
              <Icon name="material-symbols:search-rounded" aria-hidden="true" />
            </InputGroupAddon>
          </InputGroup>
        </div>

        <OrganizersListDetail
          v-model:open="detailOpen"
          :label="`Team: ${selected?.name || 'team'}`"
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
              v-else-if="!teams.length && !loadError"
              class="border-dashed"
            >
              <EmptyHeader>
                <EmptyMedia variant="icon">
                  <Icon name="material-symbols:groups-rounded" aria-hidden="true" />
                </EmptyMedia>
                <EmptyTitle>No teams yet</EmptyTitle>
                <EmptyDescription>Participants form teams on their event page. They show up here.</EmptyDescription>
              </EmptyHeader>
            </Empty>
            <Empty
              v-else-if="!visibleTeams.length && teams.length"
              class="border-dashed"
            >
              <EmptyHeader>
                <EmptyMedia variant="icon">
                  <Icon name="material-symbols:search-off-rounded" aria-hidden="true" />
                </EmptyMedia>
                <EmptyTitle>No teams match</EmptyTitle>
                <EmptyDescription>Try another search or filter.</EmptyDescription>
              </EmptyHeader>
              <EmptyContent>
                  <Button
                    variant="secondary"
                    @click="searchQuery = ''; activeFilter = 'all'"
                  >
                    Show all teams
                  </Button>
              </EmptyContent>
            </Empty>
            <ul
              v-else-if="visibleTeams.length"
              class="m-0 list-none overflow-hidden rounded-gh-lg border-gh border-gh-line bg-gh-surface p-0 *:border-gh-t *:border-gh-line-soft *:first:border-t-0 lg:max-h-[calc(100dvh-8.5rem)] lg:overflow-y-auto"
              :aria-label="`${visibleTeams.length} teams`"
            >
              <li
                v-for="team in visibleTeams"
                :key="team.id"
              >
                <button
                  type="button"
                  class="flex min-h-[68px] w-full cursor-pointer items-center justify-between gap-3 border-0 border-l-4 border-transparent bg-transparent px-4 py-2.5 text-left text-inherit transition-[background-color] duration-(--gh-dur-fast) ease-gh hover:bg-gh-ghost-hover focus-visible:outline-2 focus-visible:-outline-offset-2 focus-visible:outline-gh-focus aria-[current=true]:border-l-gh-highlight-edge aria-[current=true]:bg-gh-highlight aria-[current=true]:text-gh-highlight-ink"
                  :aria-current="team.id === selectedId ? 'true' : undefined"
                  @click="selectedId = team.id ?? null"
                >
                  <span class="flex min-w-0 flex-col gap-0.5">
                    <span class="font-bold wrap-anywhere">{{ team.name || 'Unnamed team' }}</span>
                    <span class="text-sm wrap-anywhere text-gh-muted in-aria-[current=true]:text-inherit">
                      {{ memberLabel(team.memberCount) }} · {{ challengeOf(team) || 'No challenge yet' }}
                    </span>
                  </span>
                  <Badge
                    v-if="submissionByTeamId.has(team.id ?? '')"
                    variant="success"
                    size="sm"
                  >
                    <Icon name="material-symbols:check-circle-rounded" aria-hidden="true" />
                    Submitted
                  </Badge>
                </button>
              </li>
            </ul>
          </template>

          <template #detail="{ close }">
            <OrganizersDetailPane
              v-if="selected"
              :title="selected.name || 'Unnamed team'"
              close-label="Close team"
              @close="close"
            >
              <template #meta>
                <Badge>{{ memberLabel(selected.memberCount) }}</Badge>
                <Badge
                  v-if="selectedSubmission"
                  variant="success"
                >
                  <Icon name="material-symbols:check-circle-rounded" aria-hidden="true" />
                  Submitted
                </Badge>
              </template>

              <p
                v-if="selected.description"
                class="m-0 whitespace-pre-line wrap-anywhere"
              >
                {{ selected.description }}
              </p>

              <dl class="m-0 grid grid-cols-[repeat(auto-fit,minmax(12rem,1fr))] gap-x-6 gap-y-3 [&_dd]:mt-0.5 [&_dd]:mb-0 [&_dd]:wrap-anywhere [&_dt]:text-xs [&_dt]:font-bold [&_dt]:tracking-gh-caps [&_dt]:text-gh-muted [&_dt]:uppercase">
                <div>
                  <dt>Challenge</dt>
                  <dd>{{ challengeOf(selected) || 'Not picked yet' }}</dd>
                </div>
                <div>
                  <dt>Formed</dt>
                  <dd>{{ formatOrganizerDateTime(selected.createdAt) }}</dd>
                </div>
              </dl>

              <section
                class="flex flex-col gap-3"
                aria-labelledby="tm-members"
              >
                <h3
                  id="tm-members"
                  class="m-0 text-base font-bold"
                >
                  Members
                </h3>
                <ul
                  v-if="selectedMembers.length"
                  class="m-0 flex list-none flex-col p-0 *:flex *:flex-wrap *:items-center *:justify-between *:gap-2 *:border-gh-t *:border-gh-line-soft *:py-2.5 *:first:border-t-0 *:first:pt-0"
                >
                  <li
                    v-for="member in selectedMembers"
                    :key="member.id"
                  >
                    <NuxtLink
                      :to="{ path: `/dash/${hackathonId}/participants`, query: { participant: member.id } }"
                      class="font-semibold text-inherit underline underline-offset-3 focus-visible:rounded-[2px] focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-gh-focus"
                    >
                      {{ member.name || 'Unnamed participant' }}
                    </NuxtLink>
                    <Badge
                      :variant="badgeVariant(reviewStateBadge[reviewStateOf(member)].tone, reviewStateOf(member) === 'pending' ? 'solid' : 'soft')"
                      size="sm"
                    >
                      {{ reviewStateBadge[reviewStateOf(member)].label }}
                    </Badge>
                  </li>
                </ul>
                <p
                  v-else
                  class="m-0 text-gh-muted"
                >
                  No members found.
                </p>
              </section>

              <section
                class="flex flex-col gap-3"
                aria-labelledby="tm-submission"
              >
                <h3
                  id="tm-submission"
                  class="m-0 text-base font-bold"
                >
                  Submission
                </h3>
                <div
                  v-if="selectedSubmission"
                  class="flex flex-col gap-0.5"
                >
                  <NuxtLink
                    :to="{ path: `/dash/${hackathonId}/submissions`, query: { submission: selectedSubmission.id } }"
                    class="font-semibold text-inherit underline underline-offset-3 focus-visible:rounded-[2px] focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-gh-focus text-[17px]"
                  >
                    {{ selectedSubmission.title || 'Untitled project' }}
                  </NuxtLink>
                  <span class="m-0 text-gh-muted">Submitted {{ formatOrganizerDateTime(selectedSubmission.submittedAt) }}</span>
                </div>
                <p
                  v-else
                  class="m-0 text-gh-muted"
                >
                  Not submitted yet.
                </p>
              </section>
            </OrganizersDetailPane>
          </template>

          <template #placeholder>
            <Empty>
              <EmptyHeader>
                <EmptyMedia variant="icon">
                  <Icon name="material-symbols:groups-rounded" aria-hidden="true" />
                </EmptyMedia>
                <EmptyTitle>Pick a team</EmptyTitle>
                <EmptyDescription>Its members, challenge and submission show here.</EmptyDescription>
              </EmptyHeader>
            </Empty>
          </template>
        </OrganizersListDetail>
      </div>
    </template>
  </GPanel>
</template>

