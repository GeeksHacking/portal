/** One tab in a <TabsList v-for>: its label, the v-model value it selects, and an optional icon. */
export interface TabItem {
  label: string
  value: string
  icon?: string
  disabled?: boolean
}
