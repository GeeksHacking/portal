<script setup lang="ts">
import type { WorkshopAnswerGroup } from '~/composables/useWorkshopAnswers'

/**
 * A participant's saved workshop answers (from useWorkshopAnswers): one card per category,
 * question on the left and answer on the right (stacked on phones), follow-up texts under the
 * answer. With no answers, a note that the workshop asked none.
 */
withDefaults(defineProps<{
  groups: WorkshopAnswerGroup[]
  /** heading level for the category names */
  headingLevel?: 2 | 3
}>(), {
  headingLevel: 3,
})
</script>

<template>
  <div class="flex flex-col gap-4">
    <template v-if="groups.length">
      <div
        v-for="group in groups"
        :key="group.name"
        class="flex min-w-0 flex-col gap-4 rounded-gh-lg border-gh border-gh-line bg-gh-surface p-5 sm:p-6"
      >
        <component
          :is="`h${headingLevel}`"
          class="m-0 text-base font-bold"
        >
          {{ group.name }}
        </component>
        <dl class="m-0 flex flex-col">
          <div
            v-for="detail in group.details"
            :key="detail.key"
            class="grid grid-cols-1 gap-x-6 gap-y-1 border-gh-t border-gh-line-soft py-3 first:border-t-0 first:pt-0 last:pb-0 md:grid-cols-[minmax(0,2fr)_minmax(0,3fr)]"
          >
            <dt class="text-xs font-bold tracking-gh-caps text-gh-muted uppercase md:text-sm md:font-semibold md:tracking-normal md:text-gh-text md:normal-case">
              {{ detail.question }}
            </dt>
            <dd class="m-0 flex flex-col gap-1.5 wrap-anywhere">
              <span>{{ detail.answers.join(', ') }}</span>
              <span
                v-for="followUp in detail.followUps"
                :key="`${detail.key}-${followUp.label}`"
                class="border-l-3 border-gh-line-soft pl-3 text-sm"
              >
                <span class="block text-xs text-gh-muted">{{ followUp.label }}</span>
                {{ followUp.value }}
              </span>
            </dd>
          </div>
        </dl>
      </div>
    </template>
    <Alert
      v-else
    >
      <Icon name="material-symbols:info-rounded" aria-hidden="true" />
      <AlertTitle>No answers to show</AlertTitle>
      <AlertDescription>This workshop didn't ask any registration questions.</AlertDescription>
    </Alert>
  </div>
</template>
