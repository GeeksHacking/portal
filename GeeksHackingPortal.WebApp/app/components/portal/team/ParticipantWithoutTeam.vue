<script setup lang="ts">
import {
  useGeeksHackingPortalApiEndpointsParticipantsHackathonTeamsCreateEndpoint,
  useGeeksHackingPortalApiEndpointsParticipantsTeamsJoinByCodeEndpoint,
} from '@geekshacking/portal-sdk/hooks'
import { computed, nextTick, onMounted, ref } from 'vue'

/**
 * No team yet: start one or join one with an invite code. An invite link's code arrives
 * prefilled, and then the join form comes first and gets focus.
 */
const props = defineProps<{
  hackathonId: string | null
  initialJoinCode?: string | null
}>()

// ids for label/control wiring
const uid = useId()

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
  <div class="flex flex-col gap-5">
    <div class="flex flex-col gap-1.5">
      <h2 class="m-0 font-display text-[clamp(24px,3vw,30px)] leading-[1.15] font-bold">
        You don't have a team yet
      </h2>
      <p class="m-0 max-w-[60ch] text-gh-muted">
        Start a team and invite up to four others, or join a team with the invite code they shared.
      </p>
    </div>

    <div
      class="grid grid-cols-1 gap-4 md:grid-cols-2"
      :class="{ '[&>:last-child]:-order-1': fromInvite }"
    >
      <!-- start a team -->
      <form
        class="flex min-w-0 flex-col gap-4 rounded-gh-lg border-gh border-gh-line bg-gh-surface p-5"
        novalidate
        aria-labelledby="create-team-title"
        @submit.prevent="handleCreateTeam"
      >
        <h3
          id="create-team-title"
          class="m-0 font-display text-xl font-bold"
        >
          Start a team
        </h3>
        <Field :data-invalid="!!createError || undefined">
          <FieldLabel :for="`${uid}-team-name`">
            Team name<span class="text-gh-err" aria-hidden="true"> *</span>
          </FieldLabel>
          <Input
            :id="`${uid}-team-name`"
            v-model="newTeamName"
            autocomplete="off"
            :aria-describedby="describedBy(createError && `${uid}-team-name-error`)"
            required
            :aria-invalid="!!createError || undefined"
          />
          <FieldError v-if="createError" :id="`${uid}-team-name-error`">
            {{ createError }}
          </FieldError>
        </Field>
        <Field>
          <FieldLabel :for="`${uid}-description`">
            Description
          </FieldLabel>
          <Textarea
            :id="`${uid}-description`"
            v-model="newTeamDescription"
            class="field-sizing-fixed min-h-0"
            :aria-describedby="describedBy(`${uid}-description-hint`)"
            :rows="3"
          />
          <FieldDescription :id="`${uid}-description-hint`">
            Optional. What you're hoping to build, or who you're looking for.
          </FieldDescription>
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
        class="flex min-w-0 flex-col gap-4 rounded-gh-lg border-gh border-gh-line bg-gh-surface p-5"
        novalidate
        aria-labelledby="join-team-title"
        @submit.prevent="handleJoinTeam"
      >
        <h3
          id="join-team-title"
          class="m-0 font-display text-xl font-bold"
        >
          Join a team
        </h3>
        <p
          v-if="fromInvite"
          class="-mt-2 mb-0 text-sm text-gh-muted"
        >
          You opened an invite link, so its code is filled in for you.
        </p>
        <div ref="joinInput">
          <Field :data-invalid="!!joinError || undefined">
            <FieldLabel :for="`${uid}-invite-code`">
              Invite code<span class="text-gh-err" aria-hidden="true"> *</span>
            </FieldLabel>
            <Input
              :id="`${uid}-invite-code`"
              v-model="joinCode"
              autocomplete="off"
              spellcheck="false"
              class="font-mono tracking-[0.04em]"
              :aria-describedby="describedBy(`${uid}-invite-code-hint`, joinError && `${uid}-invite-code-error`)"
              required
              :aria-invalid="!!joinError || undefined"
            />
            <FieldDescription :id="`${uid}-invite-code-hint`">
              Ask a teammate for their team's invite link or code.
            </FieldDescription>
            <FieldError v-if="joinError" :id="`${uid}-invite-code-error`">
              {{ joinError }}
            </FieldError>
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
