<script setup lang="ts">
import {
  geeksHackingPortalApiEndpointsParticipantsHackathonChallengesGetEndpointQueryOptions,
  useGeeksHackingPortalApiEndpointsParticipantsHackathonChallengesListEndpoint,
  useGeeksHackingPortalApiEndpointsParticipantsHackathonGetEndpoint,
} from '@geekshacking/portal-sdk/hooks'
import { useQueries } from '@tanstack/vue-query'
import { useLocalStorage, useMediaQuery } from '@vueuse/core'
import { TabsContent, TabsList, TabsRoot, TabsTrigger } from 'reka-ui'
import { computed, nextTick, watch } from 'vue'

/**
 * Challenge statements: a list of challenges (sponsor, title, how many teams picked it)
 * and the selected one's full statement. Tabs underneath, so arrow keys move through the list.
 * Below 1024px the list is a horizontal row above the statement.
 */
const route = useRoute()
const routeHackathonId = computed(() => (route.params.hackathonId as string) ?? '')
const { data: hackathon } = useGeeksHackingPortalApiEndpointsParticipantsHackathonGetEndpoint({ path: computed(() => ({ hackathonIdOrShortCode: routeHackathonId.value })) })
const hackathonId = computed(() => hackathon.value?.id ?? '')

// Team counts move while teams pick challenges, so refresh every 30s
const { data: challengesData, isLoading, error } = useGeeksHackingPortalApiEndpointsParticipantsHackathonChallengesListEndpoint(
  { path: computed(() => ({ hackathonId: hackathonId.value })) },
  { query: { enabled: computed(() => !!hackathonId.value), refetchInterval: 30_000 } },
)
const challenges = computed(() => [...(challengesData.value?.challenges ?? [])].reverse())

// Prefetch every challenge's details so switching is instant
const detailsQueries = useQueries({
  queries: computed(() =>
    challenges.value.map(challenge =>
      geeksHackingPortalApiEndpointsParticipantsHackathonChallengesGetEndpointQueryOptions({ path: { hackathonId: hackathonId.value, challengeId: challenge.id ?? '' } }),
    ),
  ),
})

// Remember the last challenge viewed
const selectedId = useLocalStorage<string>('challenge-selected-id', '')
watch(challenges, (list) => {
  if (list.length && !list.some(c => c.id === selectedId.value))
    selectedId.value = list[0]?.id ?? ''
}, { immediate: true })

function descriptionOf(index: number) {
  return detailsQueries.value[index]?.data?.description ?? challenges.value[index]?.description ?? ''
}

const sponsorLogos: Record<string, string> = {
  'GovTech': '/logos/govtech-colored-logo.png',
  'Ahrefs': '/logos/ahrefs-colored-logo.svg',
  'Interledger': '/logos/Interledger-Foundation.png',
  'SP Group': '/logos/SP_Group_Full_Colour_Logo_Horizontal_RGB.png',
}

function teamLabel(count: number | undefined) {
  const n = count ?? 0
  return n === 1 ? '1 team' : `${n} teams`
}

const isWide = useMediaQuery('(min-width: 1024px)')

// keep the selected challenge visible in the scrolling row on small screens
watch([selectedId, () => challenges.value.length], async () => {
  await nextTick()
  document.querySelector<HTMLElement>('.challenges__tab[data-state=active]')?.scrollIntoView({ block: 'nearest', inline: 'nearest' })
}, { immediate: true })
</script>

<template>
  <section
    class="w-full"
    aria-label="Challenge statements"
  >
    <Empty
      v-if="isLoading || !hackathonId"
      role="status"
      aria-live="polite"
    >
      <EmptyHeader>
        <Spinner class="size-6" aria-hidden="true" />
        <EmptyDescription class="font-semibold">
          Loading challenges…
        </EmptyDescription>
      </EmptyHeader>
    </Empty>

    <Alert
      v-else-if="error"
      variant="destructive"
    >
      <Icon name="material-symbols:error-rounded" aria-hidden="true" />
      <AlertTitle>We couldn't load the challenges</AlertTitle>
      <AlertDescription>Refresh the page to try again.</AlertDescription>
    </Alert>

    <Empty
      v-else-if="challenges.length === 0"
      class="border-dashed"
    >
      <EmptyHeader>
        <EmptyMedia variant="icon">
          <Icon name="material-symbols:flag-rounded" aria-hidden="true" />
        </EmptyMedia>
        <EmptyTitle>Challenge statements aren't out yet</EmptyTitle>
        <EmptyDescription>They'll appear here once the organisers release them. Check back closer to the event.</EmptyDescription>
      </EmptyHeader>
    </Empty>

    <TabsRoot
      v-else
      v-model="selectedId"
      :orientation="isWide ? 'vertical' : 'horizontal'"
      activation-mode="automatic"
      class="flex flex-col gap-6 lg:grid lg:grid-cols-[minmax(260px,340px)_1fr] lg:items-start lg:gap-8"
    >
      <div class="flex min-w-0 flex-col gap-3 lg:sticky lg:top-0">
        <p class="m-0 text-gh-sm text-gh-muted">
          {{ challenges.length }} challenge statements. Team counts update every 30 seconds.
        </p>
        <!-- a scrolling row of cards on small screens, a column on wide ones -->
        <TabsList
          variant="custom"
          class="-mx-4 flex snap-x snap-mandatory scroll-px-4 gap-2.5 overflow-x-auto px-4 pt-1 pb-2 lg:m-0 lg:flex-col lg:overflow-visible lg:p-0"
          aria-label="Challenges"
        >
          <TabsTrigger
            v-for="challenge in challenges"
            :key="challenge.id!"
            :value="challenge.id!"
            class="group flex flex-[0_0_min(260px,78%)] snap-start flex-col items-start gap-1.5 rounded-gh border-gh border-gh-line bg-gh-surface px-4 py-3.5 text-left font-normal text-gh-text transition-[background-color] duration-(--gh-dur-fast) ease-gh not-data-[state=active]:hover:bg-gh-ghost-hover focus-visible:outline-3 focus-visible:outline-offset-2 focus-visible:outline-gh-focus data-[state=active]:border-gh-ink data-[state=active]:bg-gh-accent data-[state=active]:text-gh-on-accent lg:flex-none"
          >
            <span
              v-if="challenge.sponsor"
              class="text-[11px] font-bold tracking-gh-caps text-gh-muted uppercase group-data-[state=active]:text-gh-on-accent"
            >{{ challenge.sponsor }}</span>
            <span class="font-display text-base leading-[1.25] font-bold">{{ challenge.title }}</span>
            <span class="inline-flex items-center gap-1 text-gh-sm font-semibold text-gh-muted group-data-[state=active]:text-gh-on-accent">
              <Icon
                name="material-symbols:groups-rounded"
                aria-hidden="true"
              />
              {{ teamLabel(challenge.teamCount) }}
            </span>
          </TabsTrigger>
        </TabsList>
      </div>

      <TabsContent
        v-for="(challenge, index) in challenges"
        :key="challenge.id!"
        :value="challenge.id!"
        class="flex min-w-0 flex-col gap-6 rounded-gh-lg border-gh border-gh-line bg-gh-surface p-6 focus-visible:rounded-gh-lg focus-visible:outline-3 focus-visible:outline-offset-2 focus-visible:outline-gh-focus"
      >
        <div class="flex flex-wrap items-start justify-between gap-4 border-gh-b border-gh-line-soft pb-5">
          <div class="flex min-w-0 flex-col items-start gap-2">
            <GLabelStrip
              :label="`Challenge ${index + 1} of ${challenges.length}`"
              size="sm"
            />
            <h2 class="m-0 font-display text-[clamp(24px,3vw,32px)] leading-[1.15] font-bold">
              {{ challenge.title }}
            </h2>
            <p
              v-if="challenge.sponsor"
              class="m-0 text-sm font-semibold text-gh-muted"
            >
              Set by {{ challenge.sponsor }} · {{ teamLabel(challenge.teamCount) }}
            </p>
          </div>
          <!-- logos are full colour: always on white -->
          <div
            v-if="challenge.sponsor && sponsorLogos[challenge.sponsor]"
            class="grid h-20 w-40 flex-none place-items-center rounded-gh border-gh border-gh-line-soft bg-white px-3.5 py-2.5 [&_img]:max-h-full [&_img]:max-w-full [&_img]:object-contain"
          >
            <img
              :src="sponsorLogos[challenge.sponsor]"
              :alt="challenge.sponsor"
            >
          </div>
        </div>

        <div class="flex flex-col gap-2">
          <h3 class="m-0 text-xs font-bold tracking-gh-caps text-gh-muted uppercase">
            Challenge statement
          </h3>
          <p class="m-0 max-w-[70ch] text-base leading-[1.65] whitespace-pre-line">
            {{ descriptionOf(index) || 'The full statement will be posted soon.' }}
          </p>
        </div>

        <!-- the stored criteria is a rule the API checks on submit; only describe the ones we can put into words -->
        <div
          v-if="describeChallengeRule(challenge.selectionCriteriaStmt, true)"
          class="flex flex-col gap-2"
        >
          <h3 class="m-0 text-xs font-bold tracking-gh-caps text-gh-muted uppercase">
            Who can pick it
          </h3>
          <p class="m-0 max-w-[70ch] text-base leading-[1.65] whitespace-pre-line">
            {{ describeChallengeRule(challenge.selectionCriteriaStmt, true) }}
          </p>
        </div>
      </TabsContent>
    </TabsRoot>
  </section>
</template>
