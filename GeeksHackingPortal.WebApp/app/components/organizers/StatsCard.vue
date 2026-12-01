<script setup lang="ts">
/** One section of a stats page: heading, a line saying what it covers, then its figures. */
defineProps<{
  title: string
  description?: string
  id?: string
}>()
</script>

<template>
  <section
    class="flex min-w-0 flex-col gap-[18px] rounded-gh-lg border-gh border-gh-line bg-gh-surface p-5"
    :aria-labelledby="id ? `${id}-title` : undefined"
  >
    <div class="flex flex-wrap items-start justify-between gap-3">
      <div class="flex min-w-0 flex-[1_1_16rem] flex-col gap-1">
        <h2
          :id="id ? `${id}-title` : undefined"
          class="m-0 text-lg font-bold"
        >
          {{ title }}
        </h2>
        <p
          v-if="description"
          class="m-0 text-sm text-gh-muted"
        >
          {{ description }}
        </p>
      </div>
      <div
        v-if="$slots.actions"
        class="flex flex-wrap items-end gap-2"
      >
        <slot name="actions" />
      </div>
    </div>
    <div class="flex min-w-0 flex-col gap-[18px]">
      <slot />
    </div>
  </section>
</template>

