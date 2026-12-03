<script setup lang="ts">
const route = useRoute()
const standaloneWorkshopId = computed(() => route.params.standaloneWorkshopId as string | undefined)

watch(
  standaloneWorkshopId,
  (value) => {
    if (value)
      navigateTo(`/dash/standalone/${value}/participants`)
  },
  { immediate: true },
)
</script>

<template>
  <Empty
    role="status"
    aria-live="polite"
  >
    <EmptyHeader>
      <Spinner class="size-6" aria-hidden="true" />
      <EmptyDescription class="font-semibold">
        Opening the workshop…
      </EmptyDescription>
    </EmptyHeader>
  </Empty>
</template>
