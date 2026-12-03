<script setup lang="ts">
import {
  useGeeksHackingPortalApiEndpointsAuthWhoAmIEndpoint,
  useGeeksHackingPortalApiEndpointsParticipantsHackathonGetEndpoint,
} from '@geekshacking/portal-sdk/hooks'
import { githubLoginUrl } from '~/utils/login-url'

definePageMeta({
  // Explicitly mark as public route
  auth: false,
})

const config = useRuntimeConfig()
const route = useRoute()
const routeHackathonId = computed(() => (route.params.hackathonId as string) ?? '')
const { data: hackathon } = useGeeksHackingPortalApiEndpointsParticipantsHackathonGetEndpoint({ path: computed(() => ({ hackathonIdOrShortCode: routeHackathonId.value })) })

useHead({
  titleTemplate: title => (title ? `${title} - GeeksHacking Portal` : 'GeeksHacking Portal'),
})

// Check if user is authenticated
const { data: user, isLoading, isSuccess } = useGeeksHackingPortalApiEndpointsAuthWhoAmIEndpoint({
  query: {
    retry: false,
    staleTime: 0,
    gcTime: 0,
  },
})

const loginUrl = computed(() =>
  githubLoginUrl(config.public.api, route.fullPath.replace('/registration', '/registration/form')),
)

// Only redirect to form if query succeeded and we have user data
watchEffect(() => {
  if (isSuccess.value && user.value && hackathon.value) {
    navigateTo({ path: `/${hackathon.value.shortCode}/registration/form`, query: route.query }, { replace: true })
  }
})
</script>

<template>
  <!-- Show loading while checking auth or if authenticated (redirecting) -->
  <Empty
    v-if="isLoading || user"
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
        Checking your session…
      </EmptyDescription>
    </EmptyHeader>
  </Empty>

  <!-- signed out: sign up first, then the form -->
  <AuthFrame v-else>
    <div class="flex flex-col items-start gap-3">
      <GLabelStrip
        as="p"
        label="Registration"
      />
      <h1 class="font-display text-[32px] leading-tight font-bold">
        {{ hackathon?.name ? `Register for ${hackathon.name}` : 'Register to participate' }}
      </h1>
      <p class="text-gh-muted">
        Sign up with your GitHub account, then fill in a short registration form.
      </p>
    </div>

    <RegistrationAboutEvent
      :name="hackathon?.name"
      :description="hackathon?.description"
      :collapsed-height="200"
    />

    <Alert
      variant="attention"
    >
      <Icon name="material-symbols:warning-rounded" aria-hidden="true" />
      <AlertTitle>You'll join the waiting list</AlertTitle>
      <AlertDescription>We've had a large number of registrations, so every new registration goes on a waiting list. We'll let you know as soon as a slot opens.</AlertDescription>
    </Alert>

    <Button
      as-child
      size="lg"
      class="w-full"
    >
      <NuxtLink :to="loginUrl" external>
        <Icon name="fa6-brands:github" aria-hidden="true" />
        Sign up with GitHub
      </NuxtLink>
    </Button>
    <Button
      as-child
      variant="ghost"
      class="self-center"
    >
      <NuxtLink to="/">
        Exit registration
      </NuxtLink>
    </Button>
  </AuthFrame>
</template>
