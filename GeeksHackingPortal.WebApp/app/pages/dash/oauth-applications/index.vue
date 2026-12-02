<script setup lang="ts">
import type {
  GeeksHackingPortalApiEndpointsAdminOAuthApplicationsSharedOAuthApplicationPlatformKey,
  GeeksHackingPortalApiEndpointsAdminOAuthApplicationsSharedOAuthApplicationResponse,
} from '@geekshacking/portal-sdk'
import {
  geeksHackingPortalApiEndpointsAdminOAuthApplicationsAnalyticsEndpointQueryKey,
  geeksHackingPortalApiEndpointsAdminOAuthApplicationsListEndpointQueryKey,
  useGeeksHackingPortalApiEndpointsAdminOAuthApplicationsAnalyticsEndpoint,
  useGeeksHackingPortalApiEndpointsAdminOAuthApplicationsCreateEndpoint,
  useGeeksHackingPortalApiEndpointsAdminOAuthApplicationsDeleteEndpoint,
  useGeeksHackingPortalApiEndpointsAdminOAuthApplicationsListEndpoint,
  useGeeksHackingPortalApiEndpointsAdminOAuthApplicationsUpdateEndpoint,
  useGeeksHackingPortalApiEndpointsAuthWhoAmIEndpoint,
} from '@geekshacking/portal-sdk/hooks'
import { useQueryClient } from '@tanstack/vue-query'
import { useClipboard } from '@vueuse/core'
import { toast } from 'vue-sonner'

// ids for label/control wiring
const uid = useId()

/**
 * The OAuth apps the signed-in admin owns (apps that let people sign in with their portal
 * account). What the API does (Endpoints/Admin/OAuthApplications):
 * - admins only, and each admin sees and changes only the apps they own;
 * - Web apps get a client secret, shown once: on create, when "issue a new secret" is ticked,
 *   or when a Native app is switched to Web. Native apps have none;
 * - deleting an app also deletes its sign-ins and tokens, so everyone using it is signed out.
 */
type App = GeeksHackingPortalApiEndpointsAdminOAuthApplicationsSharedOAuthApplicationResponse
type Platform = GeeksHackingPortalApiEndpointsAdminOAuthApplicationsSharedOAuthApplicationPlatformKey

useHead({ title: 'My OAuth apps' })

const queryClient = useQueryClient()
const { copy, isSupported: canCopy } = useClipboard({ legacy: true })

const { data: user, isLoading: isLoadingUser } = useGeeksHackingPortalApiEndpointsAuthWhoAmIEndpoint()
const isAdmin = computed(() => user.value?.isRoot === true)
const enabled = { query: { enabled: isAdmin } }
const listQuery = useGeeksHackingPortalApiEndpointsAdminOAuthApplicationsListEndpoint(enabled)
const analyticsQuery = useGeeksHackingPortalApiEndpointsAdminOAuthApplicationsAnalyticsEndpoint(enabled)

const apps = computed(() => [...(listQuery.data.value?.items ?? [])]
  .sort((a, b) => (a.displayName ?? '').localeCompare(b.displayName ?? '')))
const usage = computed(() => new Map((analyticsQuery.data.value?.items ?? []).map(item => [item.applicationId, item])))

const PLATFORMS: { value: Platform, label: string, icon: string, description: string }[] = [
  { value: 'Web', label: 'Web', icon: 'material-symbols:dns-rounded', description: 'Runs on a server that can keep a secret. Gets a client secret.' },
  { value: 'Native', label: 'Native', icon: 'material-symbols:devices-rounded', description: 'A mobile, desktop or browser-only app that can\'t keep a secret. No client secret.' },
]
const platformOf = (value: Platform | null | undefined) => PLATFORMS.find(p => p.value === value) ?? PLATFORMS[0]!

async function copyText(text: string | null | undefined, what: string) {
  if (!text)
    return
  try {
    await copy(text)
    toast.success(`Copied ${what}`)
  }
  catch {
    toast.error('Couldn\'t copy', { description: 'Select it and copy it by hand.', duration: 8000 })
  }
}

async function refreshLists() {
  await Promise.all([
    queryClient.invalidateQueries({ queryKey: geeksHackingPortalApiEndpointsAdminOAuthApplicationsListEndpointQueryKey() }),
    queryClient.invalidateQueries({ queryKey: geeksHackingPortalApiEndpointsAdminOAuthApplicationsAnalyticsEndpointQueryKey() }),
  ])
}

// ---- add / edit dialog ----
const createMutation = useGeeksHackingPortalApiEndpointsAdminOAuthApplicationsCreateEndpoint()
const updateMutation = useGeeksHackingPortalApiEndpointsAdminOAuthApplicationsUpdateEndpoint()
const isSaving = computed(() => createMutation.isPending.value || updateMutation.isPending.value)

const isFormOpen = ref(false)
const editing = ref<App | null>(null)
const form = reactive({
  displayName: '',
  clientId: '',
  platform: 'Web' as Platform,
  redirectUris: [''] as string[],
  postLogoutRedirectUris: [] as string[],
  rotateSecret: false,
})
type FieldErrors = Partial<Record<'displayName' | 'clientId' | 'redirectUris' | 'postLogoutRedirectUris', string>>
const errors = ref<FieldErrors>({})
const redirectRowErrors = ref<(string | undefined)[]>([])
const logoutRowErrors = ref<(string | undefined)[]>([])
const formError = ref('')
/** set after saving when the API issued a client secret: the dialog then shows it, once */
const issued = ref<{ name: string, clientId: string, secret: string, isNew: boolean } | null>(null)

const dialogTitle = computed(() => {
  if (issued.value)
    return issued.value.isNew ? `${issued.value.name} is ready` : `New secret for ${issued.value.name}`
  return editing.value ? `Edit ${editing.value.displayName || 'app'}` : 'Add an app'
})
/** switching a Native app to Web makes the API issue a secret even without the tick */
const getsSecretAnyway = computed(() => !!editing.value && editing.value.platform !== 'Web' && form.platform === 'Web')

function clearErrors() {
  errors.value = {}
  redirectRowErrors.value = []
  logoutRowErrors.value = []
  formError.value = ''
}
function openAdd() {
  editing.value = null
  issued.value = null
  Object.assign(form, { displayName: '', clientId: '', platform: 'Web', redirectUris: [''], postLogoutRedirectUris: [], rotateSecret: false })
  clearErrors()
  isFormOpen.value = true
}
function openEdit(app: App) {
  editing.value = app
  issued.value = null
  Object.assign(form, {
    displayName: app.displayName ?? '',
    clientId: app.clientId ?? '',
    platform: app.platform ?? 'Web',
    redirectUris: app.redirectUris?.length ? [...app.redirectUris] : [''],
    postLogoutRedirectUris: [...(app.postLogoutRedirectUris ?? [])],
    rotateSecret: false,
  })
  clearErrors()
  isFormOpen.value = true
}

// clear a field's error once it's changed
watch(() => form.displayName, () => (errors.value.displayName = undefined))
watch(() => form.clientId, () => (errors.value.clientId = undefined))
watch(() => [...form.redirectUris], () => {
  errors.value.redirectUris = undefined
  redirectRowErrors.value = []
})
watch(() => [...form.postLogoutRedirectUris], () => {
  errors.value.postLogoutRedirectUris = undefined
  logoutRowErrors.value = []
})
watch(() => form.platform, () => {
  redirectRowErrors.value = []
  logoutRowErrors.value = []
})

const cleanUris = (uris: string[]) => uris.map(uri => uri.trim()).filter(Boolean)

/** Same rules as the API's validator; blank rows are ignored. */
function checkUris(uris: string[], platform: Platform) {
  const seen = new Set<string>()
  return uris.map((uri) => {
    const value = uri.trim()
    if (!value)
      return undefined
    let url: URL
    try {
      url = new URL(value)
    }
    catch {
      return 'Use a full address, such as https://app.example.com/callback.'
    }
    if (platform === 'Web' && url.protocol !== 'http:' && url.protocol !== 'https:')
      return 'Web apps must use an http:// or https:// address.'
    if (seen.has(url.href))
      return 'This address is already in the list.'
    seen.add(url.href)
    return undefined
  })
}

function validate() {
  const next: FieldErrors = {}
  if (!form.displayName.trim())
    next.displayName = 'Give the app a name.'
  else if (form.displayName.trim().length > 200)
    next.displayName = 'Use 200 characters or fewer.'
  const clientId = form.clientId.trim()
  if (!clientId)
    next.clientId = 'Add a client ID.'
  else if (clientId.length < 3 || clientId.length > 100)
    next.clientId = 'Use 3 to 100 characters.'
  else if (!/^[\w.:-]+$/.test(clientId))
    next.clientId = 'Use only letters, numbers, dots, underscores, colons and hyphens.'
  if (!cleanUris(form.redirectUris).length)
    next.redirectUris = 'Add at least one redirect URI.'
  errors.value = next
  redirectRowErrors.value = checkUris(form.redirectUris, form.platform)
  logoutRowErrors.value = checkUris(form.postLogoutRedirectUris, form.platform)
  return !Object.keys(next).length && ![...redirectRowErrors.value, ...logoutRowErrors.value].some(Boolean)
}

/** The API names list errors like "redirectUris[2]", counting only the rows it was sent. */
function applyApiErrors(error: unknown) {
  const bag = getApiValidationErrors(error)
  errors.value = {
    displayName: getApiFieldError(bag, 'DisplayName'),
    clientId: getApiFieldError(bag, 'ClientId'),
    redirectUris: getApiFieldError(bag, 'RedirectUris'),
    postLogoutRedirectUris: getApiFieldError(bag, 'PostLogoutRedirectUris'),
  }
  const rowErrors = (uris: string[], name: string) => {
    let sent = -1
    return uris.map((uri) => {
      if (!uri.trim())
        return undefined
      sent++
      return getApiFieldError(bag, `${name}[${sent}]`)
    })
  }
  redirectRowErrors.value = rowErrors(form.redirectUris, 'RedirectUris')
  logoutRowErrors.value = rowErrors(form.postLogoutRedirectUris, 'PostLogoutRedirectUris')
}

function focusFirstError() {
  nextTick(() => document.querySelector<HTMLElement>('#oa-form [aria-invalid="true"]')?.focus())
}

async function save() {
  formError.value = ''
  if (!validate()) {
    focusFirstError()
    return
  }
  const body = {
    displayName: form.displayName.trim(),
    clientId: form.clientId.trim(),
    platform: form.platform,
    redirectUris: cleanUris(form.redirectUris),
    postLogoutRedirectUris: cleanUris(form.postLogoutRedirectUris),
  }
  try {
    const result = editing.value?.id
      ? await updateMutation.mutateAsync({ path: { id: editing.value.id }, body: { ...body, rotateClientSecret: form.platform === 'Web' && form.rotateSecret } })
      : await createMutation.mutateAsync({ body })
    const isNew = !editing.value
    await refreshLists()
    if (result?.clientSecret) {
      issued.value = { name: body.displayName, clientId: body.clientId, secret: result.clientSecret, isNew }
    }
    else {
      isFormOpen.value = false
      toast.success(isNew ? 'App added' : 'App saved', { description: body.displayName })
    }
  }
  catch (error) {
    applyApiErrors(error)
    formError.value = getApiValidationSummary(error) ?? getApiErrorMessage(error, 'The app wasn\'t saved. Try again.')
    focusFirstError()
  }
}

// ---- delete (inline, one at a time) ----
const deleteMutation = useGeeksHackingPortalApiEndpointsAdminOAuthApplicationsDeleteEndpoint()
const confirmingId = ref<string | null>(null)
const deleteError = ref('')
function askDelete(app: App) {
  confirmingId.value = app.id ?? null
  deleteError.value = ''
}
async function confirmDelete(app: App) {
  if (!app.id)
    return
  deleteError.value = ''
  try {
    await deleteMutation.mutateAsync({ path: { id: app.id } })
    confirmingId.value = null
    await refreshLists()
    toast.success('App deleted', { description: app.displayName ?? undefined })
  }
  catch (error) {
    deleteError.value = getApiErrorMessage(error, 'It wasn\'t deleted. Try again.')
  }
}

const URIS_SHOWN = 2
const expanded = ref(new Set<string>())
function toggleUris(id: string) {
  const next = new Set(expanded.value)
  if (next.has(id))
    next.delete(id)
  else
    next.add(id)
  expanded.value = next
}
</script>

<template>
  <GPanel id="oauth-applications">
    <template #header>
      <GPanelHeader title="My OAuth apps">
        <template #right>
          <Button
            v-if="isAdmin && apps.length"
            @click="openAdd"
          >
            <Icon name="material-symbols:add-rounded" aria-hidden="true" />
            Add app
          </Button>
        </template>
      </GPanelHeader>
    </template>

    <template #body>
      <div class="mx-auto flex w-full max-w-7xl flex-col gap-5">
        <Empty
          v-if="isLoadingUser || (isAdmin && listQuery.isLoading.value)"
          role="status"
          aria-live="polite"
        >
          <EmptyHeader>
            <Spinner class="size-6" aria-hidden="true" />
            <EmptyDescription class="font-semibold">
              Loading your apps…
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
            <EmptyDescription>OAuth apps are managed by portal admins.</EmptyDescription>
          </EmptyHeader>
        </Empty>

        <Alert
          v-else-if="listQuery.error.value && !apps.length"
          variant="destructive"
        >
          <Icon name="material-symbols:error-rounded" aria-hidden="true" />
          <AlertTitle>Couldn't load your apps</AlertTitle>
          <AlertDescription>{{ getApiErrorMessage(listQuery.error.value, 'Refresh to try again.') }}</AlertDescription>
        </Alert>

        <Empty
          v-else-if="!apps.length"
          class="border-dashed"
        >
          <EmptyHeader>
            <EmptyMedia variant="icon">
              <Icon name="material-symbols:key-rounded" aria-hidden="true" />
            </EmptyMedia>
            <EmptyTitle>No apps yet</EmptyTitle>
            <EmptyDescription>Add an app to let people sign in to it with their GeeksHacking account.</EmptyDescription>
          </EmptyHeader>
          <EmptyContent>
            <Button
              @click="openAdd"
            >
              <Icon name="material-symbols:add-rounded" aria-hidden="true" />
              Add app
            </Button>
          </EmptyContent>
        </Empty>

        <template v-else>
          <p class="m-0 text-gh-muted">
            Apps that let people sign in with their GeeksHacking account. Only you can see and change the apps you own.
          </p>

          <ul class="m-0 grid list-none grid-cols-[repeat(auto-fill,minmax(min(100%,26rem),1fr))] gap-5 p-0">
            <li
              v-for="app in apps"
              :key="app.id"
              class="flex min-w-0 flex-col gap-4 rounded-gh-lg border-gh border-gh-line bg-gh-surface p-5"
            >
              <div class="flex items-start justify-between gap-3">
                <div class="min-w-0">
                  <h2 class="m-0 text-lg font-bold wrap-anywhere">
                    {{ app.displayName || 'Untitled app' }}
                  </h2>
                  <div class="mt-0.5 flex flex-wrap items-center gap-x-2 gap-y-0.5 text-sm [&_code]:wrap-anywhere">
                    <span class="text-gh-muted">Client ID</span>
                    <code>{{ app.clientId }}</code>
                    <Button
                      v-if="canCopy"
                      variant="ghost"
                      size="icon-sm"
                      :aria-label="`Copy ${app.displayName}'s client ID`"
                      @click="copyText(app.clientId, 'the client ID')"
                    >
                      <Icon name="material-symbols:content-copy-rounded" aria-hidden="true" />
                    </Button>
                  </div>
                </div>
                <Badge
                  variant="outline"
                >
                  <Icon v-if="platformOf(app.platform).icon" :name="platformOf(app.platform).icon" aria-hidden="true" />
                  {{ platformOf(app.platform).label }}
                </Badge>
              </div>

              <dl class="m-0 flex gap-8 [&_dd]:mt-0.5 [&_dd]:mb-0 [&_dd]:text-2xl [&_dd]:font-bold [&_dd]:tabular-nums [&_dt]:text-xs [&_dt]:font-semibold [&_dt]:tracking-gh-caps [&_dt]:text-gh-muted [&_dt]:uppercase">
                <div>
                  <dt>Sign-ins</dt>
                  <dd>
                    <Skeleton
                      v-if="analyticsQuery.isLoading.value"
                      class="block h-7 w-12"
                    />
                    <template v-else>
                      {{ (usage.get(app.id)?.totalAuthorizations ?? 0).toLocaleString() }}
                    </template>
                  </dd>
                </div>
                <div>
                  <dt>People</dt>
                  <dd>
                    <Skeleton
                      v-if="analyticsQuery.isLoading.value"
                      class="block h-7 w-12"
                    />
                    <template v-else>
                      {{ (usage.get(app.id)?.uniqueUsers ?? 0).toLocaleString() }}
                    </template>
                  </dd>
                </div>
              </dl>

              <div class="flex min-w-0 flex-col gap-1.5 [&_code]:block [&_code]:rounded-gh [&_code]:border [&_code]:border-gh-line-soft [&_code]:px-2 [&_code]:py-1 [&_code]:text-gh-sm [&_code]:wrap-anywhere [&_ul]:m-0 [&_ul]:flex [&_ul]:list-none [&_ul]:flex-col [&_ul]:gap-1 [&_ul]:p-0">
                <p class="m-0 text-gh-sm font-semibold text-gh-muted">
                  Redirect URIs
                </p>
                <ul>
                  <li
                    v-for="uri in expanded.has(app.id ?? '') ? app.redirectUris : app.redirectUris?.slice(0, URIS_SHOWN)"
                    :key="uri"
                  >
                    <code>{{ uri }}</code>
                  </li>
                </ul>
                <template v-if="app.postLogoutRedirectUris?.length && expanded.has(app.id ?? '')">
                  <p class="m-0 text-gh-sm font-semibold text-gh-muted">
                    After sign-out
                  </p>
                  <ul>
                    <li
                      v-for="uri in app.postLogoutRedirectUris"
                      :key="uri"
                    >
                      <code>{{ uri }}</code>
                    </li>
                  </ul>
                </template>
                <Button
                  v-if="(app.redirectUris?.length ?? 0) > URIS_SHOWN || app.postLogoutRedirectUris?.length"
                  variant="ghost"
                  size="sm"
                  class="self-start"
                  :aria-expanded="expanded.has(app.id ?? '')"
                  @click="toggleUris(app.id ?? '')"
                >
                  {{ expanded.has(app.id ?? '') ? 'Show fewer' : `Show all addresses (${(app.redirectUris?.length ?? 0) + (app.postLogoutRedirectUris?.length ?? 0)})` }}
                </Button>
              </div>

              <div
                v-if="confirmingId === app.id"
                class="mt-auto flex flex-col gap-2 rounded-gh border-gh border-gh-err px-3.5 py-3"
                role="group"
                :aria-label="`Delete ${app.displayName}?`"
              >
                <p class="m-0 text-sm [&_strong]:mb-0.5 [&_strong]:block">
                  <strong>Delete {{ app.displayName }}?</strong>
                  Everyone signed in through it is signed out, and its sign-in history is deleted. This can't be undone.
                </p>
                <p
                  v-if="deleteError"
                  class="m-0 text-sm text-gh-err"
                  role="alert"
                >
                  {{ deleteError }}
                </p>
                <div class="flex flex-wrap justify-end gap-2">
                  <Button
                    variant="ghost"
                    size="sm"
                    :disabled="deleteMutation.isPending.value"
                    @click="confirmingId = null"
                  >
                    Keep it
                  </Button>
                  <Button
                    variant="destructive"
                    size="sm"
                    :disabled="deleteMutation.isPending.value"
                    @click="confirmDelete(app)"
                  >
                    <Spinner v-if="deleteMutation.isPending.value" aria-label="Deleting" />
                    <Icon v-else name="material-symbols:delete-rounded" aria-hidden="true" />
                    Delete app
                  </Button>
                </div>
              </div>
              <div
                v-else
                class="mt-auto flex flex-wrap justify-end gap-2 border-t border-gh-line-soft pt-3"
              >
                <Button
                  as-child
                  variant="ghost"
                  size="sm"
                >
                  <NuxtLink :to="`/dash/oauth-applications/${app.id}`">
                    <Icon name="material-symbols:history-rounded" aria-hidden="true" />
                    Sign-in history
                  </NuxtLink>
                </Button>
                <Button
                  variant="secondary"
                  size="sm"
                  @click="openEdit(app)"
                >
                  <Icon name="material-symbols:edit-rounded" aria-hidden="true" />
                  Edit
                </Button>
                <Button
                  variant="ghost"
                  size="icon-sm"
                  :aria-label="`Delete ${app.displayName}`"
                  @click="askDelete(app)"
                >
                  <Icon name="material-symbols:delete-rounded" aria-hidden="true" />
                </Button>
              </div>
            </li>
          </ul>
        </template>
      </div>

      <Dialog v-model:open="isFormOpen">
        <DialogContent
          class="max-w-[760px]"
          :show-close-button="!issued && !isSaving"
          @interact-outside="(e) => { if (!(!issued && !isSaving)) e.preventDefault() }"
          @escape-key-down="(e) => { if (!(!issued && !isSaving)) e.preventDefault() }"
        >
          <DialogHeader>
            <DialogTitle>{{ dialogTitle }}</DialogTitle>
            <DialogDescription>{{ issued ? 'Copy the client secret now and keep it somewhere safe. It won\'t be shown again.' : undefined }}</DialogDescription>
          </DialogHeader>
          <!-- the secret, shown once -->
          <div
            v-if="issued"
            class="flex flex-col items-start gap-3.5"
          >
            <dl class="m-0 flex w-full flex-col gap-3 [&_dd]:mt-1 [&_dd]:mb-0 [&_dd]:wrap-anywhere [&_dt]:text-gh-sm [&_dt]:font-semibold [&_dt]:text-gh-muted">
              <div>
                <dt>Client ID</dt>
                <dd><code>{{ issued.clientId }}</code></dd>
              </div>
              <div>
                <dt>Client secret</dt>
                <dd><code class="block rounded-gh border-gh border-gh-line p-3 text-gh-md wrap-anywhere">{{ issued.secret }}</code></dd>
              </div>
            </dl>
            <Button
              v-if="canCopy"
              variant="secondary"
              @click="copyText(issued.secret, 'the client secret')"
            >
              <Icon name="material-symbols:content-copy-rounded" aria-hidden="true" />
              Copy secret
            </Button>
            <Alert
              v-if="!issued.isNew"
              variant="attention"
            >
              <Icon name="material-symbols:warning-rounded" aria-hidden="true" />
              <AlertDescription>The old secret has stopped working. Update the app with the new one.</AlertDescription>
            </Alert>
          </div>

          <form
            v-else
            id="oa-form"
            class="flex flex-col gap-5"
            novalidate
            @submit.prevent="save"
          >
            <div class="grid grid-cols-1 gap-4 sm:grid-cols-2">
              <Field :data-invalid="!!errors.displayName || undefined">
                <FieldLabel :for="`${uid}-name`">
                  Name<span class="text-gh-err" aria-hidden="true"> *</span>
                </FieldLabel>
                <Input
                  :id="`${uid}-name`"
                  v-model="form.displayName"
                  autocomplete="off"
                  placeholder="Hackathon judging app"
                  autofocus
                  :aria-describedby="describedBy(errors.displayName && `${uid}-name-error`)"
                  required
                  :aria-invalid="!!errors.displayName || undefined"
                />
                <FieldError v-if="errors.displayName" :id="`${uid}-name-error`">
                  {{ errors.displayName }}
                </FieldError>
              </Field>
              <Field :data-invalid="!!errors.clientId || undefined">
                <FieldLabel :for="`${uid}-client-id`">
                  Client ID<span class="text-gh-err" aria-hidden="true"> *</span>
                </FieldLabel>
                <Input
                  :id="`${uid}-client-id`"
                  v-model="form.clientId"
                  autocomplete="off"
                  spellcheck="false"
                  autocapitalize="off"
                  placeholder="judging-app"
                  :aria-describedby="describedBy(`${uid}-client-id-hint`, errors.clientId && `${uid}-client-id-error`)"
                  required
                  :aria-invalid="!!errors.clientId || undefined"
                />
                <FieldDescription :id="`${uid}-client-id-hint`">
                  What the app sends when it signs people in. Letters, numbers, dots, underscores, colons or hyphens.
                </FieldDescription>
                <FieldError v-if="errors.clientId" :id="`${uid}-client-id-error`">
                  {{ errors.clientId }}
                </FieldError>
              </Field>
            </div>

            <fieldset class="m-0 border-0 p-0">
              <legend class="mb-1.5 text-sm font-semibold">
                Kind of app
              </legend>
              <!-- chosen: same as the invite dialog's role cards (yellow fill, dark text) -->
              <div class="grid grid-cols-[repeat(auto-fit,minmax(14rem,1fr))] gap-2.5">
                <label
                  v-for="option in PLATFORMS"
                  :key="option.value"
                  class="flex cursor-pointer items-start gap-2.5 rounded-gh border-gh px-3.5 py-3 has-focus-visible:outline-2 has-focus-visible:outline-offset-2 has-focus-visible:outline-gh-focus"
                  :class="form.platform === option.value ? 'border-gh-line bg-gh-accent text-gh-on-accent shadow-[3px_3px_0_var(--gh-line)]' : 'border-gh-line-soft hover:bg-gh-ghost-hover'"
                >
                  <input
                    v-model="form.platform"
                    type="radio"
                    name="oa-platform"
                    :value="option.value"
                    class="sr-only"
                  >
                  <Icon
                    :name="option.icon"
                    class="mt-0.5 flex-none text-[20px]"
                    aria-hidden="true"
                  />
                  <span>
                    <span class="block font-bold">{{ option.label }}</span>
                    <span class="block text-gh-sm" :class="{ 'text-gh-muted': form.platform !== option.value }">{{ option.description }}</span>
                  </span>
                </label>
              </div>
            </fieldset>

            <OauthUriListField
              v-model="form.redirectUris"
              label="Redirect URIs"
              item-label="redirect URI"
              hint="Where people are sent back after signing in. The app must use one of these exactly."
              placeholder="https://app.example.com/callback"
              required
              :error="errors.redirectUris"
              :row-errors="redirectRowErrors"
            />
            <OauthUriListField
              v-model="form.postLogoutRedirectUris"
              label="After sign-out"
              item-label="sign-out address"
              hint="Optional. Where people can be sent after signing out."
              placeholder="https://app.example.com/signed-out"
              :error="errors.postLogoutRedirectUris"
              :row-errors="logoutRowErrors"
            />

            <template v-if="editing && form.platform === 'Web'">
              <Alert
                v-if="getsSecretAnyway"
                variant="attention"
              >
                <Icon name="material-symbols:warning-rounded" aria-hidden="true" />
                <AlertDescription>Switching to Web gives the app a client secret. You'll see it after saving.</AlertDescription>
              </Alert>
              <Label v-else class="items-start gap-2.5 text-gh-md font-normal">
                <Checkbox v-model="form.rotateSecret" />
                <span class="grid gap-0.5">
                  <span>Issue a new client secret</span>
                  <span class="text-gh-sm text-gh-muted">The current secret stops working as soon as you save. You'll see the new one once.</span>
                </span>
              </Label>
            </template>
            <Alert
              v-if="editing && editing.platform === 'Web' && form.platform === 'Native'"
              variant="attention"
            >
              <Icon name="material-symbols:warning-rounded" aria-hidden="true" />
              <AlertDescription>Native apps have no client secret: the current one stops working when you save.</AlertDescription>
            </Alert>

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
              I've copied it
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
                form="oa-form"
              >
                <Spinner v-if="isSaving" aria-label="Saving" />
                {{ editing ? 'Save changes' : 'Add app' }}
              </Button>
            </template>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </template>
  </GPanel>
</template>
