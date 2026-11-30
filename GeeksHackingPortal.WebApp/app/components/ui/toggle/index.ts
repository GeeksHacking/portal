import type { VariantProps } from "class-variance-authority"
import { cva } from "class-variance-authority"

export { default as Toggle } from "./Toggle.vue"

export const toggleVariants = cva(
  "inline-flex cursor-pointer items-center justify-center gap-2 rounded-gh-sm border-(length:--gh-border-width) border-transparent text-sm font-semibold whitespace-nowrap text-gh-text transition-colors duration-(--gh-dur-fast) gh-focus-visible hover:not-disabled:data-[state=off]:bg-(--gh-ghost-hover) data-[state=on]:border-gh-on-accent data-[state=on]:bg-primary data-[state=on]:text-primary-foreground disabled:cursor-not-allowed disabled:text-gh-disabled [&_.iconify]:size-[1.15em] [&_.iconify]:shrink-0",
  {
    variants: {
      variant: {
        default: "bg-transparent",
        outline:
          "border border-input bg-transparent shadow-xs hover:bg-accent hover:text-accent-foreground",
      },
      size: {
        default: "h-9 px-2 min-w-9",
        sm: "h-8 px-1.5 min-w-8",
        lg: "h-10 px-2.5 min-w-10",
      },
    },
    defaultVariants: {
      variant: "default",
      size: "default",
    },
  },
)

export type ToggleVariants = VariantProps<typeof toggleVariants>
