import type { VariantProps } from "class-variance-authority"
import { cva } from "class-variance-authority"

export { default as Badge } from "./Badge.vue"

/**
 * Badge: a short status or count. Status is green / red only; "pending" is solid yellow with a
 * dark edge. `secondary` is the quiet neutral one and the default.
 */
export const badgeVariants = cva(
  "inline-flex max-w-full shrink-0 items-center gap-1 overflow-hidden rounded-gh-pill border-(length:--gh-border-width) align-middle font-body font-semibold leading-tight tracking-(--gh-tracking) whitespace-nowrap [&_.iconify]:size-[1.1em] [&_.iconify]:shrink-0 gh-focus-visible",
  {
    variants: {
      variant: {
        "secondary": "border-gh-line-soft bg-gh-sunken text-gh-text",
        "default": "border-gh-text bg-gh-text text-gh-bg",
        "outline": "border-gh-line bg-transparent text-gh-text",
        "success": "border-gh-ok bg-gh-ok-soft text-gh-ok",
        "success-solid": "border-gh-ok bg-gh-ok text-(--gh-on-ok)",
        "success-outline": "border-gh-ok bg-transparent text-gh-ok",
        "destructive": "border-gh-err bg-gh-err-soft text-gh-err",
        "destructive-solid": "border-gh-err bg-gh-err text-(--gh-on-err)",
        "destructive-outline": "border-gh-err bg-transparent text-gh-err",
        "pending": "border-gh-on-accent bg-primary text-primary-foreground",
      },
      size: {
        sm: "px-2 py-px text-xs",
        default: "px-2.5 py-[3px] text-[13px]",
      },
    },
    defaultVariants: {
      variant: "secondary",
      size: "default",
    },
  },
)
export type BadgeVariants = VariantProps<typeof badgeVariants>
