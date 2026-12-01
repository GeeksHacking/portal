<script setup lang="ts">
/** AuthFrame: page layout for signed-out screens (login, registration, organiser invites). */
withDefaults(defineProps<{
  tagline?: string
}>(), {
  tagline: 'Giving · Geeks · Grow',
})
</script>

<template>
  <div class="flex min-h-dvh flex-col bg-gh-bg font-body tracking-(--gh-tracking) text-gh-text lg:flex-row">
    <aside
      class="flex flex-col items-center justify-center gap-4 border-b-(length:--gh-border-width) border-gh-ink bg-gh-yellow px-6 py-8 text-gh-ink lg:flex-[0_0_44%] lg:gap-6 lg:border-r-(length:--gh-border-width) lg:border-b-0"
      aria-label="GeeksHacking"
    >
      <GLogo
        on="yellow"
        size="xl"
        class="[--g-logo-height:clamp(88px,22vw,120px)]! lg:[--g-logo-height:clamp(150px,15vw,210px)]!"
      />
      <p class="m-0 font-display text-[13px] font-bold tracking-[0.18em] uppercase lg:text-[15px]">
        {{ tagline }}
      </p>
    </aside>
    <main class="flex flex-1 items-center justify-center px-5 pt-10 pb-14">
      <div class="flex w-full max-w-[420px] flex-col gap-5">
        <slot />
      </div>
    </main>
  </div>
</template>
