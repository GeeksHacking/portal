<script setup lang="ts">
import {
  geeksHackingPortalApiEndpointsOrganizersStandaloneWorkshopsListEndpointQueryKey,
  useGeeksHackingPortalApiEndpointsAuthWhoAmIEndpoint,
  useGeeksHackingPortalApiEndpointsOrganizersStandaloneWorkshopsCreateEndpoint,
  useGeeksHackingPortalApiEndpointsOrganizersStandaloneWorkshopsListEndpoint,
  useGeeksHackingPortalApiEndpointsOrganizersStandaloneWorkshopsUpdateEndpoint,
} from '@geekshacking/portal-sdk/hooks'
import { useQueryClient } from '@tanstack/vue-query'
import { toast } from 'vue-sonner'
import { formatHackathonDateTimeInput, HACKATHON_TIME_ZONE_LABEL, serializeHackathonDateTimeInput } from '~/utils/hackathon-date-time'

/**
 * Create or edit a workshop on its own page (it used to be a pop-up on the workspace).
 * Admins only, as before. Same API calls, body and checks as before; errors now show next to each
 * field and in the save bar instead of a toast. Without `workshopId` it creates; with one it edits
 * that workshop (found in the organiser list, which is where the old pop-up got it from too).
 */
const props = defineProps<{
  workshopId?: string
  /**
   * The workshop's own Settings page: open to its organisers (the API lets any organiser of the
   * workshop update it; the workspace pages stay admin-only), saves in place instead of going back
   * to the workspace.
   */
  settings?: boolean
}>()

// ids for label/control wiring
const uid = useId()

const queryClient = useQueryClient()
const isEditing = computed(() => !!props.workshopId)

const { data: user, isLoading: isLoadingUser } = useGeeksHackingPortalApiEndpointsAuthWhoAmIEndpoint()
const isAdmin = computed(() => !!user.value?.isRoot)
const canEdit = computed(() => isAdmin.value || (props.settings && isEditing.value))
const backTo = computed(() => (props.settings ? `/dash/standalone/${props.workshopId}` : '/dash/manage'))

const { data: workshopsData, isLoading: isLoadingWorkshops, error: loadError } = useGeeksHackingPortalApiEndpointsOrganizersStandaloneWorkshopsListEndpoint({
  query: { enabled: computed(() => isEditing.value && canEdit.value) },
})
const workshop = computed(() => workshopsData.value?.standaloneWorkshops?.find(w => w.id === props.workshopId))

const createMutation = useGeeksHackingPortalApiEndpointsOrganizersStandaloneWorkshopsCreateEndpoint()
const updateMutation = useGeeksHackingPortalApiEndpointsOrganizersStandaloneWorkshopsUpdateEndpoint()
const isSaving = computed(() => createMutation.isPending.value || updateMutation.isPending.value)

function emptyForm() {
  return {
    title: '',
    shortCode: '',
    homepageUri: '',
    description: '',
    location: '',
    maxParticipants: '' as string | number,
    startTime: '',
    endTime: '',
    isPublished: false,
    emailTemplates: {} as Record<string, string>,
  }
}
type Form = ReturnType<typeof emptyForm>

const form = ref<Form>(emptyForm())
const snapshot = ref(JSON.stringify(form.value))
const isDirty = computed(() => JSON.stringify(form.value) !== snapshot.value)

// load once: the list refetches in the background and mustn't overwrite what's being typed
let loaded = false
function fromWorkshop(value: NonNullable<typeof workshop.value>): Form {
  return {
    title: value.title ?? '',
    shortCode: value.shortCode ?? '',
    homepageUri: value.homepageUri ?? '',
    description: value.description ?? '',
    location: value.location ?? '',
    maxParticipants: value.maxParticipants ?? '',
    startTime: formatHackathonDateTimeInput(value.startTime),
    endTime: formatHackathonDateTimeInput(value.endTime),
    isPublished: value.isPublished ?? false,
    emailTemplates: { ...(value.emailTemplates ?? {}) },
  }
}
watch(workshop, (value) => {
  if (!value || loaded)
    return
  loaded = true
  form.value = fromWorkshop(value)
  snapshot.value = JSON.stringify(form.value)
}, { immediate: true })

const errors = ref<Partial<Record<keyof Form, string>>>({})
const saveError = ref('')

/** Settings: throw away edits and show what's saved (the latest copy from the server). */
function discard() {
  errors.value = {}
  saveError.value = ''
  form.value = workshop.value ? fromWorkshop(workshop.value) : JSON.parse(snapshot.value)
  snapshot.value = JSON.stringify(form.value)
}

useHead(() => ({ title: props.settings ? `Settings · ${workshop.value?.title ?? 'Workshop'}` : isEditing.value ? `Edit ${workshop.value?.title ?? 'workshop'}` : 'New workshop' }))

// ---- validation (same rules as the old pop-up) --------------------------------------------------
function normalizeOptionalUrl(value: string | null | undefined) {
  const trimmed = (value ?? '').trim()
  return trimmed === '' ? null : trimmed
}

function validate() {
  const f = form.value
  const next: typeof errors.value = {}
  if (!f.title.trim())
    next.title = 'Give the workshop a title.'
  if (!f.description.trim())
    next.description = 'Add a description.'
  if (!f.location.trim())
    next.location = 'Add where it happens.'
  if (!f.shortCode.trim())
    next.shortCode = 'Add a short code.'
  else if (!/^[A-Z0-9-]{3,16}$/i.test(f.shortCode.trim()))
    next.shortCode = 'Use 3 to 16 letters, numbers or hyphens.'
  const homepageUri = normalizeOptionalUrl(f.homepageUri)
  if (homepageUri && (!URL.canParse(homepageUri) || !['http:', 'https:'].includes(new URL(homepageUri).protocol)))
    next.homepageUri = 'Use a full address starting with http:// or https://.'
  if (!f.startTime)
    next.startTime = 'Add a start time.'
  if (!f.endTime)
    next.endTime = 'Add an end time.'
  else if (f.startTime && f.endTime <= f.startTime)
    next.endTime = 'End after it starts.'
  const max = Number(f.maxParticipants)
  if (f.maxParticipants === '' || !Number.isFinite(max) || max <= 0)
    next.maxParticipants = 'Allow at least 1 participant.'
  errors.value = next
  return Object.keys(next).length === 0
}

const apiFields: Partial<Record<keyof Form, string>> = {
  title: 'Title',
  description: 'Description',
  startTime: 'StartTime',
  endTime: 'EndTime',
  location: 'Location',
  homepageUri: 'HomepageUri',
  shortCode: 'ShortCode',
  maxParticipants: 'MaxParticipants',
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
    title: f.title.trim(),
    description: f.description.trim(),
    startTime: serializeHackathonDateTimeInput(f.startTime),
    endTime: serializeHackathonDateTimeInput(f.endTime),
    location: f.location.trim(),
    // null removes the homepage when editing
    homepageUri: normalizeOptionalUrl(f.homepageUri),
    shortCode: f.shortCode.trim(),
    maxParticipants: Number(f.maxParticipants),
    isPublished: f.isPublished,
    emailTemplates: f.emailTemplates,
  }

  try {
    if (isEditing.value && props.workshopId) {
      await updateMutation.mutateAsync({ path: { standaloneWorkshopId: props.workshopId }, body })
      toast.success('Workshop saved', { description: body.title })
    }
    else {
      await createMutation.mutateAsync({ body })
      toast.success('Workshop created', { description: body.title })
    }
    snapshot.value = JSON.stringify(form.value)
    await queryClient.invalidateQueries({ queryKey: geeksHackingPortalApiEndpointsOrganizersStandaloneWorkshopsListEndpointQueryKey() })
    if (!props.settings)
      await navigateTo('/dash/manage')
  }
  catch (error) {
    console.error('Failed to save workshop', error)
    applyApiErrors(error)
    saveError.value = getApiValidationSummary(error) ?? getApiErrorMessage(error, 'The workshop wasn\'t saved. Try again.')
    focusFirstError()
  }
}

const sections = [
  { id: 'wf-basics', label: 'Basics' },
  { id: 'wf-description', label: 'Description' },
  { id: 'wf-venue', label: 'Venue and places' },
  { id: 'wf-schedule', label: 'Schedule' },
  { id: 'wf-emails', label: 'Emails' },
  { id: 'wf-publishing', label: 'Publishing' },
]
</script>

<template>
  <Empty
    v-if="isLoadingUser || (isEditing && canEdit && isLoadingWorkshops)"
    role="status"
    aria-live="polite"
  >
    <EmptyHeader>
      <Spinner class="size-6" aria-hidden="true" />
      <EmptyDescription class="font-semibold">
        {{ isEditing ? 'Loading the workshop…' : 'Loading…' }}
      </EmptyDescription>
    </EmptyHeader>
  </Empty>

  <Empty
    v-else-if="!canEdit"
    class="border-dashed"
  >
    <EmptyHeader>
      <EmptyMedia variant="icon">
        <Icon name="material-symbols:lock-rounded" aria-hidden="true" />
      </EmptyMedia>
      <EmptyTitle>Only admins can do this</EmptyTitle>
      <EmptyDescription>Ask a portal admin to create or edit workshops.</EmptyDescription>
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
    v-else-if="isEditing && !workshop"
    class="border-dashed"
  >
    <EmptyHeader>
      <EmptyMedia variant="icon">
        <Icon name="material-symbols:error-rounded" aria-hidden="true" />
      </EmptyMedia>
      <EmptyTitle>Couldn't find this workshop</EmptyTitle>
      <EmptyDescription>{{ loadError ? getApiErrorMessage(loadError, 'Try again in a moment.') : settings ? 'You may not be one of its organisers, or it was removed.' : 'It may have been removed, or the link is wrong.' }}</EmptyDescription>
    </EmptyHeader>
    <EmptyContent>
      <Button
        v-if="!settings"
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
    :eyebrow="settings ? 'Workshop settings' : 'Workshop'"
    :title="isEditing ? (workshop?.title || 'Edit workshop') : 'New workshop'"
    :sections="sections"
    :save-label="isEditing ? 'Save changes' : 'Create workshop'"
    :saving="isSaving"
    :dirty="isDirty"
    :error="saveError"
    :back-to="backTo"
    :in-place="settings"
    @submit="save"
    @discard="discard"
  >
    <OrganizersFormSection
      id="wf-basics"
      title="Basics"
    >
      <Field :data-invalid="!!errors.title || undefined">
        <FieldLabel :for="`${uid}-title`">
          Title<span class="text-gh-err" aria-hidden="true"> *</span>
        </FieldLabel>
        <Input
          :id="`${uid}-title`"
          v-model="form.title"
          placeholder="Intro to Rust"
          :aria-describedby="describedBy(errors.title && `${uid}-title-error`)"
          required
          :aria-invalid="!!errors.title || undefined"
        />
        <FieldError v-if="errors.title" :id="`${uid}-title-error`">
          {{ errors.title }}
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
            placeholder="rust-101"
            spellcheck="false"
            autocapitalize="off"
            :aria-describedby="describedBy(`${uid}-short-code-hint`, errors.shortCode && `${uid}-short-code-error`)"
            required
            :aria-invalid="!!errors.shortCode || undefined"
          />
          <FieldDescription :id="`${uid}-short-code-hint`">
            3 to 16 letters, numbers or hyphens. Used in the sign-up link.
          </FieldDescription>
          <FieldError v-if="errors.shortCode" :id="`${uid}-short-code-error`">
            {{ errors.shortCode }}
          </FieldError>
        </Field>
        <Field :data-invalid="!!errors.homepageUri || undefined">
          <FieldLabel :for="`${uid}-website`">
            Website
          </FieldLabel>
          <Input
            :id="`${uid}-website`"
            v-model="form.homepageUri"
            type="url"
            placeholder="https://"
            :aria-describedby="describedBy(`${uid}-website-hint`, errors.homepageUri && `${uid}-website-error`)"
            :aria-invalid="!!errors.homepageUri || undefined"
          />
          <FieldDescription :id="`${uid}-website-hint`">
            Optional.
          </FieldDescription>
          <FieldError v-if="errors.homepageUri" :id="`${uid}-website-error`">
            {{ errors.homepageUri }}
          </FieldError>
        </Field>
      </div>
    </OrganizersFormSection>

    <OrganizersFormSection
      id="wf-description"
      title="Description"
      required
      description="Shown on the workshop's sign-up page."
    >
      <Field :data-invalid="!!errors.description || undefined">
        <FieldLabel :for="`${uid}-description`" class="sr-only">
          Description<span class="text-gh-err" aria-hidden="true"> *</span>
        </FieldLabel>
        <GMarkdownEditor
          :id="`${uid}-description`"
          v-model="form.description"
          placeholder="What people will learn, who it's for, what to bring…"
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
      id="wf-venue"
      title="Venue and places"
    >
      <div class="grid grid-cols-1 gap-4 sm:grid-cols-2">
        <Field :data-invalid="!!errors.location || undefined">
          <FieldLabel :for="`${uid}-location`">
            Location<span class="text-gh-err" aria-hidden="true"> *</span>
          </FieldLabel>
          <Input
            :id="`${uid}-location`"
            v-model="form.location"
            placeholder="Building, room, address"
            :aria-describedby="describedBy(errors.location && `${uid}-location-error`)"
            required
            :aria-invalid="!!errors.location || undefined"
          />
          <FieldError v-if="errors.location" :id="`${uid}-location-error`">
            {{ errors.location }}
          </FieldError>
        </Field>
        <Field :data-invalid="!!errors.maxParticipants || undefined">
          <FieldLabel :for="`${uid}-places`">
            Places<span class="text-gh-err" aria-hidden="true"> *</span>
          </FieldLabel>
          <Input
            :id="`${uid}-places`"
            v-model="form.maxParticipants"
            type="number"
            min="1"
            inputmode="numeric"
            :aria-describedby="describedBy(`${uid}-places-hint`, errors.maxParticipants && `${uid}-places-error`)"
            required
            :aria-invalid="!!errors.maxParticipants || undefined"
          />
          <FieldDescription :id="`${uid}-places-hint`">
            How many people can register.
          </FieldDescription>
          <FieldError v-if="errors.maxParticipants" :id="`${uid}-places-error`">
            {{ errors.maxParticipants }}
          </FieldError>
        </Field>
      </div>
    </OrganizersFormSection>

    <OrganizersFormSection
      id="wf-schedule"
      title="Schedule"
      :description="`All times are ${HACKATHON_TIME_ZONE_LABEL} (UTC+8).`"
    >
      <div class="grid grid-cols-1 gap-4 sm:grid-cols-2">
        <Field :data-invalid="!!errors.startTime || undefined">
          <FieldLabel :for="`${uid}-starts`">
            Starts<span class="text-gh-err" aria-hidden="true"> *</span>
          </FieldLabel>
          <GDateTimePicker
            :id="`${uid}-starts`"
            v-model="form.startTime"
            :aria-describedby="describedBy(errors.startTime && `${uid}-starts-error`)"
            :invalid="!!errors.startTime"
            required
          />
          <FieldError v-if="errors.startTime" :id="`${uid}-starts-error`">
            {{ errors.startTime }}
          </FieldError>
        </Field>
        <Field :data-invalid="!!errors.endTime || undefined">
          <FieldLabel :for="`${uid}-ends`">
            Ends<span class="text-gh-err" aria-hidden="true"> *</span>
          </FieldLabel>
          <GDateTimePicker
            :id="`${uid}-ends`"
            v-model="form.endTime"
            :min="form.startTime || undefined"
            :aria-describedby="describedBy(errors.endTime && `${uid}-ends-error`)"
            :invalid="!!errors.endTime"
            required
          />
          <FieldError v-if="errors.endTime" :id="`${uid}-ends-error`">
            {{ errors.endTime }}
          </FieldError>
        </Field>
      </div>
    </OrganizersFormSection>

    <OrganizersFormSection
      id="wf-emails"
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
        event-kind="standalone"
      />
    </OrganizersFormSection>

    <OrganizersFormSection
      id="wf-publishing"
      title="Publishing"
    >
      <Label class="items-start gap-2.5 text-[15px] font-normal">
        <Switch v-model="form.isPublished" />
        <span class="grid gap-0.5">
          <span>Published</span>
          <span class="text-[13px] text-gh-muted">Published workshops show on Explore, and people can sign up.</span>
        </span>
      </Label>
    </OrganizersFormSection>
  </OrganizersEventFormShell>
</template>
