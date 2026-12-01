<script setup lang="ts">
import type { GNavGroup, GNavItem } from '~/utils/g-nav'
import {
  useGeeksHackingPortalApiEndpointsAuthWhoAmIEndpoint,
  useGeeksHackingPortalApiEndpointsOrganizersHackathonListEndpoint,
  useGeeksHackingPortalApiEndpointsOrganizersStandaloneWorkshopsListEndpoint,
  useGeeksHackingPortalApiEndpointsParticipantsHackathonGetEndpoint,
} from '@geekshacking/portal-sdk/hooks'
import { CONTACT_EMAIL, SOCIAL_LINKS, SPONSOR_EMAIL } from '~/constants/socials'
import { githubLoginUrl } from '~/utils/login-url'

/**
 * The signed-in portal: one sidebar for everything (Explore, the event you're taking part in,
 * organizer tools, admin) around the current page. Used by /dash/** (via pages/dash.vue) and the
 * participant event pages (/[shortCode]/team, challenges, submission, schedule). Public pages
 * (e.g. /workshops/[slug]) use it too: signed out, the footer offers "Sign in" instead of the profile.
 */
const { data: user, isLoading: userIsLoading } = useGeeksHackingPortalApiEndpointsAuthWhoAmIEndpoint()

const { data: organizerHackathons } = useGeeksHackingPortalApiEndpointsOrganizersHackathonListEndpoint({
  query: { enabled: computed(() => !!user.value?.id) },
})
const { data: organizerWorkshops } = useGeeksHackingPortalApiEndpointsOrganizersStandaloneWorkshopsListEndpoint({
  query: { enabled: computed(() => !!user.value?.id) },
})
const isOrganizer = computed(() =>
  (organizerHackathons.value?.hackathons?.length ?? 0) > 0
  || (organizerWorkshops.value?.standaloneWorkshops?.length ?? 0) > 0,
)

const route = useRoute()
const hackathonId = computed(() => route.params.hackathonId as string | undefined)
const standaloneWorkshopId = computed(() => route.params.standaloneWorkshopId as string | undefined)
const isDashRoute = computed(() => route.path === '/dash' || route.path.startsWith('/dash/'))
// the participant event pages live at /[shortCode]/…, outside /dash
const eventCode = computed(() => (!isDashRoute.value ? hackathonId.value : undefined))

// pages under /dash/[hackathonId] that are a participant's own view, not organizer tools
const isParticipantView = computed(() => route.path.includes('/participant/') || route.path.endsWith('/participant') || route.path.includes('/registration'))

/**
 * The event an organizer is managing on this page, if any: its name comes from the organizer
 * lists already loaded above, so it costs no extra request. `name` is null until they load.
 */
const managedEvent = computed(() => {
  if (standaloneWorkshopId.value) {
    const workshop = organizerWorkshops.value?.standaloneWorkshops?.find(w => w.id === standaloneWorkshopId.value)
    return { kind: 'workshop' as const, base: `/dash/standalone/${standaloneWorkshopId.value}`, name: workshop?.title || null }
  }
  if (isDashRoute.value && hackathonId.value && !isParticipantView.value) {
    const hackathon = organizerHackathons.value?.hackathons?.find(h => h.id === hackathonId.value)
    return { kind: 'hackathon' as const, base: `/dash/${hackathonId.value}`, name: hackathon?.name || null }
  }
  return null
})

// every page header shows the event first: "GeekHack › Stats"
provideGPanelCrumb(computed(() => (managedEvent.value?.name ? { label: managedEvent.value.name, to: managedEvent.value.base } : null)))

function managedEventItems(event: NonNullable<typeof managedEvent.value>): GNavItem[] {
  const base = event.base
  if (event.kind === 'workshop') {
    return [
      { label: 'Check-ins', icon: 'material-symbols:qr-code-2-rounded', to: `${base}/checkin` },
      { label: 'Resources', icon: 'material-symbols:redeem-rounded', to: `${base}/resources` },
      { label: 'Stats', icon: 'material-symbols:pie-chart-rounded', to: `${base}/stats` },
      { label: 'Participants', icon: 'material-symbols:group-rounded', to: `${base}/participants` },
      { label: 'Organizers', icon: 'material-symbols:manage-accounts-rounded', to: `${base}/organizers` },
      { label: 'Data Export', icon: 'material-symbols:download-rounded', to: `${base}/infopack` },
      { label: 'Questions', icon: 'material-symbols:help-rounded', to: `${base}/questions` },
      { label: 'Settings', icon: 'material-symbols:settings-rounded', to: `${base}/settings` },
    ]
  }
  return [
    { label: 'Check-ins', icon: 'material-symbols:qr-code-2-rounded', to: `${base}/checkin` },
    { label: 'Resources', icon: 'material-symbols:redeem-rounded', to: `${base}/resources` },
    { label: 'Stats', icon: 'material-symbols:pie-chart-rounded', to: `${base}/stats` },
    { label: 'Participants', icon: 'material-symbols:group-rounded', to: `${base}/participants` },
    { label: 'Teams', icon: 'material-symbols:group-add-rounded', to: `${base}/teams` },
    {
      label: 'Challenges',
      icon: 'material-symbols:trophy-rounded',
      children: [
        { label: 'Challenges', to: `${base}/challenges` },
        { label: 'Analytics', to: `${base}/challenge-dashboard` },
      ],
    },
    { label: 'Submissions', icon: 'material-symbols:description-rounded', to: `${base}/submissions` },
    { label: 'Judges', icon: 'material-symbols:balance-rounded', to: `${base}/judges` },
    { label: 'Organizers', icon: 'material-symbols:manage-accounts-rounded', to: `${base}/organizers` },
    { label: 'Questions', icon: 'material-symbols:help-rounded', to: `${base}/questions` },
    { label: 'Settings', icon: 'material-symbols:settings-rounded', to: `${base}/settings` },
    { label: 'Data Export', icon: 'material-symbols:download-rounded', to: `${base}/infopack` },
  ]
}

/** The sidebar label of the event page you're on, for the tab title when the page sets none. */
const managedPageLabel = computed(() => {
  if (!managedEvent.value)
    return undefined
  const at = (to?: string) => !!to && (route.path === to || route.path.startsWith(`${to}/`))
  for (const item of managedEventItems(managedEvent.value)) {
    const child = item.children?.find(c => at(c.to))
    if (child)
      return child.label === item.label ? item.label : `${item.label.replace(/s$/, '')} ${child.label.toLowerCase()}`
    if (at(item.to))
      return item.label
  }
  return undefined
})

// browser tab: "Stats · GeekHack · GeeksHacking" on an event's pages, "Explore · GeeksHacking" elsewhere
useHead(() => {
  // read here, not inside titleTemplate, so the title updates when the name loads
  const eventName = managedEvent.value?.name
  return {
    title: managedPageLabel.value,
    titleTemplate: (title?: string) => [title, eventName, 'GeeksHacking'].filter(Boolean).join(' · '),
  }
})

const { data: eventHackathon } = useGeeksHackingPortalApiEndpointsParticipantsHackathonGetEndpoint(
  { path: computed(() => ({ hackathonIdOrShortCode: eventCode.value ?? '' })) },
  { query: { enabled: computed(() => !!eventCode.value) } },
)

const groups = computed<GNavGroup[]>(() => {
  const result: GNavGroup[] = [
    { items: [{ label: 'Explore', icon: 'material-symbols:explore-rounded', exact: true, to: '/dash' }] },
  ]

  if (eventCode.value) {
    const base = `/${eventCode.value}`
    result.push({
      label: eventHackathon.value?.name ?? 'This event',
      items: [
        { label: 'Team', icon: 'material-symbols:groups-rounded', to: `${base}/team` },
        { label: 'Challenges', icon: 'material-symbols:trophy-rounded', to: `${base}/challenges` },
        { label: 'Submission', icon: 'material-symbols:upload-file-rounded', to: `${base}/submission` },
        { label: 'Schedule', icon: 'material-symbols:calendar-month-rounded', to: `${base}/schedule` },
      ],
    })
  }

  if (user.value?.id && isOrganizer.value) {
    const items: GNavItem[] = [
      { label: 'Workspace', icon: 'material-symbols:dashboard-rounded', to: '/dash/manage' },
    ]
    result.push({ label: 'Organizer', items })

    // the event being managed: its own group, named after it
    if (managedEvent.value)
      result.push({ label: managedEvent.value.name ?? 'This event', items: managedEventItems(managedEvent.value) })
  }

  if (user.value?.isRoot) {
    result.push({
      label: 'Admin',
      items: [
        { label: 'My OAuth Apps', icon: 'material-symbols:key-rounded', to: '/dash/oauth-applications' },
        { label: 'All OAuth Apps', icon: 'material-symbols:apps-rounded', to: '/dash/admin/oauth-applications' },
      ],
    })
  }

  return result
})

const contactOpen = ref(false)

const config = useRuntimeConfig()
const loginUrl = computed(() => githubLoginUrl(config.public.api, route.fullPath))
</script>

<template>
  <GShell label="Portal navigation">
    <template #header="{ collapsed }">
      <NuxtLink
        to="/dash"
        class="inline-flex min-w-0 items-center gap-2.5 rounded-gh-sm text-gh-text no-underline focus-visible:outline-3 focus-visible:outline-offset-2 focus-visible:outline-gh-focus"
        :class="{ 'mx-auto': collapsed }"
        :aria-label="collapsed ? 'GeeksHacking Portal home' : undefined"
      >
        <GLogo
          :wordmark="false"
          size="sm"
          decorative
        />
        <!-- "Portal" on its own line so the name never gets cut off next to the mark -->
        <span
          v-if="!collapsed"
          class="flex min-w-0 flex-col font-display text-base leading-[1.15] font-bold whitespace-nowrap"
        >GeeksHacking <span class="font-body text-[11px] font-semibold tracking-gh-label text-gh-muted uppercase">Portal</span></span>
      </NuxtLink>
    </template>

    <template #default="{ collapsed }">
      <GNavList
        :groups="groups"
        :collapsed="collapsed"
        label="Portal pages"
      />
    </template>

    <template #footer="{ collapsed }">
      <div
        class="group/footer flex flex-col gap-1 data-collapsed:items-center"
        :data-collapsed="collapsed || undefined"
      >
        <Skeleton
          v-if="userIsLoading"
          class="h-10 w-full"
        />
        <Button
          v-else-if="!user"
          as-child
          size="sm"
          :aria-label="collapsed ? 'Sign in with GitHub' : undefined"
          class="mb-1"
          :class="{ 'w-full': !collapsed }"
        >
          <NuxtLink :to="loginUrl" external>
            <Icon name="fa6-brands:github" aria-hidden="true" />
            {{ collapsed ? undefined : 'Sign in' }}
          </NuxtLink>
        </Button>
        <NuxtLink
          v-else
          to="/dash/profile"
          class="flex min-h-12 items-center gap-2.5 rounded-gh-sm border-gh border-transparent px-2 py-1 text-gh-text no-underline transition-[background-color] duration-(--gh-dur-fast) ease-gh hover:bg-gh-ghost-hover focus-visible:outline-3 focus-visible:outline-offset-1 focus-visible:outline-gh-focus aria-[current=page]:border-gh-line group-data-collapsed/footer:p-1"
          :aria-current="route.path === '/dash/profile' ? 'page' : undefined"
          :aria-label="collapsed ? `Profile (${user?.gitHubLogin ?? 'you'})` : undefined"
          :title="collapsed ? 'Profile' : undefined"
        >
          <img
            v-if="user?.gitHubLogin"
            :src="`https://github.com/${user.gitHubLogin}.png?size=64`"
            alt=""
            class="size-8 flex-none rounded-full border-gh border-gh-line bg-gh-sunken"
          >
          <Icon
            v-else
            name="material-symbols:person-rounded"
            class="size-8 flex-none rounded-full border-gh border-gh-line bg-gh-sunken"
            aria-hidden="true"
          />
          <span
            v-if="!collapsed"
            class="flex min-w-0 flex-col leading-tight"
          >
            <span class="truncate font-mono text-gh-sm tracking-normal">{{ user?.gitHubLogin ?? 'Profile' }}</span>
            <span class="text-xs text-gh-muted">Profile</span>
          </span>
        </NuxtLink>
        <Button
          variant="ghost"
          size="sm"
          :aria-label="collapsed ? 'Contact us' : undefined"
          class="justify-start group-data-collapsed/footer:justify-center"
          @click="contactOpen = true"
          :class="{ 'w-full': !collapsed }"
        >
          <Icon name="material-symbols:support-agent-rounded" aria-hidden="true" />
          {{ collapsed ? undefined : 'Contact us' }}
        </Button>
        <GThemeSwitch
          :compact="collapsed"
          :class="{ 'w-full': !collapsed }"
        />
      </div>
    </template>

    <template #main>
      <slot />
    </template>
  </GShell>

  <Dialog v-model:open="contactOpen">
    <DialogContent class="max-w-[420px]">
      <DialogHeader>
        <DialogTitle>Contact us</DialogTitle>
        <DialogDescription>We usually reply within a couple of days.</DialogDescription>
      </DialogHeader>
      <div class="flex flex-col gap-5">
        <div class="flex flex-col gap-1">
          <GLabelStrip
            as="h3"
            size="sm"
            label="General enquiries"
          />
          <p class="gh-small text-gh-muted">
            Email
            <a
              class="font-semibold text-gh-text underline decoration-gh-accent decoration-2 underline-offset-3"
              :href="`mailto:${CONTACT_EMAIL}`"
            >{{ CONTACT_EMAIL }}</a>
            or message us on Facebook.
          </p>
        </div>
        <div class="flex flex-col gap-1">
          <GLabelStrip
            as="h3"
            size="sm"
            label="Sponsorships"
          />
          <p class="gh-small text-gh-muted">
            Email
            <a
              class="font-semibold text-gh-text underline decoration-gh-accent decoration-2 underline-offset-3"
              :href="`mailto:${SPONSOR_EMAIL}`"
            >{{ SPONSOR_EMAIL }}</a>.
          </p>
        </div>
        <ul class="flex gap-2">
          <li
            v-for="social in SOCIAL_LINKS"
            :key="social.name"
          >
            <Button
              as-child
              variant="secondary"
              size="icon-sm"
              :aria-label="`${social.name} (opens in a new tab)`"
            >
              <NuxtLink :to="social.url" external target="_blank" rel="noopener noreferrer">
                <Icon v-if="social.icon" :name="social.icon" aria-hidden="true" />
              </NuxtLink>
            </Button>
          </li>
        </ul>
      </div>
    </DialogContent>
  </Dialog>
</template>

