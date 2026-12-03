<script setup lang="ts">
import type { TabItem } from '~/utils/tabs'
import {
  useGeeksHackingPortalApiEndpointsAdminOAuthDirectoryListEndpoint,
  useGeeksHackingPortalApiEndpointsAuthWhoAmIEndpoint,
} from '@geekshacking/portal-sdk/hooks'

// table cells; under md each app becomes a block with labelled figures
const HEAD = 'px-4 py-3 align-top text-xs font-semibold tracking-gh-caps text-gh-muted uppercase'
const CELL = 'border-t border-gh-line-soft px-4 py-3 align-top max-md:border-t-0 max-md:p-0'
const NUM = 'text-right tabular-nums max-md:text-left'

// ids for label/control wiring
const uid = useId()

/**
 * Every OAuth app on the portal, from all admins (read-only; owners change their own apps from
 * My OAuth apps). The API lists them most recently signed-in first.
 */
useHead({ title: 'All OAuth apps' })

const { data: user, isLoading: isLoadingUser } = useGeeksHackingPortalApiEndpointsAuthWhoAmIEndpoint()
const isAdmin = computed(() => user.value?.isRoot === true)
const directoryQuery = useGeeksHackingPortalApiEndpointsAdminOAuthDirectoryListEndpoint({ query: { enabled: isAdmin } })

const apps = computed(() => directoryQuery.data.value?.items ?? [])
const totals = computed(() => apps.value.reduce(
  (sum, app) => ({ signIns: sum.signIns + (app.totalAuthorizations ?? 0), tokens: sum.tokens + (app.totalTokens ?? 0) }),
  { signIns: 0, tokens: 0 },
))
const mine = computed(() => apps.value.filter(app => app.ownerUserId && app.ownerUserId === user.value?.id).length)

type KindFilter = 'all' | 'Web' | 'Native'
const kind = ref<string>('all' satisfies KindFilter)
const search = ref('')
const kindTabs = computed<TabItem[]>(() => [
  { value: 'all', label: `All (${apps.value.length})` },
  { value: 'Web', label: `Web (${apps.value.filter(a => a.platform === 'Web').length})` },
  { value: 'Native', label: `Native (${apps.value.filter(a => a.platform === 'Native').length})` },
])
const shown = computed(() => {
  const term = search.value.trim().toLowerCase()
  return apps.value.filter(app => (kind.value === 'all' || app.platform === kind.value)
    && (!term || [app.displayName, app.clientId, app.ownerName, app.ownerEmail].some(v => v?.toLowerCase().includes(term))))
})

const when = (value: string | null | undefined) => (value ? formatOrganizerDateTime(value) : 'Never')
const isMine = (ownerUserId: string | null | undefined) => !!ownerUserId && ownerUserId === user.value?.id
</script>

<template>
  <GPanel id="admin-oauth-applications">
    <template #header>
      <GPanelHeader title="All OAuth apps" />
    </template>

    <template #body>
      <div class="mx-auto flex w-full max-w-7xl flex-col gap-5">
        <Empty
          v-if="isLoadingUser || (isAdmin && directoryQuery.isLoading.value)"
          role="status"
          aria-live="polite"
        >
          <EmptyHeader>
            <Spinner class="size-6" aria-hidden="true" />
            <EmptyDescription class="font-semibold">
              Loading apps…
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

        <Alert
          v-else-if="directoryQuery.error.value && !apps.length"
          variant="destructive"
        >
          <Icon name="material-symbols:error-rounded" aria-hidden="true" />
          <AlertTitle>Couldn't load apps</AlertTitle>
          <AlertDescription>{{ getApiErrorMessage(directoryQuery.error.value, 'Refresh to try again.') }}</AlertDescription>
        </Alert>

        <Empty
          v-else-if="!apps.length"
          class="border-dashed"
        >
          <EmptyHeader>
            <EmptyMedia variant="icon">
              <Icon name="material-symbols:apps-rounded" aria-hidden="true" />
            </EmptyMedia>
            <EmptyTitle>No OAuth apps yet</EmptyTitle>
            <EmptyDescription>Apps added by any admin show here.</EmptyDescription>
          </EmptyHeader>
          <EmptyContent>
            <Button
              as-child
              variant="secondary"
            >
              <NuxtLink to="/dash/oauth-applications">
                Go to My OAuth apps
              </NuxtLink>
            </Button>
          </EmptyContent>
        </Empty>

        <template v-else>
          <p class="m-0 text-gh-muted">
            Every OAuth app on the portal, from all admins. This list is read-only: each app's owner changes it from
            <NuxtLink
              to="/dash/oauth-applications"
              class="font-semibold text-gh-text underline underline-offset-3"
            >
              My OAuth apps
            </NuxtLink>.
          </p>

          <div class="grid grid-cols-[repeat(auto-fit,minmax(12rem,1fr))] gap-4">
            <GStatTile
              label="Apps"
              :value="apps.length"
              icon="material-symbols:apps-rounded"
              :hint="mine ? `${mine} of them yours` : 'None of them yours'"
            />
            <GStatTile
              label="Sign-ins"
              :value="totals.signIns"
              icon="material-symbols:login-rounded"
              hint="Across all apps"
            />
            <GStatTile
              label="Tokens issued"
              :value="totals.tokens"
              icon="material-symbols:key-rounded"
              hint="Across all apps"
            />
          </div>

          <div class="flex flex-wrap items-center justify-between gap-x-4 gap-y-3">
            <Tabs v-model="kind" :unmount-on-hide="false">
              <TabsList size="sm" aria-label="Kind of app">
                <TabsTrigger
                  v-for="item in kindTabs"
                  :key="item.value"
                  :value="item.value"
                  :disabled="item.disabled"
                >
                  <Icon v-if="item.icon" :name="item.icon" aria-hidden="true" />
                  {{ item.label }}
                </TabsTrigger>
              </TabsList>
            </Tabs>
            <Field class="flex-[0_1_24rem]">
              <FieldLabel :for="`${uid}-find-an-app`" class="sr-only">
                Find an app
              </FieldLabel>
              <InputGroup>
                <InputGroupInput
                  :id="`${uid}-find-an-app`"
                  v-model="search"
                  type="search"
                  placeholder="Find by name, client ID or owner"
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
            {{ search ? `No app matches “${search}”.` : 'No apps of this kind.' }}
          </p>

          <div
            v-else
            class="overflow-x-auto rounded-gh-lg border-gh border-gh-line bg-gh-surface"
          >
            <table class="w-full border-collapse text-sm max-md:block">
              <caption class="sr-only">
                OAuth apps, most recently signed in first
              </caption>
              <thead class="max-md:hidden">
                <tr>
                  <th scope="col" class="text-left" :class="[HEAD]">
                    App
                  </th>
                  <th scope="col" class="text-left" :class="[HEAD]">
                    Owner
                  </th>
                  <th
                    scope="col"
                    :class="[HEAD, NUM]"
                  >
                    Sign-ins
                  </th>
                  <th
                    scope="col"
                    :class="[HEAD, NUM]"
                  >
                    People
                  </th>
                  <th scope="col" class="text-left" :class="[HEAD]">
                    Last sign-in
                  </th>
                </tr>
              </thead>
              <tbody class="max-md:block">
                <!-- the whole row opens the app: the name link's ::after covers it -->
                <tr
                  v-for="app in shown"
                  :key="app.id"
                  class="relative hover:bg-gh-ghost-hover max-md:grid max-md:grid-cols-3 max-md:gap-x-3 max-md:gap-y-2 max-md:border-t max-md:border-gh-line-soft max-md:px-4 max-md:py-3.5 max-md:first:border-t-0"
                >
                  <th scope="row" class="text-left max-md:col-span-full" :class="[CELL]">
                    <div class="flex flex-wrap items-center gap-x-2 gap-y-1">
                      <NuxtLink
                        :to="`/dash/admin/oauth-applications/${app.id}`"
                        class="text-gh-md font-bold text-gh-text underline decoration-gh-line-soft underline-offset-3 wrap-anywhere after:absolute after:inset-0 hover:decoration-current focus-visible:outline-none focus-visible:after:outline-2 focus-visible:after:-outline-offset-2 focus-visible:after:outline-gh-focus"
                      >
                        {{ app.displayName || 'Untitled app' }}
                      </NuxtLink>
                      <Badge
                        variant="outline"
                        size="sm"
                      >
                        <Icon :name="app.platform === 'Native' ? 'material-symbols:devices-rounded' : 'material-symbols:dns-rounded'" aria-hidden="true" />
                        {{ app.platform ?? 'Web' }}
                      </Badge>
                    </div>
                    <code class="mt-0.5 block text-gh-sm font-normal wrap-anywhere text-gh-muted">{{ app.clientId }}</code>
                  </th>
                  <td class="text-left max-md:col-span-full" :class="[CELL]">
                    <template v-if="app.ownerName || app.ownerEmail">
                      <span class="flex flex-wrap items-center gap-x-2 gap-y-1">
                        {{ app.ownerName }}
                        <Badge
                          v-if="isMine(app.ownerUserId)"
                          size="sm"
                        >
                          You
                        </Badge>
                      </span>
                      <span class="block wrap-anywhere text-gh-muted">{{ app.ownerEmail }}</span>
                    </template>
                    <span
                      v-else
                      class="m-0 text-gh-muted"
                    >{{ app.ownerUserId ? 'Unknown user' : 'No owner' }}</span>
                  </td>
                  <td :class="[CELL, NUM]">
                    <span class="hidden max-md:block max-md:text-xs max-md:text-gh-muted">Sign-ins</span>{{ (app.totalAuthorizations ?? 0).toLocaleString() }}
                  </td>
                  <td :class="[CELL, NUM]">
                    <span class="hidden max-md:block max-md:text-xs max-md:text-gh-muted">People</span>{{ (app.uniqueUsers ?? 0).toLocaleString() }}
                  </td>
                  <td class="text-left" :class="[CELL, { 'text-gh-muted': !app.lastAuthorizedAt }]">
                    <span class="hidden max-md:block max-md:text-xs max-md:text-gh-muted">Last sign-in</span>{{ when(app.lastAuthorizedAt) }}
                  </td>
                </tr>
              </tbody>
            </table>
          </div>
        </template>
      </div>
    </template>
  </GPanel>
</template>
