<script setup lang="ts">
/**
 * Where a participant is in a sign-up flow. Defaults to the hackathon's: sign up → answer the
 * questions → organiser review → form a team; pass `steps` for another flow (e.g. workshops).
 * Done steps get a check, the current step is the yellow block (aria-current="step"), a
 * rejected review is marked in red with a cross.
 */
const props = withDefaults(defineProps<{
  /** 0-based index of the current step; steps before it are done. steps.length = everything done. */
  current: number
  /** the review step (index 2) ended in a rejection */
  rejected?: boolean
  steps?: string[]
}>(), {
  steps: () => ['Sign up', 'Answer the questions', 'Organiser review', 'Form a team'],
})

function stateOf(index: number): 'done' | 'current' | 'failed' | 'todo' {
  if (props.rejected && index === 2)
    return 'failed'
  if (index < props.current)
    return 'done'
  if (index === props.current && !props.rejected)
    return 'current'
  return 'todo'
}

// the rail between marks is each item's ::after (none after the last)
const ITEM = { done: 'text-gh-text', current: 'text-gh-text', failed: 'text-gh-err', todo: 'text-gh-muted' }
const MARK = {
  done: 'border-gh-line bg-gh-text text-gh-bg',
  current: 'border-gh-ink bg-gh-accent text-gh-on-accent',
  failed: 'border-gh-err bg-gh-err text-gh-bg',
  todo: 'border-gh-line-soft bg-gh-surface',
}
const srState = { done: 'done', current: 'current step', failed: 'not approved', todo: 'not started' }
</script>

<template>
  <ol
    class="m-0 flex list-none flex-col p-0"
    aria-label="Registration progress"
  >
    <li
      v-for="(step, index) in steps"
      :key="step"
      class="relative flex items-center gap-3 py-1.5 text-sm font-semibold not-last:after:absolute not-last:after:top-[calc(50%+14px)] not-last:after:left-[13px] not-last:after:h-[calc(100%-16px)] not-last:after:w-[1.5px] not-last:after:bg-gh-line-soft"
      :class="ITEM[stateOf(index)]"
      :aria-current="stateOf(index) === 'current' ? 'step' : undefined"
    >
      <span
        class="grid size-7 flex-none place-items-center rounded-gh-pill border-gh font-display text-gh-sm font-bold [&_:is(.iconify,svg)]:size-[18px]"
        :class="MARK[stateOf(index)]"
        aria-hidden="true"
      >
        <Icon
          v-if="stateOf(index) === 'done'"
          name="material-symbols:check-rounded"
        />
        <Icon
          v-else-if="stateOf(index) === 'failed'"
          name="material-symbols:close-rounded"
        />
        <template v-else>{{ index + 1 }}</template>
      </span>
      <span :class="{ 'font-bold': stateOf(index) === 'current' }">{{ step }}</span>
      <span class="sr-only">({{ srState[stateOf(index)] }})</span>
    </li>
  </ol>
</template>

