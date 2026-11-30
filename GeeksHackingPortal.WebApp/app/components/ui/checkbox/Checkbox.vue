<script setup lang="ts">
import type { CheckboxRootEmits, CheckboxRootProps } from "reka-ui"
import type { HTMLAttributes } from "vue"
import { reactiveOmit } from "@vueuse/core"
import { cn } from "@/lib/utils"
import { CheckboxIndicator, CheckboxRoot, useForwardPropsEmits } from "reka-ui"

const props = defineProps<CheckboxRootProps & { class?: HTMLAttributes["class"] }>()
const emits = defineEmits<CheckboxRootEmits>()

const delegatedProps = reactiveOmit(props, "class")

const forwarded = useForwardPropsEmits(delegatedProps, emits)
</script>

<template>
  <CheckboxRoot
    v-slot="slotProps"
    data-slot="checkbox"
    v-bind="forwarded"
    :class="
      cn('peer grid size-5 shrink-0 cursor-pointer place-items-center rounded-gh-sm border-(length:--gh-border-width) border-gh-line bg-gh-surface text-gh-on-accent transition-colors duration-(--gh-dur-fast) gh-focus-visible hover:not-disabled:data-[state=unchecked]:bg-gh-sunken data-[state=checked]:bg-primary data-[state=checked]:border-gh-on-accent data-[state=indeterminate]:bg-primary data-[state=indeterminate]:border-gh-on-accent aria-invalid:border-gh-err aria-invalid:shadow-[0_0_0_1px_var(--gh-err)] disabled:cursor-not-allowed disabled:bg-gh-sunken disabled:border-(--gh-line-disabled) disabled:text-gh-disabled disabled:transition-none',
         props.class)"
  >
    <CheckboxIndicator
      data-slot="checkbox-indicator"
      class="grid place-content-center text-current transition-none"
    >
      <slot v-bind="slotProps">
        <Icon
          :name="slotProps.state === 'indeterminate' ? 'material-symbols:remove-rounded' : 'material-symbols:check-rounded'"
          class="size-3.5"
        />
      </slot>
    </CheckboxIndicator>
  </CheckboxRoot>
</template>
