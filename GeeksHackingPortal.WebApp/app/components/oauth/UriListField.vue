<script setup lang="ts">
/**
 * An editable list of URIs, one per row (an OAuth app's redirect URIs). Each row has its own
 * error; pasting several lines into a row splits them into rows. Required lists keep at least
 * one row.
 */
const props = defineProps<{
  label: string
  /** "redirect URI": used in the Add button and each row's accessible name */
  itemLabel: string
  hint?: string
  placeholder?: string
  required?: boolean
  error?: string
  rowErrors?: Array<string | undefined>
}>()

const uris = defineModel<string[]>({ required: true })

const baseId = useId()
const labelId = `${baseId}-label`
const canRemove = computed(() => !props.required || uris.value.length > 1)

function inputId(index: number) {
  return `${baseId}-${index}`
}

function updateUri(index: number, value: string) {
  uris.value = uris.value.map((uri, i) => (i === index ? value : uri))
}

async function removeUri(index: number) {
  uris.value = uris.value.filter((_, i) => i !== index)
  await nextTick()
  // keep focus in the list: the row that moved up, else the one before, else the Add button
  const next = document.getElementById(inputId(Math.min(index, uris.value.length - 1)))
  ;(next ?? document.getElementById(`${baseId}-add`))?.focus()
}

async function addUri() {
  uris.value = [...uris.value, '']
  await nextTick()
  document.getElementById(inputId(uris.value.length - 1))?.focus()
}

// A text input drops newlines, so a pasted list would collapse into one bogus URI.
// Split it into one row per line instead.
function onPaste(index: number, event: ClipboardEvent) {
  const lines = (event.clipboardData?.getData('text') ?? '')
    .split(/\r?\n/)
    .map(line => line.trim())
    .filter(Boolean)
  if (lines.length < 2)
    return

  event.preventDefault()
  const next = [...uris.value]
  if (next[index]?.trim())
    next.splice(index + 1, 0, ...lines)
  else
    next.splice(index, 1, ...lines)
  uris.value = next
}
</script>

<template>
  <div
    class="flex min-w-0 flex-col gap-1.5"
    role="group"
    :aria-labelledby="labelId"
  >
    <p
      :id="labelId"
      class="m-0 text-sm font-semibold"
    >
      {{ label }}<span
        v-if="required"
        class="text-gh-err"
        aria-hidden="true"
      > *</span>
    </p>
    <p
      v-if="hint"
      class="m-0 text-gh-sm text-gh-muted"
    >
      {{ hint }}
    </p>

    <ol class="mt-0.5 mb-0 flex list-none flex-col gap-2 p-0">
      <li
        v-for="(uri, index) in uris"
        :key="index"
      >
        <div class="flex items-center gap-1.5">
          <Input
            :id="inputId(index)"
            :model-value="uri"
            :placeholder="placeholder"
            :aria-label="`${itemLabel} ${index + 1}`"
            :aria-describedby="rowErrors?.[index] ? `${inputId(index)}-error` : undefined"
            inputmode="url"
            autocomplete="off"
            spellcheck="false"
            autocapitalize="off"
            class="min-w-0 flex-[1_1_auto]"
            @update:model-value="(value: string | number) => updateUri(index, String(value))"
            @paste="onPaste(index, $event)"
            :aria-invalid="!!rowErrors?.[index] || undefined"
          />
          <Button
            variant="ghost"
            size="icon-sm"
            :disabled="!canRemove"
            :aria-label="`Remove ${itemLabel} ${index + 1}`"
            @click="removeUri(index)"
          >
            <Icon name="material-symbols:close-rounded" aria-hidden="true" />
          </Button>
        </div>
        <p
          v-if="rowErrors?.[index]"
          :id="`${inputId(index)}-error`"
          class="mt-1 mb-0 flex items-center gap-1.5 text-gh-sm text-gh-err"
        >
          <Icon
            name="material-symbols:error-rounded"
            aria-hidden="true"
          />
          {{ rowErrors[index] }}
        </p>
      </li>
    </ol>

    <p
      v-if="error"
      class="mt-1 mb-0 flex items-center gap-1.5 text-gh-sm text-gh-err"
      role="alert"
    >
      <Icon
        name="material-symbols:error-rounded"
        aria-hidden="true"
      />
      {{ error }}
    </p>

    <Button
      variant="secondary"
      size="sm"
      :id="`${baseId}-add`"
      class="mt-1 self-start"
      @click="addUri"
    >
      <Icon name="material-symbols:add-rounded" aria-hidden="true" />
      {{ `Add ${itemLabel}` }}
    </Button>
  </div>
</template>

