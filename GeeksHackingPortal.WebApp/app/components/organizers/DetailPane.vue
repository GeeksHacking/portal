<script setup lang="ts">
/**
 * The detail side of a list/detail screen (see OrganizersListDetail): a fixed header with the
 * person's name, a scrolling body, and an optional footer pinned at the bottom for the action.
 * It fills whatever height it is given, so the footer stays in view in the side panel and in
 * the dialog used on narrow screens.
 */
defineProps<{
  title: string
  /** The heading tag; the side panel sits under the page's h1. */
  as?: string
  closeLabel?: string
}>()

const emit = defineEmits<{ close: [] }>()
</script>

<template>
  <div class="flex h-full max-h-[inherit] min-h-0 flex-col">
    <header class="flex items-start justify-between gap-3 border-gh-b border-gh-line-soft pt-5 pr-4 pb-4 pl-6 max-[480px]:pt-4 max-[480px]:pr-3 max-[480px]:pb-3 max-[480px]:pl-4">
      <div class="flex min-w-0 flex-col gap-2">
        <component
          :is="as ?? 'h2'"
          class="m-0 font-display text-2xl leading-[1.2] font-bold wrap-anywhere"
        >
          {{ title }}
        </component>
        <div
          v-if="$slots.meta"
          class="flex flex-wrap items-center gap-1.5"
        >
          <slot name="meta" />
        </div>
      </div>
      <Button
        variant="ghost"
        size="icon-sm"
        :aria-label="closeLabel ?? 'Close'"
        @click="emit('close')"
      >
        <Icon name="material-symbols:close-rounded" aria-hidden="true" />
      </Button>
    </header>
    <div class="flex min-h-0 flex-[1_1_auto] flex-col gap-6 overflow-y-auto px-6 pt-5 pb-6 max-[480px]:p-4">
      <slot />
    </div>
    <footer
      v-if="$slots.footer"
      class="shrink-0 border-gh-t border-gh-line-soft bg-gh-sunken px-6 pt-4 pb-5 max-[480px]:px-4 max-[480px]:pt-3 max-[480px]:pb-4"
    >
      <slot name="footer" />
    </footer>
  </div>
</template>

