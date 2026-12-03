<script setup lang="ts">
import {
  useGeeksHackingPortalApiEndpointsAuthWhoAmIEndpoint,
  useGeeksHackingPortalApiEndpointsOrganizersHackathonOrganizersListEndpoint,
  useGeeksHackingPortalApiEndpointsParticipantsHackathonChallengesListEndpoint,
  useGeeksHackingPortalApiEndpointsParticipantsHackathonGetEndpoint,
} from '@geekshacking/portal-sdk/hooks'
import { useLocalStorage } from '@vueuse/core'

/**
 * Live challenge dashboard, for a big screen at the venue: how many teams picked each challenge,
 * refreshed every 10 seconds. Organisers only.
 *
 * - The board is dark by default (projectors and darkened rooms), switchable to light; the choice
 *   is remembered per browser and is separate from the portal's own theme.
 * - Each challenge: its name (readable from the back of the room), team count, share of all teams
 *   as a bar, and a sparkline of the count since the page was opened (kept in memory only).
 * - When a challenge gains teams, a notice slides in for a few seconds (also announced to screen
 *   readers). "Full screen" shows just the board.
 */
const route = useRoute()
const hackathonIdOrShortCode = computed(() => (route.params.hackathonId as string | undefined) ?? '')

const { data: hackathon, isLoading: isLoadingHackathon } = useGeeksHackingPortalApiEndpointsParticipantsHackathonGetEndpoint({ path: computed(() => ({ hackathonIdOrShortCode: hackathonIdOrShortCode.value })) }, { query: { enabled: computed(() => !!hackathonIdOrShortCode.value) } })
const hackathonId = computed(() => hackathon.value?.id ?? '')

const { data: user, isLoading: isLoadingUser } = useGeeksHackingPortalApiEndpointsAuthWhoAmIEndpoint()
const { data: organizersData, isLoading: isLoadingOrganizers } = useGeeksHackingPortalApiEndpointsOrganizersHackathonOrganizersListEndpoint({ path: computed(() => ({ hackathonId: hackathonId.value })) }, { query: { enabled: computed(() => !!hackathonId.value) } })

const isOrganizer = computed(() => {
  if (!user.value?.id)
    return false
  if (user.value.isRoot)
    return true
  return organizersData.value?.organizers?.some(org => org.userId === user.value?.id) ?? false
})
const isCheckingAccess = computed(() => isLoadingHackathon.value || isLoadingUser.value || (!!hackathonId.value && isLoadingOrganizers.value))

watch([isOrganizer, isCheckingAccess], ([organizer, checking]) => {
  if (!checking && !organizer)
    navigateTo(`/dash/${hackathonIdOrShortCode.value}`)
})

// the layout adds the event's name: "Challenge dashboard · GeekHack · GeeksHacking"
useHead({ title: 'Challenge dashboard' })

const REFRESH_MS = 10_000
const { data: challengesData, dataUpdatedAt, isLoading: isLoadingChallenges, error: challengesError } = useGeeksHackingPortalApiEndpointsParticipantsHackathonChallengesListEndpoint({ path: computed(() => ({ hackathonId: hackathonId.value })) }, {
  query: {
    enabled: computed(() => !!hackathonId.value && isOrganizer.value),
    refetchInterval: REFRESH_MS,
  },
})

const challenges = computed(() => challengesData.value?.challenges ?? [])
// most teams first; ties by name so equal tiles don't swap places on every refresh
const sortedChallenges = computed(() =>
  [...challenges.value].sort((a, b) => (b.teamCount ?? 0) - (a.teamCount ?? 0)
    || (a.title ?? '').localeCompare(b.title ?? '')),
)
const totalTeams = computed(() => challenges.value.reduce((sum, c) => sum + (c.teamCount ?? 0), 0))
const maxTeams = computed(() => Math.max(0, ...challenges.value.map(c => c.teamCount ?? 0)))

const columns = computed(() => {
  const n = sortedChallenges.value.length
  if (n <= 2)
    return Math.max(n, 1)
  if (n <= 4)
    return 2
  if (n <= 9)
    return 3
  return 4
})

function share(count: number | undefined) {
  return totalTeams.value ? Math.round(((count ?? 0) / totalTeams.value) * 100) : 0
}

const updatedLabel = computed(() => dataUpdatedAt.value
  ? new Intl.DateTimeFormat(undefined, { hour: 'numeric', minute: '2-digit', second: '2-digit' }).format(new Date(dataUpdatedAt.value))
  : '')

// ---- board theme + full screen ------------------------------------------------------------------
const boardTheme = useLocalStorage<'dark' | 'light'>('challenge-dashboard-theme', 'dark')
function toggleBoardTheme() {
  boardTheme.value = boardTheme.value === 'dark' ? 'light' : 'dark'
}
const board = ref<HTMLElement | null>(null)
const isFullscreen = ref(false)
const canFullscreen = ref(false)

function syncFullscreen() {
  isFullscreen.value = !!document.fullscreenElement
}

async function toggleFullscreen() {
  try {
    if (document.fullscreenElement)
      await document.exitFullscreen()
    else
      await (board.value ?? document.documentElement).requestFullscreen()
  }
  catch (error) {
    console.error('Failed to toggle full screen', error)
    syncFullscreen()
  }
}

onMounted(() => {
  canFullscreen.value = !!document.fullscreenEnabled
  document.addEventListener('fullscreenchange', syncFullscreen)
})
onBeforeUnmount(() => {
  document.removeEventListener('fullscreenchange', syncFullscreen)
})

// ---- history (sparklines) and "new teams" notices -----------------------------------------------
const MAX_HISTORY = 30
const history = ref(new Map<string, { at: number, count: number }[]>())
const previous = new Map<string, number>()

interface Notice { id: number, title: string, delta: number, count: number }
const notices = ref<Notice[]>([])
let noticeId = 0

watch(dataUpdatedAt, () => {
  const now = Date.now()
  for (const challenge of challenges.value) {
    if (!challenge.id)
      continue
    const count = challenge.teamCount ?? 0
    const points = history.value.get(challenge.id) ?? []
    points.push({ at: now, count })
    if (points.length > MAX_HISTORY)
      points.splice(0, points.length - MAX_HISTORY)
    history.value.set(challenge.id, points)

    const before = previous.get(challenge.id)
    if (before !== undefined && count > before) {
      const notice = { id: noticeId++, title: challenge.title ?? 'A challenge', delta: count - before, count }
      notices.value.push(notice)
      setTimeout(() => {
        notices.value = notices.value.filter(n => n.id !== notice.id)
      }, 6000)
    }
    previous.set(challenge.id, count)
  }
})

// 200×48 viewBox, anchored at zero so a flat line near the bottom means "few teams"
const SPARK_W = 200
const SPARK_H = 48
const SPARK_PAD = 3

function sparkPoints(challengeId: string | undefined) {
  const points = history.value.get(challengeId ?? '') ?? []
  if (points.length < 2)
    return null
  const first = points[0]!.at
  const span = (points.at(-1)!.at - first) || 1
  const top = Math.max(1, ...points.map(p => p.count))
  return points.map(p => ({
    x: SPARK_PAD + ((p.at - first) / span) * (SPARK_W - SPARK_PAD * 2),
    y: SPARK_H - SPARK_PAD - (p.count / top) * (SPARK_H - SPARK_PAD * 2),
  }))
}

function sparkLine(challengeId: string | undefined) {
  const pts = sparkPoints(challengeId)
  return pts ? `M ${pts.map(p => `${p.x.toFixed(1)},${p.y.toFixed(1)}`).join(' L ')}` : ''
}

function sparkArea(challengeId: string | undefined) {
  const pts = sparkPoints(challengeId)
  if (!pts)
    return ''
  const base = SPARK_H - SPARK_PAD
  return `${sparkLine(challengeId)} L ${pts.at(-1)!.x.toFixed(1)},${base} L ${pts[0]!.x.toFixed(1)},${base} Z`
}

function sparkSummary(challengeId: string | undefined) {
  const points = history.value.get(challengeId ?? '') ?? []
  if (points.length < 2)
    return ''
  const change = points.at(-1)!.count - points[0]!.count
  const since = new Intl.DateTimeFormat(undefined, { hour: 'numeric', minute: '2-digit' }).format(new Date(points[0]!.at))
  return change === 0
    ? `No change since ${since}`
    : `${change > 0 ? '+' : ''}${change} since ${since}`
}
</script>

<template>
  <GPanel id="challenge-dashboard">
    <template #header>
      <GPanelHeader
        title="Challenge dashboard"
        as="h1"
      >
        <template #right>
          <div class="flex items-center gap-1">
            <span class="hidden sm:contents">
              <Button
                variant="ghost"
                size="sm"
                @click="toggleBoardTheme"
              >
                <Icon :name="boardTheme === 'dark' ? 'material-symbols:light-mode-rounded' : 'material-symbols:dark-mode-rounded'" aria-hidden="true" />
                {{ boardTheme === 'dark' ? 'Light board' : 'Dark board' }}
              </Button>
              <!-- full screen is for the venue screen, not phones -->
              <Button
                v-if="canFullscreen"
                variant="secondary"
                size="sm"
                @click="toggleFullscreen"
              >
                <Icon name="material-symbols:fullscreen-rounded" aria-hidden="true" />
                Full screen
              </Button>
            </span>
            <span class="contents sm:hidden">
              <Button
                variant="ghost"
                size="icon-sm"
                :aria-label="boardTheme === 'dark' ? 'Light board' : 'Dark board'"
                @click="toggleBoardTheme"
              >
                <Icon :name="boardTheme === 'dark' ? 'material-symbols:light-mode-rounded' : 'material-symbols:dark-mode-rounded'" aria-hidden="true" />
              </Button>
            </span>
          </div>
        </template>
      </GPanelHeader>
    </template>

    <template #body>
      <!-- the board carries its own theme (data-gh-theme), so the gh tokens inside follow it -->
      <div
        ref="board"
        class="relative flex min-h-full flex-col gap-[clamp(16px,2.5vw,32px)] rounded-gh-lg border-gh border-gh-line bg-gh-bg p-[clamp(16px,3vw,40px)] text-gh-text [&:fullscreen]:overflow-auto [&:fullscreen]:rounded-none [&:fullscreen]:border-0"
        :data-gh-theme="boardTheme"
      >
        <!-- heading row -->
        <header class="flex flex-wrap items-end justify-between gap-x-8 gap-y-3">
          <div class="flex min-w-0 flex-col gap-1">
            <p
              v-if="hackathon?.name"
              class="m-0 text-[clamp(14px,1.4vw,20px)] font-bold tracking-gh-caps text-gh-muted uppercase"
            >
              {{ hackathon.name }}
            </p>
            <h2 class="m-0 font-display text-[clamp(32px,5vw,72px)] leading-none font-bold">
              Challenge picks
            </h2>
          </div>
          <div class="flex flex-wrap items-center gap-x-6 gap-y-2">
            <p class="m-0 text-[clamp(16px,1.6vw,22px)] text-gh-muted">
              <span class="mr-1 font-display text-[1.6em] font-bold text-gh-text tabular-nums">{{ totalTeams }}</span>
              {{ totalTeams === 1 ? 'team has' : 'teams have' }} picked
            </p>
            <p class="m-0 inline-flex items-center gap-2 text-sm font-bold text-gh-muted tabular-nums">
              <span
                class="size-2.5 animate-[gh-pulse_2s_ease-in-out_infinite] rounded-full bg-gh-ok motion-reduce:animate-none"
                aria-hidden="true"
              />
              Live{{ updatedLabel ? ` · ${updatedLabel}` : '' }}
            </p>
            <Button
              v-if="isFullscreen"
              variant="ghost"
              size="sm"
              @click="toggleFullscreen"
            >
              <Icon name="material-symbols:fullscreen-exit-rounded" aria-hidden="true" />
              Exit full screen
            </Button>
          </div>
        </header>

        <Empty
          v-if="isCheckingAccess || isLoadingChallenges"
          role="status"
          aria-live="polite"
        >
          <EmptyHeader>
            <Spinner class="size-6" aria-hidden="true" />
            <EmptyDescription class="font-semibold">
              Loading the dashboard…
            </EmptyDescription>
          </EmptyHeader>
        </Empty>
        <Alert
          v-else-if="challengesError && !challenges.length"
          variant="destructive"
        >
          <Icon name="material-symbols:error-rounded" aria-hidden="true" />
          <AlertTitle>Couldn't load challenges</AlertTitle>
          <AlertDescription>{{ getApiErrorMessage(challengesError, 'It will try again in a few seconds.') }}</AlertDescription>
        </Alert>
        <Empty
          v-else-if="!challenges.length"
          class="border-dashed"
        >
          <EmptyHeader>
            <EmptyMedia variant="icon">
              <Icon name="material-symbols:flag-rounded" aria-hidden="true" />
            </EmptyMedia>
            <EmptyTitle>No challenges yet</EmptyTitle>
            <EmptyDescription>Challenges show up here once they're published.</EmptyDescription>
          </EmptyHeader>
        </Empty>

        <!-- one tile per challenge -->
        <ol
          v-else
          class="m-0 grid flex-[1_1_auto] auto-rows-[minmax(0,1fr)] list-none gap-[clamp(12px,1.6vw,24px)] p-0 max-md:grid-cols-1!"
          :style="{ gridTemplateColumns: `repeat(${columns}, minmax(0, 1fr))` }"
        >
          <!-- the most-picked challenge (or challenges, on a tie) gets a yellow edge -->
          <li
            v-for="challenge in sortedChallenges"
            :key="challenge.id"
            class="flex min-w-0 flex-col gap-[clamp(8px,1.2vw,16px)] rounded-gh-lg border-gh bg-gh-surface p-[clamp(16px,2vw,28px)]"
            :class="maxTeams > 0 && (challenge.teamCount ?? 0) === maxTeams ? 'border-gh-accent shadow-[inset_0_6px_0_var(--gh-accent)]' : 'border-gh-line'"
          >
            <div class="flex min-w-0 flex-col gap-0.5">
              <h3 class="m-0 font-display text-[clamp(20px,2vw,32px)] leading-[1.15] font-bold wrap-anywhere">
                {{ challenge.title }}
              </h3>
              <p
                v-if="challenge.sponsor"
                class="m-0 text-[clamp(13px,1vw,16px)] text-gh-muted"
              >
                {{ challenge.sponsor }}
              </p>
            </div>

            <p class="mt-auto mb-0 flex items-baseline gap-2.5">
              <span class="font-display text-[clamp(56px,7vw,120px)] leading-[0.9] font-bold tabular-nums">{{ challenge.teamCount ?? 0 }}</span>
              <span class="text-[clamp(16px,1.4vw,22px)] font-semibold text-gh-muted">{{ (challenge.teamCount ?? 0) === 1 ? 'team' : 'teams' }}</span>
            </p>

            <!-- share of all teams -->
            <div
              class="flex items-center gap-3"
              role="img"
              :aria-label="`${share(challenge.teamCount)}% of all teams`"
            >
              <div class="h-2.5 flex-[1_1_auto] overflow-hidden rounded-full bg-gh-viz-track">
                <div
                  class="h-full rounded-full bg-gh-viz-1 transition-[width] duration-600 ease-gh motion-reduce:transition-none"
                  :style="{ width: `${share(challenge.teamCount)}%` }"
                />
              </div>
              <span class="min-w-[3.5ch] text-right text-[clamp(14px,1.2vw,18px)] font-bold tabular-nums">{{ share(challenge.teamCount) }}%</span>
            </div>

            <!-- count since the page opened -->
            <div class="flex flex-col gap-1">
              <svg
                v-if="sparkLine(challenge.id)"
                :viewBox="`0 0 ${SPARK_W} ${SPARK_H}`"
                preserveAspectRatio="none"
                class="h-[clamp(32px,4vw,56px)] w-full"
                role="img"
                :aria-label="sparkSummary(challenge.id)"
              >
                <title>{{ sparkSummary(challenge.id) }}</title>
                <path
                  :d="sparkArea(challenge.id)"
                  class="fill-gh-viz-1 opacity-[0.06]"
                />
                <path
                  :d="sparkLine(challenge.id)"
                  class="fill-none stroke-gh-viz-1 stroke-2 [stroke-linecap:round] [stroke-linejoin:round]"
                  vector-effect="non-scaling-stroke"
                />
              </svg>
              <div
                v-else
                class="h-[clamp(32px,4vw,56px)] w-full border-b-2 border-dashed border-gh-viz-track"
              />
              <p class="m-0 text-gh-sm text-gh-muted">
                {{ sparkSummary(challenge.id) || 'Trend appears after the next update' }}
              </p>
            </div>
          </li>
        </ol>

        <!-- "new teams" notices: inside the board, so they show in full screen too -->
        <div
          class="pointer-events-none fixed right-6 bottom-6 z-50 flex w-[min(22rem,calc(100%-48px))] flex-col gap-2"
          aria-live="polite"
        >
          <TransitionGroup
            enter-active-class="transition-[transform,opacity] duration-300 ease-[ease] motion-reduce:transition-opacity motion-reduce:duration-150 motion-reduce:ease-linear"
            leave-active-class="transition-[transform,opacity] duration-300 ease-[ease] motion-reduce:transition-opacity motion-reduce:duration-150 motion-reduce:ease-linear"
            enter-from-class="translate-x-[110%] opacity-0 motion-reduce:translate-x-0"
            leave-to-class="translate-x-[110%] opacity-0 motion-reduce:translate-x-0"
          >
            <div
              v-for="notice in notices"
              :key="notice.id"
              class="flex items-start gap-3 rounded-gh-lg border-gh border-gh-on-accent bg-gh-accent px-4 py-3.5 text-gh-on-accent shadow-gh-md"
            >
              <Icon
                name="material-symbols:celebration-rounded"
                class="size-6 flex-none"
                aria-hidden="true"
              />
              <div class="min-w-0">
                <p class="m-0 font-bold wrap-anywhere">
                  {{ notice.title }}
                </p>
                <p class="mt-0.5 mb-0 text-sm">
                  +{{ notice.delta }} {{ notice.delta === 1 ? 'team' : 'teams' }} · now {{ notice.count }}
                </p>
              </div>
            </div>
          </TransitionGroup>
        </div>
      </div>
    </template>
  </GPanel>
</template>
