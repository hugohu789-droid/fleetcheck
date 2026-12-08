/** Where MSW's service worker is served (the `msw/vite` plugin emits it at the site root). */
export const workerScript = '/mockServiceWorker.js'

/**
 * With nothing listed, the live build starts no MSW; this removes the worker an earlier build registered,
 * so it stops answering. Only the MSW worker is removed.
 */
export async function removeMockWorker(container: ServiceWorkerContainer | undefined) {
  if (!container) {
    return
  }
  const registrations = await container.getRegistrations()
  await Promise.all(
    registrations
      .filter((r) => {
        const url = (r.active ?? r.waiting ?? r.installing)?.scriptURL
        return url !== undefined && new URL(url).pathname === workerScript
      })
      .map((r) => r.unregister()),
  )
}
