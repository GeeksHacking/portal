<script setup lang="ts">
import type { GeeksHackingPortalApiEndpointsOrganizersActivitiesRegistrationQuestionsListQuestionDto } from '@geekshacking/portal-sdk'
import type { QuestionCondition, QuestionLimits, QuestionType } from '~/utils/registration-question'

// ids for label/control wiring
const fieldUid = useId()

/**
 * Add or edit one registration question. Shared by hackathons and workshops: the only
 * difference is where the question can go (fixed form pages for hackathons, free sections for
 * workshops). The parent does the saving through `save`, which throws on failure.
 */
type Question = GeeksHackingPortalApiEndpointsOrganizersActivitiesRegistrationQuestionsListQuestionDto

export interface QuestionPayload {
  questionText: string
  questionKey: string
  helpText: string
  isRequired: boolean
  type: QuestionType
  category: string
  conditionalLogic: string
  validationRules: string
  options: { id?: string, optionText: string, optionValue: string, displayOrder: number, hasFollowUpText: boolean, followUpPlaceholder: string | null }[]
}

const props = defineProps<{
  kind: 'hackathon' | 'workshop'
  /** null to add a question */
  question: Question | null
  questions: Question[]
  save: (payload: QuestionPayload) => Promise<void>
}>()
const open = defineModel<boolean>('open', { default: false })

interface OptionRow { uid: number, id?: string, label: string, value: string, isNew: boolean, hasFollowUp: boolean, followUpPlaceholder: string }

let uid = 0
const form = reactive({
  text: '',
  helpText: '',
  type: 'Text' as QuestionType,
  isRequired: false,
  category: '',
  key: '',
  keyTouched: false,
  options: [] as OptionRow[],
  conditionsOn: false,
  conditions: [] as QuestionCondition[],
  conditionsRaw: null as string | null,
  limits: {} as QuestionLimits,
  limitsExtra: {} as Record<string, unknown>,
  limitsRaw: null as string | null,
})
const errors = reactive<Record<string, string>>({})
const limitErrors = ref<Partial<Record<keyof QuestionLimits, string>>>({})
const formError = ref('')
const isSaving = ref(false)

const isNew = computed(() => !props.question)
const otherQuestions = computed(() => props.questions.filter(q => q.id !== props.question?.id))
const takenKeys = computed(() => otherQuestions.value.map(q => q.questionKey ?? '').filter(Boolean))
const typeInfo = computed(() => QUESTION_TYPES.find(t => t.value === form.type))
const typeHint = computed(() => (props.kind === 'hackathon' ? typeInfo.value?.hackathonHint : undefined) ?? typeInfo.value?.hint)
const showsOptions = computed(() => isChoiceType(form.type))
const limitKeys = computed(() => limitKeysFor(form.type))

function reset() {
  const q = props.question
  for (const key of Object.keys(errors))
    delete errors[key]
  limitErrors.value = {}
  formError.value = ''
  const conditions = parseConditions(q?.conditionalLogic)
  const limits = parseLimits(q?.validationRules)
  Object.assign(form, {
    text: q?.questionText ?? '',
    helpText: q?.helpText ?? '',
    type: q?.type ?? 'Text',
    isRequired: q?.isRequired ?? false,
    category: q?.category ?? '',
    key: q?.questionKey ?? '',
    keyTouched: !!q,
    options: [...(q?.options ?? [])]
      .sort((a, b) => (a.displayOrder ?? 0) - (b.displayOrder ?? 0))
      .map(o => ({
        uid: ++uid,
        id: o.id,
        label: o.optionText ?? '',
        value: o.optionValue ?? '',
        isNew: false,
        hasFollowUp: o.hasFollowUpText ?? false,
        followUpPlaceholder: o.followUpPlaceholder ?? '',
      })),
    conditionsOn: !!q?.conditionalLogic?.trim(),
    conditions: conditions ?? [],
    conditionsRaw: conditions === null ? (q?.conditionalLogic ?? '') : null,
    limits: limits?.limits ?? {},
    limitsExtra: limits?.extra ?? {},
    limitsRaw: limits === null ? (q?.validationRules ?? '') : null,
  })
  if (showsOptions.value && !form.options.length)
    addOption()
  if (form.conditionsOn && !form.conditions.length && form.conditionsRaw === null)
    addCondition()
}
watch(open, (isOpen) => {
  if (isOpen)
    reset()
}, { immediate: true })

// the key follows the question text until someone edits it
watch(() => form.text, (text) => {
  if (isNew.value && !form.keyTouched)
    form.key = toQuestionKey(text)
})

// a fixed field drops its error
watch(() => form.text, () => delete errors.text)
watch(() => form.key, () => delete errors.key)
watch(() => form.category, () => delete errors.category)

watch(() => form.type, () => {
  if (showsOptions.value && !form.options.length)
    addOption()
})

// ---- where it goes ----
const hackathonCategoryItems = computed(() => {
  const items = HACKATHON_FORM_PAGES.flatMap(page => page.categories.map(c => ({ label: `${page.name} › ${c}`, value: c })))
  const current = props.question?.category
  if (current && !HACKATHON_CATEGORIES.includes(current))
    items.push({ label: `${current} (not on the form)`, value: current })
  return items
})
const workshopCategories = computed(() => [...new Set(props.questions.map(q => q.category).filter((c): c is string => !!c))])

// ---- options ----
function addOption() {
  form.options.push({ uid: ++uid, label: '', value: '', isNew: true, hasFollowUp: false, followUpPlaceholder: '' })
  const index = form.options.length - 1
  if (index > 0)
    nextTick(() => document.querySelector<HTMLInputElement>(`#qe-option-${form.options[index]!.uid}`)?.focus())
}
function removeOption(index: number) {
  form.options.splice(index, 1)
}
function moveOption(index: number, by: -1 | 1) {
  const target = index + by
  if (target < 0 || target >= form.options.length)
    return
  const [row] = form.options.splice(index, 1)
  form.options.splice(target, 0, row!)
}
function optionValueOf(row: OptionRow) {
  return row.isNew ? toOptionValue(row.label) : row.value
}

// ---- show only when ----
function addCondition() {
  form.conditions.push({ key: '', values: [] })
}
function sourceOf(key: string) {
  return otherQuestions.value.find(q => q.questionKey === key)
}
function valueItemsFor(key: string) {
  const source = sourceOf(key)
  if (!source)
    return null
  if (source.options?.length)
    return [...source.options].sort((a, b) => (a.displayOrder ?? 0) - (b.displayOrder ?? 0)).map(o => ({ label: o.optionText ?? o.optionValue ?? '', value: o.optionValue ?? '' }))
  if (source.type === 'Boolean')
    return [{ label: 'Yes', value: 'true' }, { label: 'No', value: 'false' }]
  return null
}
const conditionSourceItems = computed(() => otherQuestions.value
  .filter(q => q.questionKey)
  .map(q => ({ label: q.questionText || q.questionKey!, value: q.questionKey! })))

watch(() => form.conditionsOn, (on) => {
  if (on && !form.conditions.length && form.conditionsRaw === null)
    addCondition()
})

// ---- saving ----
function validate() {
  for (const key of Object.keys(errors))
    delete errors[key]
  if (!form.text.trim())
    errors.text = 'Write the question.'
  if (isNew.value) {
    const keyError = checkQuestionKey(form.key, takenKeys.value)
    if (keyError)
      errors.key = keyError
  }
  if (props.kind === 'hackathon' && !form.category)
    errors.category = 'Pick where it goes on the form.'
  if (showsOptions.value) {
    if (!form.options.length)
      errors.options = 'Add at least one option.'
    form.options.forEach((row) => {
      if (!row.label.trim())
        errors[`option-${row.uid}`] = 'Enter the option, or remove it.'
    })
    const values = form.options.map(optionValueOf)
    const duplicate = form.options.find((row, i) => row.label.trim() && values.indexOf(optionValueOf(row)) !== i)
    if (duplicate)
      errors[`option-${duplicate.uid}`] = 'Two options are the same.'
  }
  if (form.conditionsOn && form.conditionsRaw === null) {
    form.conditions.forEach((c, i) => {
      if (!c.key)
        errors[`cond-${i}`] = 'Pick a question.'
      else if (!c.values.some(v => v.trim()))
        errors[`cond-${i}`] = 'Pick or enter the answer it depends on.'
    })
    if (!form.conditions.length)
      errors.conditions = 'Add a condition, or turn this off.'
  }
  if (form.conditionsOn && form.conditionsRaw !== null) {
    try {
      JSON.parse(form.conditionsRaw)
    }
    catch {
      errors.conditionsRaw = 'This isn\'t valid JSON.'
    }
  }
  if (form.limitsRaw !== null && form.limitsRaw.trim()) {
    try {
      JSON.parse(form.limitsRaw)
    }
    catch {
      errors.limitsRaw = 'This isn\'t valid JSON.'
    }
  }
  limitErrors.value = form.limitsRaw === null ? checkLimits(form.type, form.limits) : {}
  return !Object.keys(errors).length && !Object.keys(limitErrors.value).length
}

async function submit() {
  if (isSaving.value)
    return
  formError.value = ''
  if (!validate()) {
    nextTick(() => document.querySelector<HTMLElement>('#qe-form [aria-invalid="true"]')?.focus())
    return
  }
  const conditionalLogic = !form.conditionsOn
    ? ''
    : form.conditionsRaw !== null ? form.conditionsRaw.trim() : buildConditions(form.conditions)
  const validationRules = form.limitsRaw !== null
    ? form.limitsRaw.trim()
    : buildLimits(form.type, form.limits, form.limitsExtra)
  const payload: QuestionPayload = {
    questionText: form.text.trim(),
    questionKey: form.key.trim(),
    helpText: form.helpText.trim(),
    isRequired: form.isRequired,
    type: form.type,
    category: form.category.trim(),
    conditionalLogic,
    validationRules,
    options: showsOptions.value
      ? form.options.map((row, index) => ({
          id: row.id,
          optionText: row.label.trim(),
          optionValue: optionValueOf(row),
          displayOrder: index,
          hasFollowUpText: row.hasFollowUp,
          followUpPlaceholder: row.hasFollowUp ? (row.followUpPlaceholder.trim() || null) : null,
        }))
      : [],
  }
  isSaving.value = true
  try {
    await props.save(payload)
    open.value = false
  }
  catch (error) {
    const bag = getApiValidationErrors(error)
    errors.key = getApiFieldError(bag, 'questionKey') ?? ''
    errors.text = getApiFieldError(bag, 'questionText') ?? ''
    if (!errors.key)
      delete errors.key
    if (!errors.text)
      delete errors.text
    if (!Object.keys(errors).length)
      formError.value = getApiErrorMessage(error, 'Nothing was saved. Try again.')
  }
  finally {
    isSaving.value = false
  }
}

const limitLabels: Record<keyof QuestionLimits, string> = {
  min: 'Lowest number',
  max: 'Highest number',
  minLength: 'Fewest characters',
  maxLength: 'Most characters',
  pattern: 'Must match (regular expression)',
  patternMessage: 'Message when it doesn\'t match',
  minSelections: 'Fewest choices',
  maxSelections: 'Most choices',
  minDate: 'Earliest date',
  maxDate: 'Latest date',
}
const rangeLimitKeys = computed(() => limitKeys.value.filter(k => k !== 'pattern' && k !== 'patternMessage'))
const limitNumber = (key: keyof QuestionLimits) => computed({
  get: () => (form.limits[key] ?? null) as number | string | null,
  set: (v) => {
    const isText = key === 'pattern' || key === 'patternMessage' || key === 'minDate' || key === 'maxDate'
    const blank = v === '' || v === null || v === undefined
    ;(form.limits as Record<string, unknown>)[key] = blank ? null : isText ? String(v) : Number(v)
  },
})
const limitModels = Object.fromEntries((Object.keys(limitLabels) as (keyof QuestionLimits)[]).map(k => [k, limitNumber(k)])) as Record<keyof QuestionLimits, ReturnType<typeof limitNumber>>
</script>

<template>
  <Dialog v-model:open="open">
    <DialogContent
      class="max-w-[760px]"
      :show-close-button="!isSaving"
      @interact-outside="(e) => { if (!(!isSaving)) e.preventDefault() }"
      @escape-key-down="(e) => { if (!(!isSaving)) e.preventDefault() }"
    >
      <DialogHeader>
        <DialogTitle>{{ isNew ? 'Add a question' : 'Edit question' }}</DialogTitle>
      </DialogHeader>
      <form
        id="qe-form"
        class="qe"
        novalidate
        @submit.prevent="submit"
      >
        <!-- the question -->
        <Field :data-invalid="!!errors.text || undefined">
          <FieldLabel :for="`${fieldUid}-question`">Question<span class="text-gh-err" aria-hidden="true"> *</span></FieldLabel>
          <Textarea
            class="min-h-[calc(2*1.5em+22px)]"
            v-model="form.text"
            autofocus
            :id="`${fieldUid}-question`"
            :aria-describedby="describedBy(errors.text && `${fieldUid}-question-error`)"
            required
            :aria-invalid="!!errors.text || undefined"
          />
          <FieldError v-if="errors.text" :id="`${fieldUid}-question-error`">{{ errors.text }}</FieldError>
        </Field>

        <Field>
          <FieldLabel :for="`${fieldUid}-help-text`">Help text</FieldLabel>
          <Input
            v-model="form.helpText"
            :id="`${fieldUid}-help-text`"
            :aria-describedby="describedBy(`${fieldUid}-help-text-hint`)"
          />
          <FieldDescription :id="`${fieldUid}-help-text-hint`">Shown under the question. Optional.</FieldDescription>
        </Field>

        <div class="qe-pair">
          <Field>
            <FieldLabel :for="`${fieldUid}-answer-type`">Answer type</FieldLabel>
            <Select v-model="form.type">
              <SelectTrigger :id="`${fieldUid}-answer-type`" :aria-describedby="describedBy(typeHint && `${fieldUid}-answer-type-hint`)">
                <SelectValue placeholder="Select" />
              </SelectTrigger>
              <SelectContent>
                <SelectItem
                  v-for="item in QUESTION_TYPES"
                  :key="String(item.value)"
                  :value="item.value"
                >
                  {{ item.label }}
                </SelectItem>
              </SelectContent>
            </Select>
            <FieldDescription v-if="typeHint" :id="`${fieldUid}-answer-type-hint`">{{ typeHint }}</FieldDescription>
          </Field>

          <Field
            v-if="kind === 'hackathon'"
            :data-invalid="!!errors.category || undefined"
          >
            <FieldLabel :for="`${fieldUid}-where-it-goes`">Where it goes<span class="text-gh-err" aria-hidden="true"> *</span></FieldLabel>
            <Select v-model="form.category" required>
              <SelectTrigger
                :id="`${fieldUid}-where-it-goes`"
                :aria-describedby="describedBy(`${fieldUid}-where-it-goes-hint`, errors.category && `${fieldUid}-where-it-goes-error`)"
                :aria-invalid="!!errors.category || undefined"
              >
                <SelectValue placeholder="Pick a section" />
              </SelectTrigger>
              <SelectContent>
                <SelectItem
                  v-for="item in hackathonCategoryItems"
                  :key="String(item.value)"
                  :value="item.value"
                >
                  {{ item.label }}
                </SelectItem>
              </SelectContent>
            </Select>
            <FieldDescription :id="`${fieldUid}-where-it-goes-hint`">The form page and section it shows in.</FieldDescription>
            <FieldError v-if="errors.category" :id="`${fieldUid}-where-it-goes-error`">{{ errors.category }}</FieldError>
          </Field>
          <Field v-else>
            <FieldLabel :for="`${fieldUid}-section`">Section</FieldLabel>
            <Input
              v-model="form.category"
              list="qe-sections"
              placeholder="e.g. About you"
              :id="`${fieldUid}-section`"
              :aria-describedby="describedBy(`${fieldUid}-section-hint`)"
            />
            <datalist id="qe-sections">
              <option
                v-for="c in workshopCategories"
                :key="c"
                :value="c"
              />
            </datalist>
            <FieldDescription :id="`${fieldUid}-section-hint`">Questions with the same section are shown together. Optional.</FieldDescription>
          </Field>
        </div>

        <Label class="items-start gap-2.5 text-[15px] font-normal">
          <Checkbox v-model="form.isRequired" />
          <span class="grid gap-0.5">
            <span>Required</span>
            <span class="text-[13px] text-gh-muted">People can't submit the form without answering.</span>
          </span>
        </Label>

        <Field
          v-if="isNew"
          :data-invalid="!!errors.key || undefined"
        >
          <FieldLabel :for="`${fieldUid}-answer-key`">Answer key<span class="text-gh-err" aria-hidden="true"> *</span></FieldLabel>
          <Input
            v-model="form.key"
            class="qe-mono"
            autocomplete="off"
            spellcheck="false"
            @input="form.keyTouched = true"
            :id="`${fieldUid}-answer-key`"
            :aria-describedby="describedBy(`${fieldUid}-answer-key-hint`, errors.key && `${fieldUid}-answer-key-error`)"
            required
            :aria-invalid="!!errors.key || undefined"
          />
          <FieldDescription :id="`${fieldUid}-answer-key-hint`">Names this answer in exports and conditions. It can't be changed later.</FieldDescription>
          <FieldError v-if="errors.key" :id="`${fieldUid}-answer-key-error`">{{ errors.key }}</FieldError>
        </Field>
        <p
          v-else
          class="qe-muted"
        >
          Answer key <code class="qe-code">{{ form.key }}</code> (can't be changed)
        </p>

        <!-- options -->
        <fieldset
          v-if="showsOptions"
          class="qe-group"
        >
          <legend class="qe-group__title">
            Options
          </legend>
          <p class="qe-muted">
            Changing an option's wording keeps the answers people already gave.
          </p>
          <ol class="qe-options">
            <li
              v-for="(row, index) in form.options"
              :key="row.uid"
              class="qe-option"
            >
              <div class="qe-option__line">
                <Field
                  class="qe-option__field"
                  :data-invalid="!!(errors[`option-${row.uid}`]) || undefined"
                >
                  <FieldLabel :for="`${fieldUid}-field-${row.uid}`" class="sr-only">{{ `Option ${index + 1}` }}</FieldLabel>
                  <Input
                    :id="`qe-option-${row.uid}`"
                    v-model="row.label"
                    :placeholder="`Option ${index + 1}`"
                    :aria-describedby="describedBy(errors[`option-${row.uid}`] && `${fieldUid}-field-${row.uid}-error`)"
                    :aria-invalid="!!(errors[`option-${row.uid}`]) || undefined"
                  />
                  <FieldError v-if="errors[`option-${row.uid}`]" :id="`${fieldUid}-field-${row.uid}-error`">{{ errors[`option-${row.uid}`] }}</FieldError>
                </Field>
                <div class="qe-option__tools">
                  <Button
                    variant="ghost"
                    size="icon-sm"
                    :disabled="index === 0"
                    :aria-label="`Move option ${index + 1} up`"
                    @click="moveOption(index, -1)"
                  >
                    <Icon name="material-symbols:arrow-upward-rounded" aria-hidden="true" />
                  </Button>
                  <Button
                    variant="ghost"
                    size="icon-sm"
                    :disabled="index === form.options.length - 1"
                    :aria-label="`Move option ${index + 1} down`"
                    @click="moveOption(index, 1)"
                  >
                    <Icon name="material-symbols:arrow-downward-rounded" aria-hidden="true" />
                  </Button>
                  <Button
                    variant="ghost"
                    size="icon-sm"
                    :aria-label="`Remove option ${index + 1}`"
                    @click="removeOption(index)"
                  >
                    <Icon name="material-symbols:close-rounded" aria-hidden="true" />
                  </Button>
                </div>
              </div>
              <Label class="items-start gap-2.5 text-[15px] font-normal">
                <Checkbox v-model="row.hasFollowUp" />
                <span class="grid gap-0.5">
                  <span>Ask for more detail when picked</span>
                </span>
              </Label>
              <Field
                v-if="row.hasFollowUp"
                class="qe-option__detail"
              >
                <FieldLabel :for="`${fieldUid}-detail-box-label-${row.uid}`">Detail box label</FieldLabel>
                <Input
                  v-model="row.followUpPlaceholder"
                  :placeholder="`Tell us more about “${row.label || 'this'}”`"
                  :id="`${fieldUid}-detail-box-label-${row.uid}`"
                />
              </Field>
            </li>
          </ol>
          <p
            v-if="errors.options"
            class="qe-error"
            role="alert"
          >
            {{ errors.options }}
          </p>
          <Button
            variant="secondary"
            size="sm"
            class="qe-fit"
            @click="addOption"
          >
            <Icon name="material-symbols:add-rounded" aria-hidden="true" />
            Add option
          </Button>
        </fieldset>

        <!-- show only when -->
        <fieldset class="qe-group">
          <legend class="qe-group__title">
            Show only when
          </legend>
          <Label class="items-start gap-2.5 text-[15px] font-normal">
            <Checkbox v-model="form.conditionsOn" :disabled="!conditionSourceItems.length && form.conditionsRaw === null" />
            <span class="grid gap-0.5">
              <span>Only ask this after a certain answer</span>
              <span class="text-[13px] text-gh-muted">Hidden until every condition matches. Once shown, it has to be answered.</span>
            </span>
          </Label>
          <template v-if="form.conditionsOn">
            <Field
              v-if="form.conditionsRaw !== null"
              :data-invalid="!!errors.conditionsRaw || undefined"
            >
              <FieldLabel :for="`${fieldUid}-condition-json`">Condition (JSON)</FieldLabel>
              <Textarea
                v-model="form.conditionsRaw"
                class="qe-mono field-sizing-fixed min-h-0"
                :id="`${fieldUid}-condition-json`"
                :aria-describedby="describedBy(`${fieldUid}-condition-json-hint`, errors.conditionsRaw && `${fieldUid}-condition-json-error`)"
                :aria-invalid="!!errors.conditionsRaw || undefined"
                :rows="3"
              />
              <FieldDescription :id="`${fieldUid}-condition-json-hint`">This condition isn't in a shape the builder can show, so it's shown as stored.</FieldDescription>
              <FieldError v-if="errors.conditionsRaw" :id="`${fieldUid}-condition-json-error`">{{ errors.conditionsRaw }}</FieldError>
            </Field>
            <template v-else>
              <div
                v-for="(condition, index) in form.conditions"
                :key="index"
                class="qe-cond"
              >
                <span
                  class="qe-cond__word"
                  aria-hidden="true"
                >{{ index === 0 ? 'When' : 'and' }}</span>
                <Field
                  class="qe-cond__field"
                  :data-invalid="!!(errors[`cond-${index}`]) || undefined"
                >
                  <FieldLabel :for="`${fieldUid}-field-2-${index}`" class="sr-only">{{ `Condition ${index + 1}: question` }}</FieldLabel>
                  <Select v-model="condition.key" @update:model-value="condition.values = []">
                    <SelectTrigger
                      :id="`${fieldUid}-field-2-${index}`"
                      :aria-describedby="describedBy(errors[`cond-${index}`] && `${fieldUid}-field-2-${index}-error`)"
                      :aria-invalid="!!(errors[`cond-${index}`]) || undefined"
                    >
                      <SelectValue placeholder="Pick a question" />
                    </SelectTrigger>
                    <SelectContent>
                      <SelectItem
                        v-for="item in conditionSourceItems"
                        :key="String(item.value)"
                        :value="item.value"
                      >
                        {{ item.label }}
                      </SelectItem>
                    </SelectContent>
                  </Select>
                  <FieldError v-if="errors[`cond-${index}`]" :id="`${fieldUid}-field-2-${index}-error`">{{ errors[`cond-${index}`] }}</FieldError>
                </Field>
                <span
                  class="qe-cond__word"
                  aria-hidden="true"
                >is</span>
                <Field class="qe-cond__field">
                  <FieldLabel :for="`${fieldUid}-field-3-${index}`" class="sr-only">{{ `Condition ${index + 1}: answer` }}</FieldLabel>
                  <Select
                    v-if="valueItemsFor(condition.key)"
                    v-model="condition.values"
                    multiple
                  >
                    <SelectTrigger :id="`${fieldUid}-field-3-${index}`">
                      <SelectValue placeholder="Any of…" />
                    </SelectTrigger>
                    <SelectContent>
                      <SelectItem
                        v-for="item in valueItemsFor(condition.key)!"
                        :key="String(item.value)"
                        :value="item.value"
                      >
                        {{ item.label }}
                      </SelectItem>
                    </SelectContent>
                  </Select>
                  <Input
                    v-else
                    :model-value="condition.values[0] ?? ''"
                    placeholder="The answer"
                    :disabled="!condition.key"
                    @update:model-value="condition.values = [String($event ?? '')]"
                  />
                </Field>
                <Button
                  variant="ghost"
                  size="icon-sm"
                  :aria-label="`Remove condition ${index + 1}`"
                  @click="form.conditions.splice(index, 1)"
                >
                  <Icon name="material-symbols:close-rounded" aria-hidden="true" />
                </Button>
              </div>
              <p
                v-if="errors.conditions"
                class="qe-error"
                role="alert"
              >
                {{ errors.conditions }}
              </p>
              <Button
                variant="secondary"
                size="sm"
                class="qe-fit"
                @click="addCondition"
              >
                <Icon name="material-symbols:add-rounded" aria-hidden="true" />
                Add condition
              </Button>
            </template>
          </template>
        </fieldset>

        <!-- limits -->
        <fieldset
          v-if="limitKeys.length || form.limitsRaw !== null"
          class="qe-group"
        >
          <legend class="qe-group__title">
            Answer limits
          </legend>
          <Field
            v-if="form.limitsRaw !== null"
            :data-invalid="!!errors.limitsRaw || undefined"
          >
            <FieldLabel :for="`${fieldUid}-rules-json`">Rules (JSON)</FieldLabel>
            <Textarea
              v-model="form.limitsRaw"
              class="qe-mono field-sizing-fixed min-h-0"
              :id="`${fieldUid}-rules-json`"
              :aria-describedby="describedBy(`${fieldUid}-rules-json-hint`, errors.limitsRaw && `${fieldUid}-rules-json-error`)"
              :aria-invalid="!!errors.limitsRaw || undefined"
              :rows="3"
            />
            <FieldDescription :id="`${fieldUid}-rules-json-hint`">These rules aren't in a shape the builder can show, so they're shown as stored.</FieldDescription>
            <FieldError v-if="errors.limitsRaw" :id="`${fieldUid}-rules-json-error`">{{ errors.limitsRaw }}</FieldError>
          </Field>
          <template v-else>
            <p class="qe-muted">
              Optional. Leave blank for no limit.
            </p>
            <div class="qe-pair">
              <Field
                v-for="key in rangeLimitKeys"
                :key="key"
                :data-invalid="!!(limitErrors[key]) || undefined"
              >
                <FieldLabel :for="`${fieldUid}-field-4-${key}`">{{ limitLabels[key] }}</FieldLabel>
                <Input
                  v-model="limitModels[key].value"
                  :type="form.type === 'Date' ? 'date' : 'number'"
                  :inputmode="form.type === 'Date' ? undefined : 'numeric'"
                  :id="`${fieldUid}-field-4-${key}`"
                  :aria-describedby="describedBy(limitErrors[key] && `${fieldUid}-field-4-${key}-error`)"
                  :aria-invalid="!!(limitErrors[key]) || undefined"
                />
                <FieldError v-if="limitErrors[key]" :id="`${fieldUid}-field-4-${key}-error`">{{ limitErrors[key] }}</FieldError>
              </Field>
            </div>
            <details
              v-if="limitKeys.includes('pattern')"
              class="qe-advanced"
              :open="!!form.limits.pattern"
            >
              <summary>Pattern</summary>
              <div class="qe-advanced__body">
                <Field :data-invalid="!!limitErrors.pattern || undefined">
                  <FieldLabel :for="`${fieldUid}-field-5`">{{ limitLabels.pattern }}</FieldLabel>
                  <Input
                    v-model="limitModels.pattern.value"
                    class="qe-mono"
                    spellcheck="false"
                    :id="`${fieldUid}-field-5`"
                    :aria-describedby="describedBy(`${fieldUid}-field-5-hint`, limitErrors.pattern && `${fieldUid}-field-5-error`)"
                    :aria-invalid="!!limitErrors.pattern || undefined"
                  />
                  <FieldDescription :id="`${fieldUid}-field-5-hint`">e.g. ^@\w+$ for a Telegram handle.</FieldDescription>
                  <FieldError v-if="limitErrors.pattern" :id="`${fieldUid}-field-5-error`">{{ limitErrors.pattern }}</FieldError>
                </Field>
                <Field>
                  <FieldLabel :for="`${fieldUid}-field-6`">{{ limitLabels.patternMessage }}</FieldLabel>
                  <Input
                    v-model="limitModels.patternMessage.value"
                    placeholder="e.g. Start with @"
                    :id="`${fieldUid}-field-6`"
                  />
                </Field>
              </div>
            </details>
          </template>
        </fieldset>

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
          variant="ghost"
          :disabled="isSaving"
          @click="open = false"
        >
          Cancel
        </Button>
        <Button
          :disabled="isSaving"
          type="submit"
          form="qe-form"
        >
          <Spinner v-if="isSaving" aria-label="Saving" />
          {{ isNew ? 'Add question' : 'Save changes' }}
        </Button>
      </DialogFooter>
    </DialogContent>
  </Dialog>
</template>

<style scoped>
.qe {
  display: flex;
  flex-direction: column;
  gap: 18px;
}
.qe-pair {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(14rem, 1fr));
  gap: 16px;
}
.qe-muted {
  margin: 0;
  font-size: 14px;
  color: var(--gh-text-muted);
}
.qe-code,
.qe-mono :deep(input),
.qe-mono :deep(textarea) {
  font-family: var(--font-mono);
}
.qe-code { color: var(--gh-text); }
.qe-group {
  display: flex;
  flex-direction: column;
  gap: 12px;
  margin: 0;
  padding: 16px 0 0;
  border: 0;
  border-top: var(--gh-border-width) solid var(--gh-line-soft);
}
.qe-group__title {
  float: left;
  width: 100%;
  margin: 0 0 4px;
  padding: 0;
  font-size: 16px;
  font-weight: 700;
}
.qe-options {
  display: flex;
  flex-direction: column;
  gap: 10px;
  margin: 0;
  padding: 0;
  list-style: none;
}
.qe-option {
  display: flex;
  flex-direction: column;
  gap: 8px;
  padding: 10px 12px;
  border: var(--gh-border-width) solid var(--gh-line-soft);
  border-radius: var(--radius-gh);
}
.qe-option__line {
  display: flex;
  align-items: flex-start;
  gap: 8px;
}
.qe-option__field {
  flex: 1;
  min-width: 0;
}
.qe-option__tools {
  display: flex;
  flex: none;
  gap: 2px;
}
.qe-cond {
  display: grid;
  grid-template-columns: auto minmax(0, 1fr) auto minmax(0, 1fr) auto;
  align-items: start;
  gap: 8px;
}
.qe-cond__word {
  padding-top: 10px;
  font-weight: 600;
  white-space: nowrap;
}
@media (max-width: 40rem) {
  .qe-cond { grid-template-columns: auto minmax(0, 1fr) auto; }
  .qe-cond > :nth-child(3) { grid-column: 1; }
  .qe-cond > :nth-child(4) { grid-column: 2; }
}
.qe-fit { align-self: flex-start; }
.qe-error {
  margin: 0;
  font-size: 14px;
  font-weight: 600;
  color: var(--gh-err);
}
.qe-advanced summary {
  width: fit-content;
  font-weight: 600;
  cursor: pointer;
}
.qe-advanced summary:focus-visible {
  outline: 2px solid var(--gh-focus);
  outline-offset: 2px;
}
.qe-advanced__body {
  display: flex;
  flex-direction: column;
  gap: 12px;
  margin-top: 12px;
}
</style>
