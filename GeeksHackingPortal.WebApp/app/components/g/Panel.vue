<script setup lang="ts">
/**
 * GPanel: one page inside <GShell>; replaces UDashboardPanel.
 *
 * `header` slot (usually <GPanelHeader>) stays at the top; `body` (or the default slot) scrolls
 * underneath, padded and laid out as a column with the same gaps UDashboardPanel used, so pages
 * swap over without layout changes.
 */
defineProps<{
  id?: string
}>()
</script>

<template>
  <!-- in the shell the panel fills the fixed frame (min-h-0) and its body is what scrolls -->
  <section
    :id="id"
    class="relative flex min-h-svh min-w-0 flex-1 flex-col in-data-[slot=shell-main]:min-h-0"
  >
    <slot name="header" />
    <!-- the body scrolls, so its children never shrink (overflow-hidden ones would collapse) -->
    <div
      data-slot="panel-body"
      class="flex min-h-0 flex-1 flex-col gap-4 overflow-y-auto p-4 *:shrink-0 sm:gap-6 sm:p-6"
    >
      <slot name="body">
        <slot />
      </slot>
    </div>
  </section>
</template>

