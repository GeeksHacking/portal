<script setup lang="ts">
import {
  geeksHackingPortalApiEndpointsOrganizersHackathonGetEndpointQueryKey,
  geeksHackingPortalApiEndpointsOrganizersHackathonListEndpointQueryKey,
  geeksHackingPortalApiEndpointsParticipantsHackathonListEndpointQueryKey,
  useGeeksHackingPortalApiEndpointsAuthWhoAmIEndpoint,
  useGeeksHackingPortalApiEndpointsOrganizersActivitiesHackathonsEndpoint,
  useGeeksHackingPortalApiEndpointsOrganizersHackathonCreateEndpoint,
  useGeeksHackingPortalApiEndpointsOrganizersHackathonGetEndpoint,
} from '@geekshacking/portal-sdk/hooks'
import { useQueryClient } from '@tanstack/vue-query'
import { toast } from 'vue-sonner'
import { formatHackathonDateTimeInput, HACKATHON_TIME_ZONE_LABEL, serializeHackathonDateTimeInput } from '~/utils/hackathon-date-time'

/**
 * Create or edit a hackathon on its own page (it used to be a pop-up on the workspace).
 * Admins only, as before. Same API calls and body as before; adds checks the browser can do
 * (name, website address, dates in order) and shows the API's field errors next to each field.
 * Without `hackathonId` it creates; with one it loads that hackathon and edits it.
 */
const props = defineProps<{
  hackathonId?: string
}>()

// ids for label/control wiring
const uid = useId()

const queryClient = useQueryClient()
const isEditing = computed(() => !!props.hackathonId)

const { data: user, isLoading: isLoadingUser } = useGeeksHackingPortalApiEndpointsAuthWhoAmIEndpoint()
const isAdmin = computed(() => !!user.value?.isRoot)

const { data: hackathon, isLoading: isLoadingHackathon, error: loadError } = useGeeksHackingPortalApiEndpointsOrganizersHackathonGetEndpoint(
  { path: computed(() => ({ hackathonId: props.hackathonId ?? '' })) },
  { query: { enabled: computed(() => isEditing.value && isAdmin.value) } },
)

const createMutation = useGeeksHackingPortalApiEndpointsOrganizersHackathonCreateEndpoint()
const updateMutation = useGeeksHackingPortalApiEndpointsOrganizersActivitiesHackathonsEndpoint()
const isSaving = computed(() => createMutation.isPending.value || updateMutation.isPending.value)

function emptyForm() {
  return {
    name: '',
    shortCode: '',
    description: '',
    venue: '',
    homepageUri: '',
    eventStartDate: '',
    eventEndDate: '',
    submissionsStartDate: '',
    challengeSelectionEndDate: '',
    submissionsEndDate: '',
    judgingStartDate: '',
    judgingEndDate: '',
    isPublished: false,
    emailTemplates: {} as Record<string, string>,
  }
}
type Form = ReturnType<typeof emptyForm>

const form = ref<Form>(emptyForm())
const snapshot = ref(JSON.stringify(form.value))
const isDirty = computed(() => JSON.stringify(form.value) !== snapshot.value)

function load(next: Form) {
  form.value = next
  snapshot.value = JSON.stringify(next)
}

// load once: a background refetch mustn't overwrite what's being typed
let loaded = false
watch(hackathon, (value) => {
  if (!value || loaded)
    return
  loaded = true
  load({
    name: value.name ?? '',
    shortCode: value.shortCode ?? '',
    description: value.description ?? '',
    venue: value.venue ?? '',
    homepageUri: value.homepageUri ?? '',
    eventStartDate: formatHackathonDateTimeInput(value.eventStartDate),
    eventEndDate: formatHackathonDateTimeInput(value.eventEndDate),
    submissionsStartDate: formatHackathonDateTimeInput(value.submissionsStartDate),
    challengeSelectionEndDate: formatHackathonDateTimeInput(value.challengeSelectionEndDate),
    submissionsEndDate: formatHackathonDateTimeInput(value.submissionsEndDate),
    judgingStartDate: formatHackathonDateTimeInput(value.judgingStartDate),
    judgingEndDate: formatHackathonDateTimeInput(value.judgingEndDate),
    isPublished: value.isPublished ?? false,
    emailTemplates: { ...(value.emailTemplates ?? {}) },
  })
}, { immediate: true })

useHead(() => ({ title: isEditing.value ? `Edit ${hackathon.value?.name ?? 'hackathon'}` : 'New hackathon' }))

// ---- validation ---------------------------------------------------------------------------------
const errors = ref<Partial<Record<keyof Form, string>>>({})
const saveError = ref('')

function isHttpUrl(value: string) {
  return URL.canParse(value) && ['http:', 'https:'].includes(new URL(value).protocol)
}

function validate() {
  const f = form.value
  const next: typeof errors.value = {}
  if (!f.name.trim())
    next.name = 'Give the hackathon a name.'
  if (!f.shortCode.trim())
    next.shortCode = 'Add a short code.'
  else if (!/^[A-Z0-9-]{3,16}$/i.test(f.shortCode.trim()))
    next.shortCode = 'Use 3 to 16 letters, numbers or hyphens.'
  if (!f.homepageUri.trim())
    next.homepageUri = 'Add the event\'s website.'
  else if (!isHttpUrl(f.homepageUri.trim()))
    next.homepageUri = 'Use a full address starting with http:// or https://.'
  if (!f.description.trim())
    next.description = 'Add a description.'
  if (!f.venue.trim())
    next.venue = 'Add where it happens.'
  const missing = {
    eventStartDate: 'Add when the event starts.',
    eventEndDate: 'Add when the event ends.',
    submissionsStartDate: 'Add when submissions open.',
    submissionsEndDate: 'Add when submissions close.',
    judgingStartDate: 'Add when judging starts.',
    judgingEndDate: 'Add when judging ends.',
  } as const
  for (const [key, message] of Object.entries(missing) as [keyof typeof missing, string][]) {
    if (!f[key])
      next[key] = message
  }
  // datetime-local values compare correctly as strings
  if (f.eventStartDate && f.eventEndDate && f.eventEndDate <= f.eventStartDate)
    next.eventEndDate = 'End after the event starts.'
  if (f.submissionsStartDate && f.submissionsEndDate && f.submissionsEndDate <= f.submissionsStartDate)
    next.submissionsEndDate = 'End after submissions open.'
  if (f.judgingStartDate && f.judgingEndDate && f.judgingEndDate <= f.judgingStartDate)
    next.judgingEndDate = 'End after judging starts.'
  errors.value = next
  return Object.keys(next).length === 0
}

const apiFields: Record<keyof Form, string> = {
  name: 'Name',
  shortCode: 'ShortCode',
  description: 'Description',
  venue: 'Venue',
  homepageUri: 'HomepageUri',
  eventStartDate: 'EventStartDate',
  eventEndDate: 'EventEndDate',
  submissionsStartDate: 'SubmissionsStartDate',
  challengeSelectionEndDate: 'ChallengeSelectionEndDate',
  submissionsEndDate: 'SubmissionsEndDate',
  judgingStartDate: 'JudgingStartDate',
  judgingEndDate: 'JudgingEndDate',
  isPublished: 'IsPublished',
  emailTemplates: 'EmailTemplates',
}

function applyApiErrors(error: unknown) {
  const bag = getApiValidationErrors(error)
  errors.value = Object.fromEntries(
    (Object.entries(apiFields) as [keyof Form, string][])
      .map(([field, apiName]) => [field, getApiFieldError(bag, apiName)] as const)
      .filter((entry): entry is [keyof Form, string] => !!entry[1]),
  )
}

function focusFirstError() {
  nextTick(() => document.querySelector<HTMLElement>('.ef-form [aria-invalid="true"]')?.focus())
}

async function save() {
  saveError.value = ''
  if (!validate()) {
    saveError.value = 'Fix the highlighted fields, then save again.'
    focusFirstError()
    return
  }

  const f = form.value
  const body = {
    name: f.name.trim() || undefined,
    shortCode: f.shortCode.trim() || undefined,
    description: f.description.trim() || undefined,
    venue: f.venue.trim() || undefined,
    homepageUri: f.homepageUri.trim(),
    eventStartDate: serializeHackathonDateTimeInput(f.eventStartDate),
    eventEndDate: serializeHackathonDateTimeInput(f.eventEndDate),
    submissionsStartDate: serializeHackathonDateTimeInput(f.submissionsStartDate),
    challengeSelectionEndDate: serializeHackathonDateTimeInput(f.challengeSelectionEndDate),
    submissionsEndDate: serializeHackathonDateTimeInput(f.submissionsEndDate),
    judgingStartDate: serializeHackathonDateTimeInput(f.judgingStartDate),
    judgingEndDate: serializeHackathonDateTimeInput(f.judgingEndDate),
    isPublished: f.isPublished,
    emailTemplates: f.emailTemplates,
  }

  try {
    if (isEditing.value && props.hackathonId) {
      await updateMutation.mutateAsync({ path: { hackathonId: props.hackathonId }, body })
      await queryClient.invalidateQueries({ queryKey: geeksHackingPortalApiEndpointsOrganizersHackathonGetEndpointQueryKey({ path: { hackathonId: props.hackathonId } }) })
      toast.success('Hackathon saved', { description: f.name.trim() })
    }
    else {
      await createMutation.mutateAsync({ body })
      toast.success('Hackathon created', { description: f.name.trim() })
    }
    await Promise.all([
      queryClient.invalidateQueries({ queryKey: geeksHackingPortalApiEndpointsParticipantsHackathonListEndpointQueryKey() }),
      queryClient.invalidateQueries({ queryKey: geeksHackingPortalApiEndpointsOrganizersHackathonListEndpointQueryKey() }),
    ])
    snapshot.value = JSON.stringify(form.value)
    await navigateTo('/dash/manage')
  }
  catch (error) {
    console.error('Failed to save hackathon', error)
    applyApiErrors(error)
    saveError.value = getApiValidationSummary(error) ?? getApiErrorMessage(error, 'The hackathon wasn\'t saved. Try again.')
    focusFirstError()
  }
}

const sections = [
  { id: 'hf-basics', label: 'Basics' },
  { id: 'hf-description', label: 'Description' },
  { id: 'hf-venue', label: 'Venue' },
  { id: 'hf-schedule', label: 'Schedule' },
  { id: 'hf-emails', label: 'Emails' },
  { id: 'hf-publishing', label: 'Publishing' },
]
</script>

<template>
  <Empty
    v-if="isLoadingUser || (isEditing && isAdmin && isLoadingHackathon)"
    role="status"
    aria-live="polite"
  >
    <EmptyHeader>
      <Spinner class="size-6" aria-hidden="true" />
      <EmptyDescription class="font-semibold">
        {{ isEditing ? 'Loading the hackathon…' : 'Loading…' }}
      </EmptyDescription>
    </EmptyHeader>
  </Empty>

  <Empty
    v-else-if="!isAdmin"
    class="border-dashed"
  >
    <EmptyHeader>
      <EmptyMedia variant="icon">
        <Icon name="material-symbols:lock-rounded" aria-hidden="true" />
      </EmptyMedia>
      <EmptyTitle>Only admins can do this</EmptyTitle>
      <EmptyDescription>Ask a portal admin to create or edit hackathons.</EmptyDescription>
    </EmptyHeader>
    <EmptyContent>
      <Button
        as-child
        variant="secondary"
      >
        <NuxtLink to="/dash/manage">
          <Icon name="material-symbols:arrow-back-rounded" aria-hidden="true" />
          Back to workspace
        </NuxtLink>
      </Button>
    </EmptyContent>
  </Empty>

  <Empty
    v-else-if="isEditing && (loadError || !hackathon)"
    class="border-dashed"
  >
    <EmptyHeader>
      <EmptyMedia variant="icon">
        <Icon name="material-symbols:error-rounded" aria-hidden="true" />
      </EmptyMedia>
      <EmptyTitle>Couldn't load this hackathon</EmptyTitle>
      <EmptyDescription>{{ getApiErrorMessage(loadError, 'It may have been removed, or the link is wrong.') }}</EmptyDescription>
    </EmptyHeader>
    <EmptyContent>
      <Button
        as-child
        variant="secondary"
      >
        <NuxtLink to="/dash/manage">
          <Icon name="material-symbols:arrow-back-rounded" aria-hidden="true" />
          Back to workspace
        </NuxtLink>
      </Button>
    </EmptyContent>
  </Empty>

  <OrganizersEventFormShell
    v-else
    eyebrow="Hackathon"
    :title="isEditing ? (hackathon?.name || 'Edit hackathon') : 'New hackathon'"
    :sections="sections"
    :save-label="isEditing ? 'Save changes' : 'Create hackathon'"
    :saving="isSaving"
    :dirty="isDirty"
    :error="saveError"
    @submit="save"
  >
    <OrganizersFormSection
      id="hf-basics"
      title="Basics"
    >
      <Field :data-invalid="!!errors.name || undefined">
        <FieldLabel :for="`${uid}-name`">
          Name<span class="text-gh-err" aria-hidden="true"> *</span>
        </FieldLabel>
        <Input
          :id="`${uid}-name`"
          v-model="form.name"
          placeholder="GeeksHacking 2026"
          :aria-describedby="describedBy(errors.name && `${uid}-name-error`)"
          required
          :aria-invalid="!!errors.name || undefined"
        />
        <FieldError v-if="errors.name" :id="`${uid}-name-error`">
          {{ errors.name }}
        </FieldError>
      </Field>
      <div class="grid grid-cols-1 gap-4 sm:grid-cols-2">
        <Field :data-invalid="!!errors.shortCode || undefined">
          <FieldLabel :for="`${uid}-short-code`">
            Short code<span class="text-gh-err" aria-hidden="true"> *</span>
          </FieldLabel>
          <Input
            :id="`${uid}-short-code`"
            v-model="form.shortCode"
            placeholder="hack-2026"
            spellcheck="false"
            autocapitalize="off"
            :aria-describedby="describedBy(`${uid}-short-code-hint`, errors.shortCode && `${uid}-short-code-error`)"
            required
            :aria-invalid="!!errors.shortCode || undefined"
          />
          <FieldDescription :id="`${uid}-short-code-hint`">
            Used in the event's links, e.g. /hack-2026/team.
          </FieldDescription>
          <FieldError v-if="errors.shortCode" :id="`${uid}-short-code-error`">
            {{ errors.shortCode }}
          </FieldError>
        </Field>
        <Field :data-invalid="!!errors.homepageUri || undefined">
          <FieldLabel :for="`${uid}-website`">
            Website<span class="text-gh-err" aria-hidden="true"> *</span>
          </FieldLabel>
          <Input
            :id="`${uid}-website`"
            v-model="form.homepageUri"
            type="url"
            placeholder="https://"
            :aria-describedby="describedBy(`${uid}-website-hint`, errors.homepageUri && `${uid}-website-error`)"
            required
            :aria-invalid="!!errors.homepageUri || undefined"
          />
          <FieldDescription :id="`${uid}-website-hint`">
            The event's own site.
          </FieldDescription>
          <FieldError v-if="errors.homepageUri" :id="`${uid}-website-error`">
            {{ errors.homepageUri }}
          </FieldError>
        </Field>
      </div>
    </OrganizersFormSection>

    <OrganizersFormSection
      id="hf-description"
      title="Description"
      required
      description="What the hackathon is about. Participants see it on Explore and the event pages."
    >
      <Field :data-invalid="!!errors.description || undefined">
        <FieldLabel :for="`${uid}-description`" class="sr-only">
          Description<span class="text-gh-err" aria-hidden="true"> *</span>
        </FieldLabel>
        <GMarkdownEditor
          :id="`${uid}-description`"
          v-model="form.description"
          placeholder="What it's about, who it's for, what to bring…"
          :aria-describedby="describedBy(errors.description && `${uid}-description-error`)"
          :invalid="!!errors.description"
          required
        />
        <FieldError v-if="errors.description" :id="`${uid}-description-error`">
          {{ errors.description }}
        </FieldError>
      </Field>
    </OrganizersFormSection>

    <OrganizersFormSection
      id="hf-venue"
      title="Venue"
      required
    >
      <Field :data-invalid="!!errors.venue || undefined">
        <FieldLabel :for="`${uid}-venue`" class="sr-only">
          Venue<span class="text-gh-err" aria-hidden="true"> *</span>
        </FieldLabel>
        <Input
          :id="`${uid}-venue`"
          v-model="form.venue"
          placeholder="Building, room, address"
          :aria-describedby="describedBy(errors.venue && `${uid}-venue-error`)"
          required
          :aria-invalid="!!errors.venue || undefined"
        />
        <FieldError v-if="errors.venue" :id="`${uid}-venue-error`">
          {{ errors.venue }}
        </FieldError>
      </Field>
    </OrganizersFormSection>

    <OrganizersFormSection
      id="hf-schedule"
      title="Schedule"
      :description="`All times are ${HACKATHON_TIME_ZONE_LABEL} (UTC+8).`"
    >
      <div class="grid grid-cols-1 gap-4 sm:grid-cols-2">
        <Field :data-invalid="!!errors.eventStartDate || undefined">
          <FieldLabel :for="`${uid}-event-starts`">
            Event starts<span class="text-gh-err" aria-hidden="true"> *</span>
          </FieldLabel>
          <GDateTimePicker
            :id="`${uid}-event-starts`"
            v-model="form.eventStartDate"
            :aria-describedby="describedBy(errors.eventStartDate && `${uid}-event-starts-error`)"
            :invalid="!!errors.eventStartDate"
            required
          />
          <FieldError v-if="errors.eventStartDate" :id="`${uid}-event-starts-error`">
            {{ errors.eventStartDate }}
          </FieldError>
        </Field>
        <Field :data-invalid="!!errors.eventEndDate || undefined">
          <FieldLabel :for="`${uid}-event-ends`">
            Event ends<span class="text-gh-err" aria-hidden="true"> *</span>
          </FieldLabel>
          <GDateTimePicker
            :id="`${uid}-event-ends`"
            v-model="form.eventEndDate"
            :min="form.eventStartDate || undefined"
            :aria-describedby="describedBy(errors.eventEndDate && `${uid}-event-ends-error`)"
            :invalid="!!errors.eventEndDate"
            required
          />
          <FieldError v-if="errors.eventEndDate" :id="`${uid}-event-ends-error`">
            {{ errors.eventEndDate }}
          </FieldError>
        </Field>
      </div>
      <div class="grid grid-cols-1 gap-4 sm:grid-cols-2">
        <Field :data-invalid="!!errors.submissionsStartDate || undefined">
          <FieldLabel :for="`${uid}-submissions-open`">
            Submissions open<span class="text-gh-err" aria-hidden="true"> *</span>
          </FieldLabel>
          <GDateTimePicker
            :id="`${uid}-submissions-open`"
            v-model="form.submissionsStartDate"
            :aria-describedby="describedBy(errors.submissionsStartDate && `${uid}-submissions-open-error`)"
            :invalid="!!errors.submissionsStartDate"
            required
          />
          <FieldError v-if="errors.submissionsStartDate" :id="`${uid}-submissions-open-error`">
            {{ errors.submissionsStartDate }}
          </FieldError>
        </Field>
        <Field :data-invalid="!!errors.submissionsEndDate || undefined">
          <FieldLabel :for="`${uid}-submissions-close`">
            Submissions close<span class="text-gh-err" aria-hidden="true"> *</span>
          </FieldLabel>
          <GDateTimePicker
            :id="`${uid}-submissions-close`"
            v-model="form.submissionsEndDate"
            :min="form.submissionsStartDate || undefined"
            :aria-describedby="describedBy(errors.submissionsEndDate && `${uid}-submissions-close-error`)"
            :invalid="!!errors.submissionsEndDate"
            required
          />
          <FieldError v-if="errors.submissionsEndDate" :id="`${uid}-submissions-close-error`">
            {{ errors.submissionsEndDate }}
          </FieldError>
        </Field>
      </div>
      <div class="grid grid-cols-1 gap-4 sm:grid-cols-2">
        <Field :data-invalid="!!errors.challengeSelectionEndDate || undefined">
          <FieldLabel :for="`${uid}-challenge-choice-closes`">
            Challenge choice closes
          </FieldLabel>
          <GDateTimePicker
            :id="`${uid}-challenge-choice-closes`"
            v-model="form.challengeSelectionEndDate"
            :aria-describedby="describedBy(`${uid}-challenge-choice-closes-hint`, errors.challengeSelectionEndDate && `${uid}-challenge-choice-closes-error`)"
            :invalid="!!errors.challengeSelectionEndDate"
          />
          <FieldDescription :id="`${uid}-challenge-choice-closes-hint`">
            Optional. Teams can't change their challenge after this. Empty means when submissions close.
          </FieldDescription>
          <FieldError v-if="errors.challengeSelectionEndDate" :id="`${uid}-challenge-choice-closes-error`">
            {{ errors.challengeSelectionEndDate }}
          </FieldError>
        </Field>
      </div>
      <div class="grid grid-cols-1 gap-4 sm:grid-cols-2">
        <Field :data-invalid="!!errors.judgingStartDate || undefined">
          <FieldLabel :for="`${uid}-judging-starts`">
            Judging starts<span class="text-gh-err" aria-hidden="true"> *</span>
          </FieldLabel>
          <GDateTimePicker
            :id="`${uid}-judging-starts`"
            v-model="form.judgingStartDate"
            :aria-describedby="describedBy(errors.judgingStartDate && `${uid}-judging-starts-error`)"
            :invalid="!!errors.judgingStartDate"
            required
          />
          <FieldError v-if="errors.judgingStartDate" :id="`${uid}-judging-starts-error`">
            {{ errors.judgingStartDate }}
          </FieldError>
        </Field>
        <Field :data-invalid="!!errors.judgingEndDate || undefined">
          <FieldLabel :for="`${uid}-judging-ends`">
            Judging ends<span class="text-gh-err" aria-hidden="true"> *</span>
          </FieldLabel>
          <GDateTimePicker
            :id="`${uid}-judging-ends`"
            v-model="form.judgingEndDate"
            :min="form.judgingStartDate || undefined"
            :aria-describedby="describedBy(errors.judgingEndDate && `${uid}-judging-ends-error`)"
            :invalid="!!errors.judgingEndDate"
            required
          />
          <FieldError v-if="errors.judgingEndDate" :id="`${uid}-judging-ends-error`">
            {{ errors.judgingEndDate }}
          </FieldError>
        </Field>
      </div>
    </OrganizersFormSection>

    <OrganizersFormSection
      id="hf-emails"
      title="Emails"
      description="Which Postmark template the portal sends for each email."
    >
      <Alert
        v-if="errors.emailTemplates"
        variant="destructive"
      >
        <Icon name="material-symbols:error-rounded" aria-hidden="true" />
        <AlertDescription>{{ errors.emailTemplates }}</AlertDescription>
      </Alert>
      <OrganizersEmailTemplateEditor
        v-model="form.emailTemplates"
        event-kind="hackathon"
      />
    </OrganizersFormSection>

    <OrganizersFormSection
      id="hf-publishing"
      title="Publishing"
    >
      <Label class="items-start gap-2.5 text-[15px] font-normal">
        <Switch v-model="form.isPublished" />
        <span class="grid gap-0.5">
          <span>Published</span>
          <span class="text-[13px] text-gh-muted">Published hackathons show on Explore, and people can join them.</span>
        </span>
      </Label>
    </OrganizersFormSection>
  </OrganizersEventFormShell>
</template>
