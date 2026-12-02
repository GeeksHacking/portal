<script setup lang="ts">
import { useGeeksHackingPortalApiEndpointsAuthWhoAmIEndpoint } from '@geekshacking/portal-sdk/hooks'
import { githubLoginUrl } from '~/utils/login-url'

definePageMeta({
  // Explicitly mark as public route
  auth: false,
})

const config = useRuntimeConfig()
const route = useRoute()
const loginFailed = computed(() => route.query.error === 'github' || route.query.error === 'session')
const sessionMissing = computed(() => route.query.error === 'session')

useHead({
  titleTemplate: title => (title ? `${title} - GeeksHacking Portal` : 'GeeksHacking Portal'),
})

const hasNavigated = ref(false)

const { data: user, isLoading, isError } = useGeeksHackingPortalApiEndpointsAuthWhoAmIEndpoint({
  query: {
    retry: false,
  },
})

// Watch for successful authentication and redirect
watch(user, (userData) => {
  if (userData && !hasNavigated.value) {
    hasNavigated.value = true
    navigateTo('/dash')
  }
})

const loginUrl = computed(() => githubLoginUrl(config.public.api, '/dash'))

const isAuthenticated = computed(() => !!user.value && !isError.value)
</script>

<template>
  <Empty
    v-if="isLoading || isAuthenticated"
    class="min-h-dvh bg-gh-bg"
    role="status"
    aria-live="polite"
  >
    <EmptyHeader>
      <EmptyMedia>
        <GLogo :wordmark="false" size="md" decorative />
      </EmptyMedia>
      <Spinner class="size-6" aria-hidden="true" />
      <EmptyDescription class="font-semibold">
        {{ isAuthenticated ? 'Taking you to the portal…' : 'Checking your session…' }}
      </EmptyDescription>
    </EmptyHeader>
  </Empty>

  <AuthFrame v-else>
    <div class="flex flex-col items-start gap-3">
      <GLabelStrip
        as="p"
        label="Sign in"
      />
      <h1 class="font-display text-[32px] leading-tight font-bold">
        Welcome to the GeeksHacking Portal
      </h1>
      <p class="text-gh-muted">
        Register for events, manage your team and run hackathons, all with your GitHub account.
      </p>
    </div>

    <Alert
      v-if="sessionMissing"
      variant="destructive"
    >
      <Icon name="material-symbols:error-rounded" aria-hidden="true" />
      <AlertTitle>We couldn't keep you signed in</AlertTitle>
      <AlertDescription>GitHub sign-in finished, but this preview couldn't keep the session. Please try again.</AlertDescription>
    </Alert>
    <Alert
      v-else-if="loginFailed"
      variant="destructive"
    >
      <Icon name="material-symbols:error-rounded" aria-hidden="true" />
      <AlertTitle>GitHub sign-in didn't finish</AlertTitle>
      <AlertDescription>Please try again.</AlertDescription>
    </Alert>

    <Button
      as-child
      size="lg"
      class="w-full"
    >
      <NuxtLink :to="loginUrl" external>
        <Icon name="fa6-brands:github" aria-hidden="true" />
        {{ loginFailed ? 'Try GitHub sign-in again' : 'Sign in with GitHub' }}
      </NuxtLink>
    </Button>
    <p class="gh-small text-gh-muted">
      Sign in to GitHub in this browser first, then come back here.
    </p>
  </AuthFrame>
</template>
