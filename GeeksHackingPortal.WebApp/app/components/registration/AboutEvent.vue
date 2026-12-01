<script setup lang="ts">
/**
 * "About {event}": the event's description, formatted, on the registration pages.
 * Long descriptions start cut to `collapsedHeight` with a fade and a Show more / Show less button.
 */
const props = withDefaults(defineProps<{
  name?: string | null
  description?: string | null
  /** px; descriptions taller than this start collapsed */
  collapsedHeight?: number
}>(), {
  collapsedHeight: 288,
})

const id = useId()
const body = ref<HTMLElement | null>(null)
const expanded = ref(false)
const overflowing = ref(false)

function measure() {
  if (body.value)
    overflowing.value = body.value.scrollHeight > props.collapsedHeight + 48
}

// the Markdown renders asynchronously, so measure whenever its size changes
let observer: ResizeObserver | null = null
onMounted(() => {
  observer = new ResizeObserver(measure)
  const content = body.value?.firstElementChild
  if (content)
    observer.observe(content)
  measure()
})
onBeforeUnmount(() => observer?.disconnect())
</script>

<template>
  <section
    v-if="description?.trim()"
    class="flex w-full flex-col gap-2.5 rounded-gh border-gh border-gh-line bg-gh-surface px-[18px] py-4"
    :aria-labelledby="`${id}-title`"
  >
    <h2
      :id="`${id}-title`"
      class="m-0 font-display text-lg leading-[1.25] font-bold"
    >
      {{ name ? `About ${name}` : 'About this event' }}
    </h2>
    <!-- cut-off text fades into the card -->
    <div
      :id="`${id}-body`"
      ref="body"
      class="relative overflow-hidden text-gh-md"
      :class="{ 'after:pointer-events-none after:absolute after:inset-x-0 after:bottom-0 after:h-16 after:bg-linear-to-b after:from-transparent after:to-gh-surface': overflowing && !expanded }"
      :style="overflowing && !expanded ? { maxHeight: `${collapsedHeight}px` } : undefined"
    >
      <GMarkdown
        :value="description"
        :heading-level="3"
      />
    </div>
    <Button
      v-if="overflowing"
      variant="ghost"
      size="sm"
      :aria-expanded="expanded"
      :aria-controls="`${id}-body`"
      class="self-start"
      @click="expanded = !expanded"
    >
      <Icon :name="expanded ? 'material-symbols:keyboard-arrow-up-rounded' : 'material-symbols:keyboard-arrow-down-rounded'" aria-hidden="true" />
      {{ expanded ? 'Show less' : 'Show more' }}
    </Button>
  </section>
</template>

