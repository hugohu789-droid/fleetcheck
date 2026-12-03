import type { components } from './schema'

/**
 * A DTO type from the API contract. The contract (src/shared/api/schema.d.ts) is generated from
 * backend/openapi.json with `npm run api:types`; never write a DTO type by hand (CLAUDE.md).
 */
export type ApiSchema<Name extends keyof components['schemas']> = components['schemas'][Name]
