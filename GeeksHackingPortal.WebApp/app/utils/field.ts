/**
 * Joins the ids a control should be described by (its hint, its error), skipping the ones that
 * aren't shown. Returns undefined when there are none, so the attribute is left off.
 *   <Input :aria-describedby="describedBy(`${uid}-email-hint`, error && `${uid}-email-error`)" />
 */
export function describedBy(...ids: Array<string | false | null | undefined>): string | undefined {
  const list = ids.filter(Boolean)
  return list.length ? list.join(' ') : undefined
}
