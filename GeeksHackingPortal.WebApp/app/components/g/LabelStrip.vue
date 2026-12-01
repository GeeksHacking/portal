<script setup lang="ts">
/**
 * GLabelStrip: the wordmark's letter-spaced label bar (D accent), for section kickers and the
 * odd emphatic tag. Not a status badge (use <Badge>) and not body text: keep it to a word or two.
 *
 * - ink     (default) dark bar, page-coloured text; flips in dark mode.
 * - accent  yellow bar with dark text, for one standout label per view.
 * - outline dark edge, no fill.
 */
withDefaults(defineProps<{
  label?: string
  tone?: 'ink' | 'accent' | 'outline'
  size?: 'sm' | 'md'
  as?: string
}>(), {
  tone: 'ink',
  size: 'md',
  as: 'span',
})

const TONES = {
  ink: 'border-gh-text bg-gh-text text-gh-bg',
  accent: 'border-gh-on-accent bg-gh-accent text-gh-on-accent',
  outline: 'border-gh-text text-gh-text',
}
// trailing tracking is trimmed by padding less on the right
const SIZES = {
  md: 'py-0.5 pr-1.5 pl-2.5 text-gh-sm tracking-[0.4em]',
  sm: 'py-px pr-1 pl-[7px] text-[11px] tracking-[0.32em]',
}
</script>

<template>
  <component
    :is="as"
    class="inline-block max-w-full truncate border-gh border-transparent align-middle font-display leading-[1.3] font-semibold"
    :class="[TONES[tone], SIZES[size]]"
  >
    <slot>{{ label }}</slot>
  </component>
</template>

