<script setup lang="ts">
/**
 * GThemeSwitch: Light / Dark / System, remembered per browser (Nuxt color-mode, which puts
 * `.dark` on <html>; the tokens follow it).
 *
 * - Default: a three-way segmented control built on native radios, so Tab lands on the chosen
 *   option and the arrow keys move and select (Reka's RadioGroup left every option at
 *   tabindex -1 until clicked).
 * - `compact`: one icon button that cycles Light → Dark → System, for the collapsed sidebar rail.
 */
withDefaults(defineProps<{
  compact?: boolean
}>(), {
  compact: false,
})

type Preference = 'light' | 'dark' | 'system'
const options: { value: Preference, label: string, icon: string }[] = [
  { value: 'light', label: 'Light', icon: 'material-symbols:light-mode-rounded' },
  { value: 'dark', label: 'Dark', icon: 'material-symbols:dark-mode-rounded' },
  { value: 'system', label: 'System', icon: 'material-symbols:computer-rounded' },
]

const colorMode = useColorMode()
const preference = computed<Preference>({
  get: () => (['light', 'dark', 'system'].includes(colorMode.preference) ? colorMode.preference as Preference : 'system'),
  set: (value) => {
    colorMode.preference = value
  },
})
const name = `g-theme-${useId()}`
const current = computed(() => options.find(o => o.value === preference.value) ?? options[2]!)

function cycle() {
  const index = options.findIndex(o => o.value === preference.value)
  preference.value = options[(index + 1) % options.length]!.value
}
</script>

<template>
  <Button
    v-if="compact"
    variant="ghost"
    size="icon-sm"
    :aria-label="`Theme: ${current.label}. Change theme`"
    :title="`Theme: ${current.label}`"
    @click="cycle"
  >
    <Icon v-if="current.icon" :name="current.icon" aria-hidden="true" />
  </Button>
  <fieldset
    v-else
    class="m-0 grid min-w-0 grid-cols-3 gap-0.5 rounded-gh-sm border-gh border-gh-line-soft p-0.5"
  >
    <legend class="sr-only">
      Theme
    </legend>
    <!-- the chosen option is the same yellow block as the current nav item -->
    <label
      v-for="option in options"
      :key="option.value"
      class="relative inline-flex h-8 cursor-pointer items-center justify-center rounded-[4px] border-gh transition-[background-color] duration-(--gh-dur-fast) ease-gh motion-reduce:transition-none has-focus-visible:outline-3 has-focus-visible:outline-offset-1 has-focus-visible:outline-gh-focus"
      :class="option.value === preference ? 'border-gh-on-accent bg-gh-accent text-gh-on-accent' : 'border-transparent text-gh-text hover:bg-gh-ghost-hover'"
      :title="option.label"
    >
      <!-- the radio itself is invisible but stays focusable; the label shows its state -->
      <input
        v-model="preference"
        type="radio"
        :name="name"
        :value="option.value"
        class="pointer-events-none absolute size-px opacity-0"
      >
      <Icon
        :name="option.icon"
        class="size-[18px]"
        aria-hidden="true"
      />
      <span class="sr-only">{{ option.label }}</span>
    </label>
  </fieldset>
</template>

