<script setup lang="ts">
import type { GeeksHackingPortalApiEndpointsOrganizersHackathonResourcesStatisticsParticipantBreakdownItem } from '@geekshacking/portal-sdk'

/** People who redeemed resources: count, which ones, first/latest, and each redemption on demand. */
defineProps<{
  people: GeeksHackingPortalApiEndpointsOrganizersHackathonResourcesStatisticsParticipantBreakdownItem[]
  multiResource: boolean
}>()

const when = (value: string | null | undefined) => (value ? formatOrganizerDateTime(value) : '–')

const CELL = 'border-t border-gh-line-soft px-3 py-2 text-left align-top'
const NUM = 'border-t border-gh-line-soft px-3 py-2 text-right align-top tabular-nums'
const HEAD = 'border-t-0 text-xs font-semibold tracking-gh-caps text-gh-muted uppercase'
</script>

<template>
  <div class="overflow-x-auto rounded-gh border-gh border-gh-line-soft">
    <table class="w-full min-w-xl border-collapse text-sm">
      <thead>
        <tr>
          <th scope="col" :class="[CELL, HEAD]">
            Name
          </th>
          <th
            scope="col"
            :class="[NUM, HEAD]"
          >
            Redeemed
          </th>
          <th
            v-if="multiResource"
            scope="col"
            :class="[CELL, HEAD]"
          >
            Resources
          </th>
          <th scope="col" :class="[CELL, HEAD]">
            Latest
          </th>
          <th scope="col" :class="[CELL, HEAD]">
            Every redemption
          </th>
        </tr>
      </thead>
      <tbody>
        <tr
          v-for="person in people"
          :key="person.participantId ?? person.userId"
        >
          <th scope="row" class="font-semibold" :class="[CELL]">
            {{ person.userName || 'Unknown' }}
          </th>
          <td :class="NUM">
            {{ (person.redemptionCount ?? 0).toLocaleString() }}
          </td>
          <td v-if="multiResource" :class="CELL">
            {{ [...new Set((person.redemptions ?? []).map(r => r.resourceName))].join(', ') }}
          </td>
          <td :class="CELL">
            {{ when(person.lastRedeemedAt) }}
          </td>
          <td :class="CELL">
            <details>
              <summary class="w-fit cursor-pointer focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-gh-focus">
                {{ (person.redemptions ?? []).length === 1 ? '1 time' : `${(person.redemptions ?? []).length} times` }}
              </summary>
              <ol class="mt-1.5 mb-0 pl-[18px] text-gh-muted">
                <li
                  v-for="r in person.redemptions"
                  :key="r.redemptionId"
                >
                  <template v-if="multiResource">
                    {{ r.resourceName }} ·
                  </template>{{ when(r.timestamp) }}
                </li>
              </ol>
            </details>
          </td>
        </tr>
      </tbody>
    </table>
  </div>
</template>
