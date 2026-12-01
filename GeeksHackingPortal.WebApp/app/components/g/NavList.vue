<script setup lang="ts">
import type { GNavGroup, GNavItem } from '~/utils/g-nav'

/**
 * GNavList: the sidebar's page links, in labelled groups; replaces the dashboard's
 * vertical UNavigationMenu.
 *
 * - `groups`: `{ label?, items }[]`. An item is `{ label, icon, to, exact? }`, or a parent with
 *   `children` (one level), shown as a disclosure button that starts open when a child is the
 *   current page.
 * - The current page gets the brand's yellow block and `aria-current="page"`. Without `exact`,
 *   an item also counts as current on its sub-pages. A `to` with a query string only matches
 *   when those query values match too.
 * - `collapsed` (the shell's icon rail): icons only, each still named for screen readers and
 *   on hover; group labels are hidden and a parent links straight to its first child.
 */
const props = defineProps<{
  groups: GNavGroup[]
  collapsed?: boolean
  label?: string
}>()

const route = useRoute()
function isActive(item: GNavItem): boolean {
  if (item.children)
    return item.children.some(isActive)
  if (!item.to)
    return false
  const [toPath = '', toQuery] = item.to.split('?')
  if (toQuery && [...new URLSearchParams(toQuery)].some(([k, v]) => route.query[k] !== v))
    return false
  const path = route.path.replace(/\/$/, '') || '/'
  return item.exact || toQuery ? path === toPath : path === toPath || path.startsWith(`${toPath}/`)
}

const uid = useId()
const openParents = ref<Record<string, boolean>>({})
function keyOf(groupIndex: number, item: GNavItem) {
  return `${groupIndex}-${item.label}`
}
function isOpen(groupIndex: number, item: GNavItem) {
  return openParents.value[keyOf(groupIndex, item)] ?? isActive(item)
}
function toggle(groupIndex: number, item: GNavItem) {
  openParents.value[keyOf(groupIndex, item)] = !isOpen(groupIndex, item)
}

// a row: the current page gets the brand's yellow block (solid fill, dark text, dark edge)
const LINK = 'flex w-full cursor-pointer items-center gap-2.5 rounded-gh-sm border-gh text-left text-sm no-underline transition-[background-color] duration-(--gh-dur-fast) ease-gh focus-visible:outline-3 focus-visible:outline-offset-1 focus-visible:outline-gh-focus'
// `marked`: a closed parent whose child is current gets a quieter marker, a dark edge
function linkClass(current: boolean, { child = false, marked = false } = {}) {
  return [
    LINK,
    props.collapsed ? 'justify-center px-0' : 'px-2.5',
    child ? 'min-h-[34px] font-medium' : 'min-h-10 font-semibold',
    current
      ? 'border-gh-on-accent bg-gh-accent text-gh-on-accent'
      : ['text-gh-text hover:bg-gh-ghost-hover', marked ? 'border-gh-line' : 'border-transparent'],
  ]
}
const LIST = 'm-0 flex list-none flex-col gap-0.5 p-0'

const visibleGroups = computed(() => props.groups.filter(g => g.items.length))
</script>

<template>
  <nav
    class="flex flex-col gap-[18px] font-body tracking-gh"
    :aria-label="label ?? 'Pages'"
  >
    <div
      v-for="(group, gi) in visibleGroups"
      :key="gi"
    >
      <p
        v-if="group.label && !collapsed"
        :id="`${uid}-g${gi}`"
        class="m-0 mb-1.5 px-2.5 font-display text-[11px] font-bold tracking-gh-label text-gh-muted uppercase"
      >
        {{ group.label }}
      </p>
      <ul
        :class="LIST"
        :aria-labelledby="group.label && !collapsed ? `${uid}-g${gi}` : undefined"
      >
        <li
          v-for="item in group.items"
          :key="item.label"
        >
          <!-- parent with children -->
          <template v-if="item.children?.length">
            <NuxtLink
              v-if="collapsed"
              :to="item.children[0]!.to"
              :class="linkClass(isActive(item))"
              :aria-current="isActive(item) ? 'page' : undefined"
              :aria-label="item.label"
              :title="item.label"
            >
              <Icon
                v-if="item.icon"
                :name="item.icon"
                class="size-5 flex-none"
                aria-hidden="true"
              />
            </NuxtLink>
            <template v-else>
              <button
                type="button"
                :class="linkClass(false, { marked: isActive(item) && !isOpen(gi, item) })"
                :aria-expanded="isOpen(gi, item)"
                :aria-controls="`${uid}-${gi}-${item.label}`"
                @click="toggle(gi, item)"
              >
                <Icon
                  v-if="item.icon"
                  :name="item.icon"
                  class="size-5 flex-none"
                  aria-hidden="true"
                />
                <span class="min-w-0 flex-1 truncate">{{ item.label }}</span>
                <Icon
                  name="material-symbols:keyboard-arrow-down-rounded"
                  class="size-[18px] flex-none text-gh-muted transition-transform duration-(--gh-dur-fast) ease-gh motion-reduce:transition-none"
                  :class="{ '-rotate-90': !isOpen(gi, item) }"
                  aria-hidden="true"
                />
              </button>
              <ul
                v-show="isOpen(gi, item)"
                :id="`${uid}-${gi}-${item.label}`"
                :class="LIST"
                class="mt-0.5 mb-1 ml-[21px] border-gh-l border-gh-line-soft pl-2.5"
              >
                <li
                  v-for="child in item.children"
                  :key="child.label"
                >
                  <NuxtLink
                    :to="child.to"
                    :class="linkClass(isActive(child), { child: true })"
                    :aria-current="isActive(child) ? 'page' : undefined"
                  >
                    <span class="min-w-0 flex-1 truncate">{{ child.label }}</span>
                  </NuxtLink>
                </li>
              </ul>
            </template>
          </template>

          <!-- plain link -->
          <NuxtLink
            v-else
            :to="item.to"
            :class="linkClass(isActive(item))"
            :aria-current="isActive(item) ? 'page' : undefined"
            :aria-label="collapsed ? item.label : undefined"
            :title="collapsed ? item.label : undefined"
          >
            <Icon
              v-if="item.icon"
              :name="item.icon"
              class="size-5 flex-none"
              aria-hidden="true"
            />
            <span
              v-if="!collapsed"
              class="min-w-0 flex-1 truncate"
            >{{ item.label }}</span>
          </NuxtLink>
        </li>
      </ul>
    </div>
  </nav>
</template>

