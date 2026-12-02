<script setup lang="ts">
import {
  geeksHackingPortalApiEndpointsAuthWhoAmIEndpointQueryKey,
  geeksHackingPortalApiEndpointsUsersProfileGetEndpointQueryKey,
  useGeeksHackingPortalApiEndpointsAuthWhoAmIEndpoint,
  useGeeksHackingPortalApiEndpointsUsersProfileUpdateEndpoint,
} from '@geekshacking/portal-sdk/hooks'
import { useQueryClient } from '@tanstack/vue-query'
import { toast } from 'vue-sonner'

// ids for label/control wiring
const uid = useId()

/**
 * Your profile: the name used on every registration (editable) and the account details that come
 * from GitHub (read-only).
 */
const queryClient = useQueryClient()
const { data: user, isLoading } = useGeeksHackingPortalApiEndpointsAuthWhoAmIEndpoint()
const updateProfileMutation = useGeeksHackingPortalApiEndpointsUsersProfileUpdateEndpoint()

const form = reactive({
  firstName: '',
  lastName: '',
})
const hasPrefilled = ref(false)
// errors show after the first save attempt, then update as you type
const showErrors = ref(false)
const saveError = ref('')

const isValid = computed(() =>
  form.firstName.trim() !== '' && form.lastName.trim() !== '',
)

const isDirty = computed(() =>
  form.firstName.trim() !== (user.value?.firstName ?? '')
  || form.lastName.trim() !== (user.value?.lastName ?? ''),
)

// Fill the form from the account, and again after each save, but never while someone is typing:
// a background refetch of whoami would otherwise wipe their edits.
watch(user, (value) => {
  if (!value || (isDirty.value && hasPrefilled.value))
    return

  form.firstName = value.firstName ?? ''
  form.lastName = value.lastName ?? ''
  hasPrefilled.value = true
}, { immediate: true })

const isSubmitting = computed(() => updateProfileMutation.isPending.value)

const firstNameError = computed(() => showErrors.value && !form.firstName.trim() ? 'Enter your first name.' : '')
const lastNameError = computed(() => showErrors.value && !form.lastName.trim() ? 'Enter your last name.' : '')

function resetForm() {
  form.firstName = user.value?.firstName ?? ''
  form.lastName = user.value?.lastName ?? ''
  showErrors.value = false
  saveError.value = ''
}

function handleSubmit(event: Event) {
  saveError.value = ''
  if (!isValid.value) {
    showErrors.value = true
    nextTick(() => (event.target as HTMLFormElement | null)?.querySelector<HTMLElement>('[aria-invalid="true"]')?.focus())
    return
  }

  if (!isDirty.value)
    return

  updateProfileMutation.mutate({
    body: {
      firstName: form.firstName.trim(),
      lastName: form.lastName.trim(),
    },
  }, {
    onSuccess() {
      showErrors.value = false
      queryClient.invalidateQueries({
        queryKey: geeksHackingPortalApiEndpointsAuthWhoAmIEndpointQueryKey(),
      })
      queryClient.invalidateQueries({
        queryKey: geeksHackingPortalApiEndpointsUsersProfileGetEndpointQueryKey(),
      })

      toast.success('Profile saved', { description: 'Your name is updated on your registrations, emails and organiser views.' })
    },
    onError(error) {
      console.error('Failed to update profile', error)
      saveError.value = getApiErrorMessage(error, 'Your profile wasn\'t saved. Try again in a moment.')
    },
  })
}
</script>

<template>
  <GPanel id="profile">
    <template #header>
      <GPanelHeader
        title="Profile"
        as="p"
      />
    </template>

    <template #body>
      <div class="mx-auto flex w-full max-w-2xl flex-col gap-6">
        <header class="flex flex-col gap-2">
          <h1 class="m-0 font-display text-[clamp(28px,4.5vw,40px)] leading-[1.1] font-bold">
            Your profile
          </h1>
          <p class="m-0 max-w-[65ch] text-gh-muted">
            Your name belongs to your account, not to one registration. Changes apply to every hackathon and workshop you join.
          </p>
        </header>

        <Empty
          v-if="isLoading"
          role="status"
          aria-live="polite"
        >
          <EmptyHeader>
            <Spinner class="size-6" aria-hidden="true" />
            <EmptyDescription class="font-semibold">
              Loading your profile…
            </EmptyDescription>
          </EmptyHeader>
        </Empty>

        <Alert
          v-else-if="!user"
          variant="destructive"
        >
          <Icon name="material-symbols:error-rounded" aria-hidden="true" />
          <AlertTitle>Couldn't load your profile</AlertTitle>
          <AlertDescription>Refresh the page to try again.</AlertDescription>
        </Alert>

        <template v-else>
          <!-- name -->
          <section
            class="flex min-w-0 flex-col gap-5 rounded-gh-lg border-gh border-gh-line bg-gh-surface p-5 sm:p-6"
            aria-labelledby="pf-name-title"
          >
            <div class="flex flex-col gap-1">
              <h2
                id="pf-name-title"
                class="m-0 font-display text-gh-h3 leading-[1.2] font-bold"
              >
                Your name
              </h2>
              <p class="m-0 text-gh-muted">
                Organisers see it on registrations and check-in, and it's used in event emails.
              </p>
            </div>

            <form
              class="flex flex-col gap-5"
              novalidate
              @submit.prevent="handleSubmit"
            >
              <div class="grid grid-cols-1 gap-4 sm:grid-cols-2">
                <Field :data-invalid="!!firstNameError || undefined">
                  <FieldLabel :for="`${uid}-first-name`">
                    First name<span class="text-gh-err" aria-hidden="true"> *</span>
                  </FieldLabel>
                  <Input
                    :id="`${uid}-first-name`"
                    v-model="form.firstName"
                    autocomplete="given-name"
                    placeholder="Ada"
                    required
                    :aria-describedby="describedBy(firstNameError && `${uid}-first-name-error`)"
                    :aria-invalid="!!firstNameError || undefined"
                  />
                  <FieldError v-if="firstNameError" :id="`${uid}-first-name-error`">
                    {{ firstNameError }}
                  </FieldError>
                </Field>
                <Field :data-invalid="!!lastNameError || undefined">
                  <FieldLabel :for="`${uid}-last-name`">
                    Last name<span class="text-gh-err" aria-hidden="true"> *</span>
                  </FieldLabel>
                  <Input
                    :id="`${uid}-last-name`"
                    v-model="form.lastName"
                    autocomplete="family-name"
                    placeholder="Lovelace"
                    required
                    :aria-describedby="describedBy(lastNameError && `${uid}-last-name-error`)"
                    :aria-invalid="!!lastNameError || undefined"
                  />
                  <FieldError v-if="lastNameError" :id="`${uid}-last-name-error`">
                    {{ lastNameError }}
                  </FieldError>
                </Field>
              </div>

              <Alert
                v-if="saveError"
                variant="destructive"
              >
                <Icon name="material-symbols:error-rounded" aria-hidden="true" />
                <AlertTitle>Not saved</AlertTitle>
                <AlertDescription>{{ saveError }}</AlertDescription>
              </Alert>

              <div class="flex flex-wrap justify-end gap-2">
                <Button
                  v-if="isDirty"
                  variant="ghost"
                  :disabled="isSubmitting"
                  @click="resetForm"
                >
                  Discard changes
                </Button>
                <Button
                  :disabled="!isDirty || isSubmitting"
                  type="submit"
                >
                  <Spinner v-if="isSubmitting" aria-label="Saving" />
                  <Icon v-else name="material-symbols:save-rounded" aria-hidden="true" />
                  Save name
                </Button>
              </div>
            </form>
          </section>

          <!-- from GitHub -->
          <section
            class="flex min-w-0 flex-col gap-5 rounded-gh-lg border-gh border-gh-line bg-gh-surface p-5 sm:p-6"
            aria-labelledby="pf-account-title"
          >
            <div class="flex items-center gap-4">
              <img
                v-if="user.gitHubLogin"
                :src="`https://github.com/${user.gitHubLogin}.png?size=128`"
                alt=""
                class="size-14 flex-none rounded-full border-gh border-gh-line bg-gh-line-soft"
                width="56"
                height="56"
              >
              <div class="flex min-w-0 flex-col gap-1">
                <h2
                  id="pf-account-title"
                  class="m-0 font-display text-gh-h3 leading-[1.2] font-bold"
                >
                  Account
                </h2>
                <p class="m-0 text-gh-muted">
                  These come from your GitHub account. Change them on GitHub.
                </p>
              </div>
            </div>
            <dl class="m-0 grid grid-cols-1 gap-x-6 gap-y-4 sm:grid-cols-2 [&_dd]:mt-0.5 [&_dd]:mb-0 [&_dd]:font-semibold [&_dd]:wrap-anywhere [&_dt]:text-xs [&_dt]:font-bold [&_dt]:tracking-gh-caps [&_dt]:text-gh-muted [&_dt]:uppercase">
              <div>
                <dt>GitHub</dt>
                <dd>
                  <a
                    v-if="user.gitHubLogin"
                    :href="`https://github.com/${user.gitHubLogin}`"
                    target="_blank"
                    rel="noopener"
                    class="text-inherit underline underline-offset-3 hover:decoration-2 focus-visible:rounded-[2px] focus-visible:outline-3 focus-visible:outline-offset-2 focus-visible:outline-gh-focus"
                  >@{{ user.gitHubLogin }}<span class="sr-only"> (opens in a new tab)</span></a>
                  <span v-else>Not available</span>
                </dd>
              </div>
              <div>
                <dt>Email</dt>
                <dd>{{ user.email || 'Not shared by GitHub' }}</dd>
              </div>
            </dl>
          </section>
        </template>
      </div>
    </template>
  </GPanel>
</template>
