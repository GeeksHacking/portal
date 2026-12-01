<script setup lang="ts">
import { toast } from 'vue-sonner'
import type { GeeksHackingPortalApiEndpointsOrganizersActivitiesRegistrationQuestionsListQuestionDto } from '@geekshacking/portal-sdk'
import type { QuestionPayload } from './QuestionEditor.vue'
import {
  geeksHackingPortalApiEndpointsOrganizersActivitiesRegistrationQuestionsListEndpoint1QueryKey,
  geeksHackingPortalApiEndpointsOrganizersActivitiesRegistrationQuestionsListEndpoint2QueryKey,
  useGeeksHackingPortalApiEndpointsOrganizersActivitiesRegistrationQuestionsCreateEndpoint1,
  useGeeksHackingPortalApiEndpointsOrganizersActivitiesRegistrationQuestionsCreateEndpoint2,
  useGeeksHackingPortalApiEndpointsOrganizersActivitiesRegistrationQuestionsDeleteEndpoint1,
  useGeeksHackingPortalApiEndpointsOrganizersActivitiesRegistrationQuestionsDeleteEndpoint2,
  useGeeksHackingPortalApiEndpointsOrganizersActivitiesRegistrationQuestionsInitializeEndpoint1,
  useGeeksHackingPortalApiEndpointsOrganizersActivitiesRegistrationQuestionsInitializeEndpoint2,
  useGeeksHackingPortalApiEndpointsOrganizersActivitiesRegistrationQuestionsListEndpoint1,
  useGeeksHackingPortalApiEndpointsOrganizersActivitiesRegistrationQuestionsListEndpoint2,
  useGeeksHackingPortalApiEndpointsOrganizersActivitiesRegistrationQuestionsUpdateEndpoint1,
  useGeeksHackingPortalApiEndpointsOrganizersActivitiesRegistrationQuestionsUpdateEndpoint2,
} from '@geekshacking/portal-sdk/hooks'
import { useQueryClient } from '@tanstack/vue-query'

/**
 * The registration questions of one event, laid out the way the sign-up form shows them.
 * Shared by hackathons and workshops (the API's "1" endpoints are hackathons, "2" workshops).
 * Hackathon questions sit on fixed form pages; a question whose section isn't one of them is
 * listed under "Not on the form", since participants never see it.
 */
type Question = GeeksHackingPortalApiEndpointsOrganizersActivitiesRegistrationQuestionsListQuestionDto

const props = defineProps<{
  kind: 'hackathon' | 'workshop'
  eventId: string
}>()

const queryClient = useQueryClient()
const isHackathon = props.kind === 'hackathon'
const path = computed(() => ({ activityId: props.eventId }))
const enabled = { query: { enabled: computed(() => !!props.eventId) } }

const listQuery = isHackathon
  ? useGeeksHackingPortalApiEndpointsOrganizersActivitiesRegistrationQuestionsListEndpoint1({ path }, enabled)
  : useGeeksHackingPortalApiEndpointsOrganizersActivitiesRegistrationQuestionsListEndpoint2({ path }, enabled)
const createMutation = isHackathon
  ? useGeeksHackingPortalApiEndpointsOrganizersActivitiesRegistrationQuestionsCreateEndpoint1()
  : useGeeksHackingPortalApiEndpointsOrganizersActivitiesRegistrationQuestionsCreateEndpoint2()
const updateMutation = isHackathon
  ? useGeeksHackingPortalApiEndpointsOrganizersActivitiesRegistrationQuestionsUpdateEndpoint1()
  : useGeeksHackingPortalApiEndpointsOrganizersActivitiesRegistrationQuestionsUpdateEndpoint2()
const deleteMutation = isHackathon
  ? useGeeksHackingPortalApiEndpointsOrganizersActivitiesRegistrationQuestionsDeleteEndpoint1()
  : useGeeksHackingPortalApiEndpointsOrganizersActivitiesRegistrationQuestionsDeleteEndpoint2()
const initMutation = isHackathon
  ? useGeeksHackingPortalApiEndpointsOrganizersActivitiesRegistrationQuestionsInitializeEndpoint1()
  : useGeeksHackingPortalApiEndpointsOrganizersActivitiesRegistrationQuestionsInitializeEndpoint2()

function refresh() {
  return queryClient.invalidateQueries({
    queryKey: isHackathon
      ? geeksHackingPortalApiEndpointsOrganizersActivitiesRegistrationQuestionsListEndpoint1QueryKey({ path: { activityId: props.eventId } })
      : geeksHackingPortalApiEndpointsOrganizersActivitiesRegistrationQuestionsListEndpoint2QueryKey({ path: { activityId: props.eventId } }),
  })
}

/** every question in form order (ties keep the API's order) */
const questions = computed<Question[]>(() => (listQuery.data.value?.questions ?? [])
  .map((q, i) => ({ q, i }))
  .sort((a, b) => (a.q.displayOrder ?? 0) - (b.q.displayOrder ?? 0) || a.i - b.i)
  .map(({ q }) => q))
const byKey = computed(() => new Map(questions.value.map(q => [q.questionKey ?? '', q])))

// ---- layout: pages (hackathon) > sections > questions ----
interface Section { name: string, questions: Question[] }
interface Group { id: string, title: string | null, note?: string, offForm?: boolean, sections: Section[] }

function sectionsOf(list: Question[]): Section[] {
  const map = new Map<string, Question[]>()
  for (const q of list) {
    const name = q.category || UNCATEGORISED
    map.set(name, [...(map.get(name) ?? []), q])
  }
  return [...map].map(([name, qs]) => ({ name, questions: qs }))
}

const groups = computed<Group[]>(() => {
  if (!isHackathon)
    return [{ id: 'all', title: null, sections: sectionsOf(questions.value) }]
  const result: Group[] = HACKATHON_FORM_PAGES.map((page, index) => ({
    id: `page-${index}`,
    title: `Page ${index + 1} · ${page.name}`,
    sections: sectionsOf(questions.value.filter(q => page.categories.includes(q.category ?? ''))),
  }))
  const offForm = questions.value.filter(q => !HACKATHON_CATEGORIES.includes(q.category ?? ''))
  if (offForm.length) {
    result.push({
      id: 'off-form',
      title: 'Not on the form',
      note: 'Their section isn\'t one of the form\'s pages, so participants never see them. Edit each one and pick where it goes.',
      offForm: true,
      sections: sectionsOf(offForm),
    })
  }
  return result
})
const offFormCount = computed(() => groups.value.find(g => g.offForm)?.sections.reduce((n, s) => n + s.questions.length, 0) ?? 0)
const requiredCount = computed(() => questions.value.filter(q => q.isRequired).length)

// ---- describing a question ----
function optionSummary(q: Question) {
  const labels = [...(q.options ?? [])].sort((a, b) => (a.displayOrder ?? 0) - (b.displayOrder ?? 0)).map(o => o.optionText ?? '')
  if (!labels.length)
    return ''
  const shown = labels.slice(0, 4).join(', ')
  return labels.length > 4 ? `${shown} +${labels.length - 4} more` : shown
}

function conditionSummary(q: Question) {
  if (!q.conditionalLogic?.trim())
    return ''
  const conditions = parseConditions(q.conditionalLogic)
  if (!conditions)
    return 'Shown on a condition the builder can\'t read'
  return `Shown when ${conditions.map((c) => {
    const source = byKey.value.get(c.key)
    const label = (value: string) => source?.options?.find(o => o.optionValue === value)?.optionText
      ?? (source?.type === 'Boolean' ? (value === 'true' ? 'Yes' : value === 'false' ? 'No' : value) : value)
    return `“${source?.questionText || c.key}” is ${c.values.map(label).join(' or ')}`
  }).join(' and ')}`
}

function conditionIsBroken(q: Question) {
  const conditions = parseConditions(q.conditionalLogic)
  return !!conditions?.some(c => !byKey.value.has(c.key))
}

// ---- add / edit ----
const isEditorOpen = ref(false)
const editing = ref<Question | null>(null)

function openAdd() {
  editing.value = null
  isEditorOpen.value = true
}
function openEdit(q: Question) {
  editing.value = q
  isEditorOpen.value = true
}

async function save(payload: QuestionPayload) {
  const target = editing.value
  if (!target?.id) {
    const nextOrder = questions.value.length ? Math.max(...questions.value.map(q => q.displayOrder ?? 0)) + 1 : 0
    await createMutation.mutateAsync({
      path: { activityId: props.eventId },
      body: {
        questionText: payload.questionText,
        questionKey: payload.questionKey,
        helpText: payload.helpText || null,
        isRequired: payload.isRequired,
        type: payload.type,
        displayOrder: nextOrder,
        category: payload.category || null,
        conditionalLogic: payload.conditionalLogic || null,
        validationRules: payload.validationRules || null,
        options: payload.options.map(({ id: _id, ...option }) => option),
      },
    })
    await refresh()
    toast.success('Question added')
    return
  }
  const hadOptions = !!target.options?.length
  await updateMutation.mutateAsync({
    path: { activityId: props.eventId, questionId: target.id },
    // the API leaves null fields unchanged, so blanks are sent as '' to clear them
    body: {
      questionText: payload.questionText,
      helpText: payload.helpText,
      isRequired: payload.isRequired,
      type: payload.type,
      category: payload.category,
      conditionalLogic: payload.conditionalLogic,
      validationRules: payload.validationRules,
      options: payload.options.length || hadOptions ? payload.options.map(o => ({ ...o, id: o.id ?? null })) : null,
    },
  })
  await refresh()
  toast.success('Question saved')
}

// ---- reorder within a section ----
const movingId = ref<string | null>(null)
const moveError = ref('')

async function move(section: Section, q: Question, by: -1 | 1) {
  const index = section.questions.indexOf(q)
  const neighbour = section.questions[index + by]
  if (!neighbour || movingId.value)
    return
  moveError.value = ''
  movingId.value = q.id ?? null
  const order = [...questions.value]
  const a = order.indexOf(q)
  const b = order.indexOf(neighbour)
  order[a] = neighbour
  order[b] = q
  try {
    await Promise.all(order
      .map((item, position) => ({ item, position }))
      .filter(({ item, position }) => item.id && item.displayOrder !== position)
      .map(({ item, position }) => updateMutation.mutateAsync({
        path: { activityId: props.eventId, questionId: item.id! },
        body: { displayOrder: position },
      })))
  }
  catch (error) {
    moveError.value = getApiErrorMessage(error, 'The order may be only partly saved. Check it and try again.')
  }
  finally {
    await refresh()
    movingId.value = null
    // keep focus on the row: the same arrow, or the other one once it reaches the end
    nextTick(() => {
      const row = document.querySelector<HTMLElement>(`[data-question="${q.id}"]`)
      ;(row?.querySelector<HTMLElement>(`[data-move="${by}"]:not(:disabled)`)
        ?? row?.querySelector<HTMLElement>(`[data-move="${-by}"]:not(:disabled)`)
        ?? row?.querySelector<HTMLElement>('button:not(:disabled)'))?.focus()
    })
  }
}

// ---- delete ----
const confirmingDelete = ref<string | null>(null)
const deleteError = ref<{ id: string, message: string } | null>(null)

async function remove(q: Question) {
  if (!q.id || deleteMutation.isPending.value)
    return
  deleteError.value = null
  try {
    await deleteMutation.mutateAsync({ path: { activityId: props.eventId, questionId: q.id } })
    confirmingDelete.value = null
    await refresh()
    toast.success('Question deleted')
  }
  catch (error) {
    deleteError.value = { id: q.id, message: getApiErrorMessage(error, 'It wasn\'t deleted. Try again.') }
  }
}

const isClearOpen = ref(false)
const clearProgress = ref<{ done: number, total: number } | null>(null)
const clearError = ref('')

async function removeAll() {
  if (clearProgress.value)
    return
  clearError.value = ''
  const list = questions.value.filter(q => q.id)
  clearProgress.value = { done: 0, total: list.length }
  try {
    for (const q of list) {
      await deleteMutation.mutateAsync({ path: { activityId: props.eventId, questionId: q.id! } })
      clearProgress.value.done++
    }
    isClearOpen.value = false
    toast.success(`Deleted ${list.length} questions`)
  }
  catch (error) {
    clearError.value = `${clearProgress.value.done} of ${list.length} were deleted before it stopped. ${getApiErrorMessage(error, 'Try again.')}`
  }
  finally {
    clearProgress.value = null
    await refresh()
  }
}

// ---- standard questions ----
const initError = ref('')
async function addStandard() {
  if (initMutation.isPending.value)
    return
  initError.value = ''
  try {
    const result = await initMutation.mutateAsync({ path: { activityId: props.eventId } })
    await refresh()
    toast.success(`Added ${result?.questionsCreated ?? 'the'} standard questions`, { description: 'Edit or delete any you don\'t need.' })
  }
  catch (error) {
    initError.value = getApiErrorMessage(error, 'No questions were added. Try again, or add your own.')
  }
}

const eventNoun = isHackathon ? 'hackathon' : 'workshop'
</script>

<template>
  <GPanel :id="isHackathon ? 'questions' : 'standalone-questions'">
    <template #header>
      <GPanelHeader title="Registration questions">
        <template #right>
          <Button
            v-if="questions.length"
            @click="openAdd"
          >
            <Icon name="material-symbols:add-rounded" aria-hidden="true" />
            Add question
          </Button>
        </template>
      </GPanelHeader>
    </template>

    <template #body>
      <div class="mx-auto flex w-full max-w-5xl flex-col gap-5">
        <Alert
          v-if="listQuery.error.value && !questions.length"
          variant="destructive"
        >
          <Icon name="material-symbols:error-rounded" aria-hidden="true" />
          <AlertTitle>Couldn't load the questions</AlertTitle>
          <AlertDescription>{{ getApiErrorMessage(listQuery.error.value, 'Refresh the page to try again.') }}</AlertDescription>
        </Alert>

        <div
          v-if="listQuery.isLoading.value"
          class="flex flex-col gap-2"
          aria-busy="true"
        >
          <Skeleton
            v-for="i in 4"
            :key="i"
            class="block h-16"
          />
        </div>

        <Empty
          v-else-if="!questions.length && !listQuery.error.value"
          class="border-dashed"
        >
          <EmptyHeader>
            <EmptyMedia variant="icon">
              <Icon name="material-symbols:list-alt-rounded" aria-hidden="true" />
            </EmptyMedia>
            <EmptyTitle>No registration questions yet</EmptyTitle>
            <EmptyDescription>{{ `Start from the standard ${eventNoun} questions and adjust them, or write your own.` }}</EmptyDescription>
          </EmptyHeader>
          <EmptyContent>
              <Button
                :disabled="initMutation.isPending.value"
                @click="addStandard"
              >
                <Spinner v-if="initMutation.isPending.value" aria-label="Adding" />
                <Icon v-else name="material-symbols:playlist-add-rounded" aria-hidden="true" />
                Use the standard questions
              </Button>
              <Button
                variant="secondary"
                @click="openAdd"
              >
                <Icon name="material-symbols:add-rounded" aria-hidden="true" />
                Write my own
              </Button>
          </EmptyContent>
        </Empty>
        <Alert
          v-if="initError"
          variant="destructive"
        >
          <Icon name="material-symbols:error-rounded" aria-hidden="true" />
          <AlertTitle>Standard questions not added</AlertTitle>
          <AlertDescription>{{ initError }}</AlertDescription>
        </Alert>

        <template v-if="questions.length">
          <p class="m-0 text-gh-muted">
            {{ questions.length }} {{ questions.length === 1 ? 'question' : 'questions' }}, {{ requiredCount }} required.
            They're listed in the order people see them. Names and emails come from each person's account, so you don't need to ask for them.
          </p>
          <Alert
            v-if="offFormCount"
            variant="attention"
          >
            <Icon name="material-symbols:warning-rounded" aria-hidden="true" />
            <AlertTitle>{{ `${offFormCount} ${offFormCount === 1 ? 'question isn\'t' : 'questions aren\'t'} on the form` }}</AlertTitle>
            <AlertDescription>Their section isn't one of the form's pages. They're listed at the bottom.</AlertDescription>
          </Alert>
          <Alert
            v-if="moveError"
            variant="destructive"
            class="pr-12"
          >
            <Icon name="material-symbols:error-rounded" aria-hidden="true" />
            <AlertTitle>Order not saved</AlertTitle>
            <AlertDescription>{{ moveError }}</AlertDescription>
            <Button
              variant="ghost"
              size="icon-sm"
              class="absolute top-2 right-2"
              aria-label="Dismiss"
              @click="moveError = ''"
            >
              <Icon name="material-symbols:close-rounded" aria-hidden="true" />
            </Button>
          </Alert>

          <section
            v-for="group in groups"
            :key="group.id"
            class="flex flex-col gap-4"
            :aria-labelledby="group.title ? `qb-${group.id}` : undefined"
            :aria-label="group.title ? undefined : 'Questions'"
          >
            <div
              v-if="group.title"
              class="flex flex-col gap-1 border-gh-b pb-2"
              :class="group.offForm ? 'border-gh-err' : 'border-gh-line'"
            >
              <h2
                :id="`qb-${group.id}`"
                class="m-0 text-lg font-bold"
              >
                {{ group.title }}
              </h2>
              <p
                v-if="group.note"
                class="m-0 text-gh-muted"
              >
                {{ group.note }}
              </p>
            </div>
            <p
              v-if="!group.sections.length"
              class="m-0 text-gh-muted text-sm"
            >
              No questions on this page.
            </p>

            <div
              v-for="section in group.sections"
              :key="section.name"
              class="flex flex-col gap-2"
            >
              <h3 class="m-0 text-sm font-bold tracking-gh text-gh-muted uppercase">
                {{ section.name }}
              </h3>
              <ol class="m-0 flex list-none flex-col rounded-gh-lg border-gh border-gh-line bg-gh-surface p-0">
                <li
                  v-for="(q, index) in section.questions"
                  :key="q.id"
                  class="flex flex-col gap-2.5 border-gh-t border-gh-line-soft px-4 py-3 first:border-t-0 aria-busy:opacity-60"
                  :data-question="q.id"
                  :aria-busy="movingId === q.id"
                >
                  <div class="flex flex-wrap items-start gap-x-3 gap-y-2">
                    <span
                      class="w-7 flex-none pt-px font-mono font-bold text-gh-muted"
                      aria-hidden="true"
                    >{{ index + 1 }}</span>
                    <div class="flex min-w-0 flex-[1_1_18rem] flex-col gap-1">
                      <p class="m-0 font-bold wrap-anywhere">
                        {{ q.questionText || 'Untitled question' }}
                        <span
                          v-if="q.isRequired"
                          class="ml-2 rounded-gh-pill border-gh border-gh-err px-1.5 py-px align-[2px] text-xs font-semibold whitespace-nowrap text-gh-err"
                        >Required</span>
                      </p>
                      <p
                        v-if="q.helpText"
                        class="m-0 text-sm text-gh-muted"
                      >
                        {{ q.helpText }}
                      </p>
                      <p class="m-0 flex flex-wrap gap-x-3 gap-y-0.5 text-sm text-gh-muted wrap-anywhere">
                        <span>{{ questionTypeLabel(q.type) }}</span>
                        <code class="font-mono text-gh-sm">{{ q.questionKey }}</code>
                        <span v-if="describeLimits(q.type, q.validationRules)">{{ describeLimits(q.type, q.validationRules) }}</span>
                      </p>
                      <p
                        v-if="optionSummary(q)"
                        class="m-0 flex flex-wrap gap-x-3 gap-y-0.5 text-sm text-gh-muted wrap-anywhere"
                      >
                        <span class="font-semibold text-gh-text">Options</span> {{ optionSummary(q) }}
                      </p>
                      <p
                        v-if="conditionSummary(q)"
                        class="mt-0.5 mb-0 flex items-start gap-1.5 text-sm [&_:is(.iconify,svg)]:mt-px [&_:is(.iconify,svg)]:size-[18px] [&_:is(.iconify,svg)]:flex-none"
                        :class="{ 'font-semibold text-gh-err': conditionIsBroken(q) }"
                      >
                        <Icon
                          :name="conditionIsBroken(q) ? 'material-symbols:warning-rounded' : 'material-symbols:call-split-rounded'"
                          aria-hidden="true"
                        />
                        <span>
                          {{ conditionSummary(q) }}<template v-if="conditionIsBroken(q)">. That question no longer exists, so this one never shows.</template>
                        </span>
                      </p>
                    </div>
                    <div class="ml-auto flex flex-none items-center gap-1">
                      <Button
                        variant="ghost"
                        size="icon-sm"
                        :disabled="index === 0 || !!movingId"
                        data-move="-1"
                        :aria-label="`Move “${q.questionText}” up`"
                        title="Move up"
                        @click="move(section, q, -1)"
                      >
                        <Icon name="material-symbols:arrow-upward-rounded" aria-hidden="true" />
                      </Button>
                      <Button
                        variant="ghost"
                        size="icon-sm"
                        :disabled="index === section.questions.length - 1 || !!movingId"
                        data-move="1"
                        :aria-label="`Move “${q.questionText}” down`"
                        title="Move down"
                        @click="move(section, q, 1)"
                      >
                        <Icon name="material-symbols:arrow-downward-rounded" aria-hidden="true" />
                      </Button>
                      <Button
                        variant="secondary"
                        size="sm"
                        :aria-label="`Edit “${q.questionText}”`"
                        @click="openEdit(q)"
                      >
                        <Icon name="material-symbols:edit-rounded" aria-hidden="true" />
                        Edit
                      </Button>
                      <Button
                        v-if="confirmingDelete !== q.id"
                        variant="ghost"
                        size="icon-sm"
                        :aria-label="`Delete “${q.questionText}”`"
                        title="Delete"
                        @click="deleteError = null; confirmingDelete = q.id ?? null"
                      >
                        <Icon name="material-symbols:delete-rounded" aria-hidden="true" />
                      </Button>
                    </div>
                  </div>
                  <div
                    v-if="confirmingDelete === q.id"
                    class="flex flex-wrap items-center justify-between gap-x-4 gap-y-2 rounded-gh border-gh border-gh-err bg-gh-err-soft px-3 py-2.5"
                    role="group"
                    aria-label="Delete this question?"
                  >
                    <p class="m-0 flex-[1_1_16rem] text-sm">
                      Delete this question? <strong>Everyone's answers to it are deleted too.</strong>
                    </p>
                    <div class="flex gap-2">
                      <Button
                        variant="ghost"
                        size="sm"
                        :disabled="deleteMutation.isPending.value"
                        @click="confirmingDelete = null"
                      >
                        Keep
                      </Button>
                      <Button
                        variant="destructive"
                        size="sm"
                        :disabled="deleteMutation.isPending.value"
                        @click="remove(q)"
                      >
                        <Spinner v-if="deleteMutation.isPending.value" aria-label="Deleting" />
                        Delete
                      </Button>
                    </div>
                  </div>
                  <p
                    v-if="deleteError?.id === q.id"
                    class="m-0 text-sm font-semibold text-gh-err"
                    role="alert"
                  >
                    {{ deleteError.message }}
                  </p>
                </li>
              </ol>
            </div>
          </section>

          <p class="m-0 text-gh-muted text-sm">
            To move a question to another section, edit it and change its section.
          </p>

          <div class="mt-3 flex flex-wrap items-center justify-between gap-x-6 gap-y-3 rounded-gh-lg border-gh border-gh-line-soft p-4">
            <div>
              <p class="m-0 font-bold">
                Start over
              </p>
              <p class="m-0 text-gh-muted">
                Delete every question and every answer to them.
              </p>
            </div>
            <Button
              variant="destructive"
              @click="clearError = ''; isClearOpen = true"
            >
              <Icon name="material-symbols:delete-sweep-rounded" aria-hidden="true" />
              Delete all questions
            </Button>
          </div>
        </template>
      </div>

      <OrganizersQuestionEditor
        v-model:open="isEditorOpen"
        :kind="kind"
        :question="editing"
        :questions="questions"
        :save="save"
      />

      <Dialog v-model:open="isClearOpen">
        <DialogContent
          class="max-w-[420px]"
          :show-close-button="!clearProgress"
          @interact-outside="(e) => { if (!(!clearProgress)) e.preventDefault() }"
          @escape-key-down="(e) => { if (!(!clearProgress)) e.preventDefault() }"
        >
          <DialogHeader>
            <DialogTitle>{{ `Delete all ${questions.length} questions?` }}</DialogTitle>
            <DialogDescription>Everyone's answers to them are deleted too. This can't be undone.</DialogDescription>
          </DialogHeader>
          <p
            v-if="clearProgress"
            class="m-0 text-gh-muted"
            role="status"
          >
            Deleted {{ clearProgress.done }} of {{ clearProgress.total }}…
          </p>
          <Alert
            v-if="clearError"
            variant="destructive"
          >
            <Icon name="material-symbols:error-rounded" aria-hidden="true" />
            <AlertTitle>Stopped</AlertTitle>
            <AlertDescription>{{ clearError }}</AlertDescription>
          </Alert>

          <DialogFooter>
            <Button
              variant="ghost"
              :disabled="!!clearProgress"
              @click="isClearOpen = false"
            >
              Keep them
            </Button>
            <Button
              variant="destructive"
              :disabled="!!clearProgress"
              @click="removeAll"
            >
              <Spinner v-if="!!clearProgress" aria-label="Deleting" />
              Delete all
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </template>
  </GPanel>
</template>

