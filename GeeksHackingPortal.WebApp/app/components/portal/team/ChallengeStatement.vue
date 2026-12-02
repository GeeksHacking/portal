<script setup lang="ts">
import {
  useGeeksHackingPortalApiEndpointsParticipantsHackathonChallengesListEndpoint,
  useGeeksHackingPortalApiEndpointsParticipantsHackathonGetEndpoint,
  useGeeksHackingPortalApiEndpointsParticipantsHackathonTeamsSelectChallengeEndpoint,
} from '@geekshacking/portal-sdk/hooks'
import { computed, ref, watch } from 'vue'
import { toast } from 'vue-sonner'
import { HACKATHON_TIME_ZONE, HACKATHON_TIME_ZONE_LABEL } from '~/utils/hackathon-date-time'

/**
 * The team's challenge pick. Choosing in the menu doesn't save by itself: "Save choice" does,
 * so a stray tap can't switch the team's challenge. After the selection deadline the pick is
 * locked and shown read-only.
 */
const props = defineProps<{
  teamName: string
  teamId: string
  hackathonId: string
  selectedChallengeId: string | null
}>()

// ids for label/control wiring
const uid = useId()

const { refresh } = useMyTeamCache(() => props.hackathonId)

const { data: hackathon } = useGeeksHackingPortalApiEndpointsParticipantsHackathonGetEndpoint({ path: computed(() => ({ hackathonIdOrShortCode: props.hackathonId })) })
const { data: challengesData, isLoading } = useGeeksHackingPortalApiEndpointsParticipantsHackathonChallengesListEndpoint({ path: computed(() => ({ hackathonId: props.hackathonId })) })

const challenges = computed(() => [...(challengesData.value?.challenges ?? [])].reverse())
const challengeItems = computed(() =>
  challenges.value.map(challenge => ({
    label: challenge.sponsor ? `${challenge.title} (${challenge.sponsor})` : (challenge.title ?? ''),
    value: challenge.id ?? '',
  })),
)
const currentChallenge = computed(() => challenges.value.find(c => c.id === props.selectedChallengeId) ?? null)

const selectionEnd = computed(() => {
  const value = hackathon.value?.challengeSelectionEndDate
  return value ? new Date(value) : null
})
const isClosed = computed(() => !!selectionEnd.value && new Date() > selectionEnd.value)
const deadlineText = computed(() => {
  if (!selectionEnd.value)
    return ''
  const formatted = new Intl.DateTimeFormat('en-SG', { timeZone: HACKATHON_TIME_ZONE, weekday: 'short', day: 'numeric', month: 'short', hour: 'numeric', minute: '2-digit' }).format(selectionEnd.value)
  return `${formatted} ${HACKATHON_TIME_ZONE_LABEL}`
})

const choice = ref<string>(props.selectedChallengeId ?? '')
watch(() => props.selectedChallengeId, (value) => {
  choice.value = value ?? ''
})
const isDirty = computed(() => !!choice.value && choice.value !== (props.selectedChallengeId ?? ''))

const selectChallengeMutation = useGeeksHackingPortalApiEndpointsParticipantsHackathonTeamsSelectChallengeEndpoint()
const saveError = ref('')

async function saveChoice() {
  if (!isDirty.value || isClosed.value)
    return
  saveError.value = ''
  try {
    await selectChallengeMutation.mutateAsync({ path: { hackathonId: props.hackathonId, teamId: props.teamId }, body: { challengeId: choice.value } })
    await refresh()
    const picked = challenges.value.find(c => c.id === choice.value)
    toast.success('Challenge saved', { description: picked?.title ? `${props.teamName} is working on “${picked.title}”.` : undefined })
  }
  catch (error) {
    saveError.value = getApiErrorMessage(error, 'We couldn\'t save your team\'s challenge. Try again.')
  }
}
</script>

<template>
  <section
    class="flex flex-col gap-4 border-gh-t border-gh-line pt-6"
    aria-labelledby="pick-title"
  >
    <div class="flex flex-col gap-1">
      <h2
        id="pick-title"
        class="m-0 font-display text-2xl font-bold"
      >
        Your challenge
      </h2>
      <p
        v-if="isClosed"
        class="m-0 max-w-[65ch] text-gh-muted [&_strong]:text-gh-text"
      >
        The challenge statement {{ teamName }} is working on.
      </p>
      <p
        v-else
        class="m-0 max-w-[65ch] text-gh-muted [&_strong]:text-gh-text"
      >
        Pick the challenge statement {{ teamName }} will work on.
        <template v-if="deadlineText && !isClosed">
          You can change it until <strong>{{ deadlineText }}</strong>.
        </template>
      </p>
    </div>

    <Empty
      v-if="isLoading"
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

    <Empty
      v-else-if="!challenges.length"
      class="border-dashed gap-2 px-4 py-6"
    >
      <EmptyHeader>
        <EmptyMedia variant="icon" class="mb-1 size-10 [&_.iconify]:size-[18px]">
          <Icon name="material-symbols:flag-rounded" aria-hidden="true" />
        </EmptyMedia>
        <EmptyTitle class="text-gh-md">
          No challenges yet
        </EmptyTitle>
        <EmptyDescription>Once the organisers release the challenge statements you can pick one here.</EmptyDescription>
      </EmptyHeader>
    </Empty>

    <!-- locked -->
    <template v-else-if="isClosed">
      <Alert>
        <Icon name="material-symbols:info-rounded" aria-hidden="true" />
        <AlertTitle>Challenge selection has closed</AlertTitle>
        <AlertDescription>{{ currentChallenge ? 'Your team\'s pick is locked in.' : 'Your team didn\'t pick a challenge before the deadline. Talk to the organisers.' }}</AlertDescription>
      </Alert>
      <div
        v-if="currentChallenge"
        class="flex items-center gap-2.5 rounded-gh-lg border-gh border-gh-line bg-gh-surface px-4 py-3.5"
      >
        <Icon
          name="material-symbols:lock-rounded"
          aria-hidden="true"
        />
        <span>
          <span class="font-bold">{{ currentChallenge.title }}</span>
          <span
            v-if="currentChallenge.sponsor"
            class="text-gh-muted"
          > · {{ currentChallenge.sponsor }}</span>
        </span>
      </div>
    </template>

    <!-- open -->
    <form
      v-else
      class="flex flex-wrap items-start gap-3"
      novalidate
      @submit.prevent="saveChoice"
    >
      <Field
        class="min-w-0 flex-1"
        :data-invalid="!!saveError || undefined"
      >
        <FieldLabel :for="`${uid}-challenge-statement`">
          Challenge statement
        </FieldLabel>
        <Select v-model="choice">
          <SelectTrigger
            :id="`${uid}-challenge-statement`"
            :aria-describedby="describedBy((currentChallenge ? `Saved: ${currentChallenge.title}` : 'Not chosen yet.') && `${uid}-challenge-statement-hint`, saveError && `${uid}-challenge-statement-error`)"
            :aria-invalid="!!saveError || undefined"
          >
            <SelectValue placeholder="Choose a challenge" />
          </SelectTrigger>
          <SelectContent>
            <SelectItem
              v-for="item in challengeItems"
              :key="String(item.value)"
              :value="item.value"
            >
              {{ item.label }}
            </SelectItem>
          </SelectContent>
        </Select>
        <FieldDescription v-if="currentChallenge ? `Saved: ${currentChallenge.title}` : 'Not chosen yet.'" :id="`${uid}-challenge-statement-hint`">
          {{ currentChallenge ? `Saved: ${currentChallenge.title}` : 'Not chosen yet.' }}
        </FieldDescription>
        <FieldError v-if="saveError" :id="`${uid}-challenge-statement-error`">
          {{ saveError }}
        </FieldError>
      </Field>
      <Button
        :disabled="!isDirty || selectChallengeMutation.isPending.value"
        type="submit"
        class="mt-[27px]"
      >
        <Spinner v-if="selectChallengeMutation.isPending.value" aria-label="Saving" />
        Save choice
      </Button>
    </form>

    <NuxtLink
      v-if="challenges.length"
      :to="`/${hackathon?.shortCode ?? ''}/challenges`"
      class="inline-flex items-center gap-1 self-start rounded-[2px] text-sm font-semibold text-gh-text underline underline-offset-3 focus-visible:outline-3 focus-visible:outline-offset-2 focus-visible:outline-gh-focus"
    >
      Read the full challenge statements
      <Icon
        name="material-symbols:arrow-forward-rounded"
        aria-hidden="true"
      />
    </NuxtLink>
  </section>
</template>
