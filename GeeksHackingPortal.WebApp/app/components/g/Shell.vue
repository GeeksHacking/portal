<script setup lang="ts">
import { G_SHELL_KEY } from '~/composables/useGShell'

/**
 * GShell: the portal frame. A sidebar on the left and the page (<GPanel>) on the right;
 * replaces UDashboardGroup + UDashboardSidebar.
 *
 * - Desktop (≥1024px): the sidebar is always there; it can shrink to an icon rail
 *   (remembered per browser under `storageKey`). The page scrolls inside its panel.
 * - Narrower: the sidebar becomes a drawer, opened by the menu button in <GPanelHeader>.
 *   It traps focus, closes on Esc, the scrim or any navigation, and returns focus on close.
 *
 * Slots (all get `{ collapsed }`; always false in the drawer): `header` (brand), default
 * (navigation, usually <GNavList>), `footer` (account). The page goes in `main`.
 * `label` names the sidebar landmark and the drawer. `contained` fills its parent instead of
 * the window (for previews such as the design lab).
 */
const props = withDefaults(defineProps<{
  label?: string
  storageKey?: string
  contained?: boolean
}>(), {
  label: 'Portal navigation',
  storageKey: 'gh-shell-collapsed',
})

const collapsed = ref(false)
const mobileOpen = ref(false)

onMounted(() => {
  collapsed.value = localStorage.getItem(props.storageKey) === '1'
})
function toggleCollapsed() {
  collapsed.value = !collapsed.value
  localStorage.setItem(props.storageKey, collapsed.value ? '1' : '0')
}
function openMobile() {
  mobileOpen.value = true
}

// the three sidebar parts, shared by the desktop sidebar and the mobile drawer
const HEADER = 'flex h-16 flex-none items-center gap-2 border-gh-b border-gh-line'
const NAV = 'min-h-0 flex-1 overflow-y-auto px-2.5 py-3'
const FOOTER = 'flex-none border-gh-t border-gh-line-soft p-2.5'

provide(G_SHELL_KEY, { collapsed, mobileOpen, toggleCollapsed, openMobile })

// any link in the drawer closes it, even one to the page you're already on
function closeOnLink(event: MouseEvent) {
  if ((event.target as HTMLElement | null)?.closest('a[href]'))
    mobileOpen.value = false
}

const route = useRoute()
watch(() => route.fullPath, () => {
  mobileOpen.value = false
})
</script>

<template>
  <div
    class="flex overflow-hidden bg-gh-bg font-body tracking-gh text-gh-text"
    :class="contained ? 'relative h-full' : 'fixed inset-0'"
  >
    <aside
      class="hidden flex-none flex-col border-gh-r border-gh-line bg-gh-surface transition-[width] duration-(--gh-dur-base) ease-gh motion-reduce:transition-none lg:flex"
      :class="collapsed ? 'w-[68px]' : 'w-[264px]'"
      :aria-label="label"
    >
      <!-- the rail is narrower than the glasses mark at its usual size -->
      <div
        :class="[HEADER, collapsed ? 'justify-center [&_[data-slot=logo]]:[--g-logo-height:20px]' : 'px-3.5']"
      >
        <slot
          name="header"
          :collapsed="collapsed"
        />
      </div>
      <div :class="NAV">
        <slot :collapsed="collapsed" />
      </div>
      <div
        v-if="$slots.footer"
        :class="FOOTER"
      >
        <slot
          name="footer"
          :collapsed="collapsed"
        />
      </div>
    </aside>

    <!-- whatever the page renders (a <GPanel>, or a wrapper around one) fills the frame -->
    <div
      data-slot="shell-main"
      class="flex min-w-0 flex-1 *:flex *:min-h-0 *:min-w-0 *:flex-1 *:flex-col"
    >
      <slot name="main" />
    </div>

    <Sheet v-model:open="mobileOpen">
      <SheetContent
        side="left"
        :show-close-button="false"
        class="w-[min(320px,calc(100vw-40px))] gap-0 rounded-none bg-gh-surface sm:max-w-none"
        @click="closeOnLink"
      >
        <SheetTitle class="sr-only">
          {{ label }}
        </SheetTitle>
        <SheetDescription class="sr-only">
          Choose a page. Press Escape to close.
        </SheetDescription>
        <div class="px-3.5" :class="[HEADER]">
          <slot
            name="header"
            :collapsed="false"
          />
          <Button
            variant="ghost"
            size="icon-sm"
            aria-label="Close menu"
            class="ml-auto"
            @click="mobileOpen = false"
          >
            <Icon name="material-symbols:close-rounded" aria-hidden="true" />
          </Button>
        </div>
        <div :class="NAV">
          <slot :collapsed="false" />
        </div>
        <div
          v-if="$slots.footer"
          :class="FOOTER"
        >
          <slot
            name="footer"
            :collapsed="false"
          />
        </div>
      </SheetContent>
    </Sheet>
  </div>
</template>
