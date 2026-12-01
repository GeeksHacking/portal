<script setup lang="ts">
/**
 * The frame for the full-page event forms (create / edit a hackathon or workshop).
 *
 * - A "Back to workspace" link, the page title, and on wide screens a list of the form's sections
 *   that jumps to each one.
 * - The form itself (default slot, made of <OrganizersFormSection>s) and a save bar that stays at the
 *   bottom of the screen with Cancel and Save, plus a summary when saving failed.
 * - Leaving with unsaved changes (`dirty`) asks first, both inside the app and when closing the tab.
 *   The page clears `dirty` (e.g. by resetting its snapshot) before navigating away after a save.
 */
const props = withDefaults(defineProps<{
  title: string
  /** small label above the title, e.g. "Hackathon" */
  eyebrow?: string
  sections: { id: string, label: string }[]
  saveLabel: string
  saving?: boolean
  dirty?: boolean
  /** shown above the save bar after a failed save */
  error?: string
  /** where Cancel and Back go */
  backTo?: string
  /**
   * The form is the page itself (an event's Settings), not a trip from the workspace:
   * no Back link, and Cancel becomes "Discard changes" (emits `discard`, shown only when dirty).
   */
  inPlace?: boolean
  /** show "Fields marked * are required" (turn off when no field is marked) */
  requiredNote?: boolean
}>(), { requiredNote: true })

const emit = defineEmits<{ submit: [], discard: [] }>()

const formId = `event-form-${useId()}`
const backTo = computed(() => props.backTo ?? '/dash/manage')

// ---- which section is in view (highlighted in the section list) -------------------------------
const root = ref<HTMLElement | null>(null)
const activeId = ref(props.sections[0]?.id ?? '')
let scroller: HTMLElement | null = null
// after a click, keep the clicked item lit until the smooth scroll settles
let lockedUntil = 0
let frame = 0

// current = the last section whose top has passed the upper third of the panel;
// at the very bottom the last section wins (the final sections are short)
function pickActive() {
  frame = 0
  if (!scroller || Date.now() < lockedUntil)
    return
  if (scroller.scrollTop + scroller.clientHeight >= scroller.scrollHeight - 4) {
    activeId.value = props.sections.at(-1)?.id ?? activeId.value
    return
  }
  const line = scroller.getBoundingClientRect().top + scroller.clientHeight / 3
  let current = props.sections[0]?.id ?? ''
  for (const section of props.sections) {
    const el = document.getElementById(section.id)
    if (el && el.getBoundingClientRect().top <= line)
      current = section.id
  }
  activeId.value = current
}

function onScroll() {
  if (!frame)
    frame = requestAnimationFrame(pickActive)
}

onMounted(() => {
  scroller = root.value?.closest<HTMLElement>('[data-slot=panel-body]') ?? null
  scroller?.addEventListener('scroll', onScroll, { passive: true })
  pickActive()
})

onBeforeUnmount(() => {
  scroller?.removeEventListener('scroll', onScroll)
  cancelAnimationFrame(frame)
})

function jumpTo(id: string) {
  activeId.value = id
  lockedUntil = Date.now() + 800
  const target = document.getElementById(id)
  target?.scrollIntoView({ behavior: window.matchMedia('(prefers-reduced-motion: reduce)').matches ? 'auto' : 'smooth', block: 'start' })
  // move focus to the section heading so keyboard and screen-reader users land there too
  target?.querySelector<HTMLElement>('h2')?.focus({ preventScroll: true })
}

// ---- unsaved changes ----------------------------------------------------------------------------
const isLeaveOpen = ref(false)
const pendingTo = ref<string | null>(null)
let leaving = false

onBeforeRouteLeave((to) => {
  if (!props.dirty || leaving)
    return true
  pendingTo.value = to.fullPath
  isLeaveOpen.value = true
  return false
})

function discardAndLeave() {
  leaving = true
  isLeaveOpen.value = false
  if (pendingTo.value)
    navigateTo(pendingTo.value)
}

function onBeforeUnload(event: BeforeUnloadEvent) {
  if (props.dirty) {
    event.preventDefault()
    event.returnValue = ''
  }
}
onMounted(() => window.addEventListener('beforeunload', onBeforeUnload))
onBeforeUnmount(() => window.removeEventListener('beforeunload', onBeforeUnload))
</script>

<template>
  <div
    ref="root"
    class="flex min-h-full w-full flex-col gap-6"
  >
    <!-- the bar spans the panel; the content keeps a readable width -->
    <div class="mx-auto flex w-full max-w-5xl flex-col gap-1.5">
      <Button
        v-if="!inPlace"
        as-child
        variant="ghost"
        size="sm"
        class="self-start"
      >
        <NuxtLink :to="backTo">
          <Icon name="material-symbols:arrow-back-rounded" aria-hidden="true" />
          Back to workspace
        </NuxtLink>
      </Button>
      <p
        v-if="eyebrow"
        class="mt-2 mb-0 text-xs font-bold tracking-gh-caps text-gh-muted uppercase"
      >
        {{ eyebrow }}
      </p>
      <h1 class="m-0 font-display text-[clamp(28px,4.5vw,40px)] leading-[1.1] font-bold wrap-anywhere">
        {{ title }}
      </h1>
      <p
        v-if="requiredNote"
        class="mt-1 mb-0 text-sm text-gh-muted"
      >
        Fields marked <span
          class="font-bold text-gh-err"
          aria-hidden="true"
        >*</span><span class="sr-only">with an asterisk</span> are required.
      </p>
    </div>

    <div class="mx-auto grid w-full max-w-5xl flex-[1_1_auto] grid-cols-1 gap-8 lg:grid-cols-[11rem_minmax(0,1fr)]">
      <nav
        class="hidden lg:block"
        aria-label="Form sections"
      >
        <ol class="sticky top-0 m-0 flex list-none flex-col gap-0.5 p-0">
          <li
            v-for="section in sections"
            :key="section.id"
          >
            <button
              type="button"
              class="w-full cursor-pointer rounded-gh-sm border-gh px-3 py-2 text-left text-sm font-semibold focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-gh-focus"
              :class="activeId === section.id ? 'border-gh-on-accent bg-gh-accent text-gh-on-accent' : 'border-transparent text-gh-muted hover:bg-gh-ghost-hover hover:text-gh-text'"
              :aria-current="activeId === section.id ? 'location' : undefined"
              @click="jumpTo(section.id)"
            >
              {{ section.label }}
            </button>
          </li>
        </ol>
      </nav>

      <form
        :id="formId"
        class="flex min-w-0 flex-col gap-4"
        novalidate
        @submit.prevent="emit('submit')"
      >
        <slot />
      </form>
    </div>

    <!-- always in view: the way out and the way to save. It sticks to the bottom of the
         scrolling panel; the negative offsets cancel the panel's padding. -->
    <div class="sticky -bottom-4 z-5 -mx-4 -mb-4 border-gh-t border-gh-line bg-gh-bg px-4 py-3 sm:-bottom-6 sm:-mx-6 sm:-mb-6 sm:px-6">
      <div class="mx-auto flex max-w-5xl flex-wrap items-center justify-end gap-x-4 gap-y-2">
        <p
          v-if="error"
          class="m-0 flex min-w-0 flex-[1_1_16rem] items-start gap-2 text-sm font-semibold text-gh-err"
          role="alert"
        >
          <Icon
            name="material-symbols:error-rounded"
            class="mt-px size-[18px] flex-none"
            aria-hidden="true"
          />
          <span>{{ error }}</span>
        </p>
        <p
          v-else-if="dirty"
          class="m-0 flex min-w-0 flex-[1_1_16rem] items-start gap-2 text-sm text-gh-muted"
        >
          Unsaved changes
        </p>
        <div class="ml-auto flex gap-2">
          <Button
            v-if="inPlace"
            v-show="dirty"
            variant="ghost"
            :disabled="saving"
            @click="emit('discard')"
          >
            Discard changes
          </Button>
          <Button
            v-else
            as-child
            variant="ghost"
          >
            <NuxtLink :to="backTo">
              Cancel
            </NuxtLink>
          </Button>
          <Button
            :disabled="saving"
            type="submit"
            :form="formId"
          >
            <Spinner v-if="saving" aria-label="Saving" />
            <Icon v-else name="material-symbols:check-rounded" aria-hidden="true" />
            {{ saveLabel }}
          </Button>
        </div>
      </div>
    </div>
  </div>

  <Dialog v-model:open="isLeaveOpen">
    <DialogContent class="max-w-[420px]">
      <DialogHeader>
        <DialogTitle>Leave without saving?</DialogTitle>
        <DialogDescription>Your changes to this event will be lost.</DialogDescription>
      </DialogHeader>
      <DialogFooter>
        <Button
          variant="ghost"
          @click="isLeaveOpen = false"
        >
          Keep editing
        </Button>
        <Button
          variant="destructive"
          @click="discardAndLeave"
        >
          Discard changes
        </Button>
      </DialogFooter>
    </DialogContent>
  </Dialog>
</template>

