import type { VariantProps } from "class-variance-authority"
import { cva } from "class-variance-authority"

export { default as Alert } from "./Alert.vue"
export { default as AlertDescription } from "./AlertDescription.vue"
export { default as AlertTitle } from "./AlertTitle.vue"

/**
 * Alert: an inline message with a thick left edge. Put an <Icon> first for the icon column.
 * destructive announces itself (role=alert); the others are polite (role=status).
 */
export const alertVariants = cva(
  "relative grid w-full grid-cols-[0_1fr] items-start gap-y-0.5 rounded-gh border-(length:--gh-border-width) border-l-6 px-4 py-3.5 font-body text-sm leading-normal tracking-(--gh-tracking) text-gh-text has-[>.iconify]:grid-cols-[20px_1fr] has-[>.iconify]:gap-x-3 [&>.iconify]:mt-px [&>.iconify]:size-5",
  {
    variants: {
      variant: {
        default: "border-gh-line bg-gh-surface [&>.iconify]:text-gh-text",
        success: "border-gh-ok bg-gh-ok-soft [&>.iconify]:text-gh-ok",
        destructive: "border-gh-err bg-gh-err-soft [&>.iconify]:text-gh-err",
        attention: "border-gh-highlight-edge bg-gh-highlight [&>.iconify]:text-gh-highlight-ink",
      },
    },
    defaultVariants: {
      variant: "default",
    },
  },
)

export type AlertVariants = VariantProps<typeof alertVariants>
