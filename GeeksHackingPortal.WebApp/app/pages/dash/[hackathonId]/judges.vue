<script setup lang="ts">
import type { GeeksHackingPortalApiEndpointsOrganizersHackathonJudgesListJudgeItem } from '@geekshacking/portal-sdk'
import {
  geeksHackingPortalApiEndpointsOrganizersHackathonJudgesListEndpointQueryKey,
  useGeeksHackingPortalApiEndpointsOrganizersHackathonJudgesCreateEndpoint,
  useGeeksHackingPortalApiEndpointsOrganizersHackathonJudgesListEndpoint,
  useGeeksHackingPortalApiEndpointsOrganizersHackathonJudgesUpdateEndpoint,
} from '@geekshacking/portal-sdk/hooks'
import { useQueryClient } from '@tanstack/vue-query'
import { useClipboard } from '@vueuse/core'
import { toast } from 'vue-sonner'

const props = withDefaults(defineProps<{
  hackathonId?: string
}>(), {
  hackathonId: '',
})

// ids for label/control wiring
const uid = useId()

/**
 * Hackathon judges: each has a name, an active flag and a secret key. Secrets are hidden in the
 * list (show or copy one at a time). Adding a judge, or issuing a new secret, ends on a screen
 * that shows the secret to copy.
 */
type Judge = GeeksHackingPortalApiEndpointsOrganizersHackathonJudgesListJudgeItem

const route = useRoute()
const hackathonId = computed(() => props.hackathonId || (route.params.hackathonId as string | undefined) || '')

const queryClient = useQueryClient()
const { copy, isSupported: canCopy } = useClipboard({ legacy: true })

const {
  data: judgesData,
  isLoading,
  error: loadError,
} = useGeeksHackingPortalApiEndpointsOrganizersHackathonJudgesListEndpoint(
  { path: computed(() => ({ hackathonId: hackathonId.value })) },
  { query: { enabled: computed(() => !!hackathonId.value) } },
)
const judges = computed<Judge[]>(() => [...(judgesData.value?.judges ?? [])]
  .sort((a, b) => Number(!!b.active) - Number(!!a.active) || (a.name ?? '').localeCompare(b.name ?? '')))
const activeCount = computed(() => judges.value.filter(j => j.active).length)

// ---- secrets in the list ----
const revealedId = ref<string | null>(null)

function maskSecret(secret: string | undefined) {
  if (!secret)
    return '—'
  return `••••••••${secret.slice(-4)}`
}

async function copySecret(secret: string | undefined, name: string | undefined) {
  if (!secret)
    return
  try {
    await copy(secret)
    toast.success(`Copied ${name || 'the judge'}'s secret`)
  }
  catch {
    toast.error('Couldn\'t copy', { description: 'Show the secret and copy it by hand.', duration: 8000 })
  }
}

// ---- add / edit ----
const createMutation = useGeeksHackingPortalApiEndpointsOrganizersHackathonJudgesCreateEndpoint()
const updateMutation = useGeeksHackingPortalApiEndpointsOrganizersHackathonJudgesUpdateEndpoint()
const isSaving = computed(() => createMutation.isPending.value || updateMutation.isPending.value)

const isFormOpen = ref(false)
const editing = ref<Judge | null>(null)
const form = reactive({ name: '', active: true, regenerateSecret: false })
const nameError = ref('')
const formError = ref('')
/** set after saving when there's a secret to hand over: the dialog then shows it */
const issued = ref<{ name: string, secret: string, isNew: boolean } | null>(null)

const dialogTitle = computed(() => {
  if (issued.value)
    return issued.value.isNew ? `${issued.value.name} is a judge` : `New secret for ${issued.value.name}`
  return editing.value ? `Edit ${editing.value.name || 'judge'}` : 'Add a judge'
})

function openCreate() {
  editing.value = null
  issued.value = null
  Object.assign(form, { name: '', active: true, regenerateSecret: false })
  nameError.value = ''
  formError.value = ''
  isFormOpen.value = true
}

function openEdit(judge: Judge) {
  editing.value = judge
  issued.value = null
  Object.assign(form, { name: judge.name ?? '', active: judge.active ?? true, regenerateSecret: false })
  nameError.value = ''
  formError.value = ''
  isFormOpen.value = true
}

async function save() {
  if (isSaving.value)
    return
  nameError.value = ''
  formError.value = ''
  const name = form.name.trim()
  if (!name) {
    nameError.value = 'Enter the judge\'s name.'
    nextTick(() => document.querySelector<HTMLElement>('#jd-form [aria-invalid="true"]')?.focus())
    return
  }
  try {
    let secret: string | undefined
    if (editing.value?.id) {
      const result = await updateMutation.mutateAsync({
        path: { hackathonId: hackathonId.value, judgeId: editing.value.id },
        body: { name, active: form.active, regenerateSecret: form.regenerateSecret },
      })
      secret = form.regenerateSecret ? (result as { secret?: string } | undefined)?.secret : undefined
    }
    else {
      const result = await createMutation.mutateAsync({ path: { hackathonId: hackathonId.value }, body: { name } })
      secret = (result as { secret?: string } | undefined)?.secret
    }
    await queryClient.invalidateQueries({ queryKey: geeksHackingPortalApiEndpointsOrganizersHackathonJudgesListEndpointQueryKey({ path: { hackathonId: hackathonId.value } }) })
    if (secret) {
      issued.value = { name, secret, isNew: !editing.value }
    }
    else {
      isFormOpen.value = false
      toast.success(editing.value ? `Saved ${name}` : `Added ${name}`)
    }
  }
  catch (error) {
    nameError.value = getApiFieldError(getApiValidationErrors(error), 'name') ?? ''
    if (!nameError.value)
      formError.value = getApiErrorMessage(error, 'Nothing was saved. Try again.')
  }
}
</script>

<template>
  <GPanel id="judges">
    <template #header>
      <GPanelHeader title="Judges">
        <template #right>
          <Button
            @click="openCreate"
          >
            <Icon name="material-symbols:person-add-rounded" aria-hidden="true" />
            Add judge
          </Button>
        </template>
      </GPanelHeader>
    </template>

    <template #body>
      <div class="mx-auto flex w-full max-w-5xl flex-col gap-4">
        <p
          v-if="judges.length"
          class="m-0 text-gh-muted"
        >
          {{ judges.length }} {{ judges.length === 1 ? 'judge' : 'judges' }} · {{ activeCount }} active.
          Each judge has a secret key: treat it like a password.
        </p>

        <Alert
          v-if="loadError && !judges.length"
          variant="destructive"
        >
          <Icon name="material-symbols:error-rounded" aria-hidden="true" />
          <AlertTitle>Couldn't load judges</AlertTitle>
          <AlertDescription>{{ getApiErrorMessage(loadError, 'Refresh the page to try again.') }}</AlertDescription>
        </Alert>

        <div
          v-if="isLoading"
          class="m-0 flex list-none flex-col rounded-gh-lg border-gh border-gh-line bg-gh-surface gap-2 p-3"
          aria-busy="true"
        >
          <Skeleton
            v-for="i in 4"
            :key="i"
            class="block h-12"
          />
        </div>

        <Empty
          v-else-if="!judges.length && !loadError"
          class="border-dashed"
        >
          <EmptyHeader>
            <EmptyMedia variant="icon">
              <Icon name="material-symbols:balance-rounded" aria-hidden="true" />
            </EmptyMedia>
            <EmptyTitle>No judges yet</EmptyTitle>
            <EmptyDescription>Add the people judging this hackathon. Each one gets a secret key.</EmptyDescription>
          </EmptyHeader>
          <EmptyContent>
            <Button
              @click="openCreate"
            >
              <Icon name="material-symbols:person-add-rounded" aria-hidden="true" />
              Add judge
            </Button>
          </EmptyContent>
        </Empty>

        <ul
          v-else
          class="m-0 flex list-none flex-col rounded-gh-lg border-gh border-gh-line bg-gh-surface p-0"
        >
          <li
            v-for="judge in judges"
            :key="judge.id"
            class="flex flex-wrap items-center gap-x-4 gap-y-2 border-gh-t border-gh-line-soft px-4 py-3 first:border-t-0"
          >
            <div class="flex min-w-0 flex-[1_1_12rem] flex-wrap items-center gap-x-2.5 gap-y-1">
              <p class="m-0 font-bold wrap-anywhere">
                {{ judge.name || 'Unnamed judge' }}
              </p>
              <Badge
                :variant="badgeVariant(judge.active ? 'ok' : 'neutral')"
                size="sm"
              >
                {{ judge.active ? 'Active' : 'Inactive' }}
              </Badge>
            </div>
            <div class="flex min-w-0 items-center gap-0.5">
              <code
                class="mr-1 max-w-64 truncate font-mono text-sm text-gh-muted"
                :aria-label="revealedId === judge.id ? 'Secret' : 'Secret, hidden'"
              >{{ revealedId === judge.id ? judge.secret : maskSecret(judge.secret) }}</code>
              <Button
                variant="ghost"
                size="icon-sm"
                :disabled="!judge.secret"
                :aria-label="revealedId === judge.id ? `Hide ${judge.name}'s secret` : `Show ${judge.name}'s secret`"
                :title="revealedId === judge.id ? 'Hide' : 'Show'"
                :aria-pressed="revealedId === judge.id"
                @click="revealedId = revealedId === judge.id ? null : (judge.id ?? null)"
              >
                <Icon :name="revealedId === judge.id ? 'material-symbols:visibility-off-rounded' : 'material-symbols:visibility-rounded'" aria-hidden="true" />
              </Button>
              <Button
                v-if="canCopy"
                variant="ghost"
                size="icon-sm"
                :disabled="!judge.secret"
                :aria-label="`Copy ${judge.name}'s secret`"
                title="Copy"
                @click="copySecret(judge.secret, judge.name)"
              >
                <Icon name="material-symbols:content-copy-rounded" aria-hidden="true" />
              </Button>
            </div>
            <Button
              variant="secondary"
              size="sm"
              :aria-label="`Edit ${judge.name || 'judge'}`"
              @click="openEdit(judge)"
            >
              <Icon name="material-symbols:edit-rounded" aria-hidden="true" />
              Edit
            </Button>
          </li>
        </ul>
      </div>

      <Dialog v-model:open="isFormOpen">
        <DialogContent>
          <DialogHeader>
            <DialogTitle>{{ dialogTitle }}</DialogTitle>
            <DialogDescription>{{ issued ? 'Copy the secret now and send it to them privately. You can see it again later on this page.' : undefined }}</DialogDescription>
          </DialogHeader>
          <!-- the secret to hand over -->
          <div
            v-if="issued"
            class="flex flex-col items-start gap-3"
          >
            <code class="block w-full rounded-gh border-gh border-gh-line bg-gh-sunken p-3 font-mono text-gh-md wrap-anywhere select-all">{{ issued.secret }}</code>
            <Button
              v-if="canCopy"
              variant="secondary"
              @click="copySecret(issued.secret, issued.name)"
            >
              <Icon name="material-symbols:content-copy-rounded" aria-hidden="true" />
              Copy secret
            </Button>
          </div>

          <form
            v-else
            id="jd-form"
            class="flex flex-col gap-4"
            novalidate
            @submit.prevent="save"
          >
            <Field :data-invalid="!!nameError || undefined">
              <FieldLabel :for="`${uid}-name`">
                Name<span class="text-gh-err" aria-hidden="true"> *</span>
              </FieldLabel>
              <Input
                :id="`${uid}-name`"
                v-model="form.name"
                autocomplete="off"
                autofocus
                :aria-describedby="describedBy(nameError && `${uid}-name-error`)"
                required
                :aria-invalid="!!nameError || undefined"
              />
              <FieldError v-if="nameError" :id="`${uid}-name-error`">
                {{ nameError }}
              </FieldError>
            </Field>
            <template v-if="editing">
              <Label class="items-start gap-2.5 text-gh-md font-normal">
                <Checkbox v-model="form.active" />
                <span class="grid gap-0.5">
                  <span>Active</span>
                  <span class="text-gh-sm text-gh-muted">Turn off for judges who are no longer judging.</span>
                </span>
              </Label>
              <Label class="items-start gap-2.5 text-gh-md font-normal">
                <Checkbox v-model="form.regenerateSecret" />
                <span class="grid gap-0.5">
                  <span>Issue a new secret</span>
                  <span class="text-gh-sm text-gh-muted">Their current secret stops working. You'll see the new one after saving.</span>
                </span>
              </Label>
            </template>
            <Alert
              v-if="formError"
              variant="destructive"
            >
              <Icon name="material-symbols:error-rounded" aria-hidden="true" />
              <AlertTitle>Not saved</AlertTitle>
              <AlertDescription>{{ formError }}</AlertDescription>
            </Alert>
          </form>

          <DialogFooter>
            <Button
              v-if="issued"
              @click="isFormOpen = false"
            >
              Done
            </Button>
            <template v-else>
              <Button
                variant="ghost"
                :disabled="isSaving"
                @click="isFormOpen = false"
              >
                Cancel
              </Button>
              <Button
                :disabled="isSaving"
                type="submit"
                form="jd-form"
              >
                <Spinner v-if="isSaving" aria-label="Saving" />
                {{ editing ? 'Save changes' : 'Add judge' }}
              </Button>
            </template>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </template>
  </GPanel>
</template>
