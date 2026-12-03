import type { ClassValue } from 'clsx'
import { clsx } from 'clsx'
import { extendTailwindMerge } from 'tailwind-merge'

/**
 * tailwind-merge with the gh theme names from assets/css/tokens.css. Without them it guesses:
 * `text-gh-sm` would count as a text colour (and be dropped next to `text-gh-muted`), and
 * `border-gh-b` as a border colour. Keep these lists in step with the @theme / @utility names.
 */
const twMerge = extendTailwindMerge({
  extend: {
    theme: {
      text: ['gh-sm', 'gh-md', 'gh-h3', 'gh-h2', 'gh-stat', 'gh-h1', 'gh-display', 'gh-numeral'],
      tracking: ['gh', 'gh-caps', 'gh-label'],
      radius: ['gh', 'gh-sm', 'gh-lg', 'gh-pill'],
      shadow: ['gh-sm', 'gh-md', 'gh-lg'],
      animate: ['gh-pulse'],
      ease: ['gh'],
    },
    classGroups: {
      'border-w': ['border-gh'],
      'border-w-x': ['border-gh-x'],
      'border-w-y': ['border-gh-y'],
      'border-w-t': ['border-gh-t'],
      'border-w-r': ['border-gh-r'],
      'border-w-b': ['border-gh-b'],
      'border-w-l': ['border-gh-l'],
    },
  },
})

export function cn(...inputs: ClassValue[]) {
  return twMerge(clsx(inputs))
}
