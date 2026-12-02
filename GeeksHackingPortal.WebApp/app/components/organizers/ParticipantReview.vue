<script setup lang="ts">
import type {
  GeeksHackingPortalApiEndpointsOrganizersHackathonParticipantsGetParticipantEmailDeliveryItem,
  GeeksHackingPortalApiEndpointsOrganizersHackathonParticipantsListParticipantItem,
} from '@geekshacking/portal-sdk'
import type { OrganizerAnswer } from '~/components/organizers/AnswerList.vue'
import {
  geeksHackingPortalApiEndpointsOrganizersHackathonParticipantsGetEndpointQueryKey,
  geeksHackingPortalApiEndpointsOrganizersHackathonParticipantsListEndpointQueryKey,
  useGeeksHackingPortalApiEndpointsOrganizersHackathonParticipantsReviewEndpoint,
} from '@geekshacking/portal-sdk/hooks'
import { useQueryClient } from '@tanstack/vue-query'
import {
  applicationTimeOf,
  formatOrganizerDateTime,
  getErrorStatusCode,
  isReviewOverdue,
  REVIEW_OVERDUE_DAYS,
  reviewDecisionLabel,
  reviewStateBadge,
  reviewStateOf,
  waitedFor,
} from '~/utils/participant-review'

const props = defineProps<{
  hackathonId: string
  participant: ParticipantItem
  /** Their answers, in the form's question order. */
  answers: OrganizerAnswer[]
  emails?: EmailDelivery[]
  loadingEmails?: boolean
  /** Who's next in the queue after this one, if anyone. */
  nextName?: string | null
}>()

const emit = defineEmits<{
  close: []
  reviewed: [decision: Decision]
  next: []
}>()

// ids for label/control wiring
const uid = useId()

/**
 * One hackathon application in the review queue: who they are, their answers, earlier
 * decisions and emails, with the approve / reject form pinned at the bottom. Applications
 * already decided show the decision, with "Change decision" to review again.
 */
type ParticipantItem = GeeksHackingPortalApiEndpointsOrganizersHackathonParticipantsListParticipantItem
type EmailDelivery = GeeksHackingPortalApiEndpointsOrganizersHackathonParticipantsGetParticipantEmailDeliveryItem
type Decision = 'accept' | 'reject'

const queryClient = useQueryClient()
const reviewMutation = useGeeksHackingPortalApiEndpointsOrganizersHackathonParticipantsReviewEndpoint()

const name = computed(() => props.participant.name || 'Unnamed participant')
const firstName = computed(() => name.value.split(/\s+/)[0] || name.value)
const state = computed(() => reviewStateOf(props.participant))
const badge = computed(() => reviewStateBadge[state.value])
const overdue = computed(() => isReviewOverdue(props.participant))
const applied = computed(() => applicationTimeOf(props.participant))

// newest decision first
const reviews = computed(() => [...(props.participant.reviews ?? [])].sort((a, b) =>
  new Date(b.createdAt ?? 0).getTime() - new Date(a.createdAt ?? 0).getTime()))
const latestReview = computed(() => reviews.value[0])

const emailsSorted = computed(() => [...(props.emails ?? [])].sort((a, b) =>
  new Date(b.sentAt ?? 0).getTime() - new Date(a.sentAt ?? 0).getTime()))

// ---- decision form ----
const isChanging = ref(false)
const decision = ref<Decision | null>(null)
const reason = ref('')
const reasonError = ref('')
const submitError = ref('')
const conflictNotice = ref('')
const reasonField = ref<{ focus: () => void } | null>(null)

const showForm = computed(() => state.value === 'pending' || isChanging.value)

function resetForm() {
  isChanging.value = false
  decision.value = null
  reason.value = ''
  reasonError.value = ''
  submitError.value = ''
}

watch(() => props.participant.id, () => {
  resetForm()
  conflictNotice.value = ''
})
watch(decision, () => {
  reasonError.value = ''
  submitError.value = ''
})

const submitLabel = computed(() => {
  if (decision.value === 'accept')
    return `Approve ${firstName.value}`
  if (decision.value === 'reject')
    return `Reject ${firstName.value}`
  return ''
})

async function invalidate() {
  await Promise.all([
    queryClient.invalidateQueries({ queryKey: geeksHackingPortalApiEndpointsOrganizersHackathonParticipantsListEndpointQueryKey({ path: { hackathonId: props.hackathonId } }) }),
    queryClient.invalidateQueries({ queryKey: geeksHackingPortalApiEndpointsOrganizersHackathonParticipantsGetEndpointQueryKey({ path: { hackathonId: props.hackathonId, userId: props.participant.id ?? '' } }) }),
  ])
}

async function submit() {
  if (!decision.value || !props.participant.id || reviewMutation.isPending.value)
    return
  const note = reason.value.trim()
  if (decision.value === 'reject' && !note) {
    reasonError.value = `Tell ${firstName.value} why, so they know what happened.`
    reasonField.value?.focus()
    return
  }

  submitError.value = ''
  const made = decision.value
  try {
    await reviewMutation.mutateAsync({
      path: { hackathonId: props.hackathonId, participantUserId: props.participant.id },
      body: { decision: made, reason: note || null },
    })
    await invalidate()
    resetForm()
    conflictNotice.value = ''
    emit('reviewed', made)
  }
  catch (error) {
    if (getErrorStatusCode(error) === 409) {
      await invalidate()
      resetForm()
      conflictNotice.value = `Another organiser reviewed ${name.value} while you had this open. Their decision is shown below.`
      return
    }
    submitError.value = getApiErrorMessage(error, 'Your decision wasn\'t saved. Try again.')
  }
}
</script>

<template>
  <OrganizersDetailPane
    :title="name"
    close-label="Close application"
    @close="emit('close')"
  >
    <template #meta>
      <Badge
        :variant="badgeVariant(badge.tone, badge.tone === 'pending' ? 'solid' : 'soft')"
      >
        <Icon v-if="badge.icon" :name="badge.icon" aria-hidden="true" />
        {{ badge.label }}
      </Badge>
      <Badge
        v-if="overdue"
        variant="destructive"
      >
        <Icon name="material-symbols:schedule-rounded" aria-hidden="true" />
        {{ `Waiting ${REVIEW_OVERDUE_DAYS}+ days` }}
      </Badge>
      <Badge
        v-if="participant.isWithdrawn"
      >
        <Icon name="material-symbols:person-off-rounded" aria-hidden="true" />
        Withdrew
      </Badge>
    </template>

    <Alert
      v-if="conflictNotice"
      variant="attention"
      class="pr-12"
    >
      <Icon name="material-symbols:warning-rounded" aria-hidden="true" />
      <AlertTitle>Already reviewed</AlertTitle>
      <AlertDescription>{{ conflictNotice }}</AlertDescription>
      <Button
        variant="ghost"
        size="icon-sm"
        class="absolute top-2 right-2"
        aria-label="Dismiss"
        @click="conflictNotice = ''"
      >
        <Icon name="material-symbols:close-rounded" aria-hidden="true" />
      </Button>
    </Alert>

    <dl class="m-0 grid grid-cols-[repeat(auto-fit,minmax(12rem,1fr))] gap-x-6 gap-y-3 [&_dd]:mt-0.5 [&_dd]:mb-0 [&_dd]:wrap-anywhere [&_dt]:text-xs [&_dt]:font-bold [&_dt]:tracking-gh-caps [&_dt]:text-gh-muted [&_dt]:uppercase">
      <div>
        <dt>Team</dt>
        <dd>{{ participant.teamName || 'No team yet' }}</dd>
      </div>
      <div>
        <dt>Email</dt>
        <dd>
          <a
            v-if="participant.email"
            :href="`mailto:${participant.email}`"
            class="text-inherit underline underline-offset-3"
          >{{ participant.email }}</a>
          <template v-else>
            —
          </template>
        </dd>
      </div>
      <div>
        <dt>Applied</dt>
        <dd>
          {{ formatOrganizerDateTime(applied) }}
          <span
            v-if="applied"
            class="m-0 text-gh-muted"
          >· {{ waitedFor(applied) }}</span>
        </dd>
      </div>
      <div v-if="participant.isWithdrawn">
        <dt>Withdrew</dt>
        <dd>{{ formatOrganizerDateTime(participant.withdrawnAt) }}</dd>
      </div>
    </dl>

    <section
      class="flex flex-col gap-3"
      aria-labelledby="opr-answers"
    >
      <h3
        id="opr-answers"
        class="m-0 text-base font-bold"
      >
        Answers
      </h3>
      <OrganizersAnswerList
        :answers="answers"
        :empty-text="`${firstName} hasn't submitted the registration form yet.`"
      />
    </section>

    <section
      v-if="reviews.length"
      class="flex flex-col gap-3"
      aria-labelledby="opr-history"
    >
      <h3
        id="opr-history"
        class="m-0 text-base font-bold"
      >
        Decisions
      </h3>
      <ol class="m-0 flex list-none flex-col gap-3 p-0 *:flex *:flex-col *:gap-1 *:border-l-3 *:border-gh-line-soft *:pl-3">
        <li
          v-for="(review, index) in reviews"
          :key="review.id ?? index"
        >
          <div class="flex flex-wrap items-center gap-x-2 gap-y-1 text-sm">
            <Badge
              :variant="badgeVariant(review.status === 'Accepted' ? 'ok' : review.status === 'Rejected' ? 'err' : 'neutral')"
              size="sm"
            >
              {{ reviewDecisionLabel(review.status) }}
            </Badge>
            <span class="m-0 text-gh-muted">{{ formatOrganizerDateTime(review.createdAt) }}</span>
            <span
              v-if="index === 0 && reviews.length > 1"
              class="m-0 text-gh-muted"
            >· current</span>
          </div>
          <p :class="review.reason ? 'm-0 whitespace-pre-line wrap-anywhere' : 'm-0 text-gh-muted'">
            {{ review.reason || 'No note' }}
          </p>
        </li>
      </ol>
    </section>

    <section
      v-if="loadingEmails || emailsSorted.length"
      class="flex flex-col gap-3"
      aria-labelledby="opr-emails"
    >
      <h3
        id="opr-emails"
        class="m-0 text-base font-bold"
      >
        Emails sent
      </h3>
      <Skeleton
        v-if="loadingEmails && !emailsSorted.length"
        class="block h-10"
      />
      <ul
        v-else
        class="m-0 flex list-none flex-col gap-3 p-0 *:flex *:flex-wrap *:items-center *:gap-x-2 *:gap-y-1 *:text-sm"
      >
        <li
          v-for="(email, index) in emailsSorted"
          :key="email.id ?? index"
        >
          <span class="font-semibold">{{ email.eventKey || 'Email' }}</span>
          <span class="m-0 text-gh-muted">{{ formatOrganizerDateTime(email.sentAt) }}</span>
          <Badge
            v-if="email.status"
            :variant="badgeVariant(email.errorMessage || /fail|error|bounce/i.test(email.status) ? 'err' : 'neutral')"
            size="sm"
          >
            {{ email.status }}
          </Badge>
          <span
            v-if="email.errorMessage"
            class="basis-full text-gh-err"
          >{{ email.errorMessage }}</span>
        </li>
      </ul>
    </section>

    <template
      v-if="state !== 'incomplete'"
      #footer
    >
      <!-- decided: show it, offer to change it -->
      <div
        v-if="!showForm"
        class="flex flex-wrap items-center justify-between gap-x-4 gap-y-2"
      >
        <p class="m-0">
          <strong>{{ badge.label }}</strong>
          <template v-if="latestReview?.createdAt">
            on {{ formatOrganizerDateTime(latestReview.createdAt) }}
          </template>
        </p>
        <div class="flex flex-wrap gap-2">
          <Button
            v-if="nextName"
            variant="ghost"
            @click="emit('next')"
          >
            <Icon name="material-symbols:arrow-forward-rounded" aria-hidden="true" />
            {{ `Next: ${nextName}` }}
          </Button>
          <Button
            variant="secondary"
            @click="isChanging = true"
          >
            <Icon name="material-symbols:edit-rounded" aria-hidden="true" />
            Change decision
          </Button>
        </div>
      </div>

      <!-- the decision form -->
      <form
        v-else
        class="flex flex-col gap-3"
        novalidate
        @submit.prevent="submit"
      >
        <fieldset class="m-0 grid grid-cols-2 gap-2 border-0 p-0">
          <legend class="col-span-full mb-2 p-0 text-sm font-semibold">
            {{ isChanging ? `New decision for ${firstName}` : 'Decision' }}
          </legend>
          <label
            class="relative flex min-h-11 cursor-pointer items-center justify-center gap-2 rounded-gh border-gh px-3 py-2 font-semibold transition-[background-color] duration-(--gh-dur-fast) ease-gh motion-reduce:transition-none has-focus-visible:outline-2 has-focus-visible:outline-offset-2 has-focus-visible:outline-gh-focus [&_:is(.iconify,svg)]:size-5"
            :class="decision === 'accept' ? 'border-gh-ok bg-gh-ok text-gh-on-ok' : 'border-gh-line bg-gh-surface hover:bg-gh-ghost-hover'"
          >
            <input
              v-model="decision"
              class="pointer-events-none absolute opacity-0"
              type="radio"
              name="opr-decision"
              value="accept"
            >
            <Icon
              name="material-symbols:check-circle-rounded"
              aria-hidden="true"
            />
            Approve
          </label>
          <label
            class="relative flex min-h-11 cursor-pointer items-center justify-center gap-2 rounded-gh border-gh px-3 py-2 font-semibold transition-[background-color] duration-(--gh-dur-fast) ease-gh motion-reduce:transition-none has-focus-visible:outline-2 has-focus-visible:outline-offset-2 has-focus-visible:outline-gh-focus [&_:is(.iconify,svg)]:size-5"
            :class="decision === 'reject' ? 'border-gh-err bg-gh-err text-gh-on-err' : 'border-gh-line bg-gh-surface hover:bg-gh-ghost-hover'"
          >
            <input
              v-model="decision"
              class="pointer-events-none absolute opacity-0"
              type="radio"
              name="opr-decision"
              value="reject"
            >
            <Icon
              name="material-symbols:cancel-rounded"
              aria-hidden="true"
            />
            Reject
          </label>
        </fieldset>

        <Field
          v-if="decision"
          :data-invalid="!!reasonError || undefined"
        >
          <FieldLabel :for="`${uid}-field`">
            {{ `Note for ${firstName}` }}<span v-if="decision === 'reject'" class="text-gh-err" aria-hidden="true"> *</span>
          </FieldLabel>
          <Textarea
            :id="`${uid}-field`"
            ref="reasonField"
            v-model="reason"
            class="min-h-[calc(2*1.5em+22px)] max-h-[calc(6*1.5em+22px)]"
            :placeholder="decision === 'reject' ? 'Say briefly and kindly why' : 'e.g. See you on the day!'"
            :aria-describedby="describedBy((decision === 'reject' ? 'Required. They see it on their registration status page.' : 'Optional. They see it on their registration status page.') && `${uid}-field-hint`, reasonError && `${uid}-field-error`)"
            :required="decision === 'reject'"
            :aria-invalid="!!reasonError || undefined"
          />
          <FieldDescription v-if="decision === 'reject' ? 'Required. They see it on their registration status page.' : 'Optional. They see it on their registration status page.'" :id="`${uid}-field-hint`">
            {{ decision === 'reject' ? 'Required. They see it on their registration status page.' : 'Optional. They see it on their registration status page.' }}
          </FieldDescription>
          <FieldError v-if="reasonError" :id="`${uid}-field-error`">
            {{ reasonError }}
          </FieldError>
        </Field>

        <Alert
          v-if="submitError"
          variant="destructive"
        >
          <Icon name="material-symbols:error-rounded" aria-hidden="true" />
          <AlertTitle>Not saved</AlertTitle>
          <AlertDescription>{{ submitError }}</AlertDescription>
        </Alert>

        <div
          v-if="decision || isChanging"
          class="flex flex-wrap justify-end gap-2"
        >
          <Button
            v-if="isChanging"
            variant="ghost"
            :disabled="reviewMutation.isPending.value"
            @click="resetForm"
          >
            Cancel
          </Button>
          <Button
            v-if="decision"
            :variant="decision === 'reject' ? 'destructive' : 'default'"
            :disabled="reviewMutation.isPending.value"
            type="submit"
          >
            <Spinner v-if="reviewMutation.isPending.value" aria-label="Saving decision" />
            {{ submitLabel }}
          </Button>
        </div>
      </form>
    </template>
  </OrganizersDetailPane>
</template>
