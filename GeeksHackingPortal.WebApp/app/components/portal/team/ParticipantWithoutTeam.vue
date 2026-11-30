<script setup lang="ts">
import {
  useGeeksHackingPortalApiEndpointsParticipantsHackathonTeamsCreateEndpoint,
  useGeeksHackingPortalApiEndpointsParticipantsTeamsJoinByCodeEndpoint,
} from '@geekshacking/portal-sdk/hooks'
import { computed, nextTick, onMounted, ref } from 'vue'

// ids for label/control wiring
const uid = useId()

/**
 * No team yet: start one or join one with an invite code. An invite link's code arrives
 * prefilled, and then the join form comes first and gets focus.
 */
const props = defineProps<{
  hackathonId: string | null
  initialJoinCode?: string | null
}>()

const { refresh } = useMyTeamCache(() => props.hackathonId)

const newTeamName = ref('')
const newTeamDescription = ref('')
const joinCode = ref(props.initialJoinCode ?? '')
const createError = ref('')
const joinError = ref('')

const createTeamMutation = useGeeksHackingPortalApiEndpointsParticipantsHackathonTeamsCreateEndpoint()
const joinTeamMutation = useGeeksHackingPortalApiEndpointsParticipantsTeamsJoinByCodeEndpoint()

const fromInvite = computed(() => !!props.initialJoinCode)

async function handleCreateTeam() {
  createError.value = ''
  if (!newTeamName.value.trim()) {
    createError.value = 'Give your team a name.'
    return
  }
  if (!props.hackathonId)
    return
  try {
    await createTeamMutation.mutateAsync({
      path: { hackathonId: props.hackathonId },
      body: {
        name: newTeamName.value.trim(),
        description: newTeamDescription.value.trim() || undefined,
      },
    })
    await refresh()
  }
  catch (error) {
    createError.value = getApiErrorMessage(error, 'We couldn\'t create the team. Try again.')
  }
}

async function handleJoinTeam() {
  joinError.value = ''
  if (!joinCode.value.trim()) {
    joinError.value = 'Enter the invite code your team shared with you.'
    return
  }
  try {
    await joinTeamMutation.mutateAsync({ body: { joinCode: joinCode.value.trim() } })
    await refresh()
  }
  catch (error) {
    joinError.value = getApiErrorMessage(error, 'That invite code didn\'t work. Check it and try again.')
  }
}

const joinInput = ref<HTMLElement | null>(null)
onMounted(async () => {
  if (!fromInvite.value)
    return
  await nextTick()
  joinInput.value?.querySelector('input')?.focus()
})
</script>

<template>
  <div class="no-team">
    <div class="no-team__intro">
      <h2 class="no-team__title">
        You don't have a team yet
      </h2>
      <p class="no-team__lead">
        Start a team and invite up to four others, or join a team with the invite code they shared.
      </p>
    </div>

    <div
      class="no-team__grid"
      :class="{ 'no-team__grid--invite': fromInvite }"
    >
      <!-- start a team -->
      <form
        class="no-team__card"
        novalidate
        aria-labelledby="create-team-title"
        @submit.prevent="handleCreateTeam"
      >
        <h3
          id="create-team-title"
          class="no-team__card-title"
        >
          Start a team
        </h3>
        <Field :data-invalid="!!createError || undefined">
          <FieldLabel :for="`${uid}-team-name`">Team name<span class="text-gh-err" aria-hidden="true"> *</span></FieldLabel>
          <Input
            v-model="newTeamName"
            autocomplete="off"
            :id="`${uid}-team-name`"
            :aria-describedby="describedBy(createError && `${uid}-team-name-error`)"
            required
            :aria-invalid="!!createError || undefined"
          />
          <FieldError v-if="createError" :id="`${uid}-team-name-error`">{{ createError }}</FieldError>
        </Field>
        <Field>
          <FieldLabel :for="`${uid}-description`">Description</FieldLabel>
          <Textarea
            class="field-sizing-fixed min-h-0"
            v-model="newTeamDescription"
            :id="`${uid}-description`"
            :aria-describedby="describedBy(`${uid}-description-hint`)"
            :rows="3"
          />
          <FieldDescription :id="`${uid}-description-hint`">Optional. What you're hoping to build, or who you're looking for.</FieldDescription>
        </Field>
        <Button
          :variant="fromInvite ? 'secondary' : 'default'"
          :disabled="createTeamMutation.isPending.value"
          type="submit"
          class="self-start"
        >
          <Spinner v-if="createTeamMutation.isPending.value" aria-label="Creating team" />
          <Icon v-else name="material-symbols:group-add-rounded" aria-hidden="true" />
          Create team
        </Button>
      </form>

      <!-- join a team -->
      <form
        class="no-team__card"
        novalidate
        aria-labelledby="join-team-title"
        @submit.prevent="handleJoinTeam"
      >
        <h3
          id="join-team-title"
          class="no-team__card-title"
        >
          Join a team
        </h3>
        <p
          v-if="fromInvite"
          class="no-team__note"
        >
          You opened an invite link, so its code is filled in for you.
        </p>
        <div ref="joinInput">
          <Field :data-invalid="!!joinError || undefined">
            <FieldLabel :for="`${uid}-invite-code`">Invite code<span class="text-gh-err" aria-hidden="true"> *</span></FieldLabel>
            <Input
              v-model="joinCode"
              autocomplete="off"
              spellcheck="false"
              class="no-team__code"
              :id="`${uid}-invite-code`"
              :aria-describedby="describedBy(`${uid}-invite-code-hint`, joinError && `${uid}-invite-code-error`)"
              required
              :aria-invalid="!!joinError || undefined"
            />
            <FieldDescription :id="`${uid}-invite-code-hint`">Ask a teammate for their team's invite link or code.</FieldDescription>
            <FieldError v-if="joinError" :id="`${uid}-invite-code-error`">{{ joinError }}</FieldError>
          </Field>
        </div>
        <Button
          :variant="fromInvite ? 'default' : 'secondary'"
          :disabled="joinTeamMutation.isPending.value"
          type="submit"
          class="self-start"
        >
          <Spinner v-if="joinTeamMutation.isPending.value" aria-label="Joining team" />
          <Icon v-else name="material-symbols:login-rounded" aria-hidden="true" />
          Join team
        </Button>
      </form>
    </div>
  </div>
</template>

<style scoped>
.no-team {
  display: flex;
  flex-direction: column;
  gap: 20px;
}
.no-team__intro {
  display: flex;
  flex-direction: column;
  gap: 6px;
}
.no-team__title {
  margin: 0;
  font-family: var(--font-display);
  font-size: clamp(24px, 3vw, 30px);
  font-weight: 700;
  line-height: 1.15;
}
.no-team__lead {
  max-width: 60ch;
  margin: 0;
  color: var(--gh-text-muted);
}
.no-team__grid {
  display: grid;
  grid-template-columns: 1fr;
  gap: 16px;
}
@media (min-width: 768px) {
  .no-team__grid { grid-template-columns: 1fr 1fr; }
}
/* arriving from an invite: the join form comes first */
.no-team__grid--invite > :last-child {
  order: -1;
}
.no-team__card {
  display: flex;
  flex-direction: column;
  gap: 16px;
  min-width: 0;
  padding: 20px;
  border: var(--gh-border-width) solid var(--gh-line);
  border-radius: var(--radius-gh-lg);
  background: var(--gh-surface);
}
.no-team__card-title {
  margin: 0;
  font-family: var(--font-display);
  font-size: 20px;
  font-weight: 700;
}
.no-team__note {
  margin: -8px 0 0;
  font-size: 14px;
  color: var(--gh-text-muted);
}
.no-team__code :deep(input) {
  font-family: var(--font-mono);
  letter-spacing: 0.04em;
}
</style>
