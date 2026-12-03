import type { AlertVariants } from '~/components/ui/alert'
import type { BadgeVariants } from '~/components/ui/badge'

/**
 * Status tones used in page data (review states, presence, publish state…), mapped to the
 * Badge / Alert variants that draw them. Keep tones in the data and convert at the template,
 * so a status's meaning doesn't depend on how it's drawn.
 *
 * Status is green / red only; "pending" is solid yellow with a dark edge.
 */
export type Tone = 'neutral' | 'ok' | 'err' | 'pending' | 'attention'
export type BadgeFill = 'soft' | 'solid' | 'outline'

export function badgeVariant(tone: Tone = 'neutral', fill: BadgeFill = 'soft'): NonNullable<BadgeVariants['variant']> {
  if (tone === 'pending' || tone === 'attention')
    return 'pending'
  if (tone === 'ok')
    return fill === 'soft' ? 'success' : `success-${fill}`
  if (tone === 'err')
    return fill === 'soft' ? 'destructive' : `destructive-${fill}`
  return ({ soft: 'secondary', solid: 'default', outline: 'outline' } as const)[fill]
}

export function alertVariant(tone: Tone = 'neutral'): NonNullable<AlertVariants['variant']> {
  return ({ neutral: 'default', ok: 'success', err: 'destructive', pending: 'attention', attention: 'attention' } as const)[tone]
}

/** The icon an Alert of each tone shows when the page doesn't pick one. */
export const alertIcon: Record<Tone, string> = {
  neutral: 'material-symbols:info-rounded',
  ok: 'material-symbols:check-circle-rounded',
  err: 'material-symbols:error-rounded',
  pending: 'material-symbols:warning-rounded',
  attention: 'material-symbols:warning-rounded',
}
