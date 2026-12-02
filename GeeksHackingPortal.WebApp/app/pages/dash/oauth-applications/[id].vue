<script setup lang="ts">
import {
  useGeeksHackingPortalApiEndpointsAdminOAuthApplicationsGetEndpoint,
  useGeeksHackingPortalApiEndpointsAdminOAuthApplicationsHistoryEndpoint,
  useGeeksHackingPortalApiEndpointsAuthWhoAmIEndpoint,
} from '@geekshacking/portal-sdk/hooks'

// sign-ins table cells; under sm each sign-in stacks into a small block
const HEAD = 'px-4 py-3 text-left align-top text-xs font-semibold tracking-gh-caps text-gh-muted uppercase'
const CELL = 'border-t border-gh-line-soft px-4 py-3 text-left align-top max-sm:border-t-0 max-sm:p-0'

// ids for label/control wiring
const uid = useId()

/**
 * Sign-in history for one of your OAuth apps: who allowed the app to use their account, and when.
 * The API returns the latest 100 (newest first) for apps the signed-in admin owns.
 */
const route = useRoute()
const appId = computed(() => (route.params.id as string | undefined) ?? '')

const { data: user, isLoading: isLoadingUser } = useGeeksHackingPortalApiEndpointsAuthWhoAmIEndpoint()
const isAdmin = computed(() => user.value?.isRoot === true)
const enabled = { query: { enabled: computed(() => isAdmin.value && !!appId.value) } }
const path = computed(() => ({ id: appId.value }))
const appQuery = useGeeksHackingPortalApiEndpointsAdminOAuthApplicationsGetEndpoint({ path }, enabled)
const historyQuery = useGeeksHackingPortalApiEndpointsAdminOAuthApplicationsHistoryEndpoint({ path }, enabled)

const app = computed(() => appQuery.data.value)
const items = computed(() => historyQuery.data.value?.items ?? [])
const LIMIT = 100

useHead(() => ({ title: `Sign-in history · ${app.value?.displayName ?? 'OAuth app'}` }))

const people = computed(() => new Set(items.value.map(i => i.subject)).size)
const search = ref('')
const shown = computed(() => {
  const q = search.value.trim().toLowerCase()
  if (!q)
    return items.value
  return items.value.filter(i => `${i.userName} ${i.userEmail}`.toLowerCase().includes(q))
})
const when = (value: string | null | undefined) => (value ? formatOrganizerDateTime(value) : '–')
</script>

<template>
  <GPanel id="oauth-history">
    <template #header>
      <GPanelHeader title="Sign-in history" />
    </template>

    <template #body>
      <div class="mx-auto flex w-full max-w-5xl flex-col gap-4">
        <Button
          as-child
          variant="ghost"
          size="sm"
          class="self-start"
        >
          <NuxtLink to="/dash/oauth-applications">
            <Icon name="material-symbols:arrow-back-rounded" aria-hidden="true" />
            My OAuth apps
          </NuxtLink>
        </Button>

        <Empty
          v-if="isLoadingUser || (isAdmin && (appQuery.isLoading.value || historyQuery.isLoading.value))"
          role="status"
          aria-live="polite"
        >
          <EmptyHeader>
            <Spinner class="size-6" aria-hidden="true" />
            <EmptyDescription class="font-semibold">
              Loading sign-ins…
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

        <Empty
          v-else-if="!app"
          class="border-dashed"
        >
          <EmptyHeader>
            <EmptyMedia variant="icon">
              <Icon name="material-symbols:error-rounded" aria-hidden="true" />
            </EmptyMedia>
            <EmptyTitle>Couldn't find this app</EmptyTitle>
            <EmptyDescription>{{ appQuery.error.value ? 'It may have been deleted, or it belongs to another admin.' : 'Try again in a moment.' }}</EmptyDescription>
          </EmptyHeader>
        </Empty>

        <template v-else>
          <div class="flex flex-col gap-1">
            <h2 class="m-0 text-2xl font-bold wrap-anywhere">
              {{ app.displayName }}
            </h2>
            <p class="m-0 text-gh-muted">
              <template v-if="items.length">
                {{ items.length >= LIMIT ? `The latest ${LIMIT} sign-ins` : `${items.length.toLocaleString()} ${items.length === 1 ? 'sign-in' : 'sign-ins'}` }}
                by {{ people.toLocaleString() }} {{ people === 1 ? 'person' : 'people' }}, newest first.
              </template>
              <template v-else>
                Client ID <code>{{ app.clientId }}</code>
              </template>
            </p>
          </div>

          <Alert
            v-if="historyQuery.error.value"
            variant="destructive"
          >
            <Icon name="material-symbols:error-rounded" aria-hidden="true" />
            <AlertTitle>Couldn't load sign-ins</AlertTitle>
            <AlertDescription>{{ getApiErrorMessage(historyQuery.error.value, 'Refresh to try again.') }}</AlertDescription>
          </Alert>

          <Empty
            v-else-if="!items.length"
            class="border-dashed"
          >
            <EmptyHeader>
              <EmptyMedia variant="icon">
                <Icon name="material-symbols:history-rounded" aria-hidden="true" />
              </EmptyMedia>
              <EmptyTitle>No sign-ins yet</EmptyTitle>
              <EmptyDescription>Each time someone allows this app to use their GeeksHacking account, it shows here.</EmptyDescription>
            </EmptyHeader>
          </Empty>

          <template v-else>
            <Field class="max-w-96">
              <FieldLabel :for="`${uid}-find-a-person`" class="sr-only">
                Find a person
              </FieldLabel>
              <InputGroup>
                <InputGroupInput
                  :id="`${uid}-find-a-person`"
                  v-model="search"
                  type="search"
                  placeholder="Find by name or email"
                />
                <InputGroupAddon>
                  <Icon name="material-symbols:search-rounded" aria-hidden="true" />
                </InputGroupAddon>
              </InputGroup>
            </Field>

            <p
              v-if="!shown.length"
              class="m-0 text-gh-muted"
            >
              No one matches “{{ search }}”.
            </p>

            <div
              v-else
              class="overflow-x-auto rounded-gh-lg border-gh border-gh-line bg-gh-surface"
            >
              <table class="w-full border-collapse text-sm max-sm:block">
                <thead class="max-sm:hidden">
                  <tr>
                    <th scope="col" :class="HEAD">
                      Person
                    </th>
                    <th scope="col" :class="HEAD">
                      When
                    </th>
                    <th scope="col" :class="HEAD">
                      Allowed
                    </th>
                  </tr>
                </thead>
                <tbody class="max-sm:block">
                  <tr
                    v-for="item in shown"
                    :key="item.id"
                    class="max-sm:flex max-sm:flex-col max-sm:gap-1 max-sm:border-t max-sm:border-gh-line-soft max-sm:px-4 max-sm:py-3 max-sm:first:border-t-0"
                  >
                    <th scope="row" :class="CELL">
                      <span class="block font-semibold">{{ item.userName || 'Unknown' }}</span>
                      <span class="block font-normal wrap-anywhere text-gh-muted">{{ item.userEmail }}</span>
                    </th>
                    <td class="whitespace-nowrap max-sm:whitespace-normal max-sm:text-gh-muted" :class="CELL">
                      {{ when(item.creationDate) }}
                    </td>
                    <td :class="CELL">
                      <ul
                        v-if="oauthScopesOf(item.scopes).length"
                        class="m-0 flex list-none flex-wrap gap-1 p-0 [&_code]:inline-block [&_code]:rounded-gh-pill [&_code]:border [&_code]:border-gh-line-soft [&_code]:px-1.5 [&_code]:py-px [&_code]:text-xs"
                      >
                        <li
                          v-for="scope in oauthScopesOf(item.scopes)"
                          :key="scope"
                        >
                          <code>{{ scope }}</code>
                        </li>
                      </ul>
                      <span
                        v-else
                        class="m-0 text-gh-muted"
                      >–</span>
                    </td>
                  </tr>
                </tbody>
              </table>
            </div>
          </template>
        </template>
      </div>
    </template>
  </GPanel>
</template>
