<script setup lang="ts">
import {
  useGeeksHackingPortalApiEndpointsAuthWhoAmIEndpoint,
  useGeeksHackingPortalApiEndpointsParticipantsStandaloneWorkshopsGetEndpoint,
  useGeeksHackingPortalApiEndpointsParticipantsStandaloneWorkshopsJoinEndpoint,
  useGeeksHackingPortalApiEndpointsParticipantsStandaloneWorkshopsRegistrationQuestionsListEndpoint,
  useGeeksHackingPortalApiEndpointsParticipantsStandaloneWorkshopsRegistrationSubmissionsListEndpoint,
  useGeeksHackingPortalApiEndpointsParticipantsStandaloneWorkshopsStatusEndpoint,
} from '@geekshacking/portal-sdk/hooks'
import { useQueryClient } from '@tanstack/vue-query'
import { useProfileName } from '~/composables/useProfileName'
import { githubLoginUrl } from '~/utils/login-url'

// ids for label/control wiring
const uid = useId()

/**
 * A workshop's public page, inside the portal shell (signed out, the sidebar offers "Sign in").
 * Details and the description on the left; the registration card on the right walks through
 * sign in → confirm your name → answer the questions → registered. While the questions are being
 * answered the form takes the main column. Registered people get their QR code and answers here.
 */
definePageMeta({
  auth: false,
  layout: 'portal',
})

const route = useRoute()
const config = useRuntimeConfig()
const queryClient = useQueryClient()

const slug = computed(() => (route.params.slug as string | undefined) ?? '')

const { data: workshop, isLoading: isLoadingWorkshop, error: workshopError } = useGeeksHackingPortalApiEndpointsParticipantsStandaloneWorkshopsGetEndpoint({ path: computed(() => ({ standaloneWorkshopIdOrShortCode: slug.value })) })
const { data: user, isSuccess: authResolved, isError: authErrored } = useGeeksHackingPortalApiEndpointsAuthWhoAmIEndpoint({
  query: {
    retry: false,
    staleTime: 0,
    gcTime: 0,
  },
})

const workshopId = computed(() => workshop.value?.id ?? '')

const { data: statusData, isLoading: isLoadingStatus } = useGeeksHackingPortalApiEndpointsParticipantsStandaloneWorkshopsStatusEndpoint({ path: computed(() => ({ standaloneWorkshopId: workshopId.value })) }, { query: { enabled: computed(() => !!workshopId.value && !!user.value) } })

const { data: questionsData, isLoading: isLoadingQuestions } = useGeeksHackingPortalApiEndpointsParticipantsStandaloneWorkshopsRegistrationQuestionsListEndpoint({ path: computed(() => ({ standaloneWorkshopId: workshopId.value })) }, { query: { enabled: computed(() => !!workshopId.value && statusData.value?.isRegistered === true) } })

const { data: submissionsData, isLoading: isLoadingSubmissions } = useGeeksHackingPortalApiEndpointsParticipantsStandaloneWorkshopsRegistrationSubmissionsListEndpoint({ path: computed(() => ({ standaloneWorkshopId: workshopId.value })) }, { query: { enabled: computed(() => !!workshopId.value && statusData.value?.isRegistered === true) } })

const joinMutation = useGeeksHackingPortalApiEndpointsParticipantsStandaloneWorkshopsJoinEndpoint()

// The name lives on the user profile and is confirmed when joining, not in the workshop's registration answers
const { profileName, isProfileNameValid, saveProfileName, isSavingProfileName } = useProfileName(user)

useHead(() => ({
  title: workshop.value?.title ?? 'Workshop',
}))

const registrationState = computed(() => {
  if (!authResolved.value && !authErrored.value)
    return 'checking-auth'
  if (!user.value)
    return 'signed-out'
  if (!workshopId.value)
    return 'loading'
  if (isLoadingStatus.value)
    return 'checking-status'
  if (!statusData.value?.isRegistered)
    return 'ready-to-join'
  if (isLoadingQuestions.value || isLoadingSubmissions.value)
    return 'loading-registration'
  if ((submissionsData.value?.requiredQuestionsRemaining ?? 0) === 0)
    return 'registered'
  return 'incomplete'
})

// Registration journey shown as a stepper: sign in -> confirm name -> answer questions -> done
const registrationSteps = ['Sign in', 'Confirm your name', 'Answer the questions', 'Registered']

// Index of the step the participant is currently on (steps before it are complete)
const currentStepIndex = computed(() => {
  switch (registrationState.value) {
    case 'registered':
      return 4
    case 'incomplete':
    case 'loading-registration':
      return 2
    case 'ready-to-join':
    case 'checking-status':
      return 1
    default:
      return 0
  }
})

const hasEnded = computed(() =>
  !!workshop.value?.endTime && new Date(workshop.value.endTime).getTime() <= Date.now(),
)

function standaloneWorkshopStatusQueryKey(standaloneWorkshopId: string) {
  return [{ url: '/participants/standalone-workshops/:standaloneWorkshopId/status', params: { standaloneWorkshopId } }] as const
}

function standaloneWorkshopRegistrationQuestionsQueryKey(standaloneWorkshopId: string) {
  return [{ url: '/participants/standalone-workshops/:standaloneWorkshopId/registration/questions', params: { standaloneWorkshopId } }] as const
}

function standaloneWorkshopRegistrationSubmissionsQueryKey(standaloneWorkshopId: string) {
  return [{ url: '/participants/standalone-workshops/:standaloneWorkshopId/registration/submissions', params: { standaloneWorkshopId } }] as const
}

const formattedDateTime = computed(() => formatWorkshopWhen(workshop.value?.startTime, workshop.value?.endTime))

const joinError = ref('')

async function startRegistration() {
  if (!workshopId.value || !isProfileNameValid.value)
    return

  joinError.value = ''
  try {
    await saveProfileName()
    await joinMutation.mutateAsync({ path: { standaloneWorkshopId: workshopId.value } })
    await Promise.all([
      queryClient.invalidateQueries({
        queryKey: standaloneWorkshopStatusQueryKey(workshopId.value),
      }),
      queryClient.invalidateQueries({
        queryKey: standaloneWorkshopRegistrationQuestionsQueryKey(workshopId.value),
      }),
      queryClient.invalidateQueries({
        queryKey: standaloneWorkshopRegistrationSubmissionsQueryKey(workshopId.value),
      }),
    ])
  }
  catch (error) {
    console.error('Failed to start standalone workshop registration', error)
    joinError.value = getApiErrorMessage(error, 'We couldn\'t start your registration. Try again.')
  }
}

const loginUrl = computed(() => githubLoginUrl(config.public.api, route.fullPath))

const participantId = computed(() => user.value?.id ?? '')
const registrationId = computed(() => statusData.value?.registrationId ?? '')

const registeredAtLabel = computed(() => formatWorkshopRegisteredAt(statusData.value?.registeredAt))

const { answerGroups, savedAnswersCount, totalQuestionsCount } = useWorkshopAnswers(questionsData, submissionsData)

const isBusy = computed(() => ['checking-auth', 'loading', 'checking-status', 'loading-registration'].includes(registrationState.value))
// the questions take the main column while they're being answered (even after the end, as before)
const showFormInMain = computed(() => registrationState.value === 'incomplete')
</script>

<template>
  <GPanel id="workshop">
    <template #header>
      <GPanelHeader
        title="Workshop"
        as="p"
      >
        <template #right>
          <WorkshopsCheckinQr
            v-if="registrationState === 'registered' && workshop"
            :workshop-id="workshopId"
            :user-id="participantId"
            :registration-id="registrationId"
            :workshop-title="workshop.title"
          />
        </template>
      </GPanelHeader>
    </template>

    <template #body>
      <div class="mx-auto flex w-full max-w-6xl flex-col gap-6">
        <Empty
          v-if="isLoadingWorkshop"
          role="status"
          aria-live="polite"
        >
          <EmptyHeader>
            <Spinner class="size-6" aria-hidden="true" />
            <EmptyDescription class="font-semibold">
              Loading the workshop…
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

        <template v-else>
          <!-- header -->
          <header class="flex flex-col gap-3">
            <div class="flex flex-wrap items-center gap-2">
              <GLabelStrip label="Workshop" />
              <Badge
                v-if="registrationState === 'registered'"
                variant="success"
              >
                <Icon name="material-symbols:check-circle-rounded" aria-hidden="true" />
                You're registered
              </Badge>
              <Badge
                v-else-if="registrationState === 'incomplete'"
                variant="pending"
              >
                Registration incomplete
              </Badge>
              <Badge
                v-if="hasEnded"
              >
                Ended
              </Badge>
            </div>
            <h1 class="m-0 font-display text-[clamp(28px,4.5vw,44px)] leading-[1.1] font-bold wrap-anywhere">
              {{ workshop.title }}
            </h1>
            <ul class="mt-1 mb-0 flex list-none flex-wrap gap-x-8 gap-y-3 p-0 *:flex *:items-start *:gap-2 [&>li>.iconify]:mt-px [&>li>.iconify]:size-5 [&>li>.iconify]:flex-none">
              <li>
                <Icon
                  name="material-symbols:calendar-month-rounded"
                  aria-hidden="true"
                />
                <span>
                  <span class="block font-semibold">{{ formattedDateTime.dateLabel }}</span>
                  <span class="block text-sm text-gh-muted">{{ formattedDateTime.timeLabel }}</span>
                </span>
              </li>
              <li>
                <Icon
                  name="material-symbols:location-on-rounded"
                  aria-hidden="true"
                />
                <span>
                  <span class="block font-semibold">{{ workshop.location || 'Location to be announced' }}</span>
                  <span class="block text-sm text-gh-muted">In person</span>
                </span>
              </li>
              <li v-if="workshop.homepageUri">
                <Icon
                  name="material-symbols:link-rounded"
                  aria-hidden="true"
                />
                <a
                  :href="workshop.homepageUri"
                  target="_blank"
                  rel="noopener noreferrer"
                  class="font-semibold text-gh-text underline underline-offset-3 focus-visible:rounded-[2px] focus-visible:outline-3 focus-visible:outline-offset-2 focus-visible:outline-gh-focus"
                >Event site<span class="sr-only"> (opens in a new tab)</span></a>
              </li>
            </ul>
          </header>

          <div class="grid grid-cols-1 items-start gap-6 lg:grid-cols-[minmax(0,1fr)_22rem]">
            <div class="flex min-w-0 flex-col gap-6">
              <!-- the questions, while they're being answered -->
              <section
                v-if="showFormInMain"
                class="flex min-w-0 flex-col gap-4 rounded-gh-lg border-gh border-gh-line bg-gh-surface p-5 sm:p-6"
                aria-labelledby="ws-questions-title"
              >
                <h2
                  id="ws-questions-title"
                  class="m-0 font-display text-gh-h3 leading-[1.2] font-bold"
                >
                  Answer the questions
                </h2>
                <LazyWorkshopsRegistrationForm
                  v-if="questionsData?.categories?.length"
                  :standalone-workshop-id="workshopId"
                  :workshop-title="workshop.title"
                  :questions="questionsData"
                />
                <Empty
                  v-else
                  class="gap-2 px-4 py-6"
                >
                  <EmptyHeader>
                    <EmptyMedia variant="icon" class="mb-1 size-10 [&_.iconify]:size-[18px]">
                      <Icon name="material-symbols:help-rounded" aria-hidden="true" />
                    </EmptyMedia>
                    <EmptyTitle class="text-gh-md">
                      No questions yet
                    </EmptyTitle>
                    <EmptyDescription>The organisers haven't set up the registration questions. Check back soon.</EmptyDescription>
                  </EmptyHeader>
                </Empty>
              </section>

              <section
                class="flex min-w-0 flex-col gap-4 rounded-gh-lg border-gh border-gh-line bg-gh-surface p-5 sm:p-6"
                aria-labelledby="ws-about-title"
              >
                <h2
                  id="ws-about-title"
                  class="m-0 font-display text-gh-h3 leading-[1.2] font-bold"
                >
                  About this workshop
                </h2>
                <GMarkdown
                  :value="workshop.description"
                  class="max-w-[70ch]"
                />
              </section>

              <!-- registered: your answers -->
              <section
                v-if="registrationState === 'registered'"
                class="flex flex-col gap-4"
                aria-labelledby="ws-answers-title"
              >
                <h2
                  id="ws-answers-title"
                  class="m-0 font-display text-gh-h3 leading-[1.2] font-bold"
                >
                  Your answers
                </h2>
                <WorkshopsAnswerList :groups="answerGroups" />
              </section>
            </div>

            <!-- registration card -->
            <!-- below lg the registration card comes first: it's what people came to do -->
            <aside
              class="max-lg:-order-1 lg:sticky lg:top-0"
              aria-labelledby="ws-reg-title"
            >
              <div class="flex min-w-0 flex-col gap-4 rounded-gh-lg border-gh border-gh-line bg-gh-surface p-5 sm:p-6">
                <div class="flex flex-col gap-1">
                  <h2
                    id="ws-reg-title"
                    class="m-0 font-display text-gh-h3 leading-[1.2] font-bold"
                  >
                    {{ registrationState === 'registered' ? 'You\'re in' : 'Reserve your spot' }}
                  </h2>
                  <p
                    v-if="registrationState !== 'registered'"
                    class="m-0 text-sm text-gh-muted"
                  >
                    Free to join. Sign in, confirm your name and answer a few questions.
                  </p>
                </div>

                <RegistrationSteps
                  :current="currentStepIndex"
                  :steps="registrationSteps"
                />

                <Alert
                  v-if="hasEnded && registrationState !== 'registered'"
                >
                  <Icon name="material-symbols:info-rounded" aria-hidden="true" />
                  <AlertTitle>This workshop has ended</AlertTitle>
                  <AlertDescription>Registration is closed.</AlertDescription>
                  <div class="col-start-2 mt-2.5 flex flex-wrap gap-2">
                    <Button
                      as-child
                      variant="secondary"
                      size="sm"
                    >
                      <NuxtLink to="/dash">
                        Explore events
                        <Icon name="material-symbols:arrow-forward-rounded" aria-hidden="true" />
                      </NuxtLink>
                    </Button>
                  </div>
                </Alert>

                <Empty
                  v-if="isBusy"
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

                <!-- registered -->
                <template v-else-if="registrationState === 'registered'">
                  <dl class="m-0 grid grid-cols-2 gap-3 [&_dd]:mt-0.5 [&_dd]:mb-0 [&_dd]:font-semibold [&_dt]:text-xs [&_dt]:font-bold [&_dt]:tracking-gh-caps [&_dt]:text-gh-muted [&_dt]:uppercase">
                    <div>
                      <dt>Registered</dt>
                      <dd>{{ registeredAtLabel }}</dd>
                    </div>
                    <div>
                      <dt>Answers saved</dt>
                      <dd>{{ savedAnswersCount }} of {{ totalQuestionsCount }}</dd>
                    </div>
                  </dl>
                  <p class="m-0 text-sm text-gh-muted">
                    Show your QR code when an organiser checks you in.
                  </p>
                  <WorkshopsCheckinQr
                    :workshop-id="workshopId"
                    :user-id="participantId"
                    :registration-id="registrationId"
                    :workshop-title="workshop.title"
                    label="Show my QR code"
                    variant="default"
                    size="default"
                    block
                  />
                  <Button
                    as-child
                    variant="ghost"
                    class="w-full"
                  >
                    <NuxtLink :to="`/workshops/${slug}/registered`">
                      <Icon name="material-symbols:edit-calendar-rounded" aria-hidden="true" />
                      Manage registration
                    </NuxtLink>
                  </Button>
                </template>

                <template v-else-if="hasEnded" />

                <!-- step 1: sign in -->
                <template v-else-if="registrationState === 'signed-out'">
                  <p class="m-0 text-sm text-gh-muted">
                    Sign in with GitHub to register. We'll bring you straight back here.
                  </p>
                  <Button
                    as-child
                    size="lg"
                    class="w-full"
                  >
                    <NuxtLink :to="loginUrl" external>
                      <Icon name="fa6-brands:github" aria-hidden="true" />
                      Sign in to register
                    </NuxtLink>
                  </Button>
                </template>

                <!-- step 2: confirm name -->
                <form
                  v-else-if="registrationState === 'ready-to-join'"
                  class="flex flex-col gap-4"
                  novalidate
                  @submit.prevent="startRegistration"
                >
                  <Field>
                    <FieldLabel :for="`${uid}-first-name`">
                      First name<span class="text-gh-err" aria-hidden="true"> *</span>
                    </FieldLabel>
                    <Input
                      :id="`${uid}-first-name`"
                      v-model="profileName.firstName"
                      autocomplete="given-name"
                      required
                    />
                  </Field>
                  <Field>
                    <FieldLabel :for="`${uid}-last-name`">
                      Last name<span class="text-gh-err" aria-hidden="true"> *</span>
                    </FieldLabel>
                    <Input
                      :id="`${uid}-last-name`"
                      v-model="profileName.lastName"
                      autocomplete="family-name"
                      :aria-describedby="describedBy(`${uid}-last-name-hint`)"
                      required
                    />
                    <FieldDescription :id="`${uid}-last-name-hint`">
                      Your GeeksHacking profile name. Organisers of every event you join see it, and changing it here updates it everywhere.
                    </FieldDescription>
                  </Field>
                  <Alert
                    v-if="joinError"
                    variant="destructive"
                  >
                    <Icon name="material-symbols:error-rounded" aria-hidden="true" />
                    <AlertTitle>Not started</AlertTitle>
                    <AlertDescription>{{ joinError }}</AlertDescription>
                  </Alert>
                  <Button
                    size="lg"
                    :disabled="!isProfileNameValid || joinMutation.isPending.value || isSavingProfileName"
                    class="w-full"
                    type="submit"
                  >
                    <Spinner v-if="joinMutation.isPending.value || isSavingProfileName" aria-label="Starting" />
                    Continue to questions
                    <Icon v-if="!(joinMutation.isPending.value || isSavingProfileName)" name="material-symbols:arrow-forward-rounded" aria-hidden="true" />
                  </Button>
                </form>

                <!-- step 3: questions are in the main column -->
                <p
                  v-else-if="registrationState === 'incomplete'"
                  class="m-0 text-sm text-gh-muted"
                >
                  Answer the questions to finish. Your answers can't be changed after you submit.
                </p>
              </div>
            </aside>
          </div>
        </template>
      </div>
    </template>
  </GPanel>
</template>
