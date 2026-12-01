<script setup lang="ts">
/**
 * GPanelHeader: the bar at the top of a <GPanel>; replaces UDashboardNavbar +
 * UDashboardSidebarCollapse (pages no longer add the collapse button themselves).
 *
 * - `title` is the page's heading (an <h1> unless `as` says otherwise).
 * - Inside <GShell> it adds the menu button that opens the sidebar drawer (below 1024px) and
 *   the button that shrinks the sidebar to icons (from 1024px).
 * - Slots, in reading order: `leading` (e.g. a back button), `trailing` (right after the
 *   title), `right` (actions at the far end).
 * - When an ancestor provides a breadcrumb (provideGPanelCrumb, e.g. the event being managed),
 *   it shows before the title as a link: "GeekHack › Stats". The title stays the heading; the
 *   crumb shortens first when space runs out. On phones it sits on a small line above the title.
 */
withDefaults(defineProps<{
  title?: string
  as?: string
}>(), {
  as: 'h1',
})

const shell = useGShell()
const injectedCrumb = useGPanelCrumb()
const crumb = computed(() => injectedCrumb?.value ?? null)
</script>

<template>
  <header class="flex h-16 flex-none items-center justify-between gap-2 border-gh-b border-gh-line bg-gh-bg px-4 font-body tracking-gh text-gh-text sm:px-6">
    <div class="flex min-w-0 items-center gap-2">
      <template v-if="shell">
        <Button
          variant="ghost"
          size="icon-sm"
          class="lg:hidden"
          aria-label="Open menu"
          :aria-expanded="shell.mobileOpen.value"
          @click="shell.openMobile()"
        >
          <Icon name="material-symbols:menu-rounded" aria-hidden="true" />
        </Button>
        <Button
          variant="ghost"
          size="icon-sm"
          class="hidden lg:inline-flex"
          :aria-label="shell.collapsed.value ? 'Expand sidebar' : 'Collapse sidebar'"
          :aria-pressed="shell.collapsed.value"
          @click="shell.toggleCollapsed()"
        >
          <Icon :name="shell.collapsed.value ? 'material-symbols:left-panel-open-rounded' : 'material-symbols:left-panel-close-rounded'" aria-hidden="true" />
        </Button>
      </template>
      <slot name="leading" />
      <!-- the title, with the breadcrumb before it when there is one; on phones there's no room
           for both on one line, so the crumb goes on a small line above -->
      <div
        v-if="title || $slots.title"
        class="flex min-w-0 items-center gap-2"
        :class="{ 'max-sm:flex-col max-sm:items-start max-sm:gap-0': crumb }"
      >
        <template v-if="crumb">
          <!-- the parent (e.g. the event): muted, and the first thing to shorten -->
          <NuxtLink
            :to="crumb.to"
            class="max-w-96 min-w-12 flex-[0_1_auto] truncate rounded-gh-sm text-gh-md font-semibold text-gh-muted no-underline hover:text-gh-text hover:underline hover:underline-offset-3 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-gh-focus max-sm:max-w-full max-sm:min-w-0 max-sm:text-xs max-sm:leading-[1.3]"
            :title="crumb.label"
          >
            {{ crumb.label }}
          </NuxtLink>
          <Icon
            name="material-symbols:chevron-right-rounded"
            class="-mx-1 size-[18px] flex-none text-gh-muted max-sm:hidden"
            aria-hidden="true"
          />
        </template>
        <component
          :is="as"
          class="m-0 truncate font-display text-lg leading-[1.2] font-bold"
          :class="crumb ? 'flex-none max-sm:max-w-full max-sm:text-base' : 'min-w-0'"
        >
          <slot name="title">
            {{ title }}
          </slot>
        </component>
      </div>
      <slot name="trailing" />
    </div>
    <div
      v-if="$slots.right"
      class="flex flex-none items-center gap-2"
    >
      <slot name="right" />
    </div>
  </header>
</template>

