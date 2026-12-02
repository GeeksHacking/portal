<script setup lang="ts">
import {
  useGeeksHackingPortalApiEndpointsParticipantsHackathonGetEndpoint,
  useGeeksHackingPortalApiEndpointsParticipantsHackathonStatusEndpoint,
  useGeeksHackingPortalApiEndpointsParticipantsHackathonTeamsGetMineEndpoint,
} from '@geekshacking/portal-sdk/hooks'
import { computed } from 'vue'

/**
 * The event's Team page: the survival guide, then one of three states (not a participant /
 * no team yet / your team), and once the event has started, the team's challenge pick.
 */
const route = useRoute()
const routeHackathonId = computed(() => (route.params.hackathonId as string) ?? '')
const { data: hackathon } = useGeeksHackingPortalApiEndpointsParticipantsHackathonGetEndpoint({ path: computed(() => ({ hackathonIdOrShortCode: routeHackathonId.value })) })
const hackathonId = computed(() => hackathon.value?.id ?? '')

// Invite links carry ?joinCode=… : prefill the join form with it
const joinCodeParam = computed(() => {
  const code = route.query.joinCode
  return typeof code === 'string' ? code : null
})

const { data: statusData, isLoading: isLoadingStatus } = useGeeksHackingPortalApiEndpointsParticipantsHackathonStatusEndpoint({ path: computed(() => ({ hackathonId: hackathonId.value })) }, { query: { enabled: computed(() => !!hackathonId.value) } })

const { data: teamData, isLoading: isLoadingTeam } = useGeeksHackingPortalApiEndpointsParticipantsHackathonTeamsGetMineEndpoint({ path: computed(() => ({ hackathonId: hackathonId.value })) }, { query: { enabled: computed(() => !!hackathonId.value && !!statusData.value?.isParticipant) } })

const isLoading = computed(() => !hackathonId.value || isLoadingStatus.value || isLoadingTeam.value)
const isParticipant = computed(() => !!statusData.value?.isParticipant)
const hasTeam = computed(() => !!teamData.value?.id)
const survivalGuideUrl = 'https://drive.google.com/file/d/1Bs9V5yBeRH_-jgqPNNvWIKN_dHP6x9AL/view?usp=drive_link'

// The challenge pick only opens once the event has started
const hasHackathonStarted = computed(() => {
  const start = hackathon.value?.eventStartDate
  if (!start)
    return true
  return new Date() >= new Date(start)
})
</script>

<template>
  <section
    class="flex w-full flex-col gap-8"
    aria-label="Team"
  >
    <!-- survival guide -->
    <div class="flex flex-wrap items-center gap-x-4 gap-y-3 rounded-gh-lg border-gh border-gh-line bg-gh-surface px-4 py-3.5">
      <Icon
        name="material-symbols:menu-book-rounded"
        class="size-7 flex-none"
        aria-hidden="true"
      />
      <div class="min-w-0 flex-[1_1_14rem]">
        <p class="m-0 font-bold">
          Participant survival guide
        </p>
        <p class="m-0 text-sm text-gh-muted">
          Event details, reminders and logistics, all in one place.
        </p>
      </div>
      <Button
        as-child
        variant="secondary"
        size="sm"
        aria-label="Open the survival guide (opens in a new tab)"
      >
        <NuxtLink :to="survivalGuideUrl" external target="_blank" rel="noopener noreferrer">
          Open the guide
          <Icon name="material-symbols:open-in-new-rounded" aria-hidden="true" />
        </NuxtLink>
      </Button>
    </div>

    <Empty
      v-if="isLoading"
      role="status"
      aria-live="polite"
    >
      <EmptyHeader>
        <Spinner class="size-6" aria-hidden="true" />
        <EmptyDescription class="font-semibold">
          Loading your team…
        </EmptyDescription>
      </EmptyHeader>
    </Empty>

    <Empty
      v-else-if="!isParticipant"
      class="border-dashed"
    >
      <EmptyHeader>
        <EmptyMedia variant="icon">
          <Icon name="material-symbols:person-off-rounded" aria-hidden="true" />
        </EmptyMedia>
        <EmptyTitle>{{ `You're not taking part in ${hackathon?.name ?? 'this hackathon'}` }}</EmptyTitle>
        <EmptyDescription>Register for the event first. Once you're accepted you can form or join a team here.</EmptyDescription>
      </EmptyHeader>
    </Empty>

    <PortalTeamParticipantWithoutTeam
      v-else-if="!hasTeam"
      :hackathon-id="hackathonId"
      :initial-join-code="joinCodeParam"
    />

    <template v-else>
      <PortalTeamParticipantWithTeam
        :team="teamData!"
        :hackathon-id="hackathonId"
        :short-code="hackathon?.shortCode ?? routeHackathonId"
      />
      <PortalTeamChallengeStatement
        v-if="hasHackathonStarted"
        :team-name="teamData!.name!"
        :team-id="teamData!.id!"
        :hackathon-id="hackathonId"
        :selected-challenge-id="teamData!.challengeId ?? null"
      />
    </template>
  </section>
</template>
