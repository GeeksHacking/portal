<script setup lang="ts">
/**
 * One person's registration answers as organisers see them (hackathon review queue and
 * workshop participants): question, answer, then the follow-up text. Pass the submissions
 * already in question order. Answers keep their line breaks.
 */
export interface OrganizerAnswer {
  questionId?: string | null
  questionText?: string | null
  value?: string | null
  followUpValue?: string | null
}

defineProps<{
  answers: OrganizerAnswer[]
  emptyText?: string
}>()
</script>

<template>
  <dl
    v-if="answers.length"
    class="m-0 flex flex-col"
  >
    <div
      v-for="(answer, index) in answers"
      :key="answer.questionId ?? index"
      class="flex flex-col gap-1 border-gh-t border-gh-line-soft py-3 first:border-t-0 first:pt-0 last:pb-0"
    >
      <dt class="text-sm font-semibold text-gh-muted">
        {{ answer.questionText || 'Question' }}
      </dt>
      <dd class="m-0 flex flex-col gap-1.5 wrap-anywhere">
        <span
          v-if="answer.value?.trim()"
          class="whitespace-pre-line"
        >{{ answer.value.trim() }}</span>
        <span
          v-else-if="!answer.followUpValue?.trim()"
          class="m-0 text-gh-muted"
        >No answer</span>
        <span
          v-if="answer.followUpValue?.trim()"
          class="border-l-3 border-gh-line-soft pl-3 text-sm whitespace-pre-line"
        >
          <span class="block text-xs text-gh-muted">Follow-up</span>
          {{ answer.followUpValue.trim() }}
        </span>
      </dd>
    </div>
  </dl>
  <p
    v-else
    class="m-0 text-gh-muted"
  >
    {{ emptyText ?? 'No answers yet.' }}
  </p>
</template>
