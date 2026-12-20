export default {
  async fetch(request, env) {
    const url = new globalThis.URL(request.url)
    if (url.pathname === '/api' || url.pathname.startsWith('/api/')) {
      const target = new globalThis.URL(url.pathname + url.search, 'https://pulse-api-pmwe.onrender.com')
      return globalThis.fetch(new globalThis.Request(target, request))
    }
    return env.ASSETS.fetch(request)
  },
}
