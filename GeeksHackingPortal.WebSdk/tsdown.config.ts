import { defineConfig } from 'tsdown'

export default defineConfig(({ watch }) => ({
  name: '@geekshacking/portal-sdk',
  entry: [
    './src/index.ts',
    './src/hooks.ts',
    './src/zod.ts',
    './src/testing.ts',
    './src/testing/handlers.ts',
    './src/testing/mocks.ts',
    './src/client/index.ts'
  ],
  root: './src',
  platform: 'neutral',
  target: 'es2022',
  format: ['esm'],
  dts: true,
  // Watch mode (`pnpm dev`, the Aspire `sdk` resource) must never delete dist:
  // the WebApp dev server resolves @geekshacking/portal-sdk/* from it, and Vite
  // keeps a failed import until restarted, which shows up as a blank page.
  // With clean off, rebuilds overwrite files in place.
  // The postinstall build mustn't clean either: Aspire's `sdk` resource runs `pnpm install`,
  // and that build can still be running when the WebApp's nuxt dev starts.
  // Explicit one-off builds (`codegen`) still clean.
  clean: !watch && process.env.npm_lifecycle_event !== 'postinstall',
  unbundle: true,
  treeshake: {
    moduleSideEffects: false,
  },
  checks: {
    pluginTimings: false,
  },
  report: false,
}))
