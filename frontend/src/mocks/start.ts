/**
 * Starts, or removes, MSW for this build (SPEC 6.3), before the first API call:
 * - mock mode (`VITE_USE_MOCK`): every call is mocked;
 * - a live build with endpoints on the live mock list (`VITE_LIVE_MOCKS`, set by vite.config.ts from that list): only
 *   those are, and the app mounts even when the worker cannot start;
 * - otherwise nothing is: the worker an earlier build registered is removed.
 *
 * The flags are read here directly (not through shared/config), so the bundler sees constants and drops the MSW
 * imports in builds without it.
 */
export async function startMocks() {
  if (import.meta.env.VITE_USE_MOCK === 'true') {
    const { startMockWorker } = await import('./browser')
    await startMockWorker()
  } else if (import.meta.env.VITE_LIVE_MOCKS === 'true') {
    const { startLiveMocksOrContinue } = await import('./live/start')
    await startLiveMocksOrContinue()
  } else {
    // Not awaited: the MSW worker passes through every request of a page that has not started MSW, as this one has not.
    const { removeMockWorker } = await import('./live/worker')
    void removeMockWorker(navigator.serviceWorker)
  }
}
