<script setup lang="ts">
import type { TabItem } from '~/utils/tabs'
import {
  useGeeksHackingPortalApiEndpointsAdminOAuthDirectoryGetEndpoint,
  useGeeksHackingPortalApiEndpointsAdminOAuthDirectoryHistoryEndpoint,
  useGeeksHackingPortalApiEndpointsAuthWhoAmIEndpoint,
} from '@geekshacking/portal-sdk/hooks'
import { useClipboard } from '@vueuse/core'
import { toast } from 'vue-sonner'

// sign-ins table cells; under md each row stacks into a card
const HEAD = 'px-4 py-3 text-left align-top text-xs font-semibold tracking-gh-caps text-gh-muted uppercase'
const CELL = 'border-t border-gh-line-soft px-4 py-3 text-left align-top max-md:border-t-0 max-md:p-0'

// ids for label/control wiring
const uid = useId()

/**
 * One OAuth app from the admin directory (any owner), read-only: usage, settings in plain words,
 * what it's allowed to do, and its sign-ins. The API returns the latest 500 sign-ins plus the total.
 */
const route = useRoute()
const appId = computed(() => (route.params.id as string | undefined) ?? '')

const { data: user, isLoading: isLoadingUser } = useGeeksHackingPortalApiEndpointsAuthWhoAmIEndpoint()
const isAdmin = computed(() => user.value?.isRoot === true)
const options = { query: { enabled: computed(() => isAdmin.value && !!appId.value), retry: false } }
const path = computed(() => ({ id: appId.value }))
const detailQuery = useGeeksHackingPortalApiEndpointsAdminOAuthDirectoryGetEndpoint({ path }, options)
const historyQuery = useGeeksHackingPortalApiEndpointsAdminOAuthDirectoryHistoryEndpoint({ path }, options)

const app = computed(() => detailQuery.data.value?.application)
const isMine = computed(() => !!app.value?.ownerUserId && app.value.ownerUserId === user.value?.id)
const permissions = computed(() => groupOAuthPermissions(detailQuery.data.value?.permissions))
const requirements = computed(() => detailQuery.data.value?.requirements ?? [])

useHead(() => ({ title: app.value?.displayName ?? 'OAuth app' }))

const { copy, isSupported: canCopy } = useClipboard({ legacy: true })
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

const when = (value: string | null | undefined, fallback = '–') => (value ? formatOrganizerDateTime(value) : fallback)

// ---- sign-ins ----
const items = computed(() => historyQuery.data.value?.items ?? [])
const total = computed(() => historyQuery.data.value?.totalCount ?? items.value.length)
type StatusFilter = 'all' | 'valid' | 'revoked' | 'other'
const status = ref<string>('all' satisfies StatusFilter)
const search = ref('')
const statusTabs = computed<TabItem[]>(() => {
  const count = (fn: (s: string | null | undefined) => boolean) => items.value.filter(i => fn(i.status)).length
  return [
    { value: 'all', label: `All (${items.value.length})` },
    { value: 'valid', label: `Allowed (${count(s => s === 'valid')})` },
    { value: 'revoked', label: `Revoked (${count(s => s === 'revoked')})` },
    ...(count(s => s !== 'valid' && s !== 'revoked') ? [{ value: 'other', label: `Other (${count(s => s !== 'valid' && s !== 'revoked')})` }] : []),
  ]
})
const shown = computed(() => {
  const term = search.value.trim().toLowerCase()
  return items.value.filter((item) => {
    const s = item.status
    const statusOk = status.value === 'all'
      || (status.value === 'other' ? s !== 'valid' && s !== 'revoked' : s === status.value)
    return statusOk && (!term || [item.userName, item.userEmail, item.subject].some(v => v?.toLowerCase().includes(term)))
  })
})
</script>

<template>
  <GPanel id="admin-oauth-application">
    <template #header>
      <GPanelHeader title="All OAuth apps" />
    </template>

    <template #body>
      <div class="mx-auto flex w-full max-w-7xl flex-col gap-5">
        <Button
          as-child
          variant="ghost"
          size="sm"
          class="self-start"
        >
          <NuxtLink to="/dash/admin/oauth-applications">
            <Icon name="material-symbols:arrow-back-rounded" aria-hidden="true" />
            All OAuth apps
          </NuxtLink>
        </Button>

        <Empty
          v-if="isLoadingUser || (isAdmin && detailQuery.isLoading.value)"
          role="status"
          aria-live="polite"
        >
          <EmptyHeader>
            <Spinner class="size-6" aria-hidden="true" />
            <EmptyDescription class="font-semibold">
              Loading the app…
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
            <EmptyDescription>The list of OAuth apps is for portal admins.</EmptyDescription>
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
            <EmptyDescription>It may have been deleted, or the link is wrong.</EmptyDescription>
          </EmptyHeader>
        </Empty>

        <template v-else>
          <!-- who and what -->
          <div class="flex flex-wrap items-start justify-between gap-x-6 gap-y-3">
            <div class="flex min-w-0 flex-col gap-1.5">
              <h2 class="m-0 text-[28px] font-bold wrap-anywhere">
                {{ app.displayName }}
              </h2>
              <div class="flex flex-wrap items-center gap-x-2 gap-y-0.5 [&_code]:wrap-anywhere">
                <span class="m-0 text-gh-muted">Client ID</span>
                <code>{{ app.clientId }}</code>
                <Button
                  v-if="canCopy"
                  variant="ghost"
                  size="icon-sm"
                  aria-label="Copy the client ID"
                  @click="copyText(app.clientId, 'the client ID')"
                >
                  <Icon name="material-symbols:content-copy-rounded" aria-hidden="true" />
                </Button>
              </div>
              <p class="m-0 flex flex-wrap items-center gap-x-2.5 gap-y-1.5">
                <Badge
                  variant="outline"
                >
                  <Icon :name="app.platform === 'Native' ? 'material-symbols:devices-rounded' : 'material-symbols:dns-rounded'" aria-hidden="true" />
                  {{ app.platform ?? 'Web' }}
                </Badge>
                <span>
                  Owned by
                  <template v-if="app.ownerName || app.ownerEmail">
                    <strong>{{ app.ownerName || app.ownerEmail }}</strong><template v-if="app.ownerName && app.ownerEmail">
                      ({{ app.ownerEmail }})
                    </template>
                  </template>
                  <span
                    v-else
                    class="m-0 text-gh-muted"
                  >{{ app.ownerUserId ? 'an unknown user' : 'no one' }}</span>
                </span>
                <Badge
                  v-if="isMine"
                  size="sm"
                >
                  You
                </Badge>
              </p>
            </div>
            <Button
              v-if="isMine"
              as-child
              variant="secondary"
            >
              <NuxtLink to="/dash/oauth-applications">
                <Icon name="material-symbols:edit-rounded" aria-hidden="true" />
                Edit in My OAuth apps
              </NuxtLink>
            </Button>
          </div>

          <div class="grid grid-cols-2 gap-4 min-[60rem]:grid-cols-4">
            <GStatTile
              label="Sign-ins"
              :value="app.totalAuthorizations ?? 0"
              icon="material-symbols:login-rounded"
              :hint="`Last ${when(app.lastAuthorizedAt, 'never')}`"
            />
            <GStatTile
              label="Still allowed"
              :value="app.validAuthorizations ?? 0"
              icon="material-symbols:verified-user-rounded"
              hint="Sign-ins not revoked"
            />
            <GStatTile
              label="People"
              :value="app.uniqueUsers ?? 0"
              icon="material-symbols:group-rounded"
              hint="Who have signed in"
            />
            <GStatTile
              label="Tokens issued"
              :value="app.totalTokens ?? 0"
              icon="material-symbols:key-rounded"
              :hint="`Last ${when(app.lastTokenIssuedAt, 'never')}`"
            />
          </div>

          <div class="grid grid-cols-[repeat(auto-fit,minmax(min(100%,26rem),1fr))] gap-5">
            <section
              class="flex min-w-0 flex-col gap-3.5 rounded-gh-lg border-gh border-gh-line bg-gh-surface p-5"
              aria-labelledby="ap-settings"
            >
              <h3
                id="ap-settings"
                class="m-0 text-lg font-bold"
              >
                Settings
              </h3>
              <dl class="m-0 flex flex-col gap-3.5 [&_dd]:mt-1 [&_dd]:mb-0 [&_dd]:min-w-0 [&_dt]:text-gh-sm [&_dt]:font-semibold [&_dt]:text-gh-muted">
                <div>
                  <dt>Client type</dt>
                  <dd>{{ oauthClientTypeLabel(app.clientType) }}</dd>
                </div>
                <div>
                  <dt>Consent</dt>
                  <dd>{{ oauthConsentTypeLabel(app.consentType) }}</dd>
                </div>
                <div>
                  <dt>Redirect URIs</dt>
                  <dd>
                    <ul class="m-0 flex list-none flex-col gap-1 p-0 [&_code]:block [&_code]:rounded-gh [&_code]:border [&_code]:border-gh-line-soft [&_code]:px-2 [&_code]:py-1 [&_code]:text-gh-sm [&_code]:wrap-anywhere">
                      <li
                        v-for="uri in app.redirectUris"
                        :key="uri"
                      >
                        <code>{{ uri }}</code>
                      </li>
                    </ul>
                  </dd>
                </div>
                <div v-if="app.postLogoutRedirectUris?.length">
                  <dt>After sign-out</dt>
                  <dd>
                    <ul class="m-0 flex list-none flex-col gap-1 p-0 [&_code]:block [&_code]:rounded-gh [&_code]:border [&_code]:border-gh-line-soft [&_code]:px-2 [&_code]:py-1 [&_code]:text-gh-sm [&_code]:wrap-anywhere">
                      <li
                        v-for="uri in app.postLogoutRedirectUris"
                        :key="uri"
                      >
                        <code>{{ uri }}</code>
                      </li>
                    </ul>
                  </dd>
                </div>
                <div>
                  <dt>Internal ID</dt>
                  <dd><code class="text-gh-sm wrap-anywhere">{{ app.id }}</code></dd>
                </div>
              </dl>
            </section>

            <section
              class="flex min-w-0 flex-col gap-3.5 rounded-gh-lg border-gh border-gh-line bg-gh-surface p-5"
              aria-labelledby="ap-allowed"
            >
              <h3
                id="ap-allowed"
                class="m-0 text-lg font-bold"
              >
                What it's allowed to do
              </h3>
              <p
                v-if="!permissions.length && !requirements.length"
                class="m-0 text-gh-muted"
              >
                No permissions recorded.
              </p>
              <dl
                v-else
                class="m-0 flex flex-col gap-3.5 [&_dd]:mt-1 [&_dd]:mb-0 [&_dd]:min-w-0 [&_dt]:text-gh-sm [&_dt]:font-semibold [&_dt]:text-gh-muted"
              >
                <div
                  v-for="group in permissions"
                  :key="group.group"
                >
                  <dt>{{ group.title }}</dt>
                  <dd>
                    <ul class="m-0 flex list-none flex-col gap-1 p-0 *:flex *:flex-wrap *:items-baseline *:gap-x-2 *:gap-y-0.5 [&_code]:text-xs [&_code]:text-gh-muted">
                      <li
                        v-for="item in group.items"
                        :key="item.code"
                      >
                        {{ item.label }} <code>{{ item.code }}</code>
                      </li>
                    </ul>
                  </dd>
                </div>
                <div v-if="requirements.length">
                  <dt>Requirements</dt>
                  <dd>
                    <ul class="m-0 flex list-none flex-col gap-1 p-0 *:flex *:flex-wrap *:items-baseline *:gap-x-2 *:gap-y-0.5 [&_code]:text-xs [&_code]:text-gh-muted">
                      <li
                        v-for="code in requirements"
                        :key="code"
                      >
                        {{ oauthRequirementLabel(code) }} <code>{{ code }}</code>
                      </li>
                    </ul>
                  </dd>
                </div>
              </dl>
            </section>
          </div>

          <!-- sign-ins -->
          <section
            class="flex min-w-0 flex-col gap-3.5"
            aria-labelledby="ap-history"
          >
            <div class="flex justify-between gap-3">
              <div>
                <h3
                  id="ap-history"
                  class="m-0 text-lg font-bold"
                >
                  Sign-ins
                </h3>
                <p class="m-0 text-gh-muted">
                  <template v-if="total > items.length">
                    The latest {{ items.length.toLocaleString() }} of {{ total.toLocaleString() }}, newest first.
                  </template>
                  <template v-else-if="items.length">
                    {{ total.toLocaleString() }} {{ total === 1 ? 'sign-in' : 'sign-ins' }}, newest first.
                  </template>
                </p>
              </div>
            </div>

            <Empty
              v-if="historyQuery.isLoading.value"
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
            <Alert
              v-else-if="historyQuery.error.value"
              variant="destructive"
            >
              <Icon name="material-symbols:error-rounded" aria-hidden="true" />
              <AlertTitle>Couldn't load sign-ins</AlertTitle>
              <AlertDescription>{{ getApiErrorMessage(historyQuery.error.value, 'Refresh to try again.') }}</AlertDescription>
            </Alert>
            <Empty
              v-else-if="!items.length"
              class="border-dashed gap-2 px-4 py-6"
            >
              <EmptyHeader>
                <EmptyMedia variant="icon" class="mb-1 size-10 [&_.iconify]:size-[18px]">
                  <Icon name="material-symbols:history-rounded" aria-hidden="true" />
                </EmptyMedia>
                <EmptyTitle class="text-gh-md">
                  No sign-ins yet
                </EmptyTitle>
                <EmptyDescription>Each time someone allows this app to use their GeeksHacking account, it shows here.</EmptyDescription>
              </EmptyHeader>
            </Empty>
            <template v-else>
              <div class="flex flex-wrap items-center justify-between gap-x-4 gap-y-3">
                <Tabs v-model="status" :unmount-on-hide="false">
                  <TabsList size="sm" aria-label="Sign-in status">
                    <TabsTrigger
                      v-for="item in statusTabs"
                      :key="item.value"
                      :value="item.value"
                      :disabled="item.disabled"
                    >
                      <Icon v-if="item.icon" :name="item.icon" aria-hidden="true" />
                      {{ item.label }}
                    </TabsTrigger>
                  </TabsList>
                </Tabs>
                <Field class="flex-[0_1_22rem]">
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
              </div>

              <p
                v-if="!shown.length"
                class="m-0 text-gh-muted"
              >
                {{ search ? `No one matches “${search}”.` : 'No sign-ins with this status.' }}
              </p>
              <div
                v-else
                class="overflow-x-auto rounded-gh-lg border-gh border-gh-line bg-gh-surface"
              >
                <table class="w-full border-collapse text-sm max-md:block">
                  <thead class="max-md:hidden">
                    <tr>
                      <th scope="col" :class="HEAD">
                        Person
                      </th>
                      <th scope="col" :class="HEAD">
                        When
                      </th>
                      <th scope="col" :class="HEAD">
                        Status
                      </th>
                      <th scope="col" :class="HEAD">
                        Allowed
                      </th>
                      <th scope="col" :class="HEAD">
                        Tokens
                      </th>
                    </tr>
                  </thead>
                  <tbody class="max-md:block">
                    <tr
                      v-for="item in shown"
                      :key="item.id"
                      class="max-md:flex max-md:flex-col max-md:gap-1.5 max-md:border-t max-md:border-gh-line-soft max-md:px-4 max-md:py-3 max-md:first:border-t-0"
                    >
                      <th scope="row" :class="CELL">
                        <span class="block font-semibold">{{ item.userName || 'Unknown user' }}</span>
                        <span class="block font-normal wrap-anywhere text-gh-muted">{{ item.userEmail || item.subject }}</span>
                      </th>
                      <td class="whitespace-nowrap max-md:whitespace-normal max-md:text-gh-muted" :class="CELL">
                        {{ when(item.creationDate) }}
                      </td>
                      <td :class="CELL">
                        <Badge
                          :variant="badgeVariant(oauthStatusBadge(item.status).tone, 'outline')"
                          size="sm"
                        >
                          {{ oauthStatusBadge(item.status).label }}
                        </Badge>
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
                      <td :class="CELL">
                        <span class="block font-semibold">{{ (item.tokenCount ?? 0).toLocaleString() }} {{ item.tokenCount === 1 ? 'token' : 'tokens' }}</span>
                        <span
                          v-if="item.lastTokenIssuedAt"
                          class="block font-normal wrap-anywhere text-gh-muted"
                        >last {{ when(item.lastTokenIssuedAt) }}</span>
                      </td>
                    </tr>
                  </tbody>
                </table>
              </div>
            </template>
          </section>
        </template>
      </div>
    </template>
  </GPanel>
</template>
