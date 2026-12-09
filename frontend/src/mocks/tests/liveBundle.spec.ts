// @vitest-environment node
import { mkdtempSync, readdirSync, readFileSync, rmSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { join } from 'node:path'

import { build } from 'vite'
import { afterAll, beforeAll, describe, expect, it } from 'vitest'

import { mockDemoPassword, mockSuperAdmin } from '@/mocks/auth'

// SPEC 6.3: the mock-only Super Admin exists only in mock mode and is never in the live build. This builds the
// live site as the Dockerfile does (a normal production build) and reads every file it writes.
let outDir = ''
let files: { name: string; text: string }[] = []

function listFiles(dir: string): string[] {
  return readdirSync(dir, { withFileTypes: true }).flatMap((entry) =>
    entry.isDirectory() ? listFiles(join(dir, entry.name)) : [join(dir, entry.name)],
  )
}

beforeAll(async () => {
  outDir = mkdtempSync(join(tmpdir(), 'fleetcheck-live-build-'))
  await build({
    mode: 'production',
    logLevel: 'silent',
    build: { outDir, emptyOutDir: true },
  })
  files = listFiles(outDir).map((name) => ({ name, text: readFileSync(name, 'latin1') }))
}, 120_000)

afterAll(() => {
  if (outDir) {
    rmSync(outDir, { recursive: true, force: true })
  }
})

const containing = (needle: string) =>
  files.filter((f) => f.text.includes(needle)).map((f) => f.name)

describe('the live build (SPEC 6.3)', () => {
  it('builds the app', () => {
    expect(files.some((f) => f.name.endsWith('index.html'))).toBe(true)
    expect(files.some((f) => f.name.endsWith('.js'))).toBe(true)
  })

  it('does not contain the mock password or the mock-only Super Admin', () => {
    expect(containing(mockDemoPassword)).toEqual([])
    expect(containing(mockSuperAdmin.email)).toEqual([])
  })

  it('does not contain the mock auth handlers', () => {
    // Every mock access token starts with this; only src/mocks/auth.ts writes it.
    expect(containing('mock-access-token:')).toEqual([])
  })
})
