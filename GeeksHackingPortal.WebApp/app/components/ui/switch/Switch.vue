<script setup lang="ts">
import type { SwitchRootEmits, SwitchRootProps } from "reka-ui"
import type { HTMLAttributes } from "vue"
import { reactiveOmit } from "@vueuse/core"
import { cn } from "@/lib/utils"
import {
  SwitchRoot,
  SwitchThumb,
  useForwardPropsEmits,
} from "reka-ui"

const props = defineProps<SwitchRootProps & { class?: HTMLAttributes["class"] }>()

const emits = defineEmits<SwitchRootEmits>()

const delegatedProps = reactiveOmit(props, "class")

const forwarded = useForwardPropsEmits(delegatedProps, emits)
</script>

<template>
  <SwitchRoot
    v-slot="slotProps"
    data-slot="switch"
    v-bind="forwarded"
    :class="cn(
      'peer group/switch inline-flex h-6 w-10 shrink-0 cursor-pointer items-center rounded-gh-pill border-(length:--gh-border-width) border-gh-line bg-gh-sunken px-[3px] transition-colors duration-(--gh-dur-fast) gh-focus-visible data-[state=checked]:bg-primary data-[state=checked]:border-gh-on-accent aria-invalid:border-gh-err aria-invalid:shadow-[0_0_0_1px_var(--gh-err)] disabled:cursor-not-allowed disabled:bg-gh-sunken disabled:border-(--gh-line-disabled) disabled:transition-none',
      props.class,
    )"
  >
    <SwitchThumb
      data-slot="switch-thumb"
      class="pointer-events-none block size-4 rounded-full bg-gh-line transition-transform duration-(--gh-dur-fast) data-[state=checked]:translate-x-[15px] data-[state=checked]:bg-gh-on-accent group-disabled/switch:bg-(--gh-line-disabled) group-disabled/switch:data-[state=checked]:bg-gh-disabled group-disabled/switch:transition-none"
    >
      <slot name="thumb" v-bind="slotProps" />
    </SwitchThumb>
  </SwitchRoot>
</template>
