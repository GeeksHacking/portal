/* eslint-disable node/prefer-global/process */
import { createRequire } from 'node:module'
import tailwindcss from '@tailwindcss/vite'
import * as vueCompiler from 'vue/compiler-sfc'

// shadcn/vue components declare props with types imported from reka-ui. Vue's SFC compiler
// resolves those through TypeScript's JS API, which TypeScript 7 doesn't ship yet, so hand it
// TypeScript 5 for that job only (the project itself still builds and checks with 7).
vueCompiler.registerTS(() => createRequire(import.meta.url)('typescript-5'))

// https://nuxt.com/docs/api/configuration/nuxt-config
export default defineNuxtConfig({
  modules: ['@nuxt/hints', '@nuxt/fonts', '@nuxt/icon', '@nuxt/image', '@nuxt/scripts', '@nuxt/test-utils', '@nuxtjs/color-mode', '@vite-pwa/nuxt', 'shadcn-nuxt'],

  ssr: false,

  // Icon's runtime CSS (width/height 1em) is unlayered by default, which beats every Tailwind
  // utility, so `size-*` on an <Icon> did nothing. In the base layer, utilities win.
  icon: {
    cssLayer: 'base',
  },

  // allows auto-import for constants
  imports: {
    dirs: ['composables/constants'],
  },
  devtools: { enabled: true },

  $production: {
    scripts: {
      registry: {
        clarity: {
          id: 'v9hg1hk686',
        },
      },
    },
  },

  css: ['~/assets/css/main.css'],

  vite: {
    plugins: [tailwindcss()],
    vue: {
      compiler: vueCompiler,
    },
    // Pre-bundle these when nuxt dev starts. Otherwise Vite discovers them the first time a
    // page uses one, re-bundles, and reloads the page (a few seconds of blank page in dev).
    // Keep in sync when adding a package that only some pages import.
    optimizeDeps: {
      include: [
        // shadcn/vue components (components/ui)
        'reka-ui',
        'reka-ui/date',
        '@internationalized/date',
        '@vueuse/core',
        'class-variance-authority',
        'clsx',
        'tailwind-merge',
        'vue-sonner',
        // used by only some pages
        '@tanstack/vue-query',
        'qrcode',
        'xlsx',
        '@tiptap/vue-3',
        '@tiptap/starter-kit',
        '@tiptap/markdown',
        '@tiptap/extension-placeholder',
        '@comark/vue',
        '@comark/vue/plugins/breaks',
        '@comark/vue/plugins/html',
        '@comark/vue/plugins/security',
      ],
    },
  },

  // shadcn/vue primitives live in app/components/ui and are used unprefixed (<Button>, <Dialog>…)
  shadcn: {
    prefix: '',
    componentDir: '@/components/ui',
  },

  // Redesign fonts (see app/assets/css/tokens.css). Libre Franklin stands in for Franklin Gothic.
  fonts: {
    families: [
      { name: 'Libre Franklin', weights: ['500 800'] },
      { name: 'Open Sans', weights: ['300 700'] },
      { name: 'JetBrains Mono', weights: ['500 700'] },
    ],
  },

  colorMode: {
    // Light / Dark / System is chosen in the sidebar (GThemeSwitch); System follows the device
    preference: 'system',
    fallback: 'light',
    classSuffix: '',
  },

  runtimeConfig: {
    public: {
      api: process.env.services__api__http__0 || process.env.SERVICES__API_HTTP_0 || 'https://portal-api.geekshacking.com',
    },
  },

  nitro: {
    cloudflare: {
      wrangler: {
        keep_vars: true,
        observability: {
          logs: {
            enabled: true,
            head_sampling_rate: 1,
            invocation_logs: true,
          },
        },
      },
    },
  },

  eslint: {
    config: {
      stylistic: true,
    },
  },
  
  pwa: {
    registerType: 'autoUpdate',
    manifest: {
      name: 'GeeksHacking Portal',
      short_name: 'GeeksHacking',
      description: 'Portal for GeeksHacking stuff',
      theme_color: '#ffffff',
      icons: [
        {
          src: 'pwa-192x192.png',
          sizes: '192x192',
          type: 'image/png'
        },
        {
          src: 'pwa-512x512.png',
          sizes: '512x512',
          type: 'image/png'
        }
      ]
    }
  }
})
