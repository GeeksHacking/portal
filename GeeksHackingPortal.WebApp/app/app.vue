<script setup lang="ts">
import { toast } from 'vue-sonner'

const { $pwa } = useNuxtApp()

onMounted(() => {
  if ($pwa?.offlineReady)
    toast.success('Ready to work offline')
})
</script>

<template>
  <NuxtPwaManifest />
  <NuxtLayout>
    <NuxtRouteAnnouncer />
    <NuxtPage />
    <div
      v-show="$pwa?.needRefresh"
      class="fixed right-4 bottom-4 z-50 w-[calc(100vw-2rem)] max-w-md"
    >
      <Alert variant="attention" class="shadow-gh-md">
        <Icon name="material-symbols:refresh-rounded" aria-hidden="true" />
        <AlertTitle>Update available</AlertTitle>
        <AlertDescription>New content is ready. Reload to update the app.</AlertDescription>
        <div class="col-start-2 mt-2.5 flex flex-wrap gap-2">
          <Button
            size="sm"
            @click="$pwa?.updateServiceWorker()"
          >
            <Icon name="material-symbols:refresh-rounded" aria-hidden="true" />
            Reload
          </Button>
        </div>
      </Alert>
    </div>
  </NuxtLayout>
  <Toaster />
</template>
