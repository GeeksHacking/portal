<script setup lang="ts">
import type { NuxtError } from '#app'

/**
 * Error page (Nuxt renders it instead of app.vue, so no layout or portal shell around it).
 * The status code is the big numeral; the copy says what happened in plain words and what to do.
 * Raw messages are only shown for unexpected errors, under "Details".
 */
const props = defineProps<{
  error: NuxtError
}>()

const code = computed(() => props.error?.statusCode ?? 500)

const copy = computed(() => {
  switch (code.value) {
    case 404:
      return { title: 'Page not found', body: 'This page doesn\'t exist or has moved. Check the link, or head back to the portal.' }
    case 401:
      return { title: 'Please sign in', body: 'Your session has ended. Sign in again to carry on.' }
    case 403:
      return { title: 'You don\'t have access', body: 'This page is only for some accounts. If you think you should see it, contact the organisers.' }
    default:
      return { title: 'Something went wrong', body: 'We couldn\'t load this page. Try again in a moment.' }
  }
})

const details = computed(() => {
  if ([401, 403, 404].includes(code.value))
    return null
  return props.error?.statusMessage || props.error?.message || null
})

useHead({ title: computed(() => `${copy.value.title} - GeeksHacking`) })

function goHome() {
  clearError({ redirect: code.value === 401 ? '/login' : '/' })
}
function retry() {
  window.location.reload()
}
</script>

<template>
  <main class="grid min-h-dvh place-items-center bg-gh-bg px-4 py-6 font-body tracking-gh text-gh-text">
    <div class="flex w-full max-w-[520px] flex-col items-start gap-5 rounded-gh-lg border-gh border-gh-line bg-gh-surface px-7 py-8">
      <GLogo
        :wordmark="false"
        size="md"
        decorative
      />
      <div class="flex w-full items-end gap-[18px] border-t-2 border-gh-text pt-3">
        <span
          class="flex-none font-display text-gh-numeral leading-[0.8] font-semibold max-[480px]:text-gh-display"
          aria-hidden="true"
        >{{ code }}</span>
        <div class="flex min-w-0 flex-col items-start gap-2">
          <GLabelStrip
            size="sm"
            :label="`Error ${code}`"
          />
          <h1 class="m-0 font-display text-[28px] leading-[1.15] font-bold max-[480px]:text-2xl max-[480px]:leading-[1.15]">
            {{ copy.title }}
          </h1>
        </div>
      </div>
      <p class="m-0 max-w-[60ch] text-gh-md leading-[1.55] text-gh-muted">
        {{ copy.body }}
      </p>
      <details
        v-if="details"
        class="w-full text-gh-sm text-gh-muted"
      >
        <summary class="cursor-pointer font-semibold text-gh-text focus-visible:rounded-[2px] focus-visible:outline-3 focus-visible:outline-offset-2 focus-visible:outline-gh-focus">
          Details
        </summary>
        <code class="mt-2 block rounded-gh-sm bg-gh-sunken px-3 py-2.5 font-mono text-xs tracking-normal wrap-anywhere text-gh-text">{{ details }}</code>
      </details>
      <div class="flex flex-wrap gap-3">
        <Button
          @click="goHome"
        >
          {{ code === 401 ? 'Sign in' : 'Back to the portal' }}
        </Button>
        <Button
          v-if="code >= 500"
          variant="secondary"
          @click="retry"
        >
          <Icon name="material-symbols:refresh-rounded" aria-hidden="true" />
          Try again
        </Button>
      </div>
    </div>
  </main>
</template>
