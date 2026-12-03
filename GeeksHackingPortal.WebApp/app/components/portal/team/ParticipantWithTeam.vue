<script setup lang="ts">
import type { GeeksHackingPortalApiEndpointsParticipantsHackathonTeamsGetMineEndpointStatus200 } from '@geekshacking/portal-sdk'
import {
  useGeeksHackingPortalApiEndpointsParticipantsHackathonTeamsLeaveEndpoint,
  useGeeksHackingPortalApiEndpointsParticipantsHackathonTeamsRemoveMemberEndpoint,
  useGeeksHackingPortalApiEndpointsParticipantsHackathonTeamsUpdateEndpoint,
} from '@geekshacking/portal-sdk/hooks'
import { computed, ref } from 'vue'
import { toast } from 'vue-sonner'

/**
 * Your team: name and description (editable), the member list with open spots, the invite
 * link to share, and leaving. Edits, removals and leaving go through confirm dialogs that keep
 * the API's error message in view when something fails.
 */
const props = defineProps<{
  team: GeeksHackingPortalApiEndpointsParticipantsHackathonTeamsGetMineEndpointStatus200
  hackathonId: string | null
  shortCode: string
}>()

// ids for label/control wiring
const uid = useId()

const MAX_TEAM_SIZE = 5

const { refresh, reset } = useMyTeamCache(() => props.hackathonId)

const members = computed(() => props.team.members ?? [])
const openSpots = computed(() => Math.max(0, MAX_TEAM_SIZE - members.value.length))
const isFull = computed(() => openSpots.value === 0)

const leaveTeamMutation = useGeeksHackingPortalApiEndpointsParticipantsHackathonTeamsLeaveEndpoint()
const removeTeamMemberMutation = useGeeksHackingPortalApiEndpointsParticipantsHackathonTeamsRemoveMemberEndpoint()
const updateTeamMutation = useGeeksHackingPortalApiEndpointsParticipantsHackathonTeamsUpdateEndpoint()

// ---- edit details
const showEditTeam = ref(false)
const editTeamName = ref('')
const editTeamDescription = ref('')
const editError = ref('')

function openEditTeam() {
  editTeamName.value = props.team.name ?? ''
  editTeamDescription.value = props.team.description ?? ''
  editError.value = ''
  showEditTeam.value = true
}

async function handleUpdateTeam() {
  if (!props.hackathonId || !props.team.id)
    return
  if (!editTeamName.value.trim()) {
    editError.value = 'Your team needs a name.'
    return
  }
  editError.value = ''
  try {
    await updateTeamMutation.mutateAsync({ path: { hackathonId: props.hackathonId, teamId: props.team.id }, body: { name: editTeamName.value.trim(), description: editTeamDescription.value.trim() } })
    await refresh()
    showEditTeam.value = false
    toast.success('Team details saved')
  }
  catch (error) {
    editError.value = getApiErrorMessage(error, 'We couldn\'t save your changes. Try again.')
  }
}

// ---- remove a member
const removeTarget = ref<{ userId: string, name: string } | null>(null)
const removeError = ref('')

function askRemove(member: { userId?: string | null, name?: string | null }) {
  if (!member.userId)
    return
  removeError.value = ''
  removeTarget.value = { userId: member.userId, name: member.name || 'this member' }
}

async function handleRemoveMember() {
  if (!removeTarget.value || !props.hackathonId || !props.team.id)
    return
  removeError.value = ''
  try {
    const name = removeTarget.value.name
    await removeTeamMemberMutation.mutateAsync({ path: { hackathonId: props.hackathonId, teamId: props.team.id, userId: removeTarget.value.userId } })
    await refresh()
    removeTarget.value = null
    toast.success(`${name} was removed from the team`)
  }
  catch (error) {
    removeError.value = getApiErrorMessage(error, 'We couldn\'t remove this member. Try again.')
  }
}

// ---- leave
const showLeaveConfirm = ref(false)
const leaveError = ref('')

function askLeave() {
  leaveError.value = ''
  showLeaveConfirm.value = true
}

async function handleLeaveTeam() {
  if (!props.hackathonId)
    return
  leaveError.value = ''
  try {
    await leaveTeamMutation.mutateAsync({ path: { hackathonId: props.hackathonId } })
    showLeaveConfirm.value = false
    toast.success(`You left ${props.team.name ?? 'the team'}`)
    await reset()
  }
  catch (error) {
    leaveError.value = getApiErrorMessage(error, 'We couldn\'t take you out of the team. Try again.')
  }
}

// ---- invite link
const inviteUrl = computed(() => {
  if (!props.team.joinCode || !import.meta.client)
    return ''
  const url = new URL(`/${props.shortCode}/team`, window.location.origin)
  url.searchParams.set('joinCode', props.team.joinCode)
  return url.toString()
})
const isCopied = ref(false)
async function copyInviteUrl() {
  if (!inviteUrl.value)
    return
  try {
    await navigator.clipboard.writeText(inviteUrl.value)
    isCopied.value = true
    setTimeout(() => {
      isCopied.value = false
    }, 2000)
  }
  catch {
    toast.error('Couldn\'t copy the link', { description: 'Select the link and copy it yourself.', duration: 8000 })
  }
}

function initialOf(name?: string | null) {
  return (name?.trim()?.[0] ?? '?').toUpperCase()
}
</script>

<template>
  <div class="flex flex-col gap-5">
    <!-- name + description -->
    <div class="flex flex-wrap items-start justify-between gap-x-4 gap-y-2">
      <div class="flex min-w-0 flex-[1_1_18rem] flex-col items-start gap-2">
        <GLabelStrip
          label="Your team"
          size="sm"
        />
        <h2 class="m-0 font-display text-[clamp(26px,4vw,36px)] leading-[1.1] font-bold wrap-anywhere">
          {{ team.name }}
        </h2>
        <p
          class="m-0 max-w-[60ch]"
          :class="{ 'text-gh-muted': !team.description }"
        >
          {{ team.description || 'No description yet.' }}
        </p>
      </div>
      <Button
        variant="ghost"
        size="sm"
        class="flex-none"
        @click="openEditTeam"
      >
        <Icon name="material-symbols:edit-rounded" aria-hidden="true" />
        Edit details
      </Button>
    </div>

    <!-- members -->
    <section
      class="flex flex-col gap-3.5 rounded-gh-lg border-gh border-gh-line bg-gh-surface p-5"
      aria-labelledby="team-members-title"
    >
      <div class="flex items-center justify-between gap-3">
        <h3
          id="team-members-title"
          class="m-0 font-display text-lg font-bold"
        >
          Members
        </h3>
        <Badge
          :variant="badgeVariant(isFull ? 'ok' : 'neutral')"
        >
          {{ `${members.length} of ${MAX_TEAM_SIZE}` }}
        </Badge>
      </div>
      <ul class="m-0 flex list-none flex-col p-0">
        <li
          v-for="member in members"
          :key="member.userId!"
          class="flex min-h-[52px] items-center gap-3 py-1.5 not-first:border-gh-t not-first:border-gh-line-soft"
        >
          <span
            class="grid size-9 flex-none place-items-center rounded-gh-pill border-gh font-display font-bold border-gh-line bg-gh-sunken"
            aria-hidden="true"
          >{{ initialOf(member.name) }}</span>
          <span class="flex min-w-0 flex-1 flex-wrap items-center gap-2 wrap-anywhere font-semibold">
            {{ member.name }}
            <span
              v-if="member.isCurrentUser"
              class="rounded-gh-pill bg-gh-accent px-2 py-px text-[11px] font-bold tracking-[0.06em] text-gh-on-accent uppercase"
            >You</span>
          </span>
          <Button
            v-if="!member.isCurrentUser"
            variant="ghost"
            size="sm"
            :aria-label="`Remove ${member.name}`"
            class="text-gh-err"
            @click="askRemove(member)"
          >
            Remove
          </Button>
        </li>
        <li
          v-for="n in openSpots"
          :key="`open-${n}`"
          class="flex min-h-[52px] items-center gap-3 py-1.5 not-first:border-gh-t not-first:border-gh-line-soft"
        >
          <span
            class="grid size-9 flex-none place-items-center rounded-gh-pill border-gh font-display font-bold border-dashed border-gh-line-soft text-gh-muted"
            aria-hidden="true"
          >
            <Icon name="material-symbols:add-rounded" />
          </span>
          <span class="flex min-w-0 flex-1 flex-wrap items-center gap-2 wrap-anywhere font-medium text-gh-muted">Open spot</span>
        </li>
      </ul>
    </section>

    <!-- invite -->
    <section
      v-if="!isFull"
      class="flex flex-col gap-3.5 rounded-gh-lg border-gh border-gh-line bg-gh-surface p-5"
      aria-labelledby="team-invite-title"
    >
      <div class="flex flex-col gap-1">
        <h3
          id="team-invite-title"
          class="m-0 font-display text-lg font-bold"
        >
          Invite teammates
        </h3>
        <p class="m-0 text-sm text-gh-muted">
          Share this link. Anyone accepted into the event can use it to join, until the team is full.
        </p>
      </div>
      <div class="flex flex-wrap items-end gap-2.5">
        <Field class="min-w-0 flex-1">
          <FieldLabel :for="`${uid}-invite-link`" class="sr-only">
            Invite link
          </FieldLabel>
          <Input
            :id="`${uid}-invite-link`"
            :model-value="inviteUrl"
            readonly
            class="font-mono text-gh-sm tracking-normal"
            @focus="(e: FocusEvent) => (e.target as HTMLInputElement).select()"
          />
        </Field>
        <Button
          class="flex-none"
          @click="copyInviteUrl"
        >
          <Icon :name="isCopied ? 'material-symbols:check-rounded' : 'material-symbols:content-copy-rounded'" aria-hidden="true" />
          {{ isCopied ? 'Copied' : 'Copy link' }}
        </Button>
      </div>
      <p class="m-0 text-sm text-gh-muted">
        Invite code: <code class="rounded-gh-sm bg-gh-sunken px-1.5 py-px font-mono text-gh-sm text-gh-text">{{ team.joinCode }}</code>
      </p>
      <span
        class="sr-only"
        aria-live="polite"
      >{{ isCopied ? 'Invite link copied' : '' }}</span>
    </section>

    <div>
      <Button
        variant="ghost"
        class="text-gh-err"
        @click="askLeave"
      >
        <Icon name="material-symbols:logout-rounded" aria-hidden="true" />
        Leave team
      </Button>
    </div>

    <!-- edit details -->
    <Dialog v-model:open="showEditTeam">
      <DialogContent>
        <DialogHeader>
          <DialogTitle>Edit team details</DialogTitle>
        </DialogHeader>
        <form
          id="edit-team-form"
          class="flex flex-col gap-4"
          novalidate
          @submit.prevent="handleUpdateTeam"
        >
          <Field :data-invalid="!!editError || undefined">
            <FieldLabel :for="`${uid}-team-name`">
              Team name<span class="text-gh-err" aria-hidden="true"> *</span>
            </FieldLabel>
            <Input
              :id="`${uid}-team-name`"
              v-model="editTeamName"
              :aria-describedby="describedBy(editError && `${uid}-team-name-error`)"
              required
              :aria-invalid="!!editError || undefined"
            />
            <FieldError v-if="editError" :id="`${uid}-team-name-error`">
              {{ editError }}
            </FieldError>
          </Field>
          <Field>
            <FieldLabel :for="`${uid}-description`">
              Description
            </FieldLabel>
            <Textarea
              :id="`${uid}-description`"
              v-model="editTeamDescription"
              class="field-sizing-fixed min-h-0"
              :rows="3"
            />
          </Field>
        </form>

        <DialogFooter>
          <Button
            variant="ghost"
            @click="showEditTeam = false"
          >
            Cancel
          </Button>
          <Button
            :disabled="updateTeamMutation.isPending.value"
            type="submit"
            form="edit-team-form"
          >
            <Spinner v-if="updateTeamMutation.isPending.value" aria-label="Saving" />
            Save
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>

    <!-- remove member -->
    <Dialog :open="!!removeTarget" @update:open="(open: boolean) => { if (!open) removeTarget = null }">
      <DialogContent class="max-w-[420px]">
        <DialogHeader>
          <DialogTitle>{{ `Remove ${removeTarget?.name ?? 'member'}?` }}</DialogTitle>
          <DialogDescription>They'll lose access to the team and its submission. They can rejoin with the invite link.</DialogDescription>
        </DialogHeader>
        <Alert
          v-if="removeError"
          variant="destructive"
        >
          <Icon name="material-symbols:error-rounded" aria-hidden="true" />
          <AlertTitle>Not removed</AlertTitle>
          <AlertDescription>{{ removeError }}</AlertDescription>
        </Alert>

        <DialogFooter>
          <Button
            variant="ghost"
            @click="removeTarget = null"
          >
            Cancel
          </Button>
          <Button
            variant="destructive"
            :disabled="removeTeamMemberMutation.isPending.value"
            @click="handleRemoveMember"
          >
            <Spinner v-if="removeTeamMemberMutation.isPending.value" aria-label="Removing" />
            Remove
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>

    <!-- leave -->
    <Dialog v-model:open="showLeaveConfirm">
      <DialogContent class="max-w-[420px]">
        <DialogHeader>
          <DialogTitle>{{ `Leave ${team.name}?` }}</DialogTitle>
          <DialogDescription>{{ members.length === 1 ? 'You\'re the only member, so the team will be left empty.' : 'Your teammates keep the team. You can rejoin with their invite link.' }}</DialogDescription>
        </DialogHeader>
        <Alert
          v-if="leaveError"
          variant="destructive"
        >
          <Icon name="material-symbols:error-rounded" aria-hidden="true" />
          <AlertTitle>You're still in the team</AlertTitle>
          <AlertDescription>{{ leaveError }}</AlertDescription>
        </Alert>

        <DialogFooter>
          <Button
            variant="ghost"
            @click="showLeaveConfirm = false"
          >
            Stay
          </Button>
          <Button
            variant="destructive"
            :disabled="leaveTeamMutation.isPending.value"
            @click="handleLeaveTeam"
          >
            <Spinner v-if="leaveTeamMutation.isPending.value" aria-label="Leaving" />
            Leave team
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  </div>
</template>
