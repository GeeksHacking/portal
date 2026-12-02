<script setup lang="ts">
const props = withDefaults(defineProps<{
  modelValue?: Record<string, string>
  eventKind?: 'hackathon' | 'standalone'
}>(), {
  modelValue: () => ({}),
  eventKind: 'standalone',
})

const emit = defineEmits<{
  'update:modelValue': [value: Record<string, string>]
}>()

// ids for label/control wiring
const uid = useId()

/**
 * Which Postmark template to send for each email the portal triggers for this event.
 * `v-model` is `{ [eventKey]: templateAliasOrId }`; rows missing either half are left out.
 *
 * - One row per email: event key + template alias/ID, with Remove.
 * - "Emails this event sends" lists the known keys; "Add" fills in a row for one.
 * - "Template variables" lists the model keys a Postmark template can use.
 */
interface TemplateRow {
  id: number
  key: string
  templateId: string
}

const knownTemplateKeys = [
  {
    key: 'participant.review.accepted',
    label: 'Participant accepted',
    description: 'Sent when an organiser accepts a participant.',
    scope: 'hackathon',
  },
  {
    key: 'participant.review.rejected',
    label: 'Participant not accepted',
    description: 'Sent when an organiser rejects a participant.',
    scope: 'hackathon',
  },
] as const

const templateVariables = [
  'participant_name',
  'participant_first_name',
  'participant_last_name',
  'participant_email',
  'hackathon_name',
  'hackathon_short_code',
  'hackathon_venue',
  'event_start_date_formatted',
  'event_end_date_formatted',
  'review_status',
  'reason',
  'has_reason',
]

let nextId = 0
const rows = ref<TemplateRow[]>([])

function toValue(list: TemplateRow[]) {
  return Object.fromEntries(
    list
      .map(row => [row.key.trim().toLowerCase(), row.templateId.trim()] as const)
      .filter(([key, templateId]) => key && templateId),
  )
}

// take the parent's value, unless it's just our own rows coming back (keeps half-filled rows)
watch(
  () => props.modelValue,
  (value) => {
    if (JSON.stringify(value ?? {}) === JSON.stringify(toValue(rows.value)))
      return
    rows.value = Object.entries(value ?? {}).map(([key, templateId]) => ({ id: nextId++, key, templateId }))
  },
  { immediate: true },
)

watch(rows, (list) => {
  const value = toValue(list)
  if (JSON.stringify(value) !== JSON.stringify(props.modelValue ?? {}))
    emit('update:modelValue', value)
}, { deep: true })

const availableTemplateKeys = computed(() =>
  knownTemplateKeys.filter(item => item.scope === props.eventKind),
)

function addTemplate(key = '') {
  rows.value = [...rows.value, { id: nextId++, key, templateId: '' }]
}

function removeTemplate(id: number) {
  rows.value = rows.value.filter(row => row.id !== id)
}

function hasKey(key: string) {
  return rows.value.some(row => row.key.trim().toLowerCase() === key)
}
</script>

<template>
  <div class="flex flex-col gap-3">
    <ul
      v-if="rows.length"
      class="m-0 flex list-none flex-col gap-3 p-0"
    >
      <li
        v-for="(row, index) in rows"
        :key="row.id"
        class="grid grid-cols-[minmax(0,1fr)_auto] items-end gap-2 sm:grid-cols-[minmax(0,1fr)_minmax(0,1fr)_auto]"
      >
        <Field class="col-start-1">
          <FieldLabel :for="`${uid}-email-${row.id}`" class="sr-only">
            Email
          </FieldLabel>
          <Input
            :id="`${uid}-email-${row.id}`"
            v-model="row.key"
            placeholder="participant.review.accepted"
            spellcheck="false"
            autocapitalize="off"
          />
        </Field>
        <Field class="col-start-1 sm:col-start-2">
          <FieldLabel :for="`${uid}-postmark-template-alias-${row.id}`" class="sr-only">
            Postmark template alias or ID
          </FieldLabel>
          <Input
            :id="`${uid}-postmark-template-alias-${row.id}`"
            v-model="row.templateId"
            placeholder="participant-accepted"
            spellcheck="false"
            autocapitalize="off"
          />
        </Field>
        <Button
          variant="ghost"
          size="icon"
          :aria-label="`Remove ${row.key || `email ${index + 1}`}`"
          title="Remove"
          class="col-start-2 row-[1/span_2] self-center sm:col-start-3 sm:row-auto sm:self-end"
          @click="removeTemplate(row.id)"
        >
          <Icon name="material-symbols:delete-rounded" aria-hidden="true" />
        </Button>
      </li>
    </ul>
    <p
      v-else
      class="m-0 text-sm text-gh-muted"
    >
      No templates yet. Without one, an email isn't sent.
    </p>

    <Button
      variant="secondary"
      size="sm"
      class="self-start"
      @click="addTemplate()"
    >
      <Icon name="material-symbols:add-rounded" aria-hidden="true" />
      Add template
    </Button>

    <div class="mt-1 grid grid-cols-1 gap-4 rounded-gh-sm border-gh border-gh-line-soft bg-gh-sunken p-4">
      <div class="flex min-w-0 flex-col gap-2">
        <h3 class="m-0 text-sm font-bold">
          Emails this event sends
        </h3>
        <ul
          v-if="availableTemplateKeys.length"
          class="m-0 flex list-none flex-col gap-2 p-0"
        >
          <li
            v-for="item in availableTemplateKeys"
            :key="item.key"
            class="flex flex-wrap items-start justify-between gap-2 rounded-gh-sm border-gh border-gh-line-soft bg-gh-surface px-3 py-2.5"
          >
            <div class="min-w-0 flex-[1_1_15rem]">
              <p class="m-0 text-sm font-bold">
                {{ item.label }}
              </p>
              <p class="mt-0.5 mb-1 text-gh-sm text-gh-muted">
                {{ item.description }}
              </p>
              <code class="rounded-[4px] border-gh border-gh-line-soft bg-gh-surface px-1.5 py-px font-mono text-xs wrap-anywhere">{{ item.key }}</code>
            </div>
            <Button
              variant="ghost"
              size="sm"
              :disabled="hasKey(item.key)"
              :aria-label="hasKey(item.key) ? `${item.label} added` : `Add ${item.label}`"
              @click="addTemplate(item.key)"
            >
              <Icon :name="hasKey(item.key) ? 'material-symbols:check-rounded' : 'material-symbols:add-rounded'" aria-hidden="true" />
              {{ hasKey(item.key) ? 'Added' : 'Add' }}
            </Button>
          </li>
        </ul>
        <p
          v-else
          class="m-0 text-sm text-gh-muted"
        >
          Workshops don't send any template emails yet.
        </p>
      </div>
      <div class="flex min-w-0 flex-col gap-2">
        <h3 class="m-0 text-sm font-bold">
          Template variables
        </h3>
        <p class="m-0 text-sm text-gh-muted">
          Use these in the Postmark template, e.g. <code class="rounded-[4px] border-gh border-gh-line-soft bg-gh-surface px-1.5 py-px font-mono text-xs wrap-anywhere">{{ '{' }}{{ '{' }}participant_first_name}}</code>.
        </p>
        <ul class="m-0 flex list-none flex-wrap gap-1.5 p-0">
          <li
            v-for="variable in templateVariables"
            :key="variable"
          >
            <code class="rounded-[4px] border-gh border-gh-line-soft bg-gh-surface px-1.5 py-px font-mono text-xs wrap-anywhere">{{ variable }}</code>
          </li>
        </ul>
      </div>
    </div>
  </div>
</template>
