export default {
  async fetch(request, env) {
    const url = new URL(request.url)
    if (url.pathname === '/api' || url.pathname.startsWith('/api/')) {
      const target = new URL(url.pathname + url.search, 'https://pulse-api-pmwe.onrender.com')
      return fetch(new Request(target, request))
    }
    return env.ASSETS.fetch(request)
  },
}
