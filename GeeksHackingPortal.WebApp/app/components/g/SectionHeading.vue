<script setup lang="ts">
/**
 * GSectionHeading: big section numeral (B accent) + label strip + heading, with a rule above.
 * For long pages split into numbered steps or sections (registration, event portal, design lab).
 *
 * Give the section `aria-labelledby` pointing at `id`. The numeral is decorative and hidden from
 * screen readers; put the step number in the title or label if it matters.
 */
const props = withDefaults(defineProps<{
  title: string
  numeral?: string | number
  label?: string
  level?: 1 | 2 | 3
  id?: string
}>(), {
  level: 2,
})

const TITLE_SIZES = {
  1: 'text-[34px] leading-[1.1] sm:text-gh-h1',
  2: 'text-[26px] leading-[1.15] sm:text-gh-h2',
  3: 'text-gh-h3 leading-[1.3]',
}

const numeralText = computed(() => (typeof props.numeral === 'number' ? String(props.numeral).padStart(2, '0') : props.numeral))
</script>

<template>
  <div class="flex items-end gap-3.5 border-t-2 border-gh-text pt-3 text-gh-text sm:gap-5">
    <span
      v-if="numeralText"
      class="flex-none font-display text-[52px] leading-[0.8] font-semibold sm:text-gh-numeral"
      aria-hidden="true"
    >{{ numeralText }}</span>
    <div class="flex min-w-0 flex-col items-start gap-2">
      <GLabelStrip
        v-if="label"
        :label="label"
      />
      <component
        :is="`h${level}`"
        :id="id"
        class="m-0 font-display font-bold tracking-gh"
        :class="TITLE_SIZES[level]"
      >
        {{ title }}
      </component>
      <p
        v-if="$slots.default"
        class="m-0 max-w-[70ch] font-body text-gh-md text-gh-muted"
      >
        <slot />
      </p>
    </div>
  </div>
</template>

