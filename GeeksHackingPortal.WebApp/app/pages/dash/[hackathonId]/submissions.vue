<script setup lang="ts">
import type { GeeksHackingPortalApiEndpointsOrganizersHackathonSubmissionsListSubmissionItem } from '@geekshacking/portal-sdk'
import {
  geeksHackingPortalApiEndpointsOrganizersHackathonSubmissionsGetEndpointQueryOptions,
  useGeeksHackingPortalApiEndpointsOrganizersHackathonChallengesListEndpoint,
  useGeeksHackingPortalApiEndpointsOrganizersHackathonSubmissionsListEndpoint,
} from '@geekshacking/portal-sdk/hooks'
import { useQueries } from '@tanstack/vue-query'
import * as XLSX from 'xlsx'
import { formatOrganizerDateTime } from '~/utils/participant-review'

/**
 * Hackathon submissions: filter by challenge, search (titles, teams, descriptions), export to
 * Excel; pick one to read it and open its links in the side panel. Details (description and
 * links) are fetched for every submission, as before, so search and export can use them.
 */
type SubmissionItem = GeeksHackingPortalApiEndpointsOrganizersHackathonSubmissionsListSubmissionItem
interface Submission extends SubmissionItem {
  description?: string
  repositoryUri?: string
  demoUri?: string
  slidesUri?: string
  detailsLoaded: boolean
}

const props = withDefaults(defineProps<{
  hackathonId?: string
}>(), {
  hackathonId: '',
})
const route = useRoute()
const hackathonId = computed(() => props.hackathonId || (route.params.hackathonId as string | undefined) || '')
const path = computed(() => ({ hackathonId: hackathonId.value }))

const { data: submissionsData, isLoading, error: loadError } = useGeeksHackingPortalApiEndpointsOrganizersHackathonSubmissionsListEndpoint({ path })
const { data: challengesData } = useGeeksHackingPortalApiEndpointsOrganizersHackathonChallengesListEndpoint({ path })

const list = computed<SubmissionItem[]>(() => submissionsData.value?.submissions ?? [])

const detailQueries = useQueries({
  queries: computed(() => list.value.map(s =>
    geeksHackingPortalApiEndpointsOrganizersHackathonSubmissionsGetEndpointQueryOptions({ path: { hackathonId: hackathonId.value, submissionId: s.id ?? '' } }))),
})

const submissions = computed<Submission[]>(() => {
  const details = new Map(detailQueries.value.filter(q => q.data?.id).map(q => [q.data!.id as string, q.data!]))
  return list.value.map((s) => {
    const d = details.get(s.id ?? '')
    return {
      ...s,
      description: d?.description,
      repositoryUri: d?.repositoryUri,
      demoUri: d?.demoUri,
      slidesUri: d?.slidesUri,
      detailsLoaded: !!d,
    }
  })
})
const detailsLoading = computed(() => detailQueries.value.some(q => q.isLoading))

// The API stores a placeholder when no demo link was given: don't show it as a real link
function realLink(uri: string | null | undefined) {
  if (!uri)
    return ''
  try {
    return new URL(uri).hostname === 'example.com' ? '' : uri
  }
  catch {
    return uri
  }
}

function linksOf(s: Submission) {
  return [
    { label: 'Repository', icon: 'material-symbols:code-rounded', href: realLink(s.repositoryUri) },
    { label: 'Slides', icon: 'material-symbols:slideshow-rounded', href: realLink(s.slidesUri) },
    { label: 'Demo', icon: 'material-symbols:play-circle-rounded', href: realLink(s.demoUri) },
  ].filter(link => link.href)
}

// ---- filters ----
const searchQuery = ref('')
const challengeFilter = ref<string>('all')
const challengeOptions = computed(() => [
  { label: 'All challenges', value: 'all' },
  ...(challengesData.value?.challenges ?? []).filter(c => c.id).map(c => ({ label: c.title || 'Untitled challenge', value: c.id as string })),
])

const visibleSubmissions = computed(() => {
  const query = searchQuery.value.trim().toLowerCase()
  return submissions.value
    .filter(s => challengeFilter.value === 'all' || s.challengeId === challengeFilter.value)
    .filter(s => !query || [s.title, s.teamName, s.challengeTitle, s.description].join(' ').toLowerCase().includes(query))
    .sort((a, b) => new Date(b.submittedAt ?? 0).getTime() - new Date(a.submittedAt ?? 0).getTime())
})

function clearFilters() {
  searchQuery.value = ''
  challengeFilter.value = 'all'
}

// ---- selection ----
const selectedId = ref<string | null>(null)
const detailOpen = computed({
  get: () => !!selectedId.value,
  set: (value) => {
    if (!value)
      selectedId.value = null
  },
})
const selected = computed(() => submissions.value.find(s => s.id === selectedId.value) ?? null)

// ?submission=<id> (e.g. from a team's panel) opens it once the list loads
watch([list, () => route.query.submission], ([items, wanted]) => {
  if (typeof wanted === 'string' && wanted && !selectedId.value && items.some(s => s.id === wanted)) {
    clearFilters()
    selectedId.value = wanted
  }
}, { immediate: true })

// ---- export ----
function exportToExcel() {
  const rows = visibleSubmissions.value.map(s => ({
    'Title': s.title ?? '',
    'Team': s.teamName ?? '',
    'Challenge': s.challengeTitle ?? 'No challenge',
    'Description': s.description ?? '',
    'Repository URL': s.repositoryUri ?? '',
    'Demo URL': s.demoUri ?? '',
    'Slides URL': s.slidesUri ?? '',
    'Submitted At': s.submittedAt ? new Date(s.submittedAt).toISOString() : '',
  }))
  const workbook = XLSX.utils.book_new()
  XLSX.utils.book_append_sheet(workbook, XLSX.utils.json_to_sheet(rows), 'Submissions')
  XLSX.writeFile(workbook, `submissions-${new Date().toISOString().split('T')[0]}.xlsx`)
}
</script>

<template>
  <GPanel id="submissions">
    <template #header>
      <GPanelHeader title="Submissions">
        <template #right>
          <Button
            variant="secondary"
            :disabled="!visibleSubmissions.length || detailsLoading"
            @click="exportToExcel"
          >
            <Spinner v-if="detailsLoading" aria-label="Loading details" />
            <Icon v-else name="material-symbols:download-rounded" aria-hidden="true" />
            {{ visibleSubmissions.length === submissions.length ? 'Export to Excel' : `Export ${visibleSubmissions.length} to Excel` }}
          </Button>
        </template>
      </GPanelHeader>
    </template>

    <template #body>
      <div class="mx-auto flex w-full max-w-352 flex-col gap-4">
        <Alert
          v-if="loadError && !list.length"
          variant="destructive"
        >
          <Icon name="material-symbols:error-rounded" aria-hidden="true" />
          <AlertTitle>Couldn't load submissions</AlertTitle>
          <AlertDescription>{{ getApiErrorMessage(loadError, 'Refresh the page to try again.') }}</AlertDescription>
        </Alert>

        <div class="flex flex-wrap items-center gap-x-3 gap-y-2">
          <Select v-model="challengeFilter">
            <SelectTrigger aria-label="Challenge" class="min-w-48 flex-[0_1_18rem]">
              <SelectValue placeholder="Select" />
            </SelectTrigger>
            <SelectContent>
              <SelectItem
                v-for="item in challengeOptions"
                :key="String(item.value)"
                :value="item.value"
              >
                {{ item.label }}
              </SelectItem>
            </SelectContent>
          </Select>
          <InputGroup class="flex-[1_1_18rem]">
            <InputGroupInput
              v-model="searchQuery"
              type="search"
              placeholder="Search titles, teams, descriptions"
              aria-label="Search submissions"
            />
            <InputGroupAddon>
              <Icon name="material-symbols:search-rounded" aria-hidden="true" />
            </InputGroupAddon>
          </InputGroup>
        </div>
        <p
          v-if="submissions.length"
          class="m-0 text-gh-muted"
          aria-live="polite"
        >
          {{ visibleSubmissions.length === submissions.length
            ? `${submissions.length} ${submissions.length === 1 ? 'submission' : 'submissions'}`
            : `${visibleSubmissions.length} of ${submissions.length} submissions` }}
        </p>

        <OrganizersListDetail
          v-model:open="detailOpen"
          :label="`Submission: ${selected?.title || 'project'}`"
        >
          <template #list>
            <div
              v-if="isLoading"
              class="flex flex-col gap-2 rounded-gh-lg border-gh border-gh-line bg-gh-surface p-3"
              aria-busy="true"
            >
              <Skeleton
                v-for="i in 5"
                :key="i"
                class="block h-14"
              />
            </div>
            <Empty
              v-else-if="!list.length && !loadError"
              class="border-dashed"
            >
              <EmptyHeader>
                <EmptyMedia variant="icon">
                  <Icon name="material-symbols:description-rounded" aria-hidden="true" />
                </EmptyMedia>
                <EmptyTitle>No submissions yet</EmptyTitle>
                <EmptyDescription>Teams submit from their event page once submissions open.</EmptyDescription>
              </EmptyHeader>
            </Empty>
            <Empty
              v-else-if="!visibleSubmissions.length && list.length"
              class="border-dashed"
            >
              <EmptyHeader>
                <EmptyMedia variant="icon">
                  <Icon name="material-symbols:search-off-rounded" aria-hidden="true" />
                </EmptyMedia>
                <EmptyTitle>No submissions match</EmptyTitle>
                <EmptyDescription>Try another search or challenge.</EmptyDescription>
              </EmptyHeader>
              <EmptyContent>
                  <Button
                    variant="secondary"
                    @click="clearFilters"
                  >
                    Show all submissions
                  </Button>
              </EmptyContent>
            </Empty>
            <ul
              v-else-if="visibleSubmissions.length"
              class="m-0 list-none overflow-hidden rounded-gh-lg border-gh border-gh-line bg-gh-surface p-0 *:border-gh-t *:border-gh-line-soft *:first:border-t-0 lg:max-h-[calc(100dvh-8.5rem)] lg:overflow-y-auto"
            >
              <li
                v-for="s in visibleSubmissions"
                :key="s.id"
              >
                <button
                  type="button"
                  class="flex w-full cursor-pointer flex-col gap-0.5 border-0 border-l-4 border-transparent bg-transparent px-4 py-3 text-left text-inherit transition-[background-color] duration-(--gh-dur-fast) ease-gh hover:bg-gh-ghost-hover focus-visible:outline-2 focus-visible:-outline-offset-2 focus-visible:outline-gh-focus aria-[current=true]:border-l-gh-highlight-edge aria-[current=true]:bg-gh-highlight aria-[current=true]:text-gh-highlight-ink"
                  :aria-current="s.id === selectedId ? 'true' : undefined"
                  @click="selectedId = s.id ?? null"
                >
                  <span class="font-bold wrap-anywhere">{{ s.title || 'Untitled project' }}</span>
                  <span class="text-sm wrap-anywhere text-gh-muted in-aria-[current=true]:text-inherit">{{ s.teamName || 'Unknown team' }} · {{ s.challengeTitle || 'No challenge' }}</span>
                  <span class="text-sm wrap-anywhere text-gh-muted in-aria-[current=true]:text-inherit">{{ formatOrganizerDateTime(s.submittedAt) }}</span>
                </button>
              </li>
            </ul>
          </template>

          <template #detail="{ close }">
            <OrganizersDetailPane
              v-if="selected"
              :title="selected.title || 'Untitled project'"
              close-label="Close submission"
              @close="close"
            >
              <template #meta>
                <Badge>
                  <Icon name="material-symbols:trophy-rounded" aria-hidden="true" />
                  {{ selected.challengeTitle || 'No challenge' }}
                </Badge>
              </template>

              <dl class="m-0 grid grid-cols-[repeat(auto-fit,minmax(12rem,1fr))] gap-x-6 gap-y-3 [&_dd]:mt-0.5 [&_dd]:mb-0 [&_dd]:wrap-anywhere [&_dt]:text-xs [&_dt]:font-bold [&_dt]:tracking-gh-caps [&_dt]:text-gh-muted [&_dt]:uppercase">
                <div>
                  <dt>Team</dt>
                  <dd>
                    <NuxtLink
                      v-if="selected.teamId"
                      :to="{ path: `/dash/${hackathonId}/teams`, query: { team: selected.teamId } }"
                      class="text-inherit underline underline-offset-3"
                    >
                      {{ selected.teamName || 'Unknown team' }}
                    </NuxtLink>
                    <template v-else>
                      {{ selected.teamName || 'Unknown team' }}
                    </template>
                  </dd>
                </div>
                <div>
                  <dt>Submitted</dt>
                  <dd>{{ formatOrganizerDateTime(selected.submittedAt) }}</dd>
                </div>
              </dl>

              <Skeleton
                v-if="!selected.detailsLoaded"
                class="block h-14"
              />
              <template v-else>
                <section
                  v-if="linksOf(selected).length"
                  class="flex flex-col gap-3"
                  aria-labelledby="sb-links"
                >
                  <h3
                    id="sb-links"
                    class="m-0 text-base font-bold"
                  >
                    Links
                  </h3>
                  <ul class="m-0 grid list-none grid-cols-[repeat(auto-fit,minmax(14rem,1fr))] gap-2 p-0">
                    <li
                      v-for="link in linksOf(selected)"
                      :key="link.label"
                    >
                      <a
                        :href="link.href"
                        target="_blank"
                        rel="noopener noreferrer"
                        class="flex items-center gap-3 rounded-gh border-gh border-gh-line bg-gh-surface p-3 text-inherit no-underline transition-[background-color] duration-(--gh-dur-fast) ease-gh hover:bg-gh-ghost-hover focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-gh-focus"
                      >
                        <Icon
                          :name="link.icon"
                          class="size-5 shrink-0"
                          aria-hidden="true"
                        />
                        <span class="flex min-w-0 flex-1 flex-col">
                          <span class="font-bold">{{ link.label }}</span>
                          <span class="truncate text-gh-sm text-gh-muted">{{ link.href }}</span>
                        </span>
                        <Icon
                          name="material-symbols:open-in-new-rounded"
                          class="size-5 shrink-0 text-gh-muted"
                          aria-hidden="true"
                        />
                        <span class="sr-only">(opens in a new tab)</span>
                      </a>
                    </li>
                  </ul>
                </section>

                <section
                  class="flex flex-col gap-3"
                  aria-labelledby="sb-summary"
                >
                  <h3
                    id="sb-summary"
                    class="m-0 text-base font-bold"
                  >
                    Summary
                  </h3>
                  <p
                    :class="selected.description ? 'm-0 whitespace-pre-line wrap-anywhere' : 'm-0 text-gh-muted'"
                  >
                    {{ selected.description || 'No summary given.' }}
                  </p>
                </section>
              </template>
            </OrganizersDetailPane>
          </template>

          <template #placeholder>
            <Empty>
              <EmptyHeader>
                <EmptyMedia variant="icon">
                  <Icon name="material-symbols:description-rounded" aria-hidden="true" />
                </EmptyMedia>
                <EmptyTitle>Pick a submission</EmptyTitle>
                <EmptyDescription>Its summary and links show here.</EmptyDescription>
              </EmptyHeader>
            </Empty>
          </template>
        </OrganizersListDetail>
      </div>
    </template>
  </GPanel>
</template>

