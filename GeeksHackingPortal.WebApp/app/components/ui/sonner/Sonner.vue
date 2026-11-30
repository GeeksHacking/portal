<script lang="ts" setup>
import type { ToasterProps } from "vue-sonner"
import { buttonVariants } from "@/components/ui/button"
import { cn } from "@/lib/utils"
import { Toaster as Sonner } from "vue-sonner"
import "vue-sonner/style.css"

/**
 * Toasts: short, temporary messages. Call `toast()` / `toast.success()` / `toast.error()` /
 * `toast.warning()` from vue-sonner; this is mounted once in app.vue.
 * Same card as an Alert: raised surface, offset shadow, a thick left edge in the status colour.
 * Don't put the only copy of important information in a toast: it goes away.
 */
const props = withDefaults(defineProps<ToasterProps>(), {
  position: "bottom-right",
  closeButton: true,
  visibleToasts: 4,
})
</script>

<template>
  <Sonner
    :class="cn('toaster group', props.class)"
    v-bind="props"
    :toast-options="{
      unstyled: true,
      ...props.toastOptions,
      classes: {
        toast: 'gh-overlay flex w-full items-start gap-3 rounded-gh border-l-6 py-3 pr-3 pl-3.5 text-sm leading-[1.45]',
        icon: 'mt-px size-5 shrink-0 [&_.iconify]:size-5',
        content: 'flex min-w-0 flex-1 flex-col gap-0.5',
        title: 'font-bold',
        description: 'text-gh-muted',
        actionButton: cn(buttonVariants({ variant: 'secondary', size: 'sm' }), 'mt-0.5 self-start'),
        closeButton: cn(buttonVariants({ variant: 'ghost', size: 'icon-sm' }), 'static order-last -my-1 -mr-1 translate-none border-0 bg-transparent'),
        default: 'border-l-gh-line [&_[data-icon]]:text-gh-text',
        info: 'border-l-gh-line [&_[data-icon]]:text-gh-text',
        success: 'border-l-gh-ok [&_[data-icon]]:text-gh-ok',
        error: 'border-l-gh-err [&_[data-icon]]:text-gh-err',
        warning: 'border-l-gh-highlight-edge [&_[data-icon]]:text-gh-highlight-ink',
        ...props.toastOptions?.classes,
      },
    }"
  >
    <template #success-icon>
      <Icon name="material-symbols:check-circle-rounded" />
    </template>
    <template #info-icon>
      <Icon name="material-symbols:info-rounded" />
    </template>
    <template #warning-icon>
      <Icon name="material-symbols:warning-rounded" />
    </template>
    <template #error-icon>
      <Icon name="material-symbols:error-rounded" />
    </template>
    <template #loading-icon>
      <Icon name="material-symbols:progress-activity" class="animate-spin" />
    </template>
    <template #close-icon>
      <Icon name="material-symbols:close-rounded" />
    </template>
  </Sonner>
</template>
