<script setup lang="ts">
import { useGeeksHackingPortalApiEndpointsParticipantsHackathonGetEndpoint } from '@geekshacking/portal-sdk/hooks'

/**
 * Top bar of the standalone registration form: the GeeksHacking mark, which event this is for,
 * and a way out.
 */
const props = defineProps<{
  hackathonId?: string | null
}>()

const { data: hackathon } = useGeeksHackingPortalApiEndpointsParticipantsHackathonGetEndpoint(
  { path: computed(() => ({ hackathonIdOrShortCode: props.hackathonId ?? '' })) },
  { query: { enabled: computed(() => !!props.hackathonId) } },
)
</script>

<template>
  <header class="sticky top-0 z-40 border-gh-b border-gh-line bg-gh-bg">
    <div class="mx-auto flex h-16 max-w-4xl items-center justify-between gap-3 px-4">
      <span class="flex min-w-0 items-center gap-2.5">
        <GLogo
          :wordmark="false"
          size="sm"
          decorative
        />
        <span class="flex min-w-0 flex-col leading-[1.2]">
          <span class="font-display text-base leading-[1.2] font-bold">GeeksHacking</span>
          <span class="truncate text-xs leading-[1.2] font-semibold text-gh-muted">{{ hackathon?.name ? `Registration · ${hackathon.name}` : 'Registration' }}</span>
        </span>
      </span>
      <Button
        as-child
        variant="ghost"
        size="sm"
        aria-label="Exit registration"
        class="flex-none"
      >
        <NuxtLink to="/">
          <Icon name="material-symbols:close-rounded" aria-hidden="true" />
          Exit
        </NuxtLink>
      </Button>
    </div>
  </header>
</template>

