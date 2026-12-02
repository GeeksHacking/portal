<script setup lang="ts">
import {
  geeksHackingPortalApiEndpointsParticipantsStandaloneWorkshopsRegistrationSubmissionsListEndpointQueryKey,
  geeksHackingPortalApiEndpointsParticipantsStandaloneWorkshopsStatusEndpointQueryKey,
  useGeeksHackingPortalApiEndpointsAuthWhoAmIEndpoint,
  useGeeksHackingPortalApiEndpointsParticipantsStandaloneWorkshopsGetEndpoint,
  useGeeksHackingPortalApiEndpointsParticipantsStandaloneWorkshopsRegistrationQuestionsListEndpoint,
  useGeeksHackingPortalApiEndpointsParticipantsStandaloneWorkshopsRegistrationSubmissionsListEndpoint,
  useGeeksHackingPortalApiEndpointsParticipantsStandaloneWorkshopsStatusEndpoint,
  useGeeksHackingPortalApiEndpointsParticipantsStandaloneWorkshopsWithdrawEndpoint,
} from '@geekshacking/portal-sdk/hooks'
import { useQueryClient } from '@tanstack/vue-query'
import { toast } from 'vue-sonner'
import { githubLoginUrl } from '~/utils/login-url'

/**
 * "Your registration" for a workshop, inside the portal shell: confirmation, when and where,
 * add-to-calendar, the saved answers and a way to withdraw. Only for people who finished
 * registering; everyone else is sent to the workshop page (or to sign in).
 */
definePageMeta({
  auth: false,
  layout: 'portal',
})

const route = useRoute()
const queryClient = useQueryClient()
const config = useRuntimeConfig()

const slug = computed(() => (route.params.slug as string | undefined) ?? '')
const registrationPath = computed(() => `/workshops/${slug.value}`)
const loginUrl = computed(() => githubLoginUrl(config.public.api, route.fullPath))

const { data: workshop, isLoading: isLoadingWorkshop, error: workshopError } = useGeeksHackingPortalApiEndpointsParticipantsStandaloneWorkshopsGetEndpoint({ path: computed(() => ({ standaloneWorkshopIdOrShortCode: slug.value })) })
const workshopId = computed(() => workshop.value?.id ?? '')

const { data: user, isLoading: isLoadingUser, isError: isAuthError } = useGeeksHackingPortalApiEndpointsAuthWhoAmIEndpoint({
  query: {
    retry: false,
    staleTime: 0,
    gcTime: 0,
  },
})

const { data: statusData, isLoading: isLoadingStatus } = useGeeksHackingPortalApiEndpointsParticipantsStandaloneWorkshopsStatusEndpoint({ path: computed(() => ({ standaloneWorkshopId: workshopId.value })) }, { query: { enabled: computed(() => !!workshopId.value && !!user.value) } })
const isRegistered = computed(() => statusData.value?.isRegistered === true)

const { data: questionsData, isLoading: isLoadingQuestions } = useGeeksHackingPortalApiEndpointsParticipantsStandaloneWorkshopsRegistrationQuestionsListEndpoint({ path: computed(() => ({ standaloneWorkshopId: workshopId.value })) }, { query: { enabled: computed(() => !!workshopId.value && isRegistered.value) } })
const { data: submissionsData, isLoading: isLoadingSubmissions } = useGeeksHackingPortalApiEndpointsParticipantsStandaloneWorkshopsRegistrationSubmissionsListEndpoint({ path: computed(() => ({ standaloneWorkshopId: workshopId.value })) }, { query: { enabled: computed(() => !!workshopId.value && isRegistered.value) } })

useHead(() => ({
  title: workshop.value?.title ? `Your registration · ${workshop.value.title}` : 'Your registration',
}))

const isLoading = computed(() =>
  isLoadingWorkshop.value
  || isLoadingUser.value
  || isLoadingStatus.value
  || isLoadingQuestions.value
  || isLoadingSubmissions.value,
)

// Only for finished registrations: sign in first, and anyone not (fully) registered goes to the workshop page
const isLeaving = ref(false)
watchEffect(() => {
  if (isLeaving.value || isLoadingWorkshop.value || !workshop.value)
    return

  if (!isLoadingUser.value && (!user.value || isAuthError.value)) {
    navigateTo(loginUrl.value, { external: true })
    return
  }

  if (!isLoadingStatus.value && statusData.value && !statusData.value.isRegistered) {
    navigateTo(registrationPath.value, { replace: true })
    return
  }

  if (!isLoadingSubmissions.value && submissionsData.value && (submissionsData.value.requiredQuestionsRemaining ?? 0) > 0)
    navigateTo(registrationPath.value, { replace: true })
})

const formattedDateTime = computed(() => formatWorkshopWhen(workshop.value?.startTime, workshop.value?.endTime))
const registeredAtLabel = computed(() => formatWorkshopRegisteredAt(statusData.value?.registeredAt))
const { answerGroups, savedAnswersCount, totalQuestionsCount } = useWorkshopAnswers(questionsData, submissionsData)

// ---- withdraw ---------------------------------------------------------------------------------
const withdrawMutation = useGeeksHackingPortalApiEndpointsParticipantsStandaloneWorkshopsWithdrawEndpoint()
const isWithdrawModalOpen = ref(false)
const withdrawError = ref('')

const canWithdraw = computed(() =>
  !!workshop.value?.endTime && new Date(workshop.value.endTime).getTime() > Date.now(),
)

watch(isWithdrawModalOpen, (open) => {
  if (open)
    withdrawError.value = ''
})

async function withdrawFromWorkshop() {
  if (!workshopId.value)
    return

  withdrawError.value = ''
  try {
    await withdrawMutation.mutateAsync({ path: { standaloneWorkshopId: workshopId.value } })
    isLeaving.value = true
    await Promise.all([
      queryClient.invalidateQueries({ queryKey: geeksHackingPortalApiEndpointsParticipantsStandaloneWorkshopsStatusEndpointQueryKey({ path: { standaloneWorkshopId: workshopId.value } }) }),
      queryClient.invalidateQueries({ queryKey: geeksHackingPortalApiEndpointsParticipantsStandaloneWorkshopsRegistrationSubmissionsListEndpointQueryKey({ path: { standaloneWorkshopId: workshopId.value } }) }),
    ])
    isWithdrawModalOpen.value = false
    toast.success('You\'ve withdrawn', { description: workshop.value?.title ? `You're no longer registered for ${workshop.value.title}.` : undefined })
    await navigateTo(registrationPath.value, { replace: true })
  }
  catch (error) {
    console.error('Failed to withdraw from workshop', error)
    isLeaving.value = false
    withdrawError.value = getApiErrorMessage(error, 'We couldn\'t withdraw you. Try again in a moment.')
  }
}

// ---- calendar ---------------------------------------------------------------------------------
function formatCalendarDate(value: string | undefined) {
  if (!value)
    return ''

  return new Date(value).toISOString().replace(/[-:]/g, '').replace(/\.\d{3}Z$/, 'Z')
}

function escapeCalendarText(value: string | null | undefined) {
  return (value ?? '')
    .replace(/\\/g, '\\\\')
    .replace(/\n/g, '\\n')
    .replace(/,/g, '\\,')
    .replace(/;/g, '\\;')
}

const calendarEvent = computed(() => {
  if (!workshop.value?.startTime || !workshop.value?.endTime)
    return null

  const title = workshop.value.title ?? 'Workshop'
  const location = workshop.value.location ?? ''
  const detailsUrl = import.meta.client ? `${window.location.origin}${registrationPath.value}` : registrationPath.value

  return {
    title,
    description: `Registered for ${title}. Details: ${detailsUrl}`,
    location,
    start: formatCalendarDate(workshop.value.startTime),
    end: formatCalendarDate(workshop.value.endTime),
  }
})

const googleCalendarUrl = computed(() => {
  if (!calendarEvent.value)
    return ''

  const event = calendarEvent.value
  const params = new URLSearchParams({
    action: 'TEMPLATE',
    text: event.title,
    dates: `${event.start}/${event.end}`,
    details: event.description,
    location: event.location,
  })

  return `https://calendar.google.com/calendar/render?${params.toString()}`
})

function downloadCalendarFile() {
  if (!calendarEvent.value || !import.meta.client)
    return

  const event = calendarEvent.value
  const content = [
    'BEGIN:VCALENDAR',
    'VERSION:2.0',
    'PRODID:-//GeeksHacking//Portal//EN',
    'BEGIN:VEVENT',
    `UID:${workshopId.value || slug.value}@geekshacking.com`,
    `DTSTAMP:${formatCalendarDate(new Date().toISOString())}`,
    `DTSTART:${event.start}`,
    `DTEND:${event.end}`,
    `SUMMARY:${escapeCalendarText(event.title)}`,
    `DESCRIPTION:${escapeCalendarText(event.description)}`,
    `LOCATION:${escapeCalendarText(event.location)}`,
    'END:VEVENT',
    'END:VCALENDAR',
  ].join('\r\n')

  const url = URL.createObjectURL(new Blob([content], { type: 'text/calendar;charset=utf-8' }))
  const link = document.createElement('a')
  link.href = url
  link.download = `${slug.value || 'workshop'}.ics`
  link.click()
  URL.revokeObjectURL(url)
}
</script>

<template>
  <GPanel id="workshop-registration">
    <template #header>
      <GPanelHeader
        title="Your registration"
        as="p"
      >
        <template #right>
          <WorkshopsCheckinQr
            v-if="workshop && isRegistered"
            :workshop-id="workshopId"
            :user-id="user?.id ?? ''"
            :registration-id="statusData?.registrationId"
            :workshop-title="workshop.title"
          />
        </template>
      </GPanelHeader>
    </template>

    <template #body>
      <div class="mx-auto flex w-full max-w-4xl flex-col gap-6">
        <Empty
          v-if="isLoading"
          role="status"
          aria-live="polite"
        >
          <EmptyHeader>
            <Spinner class="size-6" aria-hidden="true" />
            <EmptyDescription class="font-semibold">
              Loading your registration…
            </EmptyDescription>
          </EmptyHeader>
        </Empty>

        <Empty
          v-else-if="workshopError || !workshop"
          class="border-dashed"
        >
          <EmptyHeader>
            <EmptyMedia variant="icon">
              <Icon name="material-symbols:search-off-rounded" aria-hidden="true" />
            </EmptyMedia>
            <EmptyTitle>Workshop not found</EmptyTitle>
            <EmptyDescription>It may no longer be public, or the link may be wrong.</EmptyDescription>
          </EmptyHeader>
          <EmptyContent>
            <Button
              as-child
              variant="secondary"
            >
              <NuxtLink to="/dash">
                <Icon name="material-symbols:explore-rounded" aria-hidden="true" />
                Explore events
              </NuxtLink>
            </Button>
          </EmptyContent>
        </Empty>

        <template v-else-if="isRegistered">
          <!-- confirmation -->
          <header class="flex flex-col gap-3">
            <div class="flex flex-wrap items-center gap-2">
              <GLabelStrip label="Workshop" />
              <Badge
                variant="success"
              >
                <Icon name="material-symbols:check-circle-rounded" aria-hidden="true" />
                You're registered
              </Badge>
            </div>
            <h1 class="m-0 font-display text-[clamp(28px,4.5vw,40px)] leading-[1.1] font-bold wrap-anywhere">
              {{ workshop.title }}
            </h1>
            <p class="m-0 max-w-[65ch] text-gh-muted">
              Your registration is complete. If something below looks wrong, contact the organisers.
            </p>
          </header>

          <!-- when, where, calendar -->
          <section
            class="flex min-w-0 flex-col gap-5 rounded-gh-lg border-gh border-gh-line bg-gh-surface p-5 sm:p-6"
            aria-labelledby="wr-details-title"
          >
            <h2
              id="wr-details-title"
              class="m-0 font-display text-gh-h3 leading-[1.2] font-bold"
            >
              Details
            </h2>
            <dl class="m-0 grid grid-cols-1 gap-x-6 gap-y-4 sm:grid-cols-2 [&_dd]:mt-0.5 [&_dd]:mb-0 [&_dd]:font-semibold [&_dd]:wrap-anywhere [&_dt]:text-xs [&_dt]:font-bold [&_dt]:tracking-gh-caps [&_dt]:text-gh-muted [&_dt]:uppercase">
              <div>
                <dt>When</dt>
                <dd>
                  {{ formattedDateTime.dateLabel }}
                  <span class="block text-sm font-normal text-gh-muted">{{ formattedDateTime.timeLabel }}</span>
                </dd>
              </div>
              <div>
                <dt>Where</dt>
                <dd>{{ workshop.location || 'To be announced' }}</dd>
              </div>
              <div>
                <dt>Registered</dt>
                <dd>{{ registeredAtLabel }}</dd>
              </div>
              <div>
                <dt>Answers saved</dt>
                <dd>{{ savedAnswersCount }} of {{ totalQuestionsCount }}</dd>
              </div>
            </dl>

            <div
              v-if="calendarEvent"
              class="flex flex-wrap items-center justify-between gap-x-4 gap-y-3 border-gh-t border-gh-line-soft pt-4"
            >
              <p class="m-0 text-sm text-gh-muted">
                Add it to your calendar so you have the time and place handy.
              </p>
              <div class="flex flex-wrap gap-2">
                <Button
                  as-child
                  variant="secondary"
                  size="sm"
                  aria-label="Add to Google Calendar (opens in a new tab)"
                >
                  <NuxtLink :to="googleCalendarUrl" external target="_blank" rel="noopener noreferrer">
                    <Icon name="material-symbols:calendar-add-on-rounded" aria-hidden="true" />
                    Google Calendar
                  </NuxtLink>
                </Button>
                <Button
                  variant="secondary"
                  size="sm"
                  aria-label="Download a calendar file (.ics)"
                  @click="downloadCalendarFile"
                >
                  <Icon name="material-symbols:download-rounded" aria-hidden="true" />
                  Download .ics
                </Button>
              </div>
            </div>

            <div class="-my-2 mr-0 -ml-3 flex flex-wrap gap-2">
              <Button
                as-child
                variant="ghost"
              >
                <NuxtLink :to="registrationPath">
                  <Icon name="material-symbols:arrow-back-rounded" aria-hidden="true" />
                  Workshop details
                </NuxtLink>
              </Button>
              <Button
                v-if="workshop.homepageUri"
                as-child
                variant="ghost"
                aria-label="Event site (opens in a new tab)"
              >
                <NuxtLink :to="workshop.homepageUri" external target="_blank" rel="noopener noreferrer">
                  Event site
                  <Icon name="material-symbols:open-in-new-rounded" aria-hidden="true" />
                </NuxtLink>
              </Button>
            </div>
          </section>

          <!-- answers -->
          <section
            class="flex flex-col gap-4"
            aria-labelledby="wr-answers-title"
          >
            <h2
              id="wr-answers-title"
              class="m-0 font-display text-gh-h3 leading-[1.2] font-bold"
            >
              Your answers
            </h2>
            <WorkshopsAnswerList :groups="answerGroups" />
          </section>

          <!-- withdraw -->
          <section
            v-if="canWithdraw"
            class="flex flex-wrap items-center gap-x-6 gap-y-3 rounded-gh-lg border-gh border-dashed border-gh-line p-5"
            aria-labelledby="wr-withdraw-title"
          >
            <div class="min-w-0 flex-[1_1_18rem]">
              <h2
                id="wr-withdraw-title"
                class="m-0 text-base font-bold"
              >
                Can't make it?
              </h2>
              <p class="mt-1 mb-0 max-w-[60ch] text-sm text-gh-muted">
                Withdraw to free up your spot for someone else. You can register again later if there's still room.
              </p>
            </div>
            <Button
              variant="destructive"
              @click="isWithdrawModalOpen = true"
            >
              <Icon name="material-symbols:person-remove-rounded" aria-hidden="true" />
              Withdraw
            </Button>
          </section>
        </template>
      </div>
    </template>
  </GPanel>

  <Dialog v-model:open="isWithdrawModalOpen">
    <DialogContent class="max-w-[420px]">
      <DialogHeader>
        <DialogTitle>{{ `Withdraw from ${workshop?.title ?? 'this workshop'}?` }}</DialogTitle>
        <DialogDescription>Your registration and answers are cancelled. You can register again later if there's still room.</DialogDescription>
      </DialogHeader>
      <Alert
        v-if="withdrawError"
        variant="destructive"
      >
        <Icon name="material-symbols:error-rounded" aria-hidden="true" />
        <AlertTitle>Not withdrawn</AlertTitle>
        <AlertDescription>{{ withdrawError }}</AlertDescription>
      </Alert>

      <DialogFooter>
        <Button
          variant="ghost"
          @click="isWithdrawModalOpen = false"
        >
          Stay registered
        </Button>
        <Button
          variant="destructive"
          :disabled="withdrawMutation.isPending.value"
          @click="withdrawFromWorkshop"
        >
          <Spinner v-if="withdrawMutation.isPending.value" aria-label="Withdrawing" />
          Withdraw
        </Button>
      </DialogFooter>
    </DialogContent>
  </Dialog>
</template>
