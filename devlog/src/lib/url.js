// Join a site-relative path onto the configured base ("/Monolith").
// Usage: url('images/foo.webp') -> '/Monolith/images/foo.webp'
export function url(path = '') {
  const base = import.meta.env.BASE_URL.replace(/\/$/, '');
  return `${base}/${path.replace(/^\//, '')}`;
}

// All devlog posts, newest first. Posts are Markdown files in src/pages/posts/.
export function getPosts() {
  const modules = import.meta.glob('../pages/posts/*.md', { eager: true });
  return Object.values(modules)
    .map((m) => ({ ...m.frontmatter, href: m.url }))
    .filter((p) => !p.draft)
    .sort((a, b) => b.number - a.number);
}

export function formatDate(iso) {
  return new Date(iso).toLocaleDateString('en-GB', {
    day: 'numeric',
    month: 'long',
    year: 'numeric',
  });
}
