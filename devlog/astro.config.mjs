// @ts-check
import { defineConfig } from 'astro/config';

// Served from GitHub Pages at https://badsadcode.github.io/Monolith/
// Every internal link must go through import.meta.env.BASE_URL (see src/lib/url.js).
export default defineConfig({
  site: 'https://badsadcode.github.io',
  base: '/Monolith',
  trailingSlash: 'ignore',
});
