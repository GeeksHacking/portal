<script setup lang="ts">
/**
 * One titled section of an event form (Basics, Schedule, …). `id` is what the section list in
 * <OrganizersEventFormShell> jumps to.
 */
defineProps<{
  id: string
  title: string
  description?: string
  /** marks the title, for a section whose only field hides its own label */
  required?: boolean
}>()
</script>

<template>
  <section
    :id="id"
    class="flex scroll-mt-4 flex-col gap-4 rounded-gh-lg border-gh border-gh-line bg-gh-surface p-5"
    :aria-labelledby="`${id}-title`"
  >
    <div class="flex flex-col gap-1">
      <h2
        :id="`${id}-title`"
        class="m-0 font-display text-xl font-bold focus:outline-none"
        tabindex="-1"
      >
        {{ title }}<span
          v-if="required"
          class="text-gh-err"
          aria-hidden="true"
        > *</span>
      </h2>
      <p
        v-if="description"
        class="m-0 max-w-[65ch] text-sm text-gh-muted"
      >
        {{ description }}
      </p>
    </div>
    <div class="flex flex-col gap-4">
      <slot />
    </div>
  </section>
</template>

