import type { VariantProps } from "class-variance-authority"
import { cva } from "class-variance-authority"

export { default as Button } from "./Button.vue"

/**
 * Button (direction A "Offset").
 * - default      yellow fill, dark outline, offset shadow. One per group.
 * - secondary    surface fill, outline, offset shadow. (`outline` is the same look.)
 * - ghost        no outline or shadow; tints on hover and never moves.
 * - destructive  outlined red, for destructive actions.
 * Motion only means "you can click this": disabled buttons are flat and grey, and
 * aria-disabled (used while loading) keeps the colours but stops moving.
 * Icon-only buttons need an aria-label.
 */
export const buttonVariants = cva(
  "inline-flex items-center justify-center gap-2 shrink-0 whitespace-nowrap rounded-gh border-(length:--gh-border-width) font-body font-semibold leading-tight tracking-(--gh-tracking) no-underline cursor-pointer select-none gh-focus-visible focus-visible:outline-offset-3 aria-disabled:cursor-progress disabled:cursor-not-allowed disabled:bg-gh-sunken disabled:text-gh-disabled disabled:border-(--gh-line-disabled) [&_.iconify]:size-[1.15em] [&_.iconify]:shrink-0 [&_svg]:size-[1.15em] [&_svg]:shrink-0",
  {
    variants: {
      variant: {
        default: "gh-press bg-primary text-primary-foreground border-gh-on-accent",
        secondary: "gh-press bg-gh-surface text-gh-text border-gh-line",
        outline: "gh-press bg-gh-surface text-gh-text border-gh-line",
        destructive: "gh-press bg-gh-surface text-gh-err border-gh-err",
        ghost: "bg-transparent border-transparent text-gh-text transition-colors duration-(--gh-dur-fast) hover:not-disabled:bg-(--gh-ghost-hover) disabled:bg-transparent disabled:border-transparent",
        link: "border-transparent text-gh-text underline-offset-4 hover:underline",
      },
      size: {
        "xs": "px-2 py-1 text-xs",
        "sm": "px-3 py-1.5 text-[13px]",
        "default": "px-[18px] py-2.5 text-[15px]",
        "lg": "px-[22px] py-3.5 text-[17px]",
        "icon-xs": "p-1 text-xs",
        "icon-sm": "p-1.5 text-[13px]",
        "icon": "p-2.5 text-[15px]",
        "icon-lg": "p-3.5 text-[17px]",
      },
    },
    defaultVariants: {
      variant: "default",
      size: "default",
    },
  },
)
export type ButtonVariants = VariantProps<typeof buttonVariants>
