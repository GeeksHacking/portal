<script setup lang="ts">
import { toast } from 'vue-sonner'
import QRCode from 'qrcode'

/**
 * A registered participant's workshop check-in code: a button that opens the QR code in a
 * dialog. The code carries the workshop, user and registration ids, which the organisers'
 * scanner reads. Button styling comes from the props (header button vs. full-width primary).
 */
const props = withDefaults(defineProps<{
  workshopId: string
  userId: string
  registrationId?: string | null
  workshopTitle?: string | null
  label?: string
  variant?: 'default' | 'secondary'
  size?: 'sm' | 'default' | 'lg'
  block?: boolean
}>(), {
  label: 'My QR code',
  variant: 'secondary',
  size: 'sm',
})

const open = ref(false)
const dataUrl = ref('')

async function show() {
  if (!props.userId || !import.meta.client)
    return
  try {
    dataUrl.value = await QRCode.toDataURL(JSON.stringify({
      kind: 'standalone-workshop-check-in',
      workshopId: props.workshopId,
      userId: props.userId,
      registrationId: props.registrationId ?? '',
    }), {
      width: 320,
      margin: 2,
      color: { dark: '#000000', light: '#FFFFFF' },
    })
    open.value = true
  }
  catch (error) {
    console.error('Failed to generate participant QR code', error)
    toast.error('Couldn\'t show your QR code', { description: 'Try again in a moment.', duration: 8000 })
  }
}
</script>

<template>
  <Button
    :variant="variant"
    :size="size"
    :disabled="!userId"
    @click="show"
    :class="{ 'w-full': block }"
  >
    <Icon name="material-symbols:qr-code-2-rounded" aria-hidden="true" />
    {{ label }}
  </Button>
  <Dialog v-model:open="open">
    <DialogContent class="max-w-[420px]">
      <DialogHeader>
        <DialogTitle>Your QR code</DialogTitle>
        <DialogDescription>Show this to an organiser when they check you in.</DialogDescription>
      </DialogHeader>
      <div class="flex flex-col items-center gap-3">
        <img
          v-if="dataUrl"
          :src="dataUrl"
          alt="Your workshop check-in QR code"
          class="h-auto w-full max-w-[280px] rounded-gh border-[1.5px] border-gh-line bg-white"
        >
        <p
          v-if="workshopTitle"
          class="gh-small text-gh-muted"
        >
          {{ workshopTitle }}
        </p>
      </div>
    </DialogContent>
  </Dialog>
</template>
