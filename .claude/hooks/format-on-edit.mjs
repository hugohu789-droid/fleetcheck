// PostToolUse hook (Edit, Write, MultiEdit): formats and lints the file just edited, so style
// problems are fixed at once rather than at the pre-push check (CLAUDE.md, How to work, step 5).
// Front end: Prettier, then ESLint with --fix; problems ESLint cannot fix are sent back (exit 2).
// Back end: dotnet format's whitespace pass on that one file (fast: no project load); the full
// `dotnet format --verify-no-changes` still runs before every push.
import { spawnSync } from 'node:child_process'
import { readFileSync } from 'node:fs'
import path from 'node:path'

const input = JSON.parse(readFileSync(0, 'utf8'))
const file = input.tool_input?.file_path
if (!file) process.exit(0)

const root = process.env.CLAUDE_PROJECT_DIR ?? process.cwd()
const rel = path.relative(root, path.resolve(file)).split(path.sep).join('/')
if (rel.startsWith('..')) process.exit(0) // outside the repository

// One quoted command line through the shell, so npx and dotnet resolve on Windows too (.cmd
// shims need a shell) without handing Node an argument list to join unescaped.
const run = (cmd, args, cwd) =>
  spawnSync([cmd, ...args.map((a) => `"${a}"`)].join(' '), { cwd, encoding: 'utf8', shell: true })

if (rel.startsWith('frontend/') && !rel.includes('/node_modules/')) {
  const front = path.join(root, 'frontend')
  const inFront = rel.slice('frontend/'.length)
  if (/\.(ts|tsx|js|mjs|cjs|vue|json|css|scss|md|html)$/.test(inFront)) {
    run('npx', ['prettier', '--write', '--ignore-unknown', inFront], front)
  }
  if (/\.(ts|tsx|js|mjs|cjs|vue)$/.test(inFront)) {
    const lint = run('npx', ['eslint', '--fix', inFront], front)
    if (lint.status !== 0) {
      process.stderr.write(`ESLint problems in ${rel}:\n${lint.stdout}${lint.stderr}`)
      process.exit(2)
    }
  }
} else if (rel.startsWith('backend/') && rel.endsWith('.cs')) {
  const fmt = run('dotnet', ['format', 'whitespace', 'backend', '--folder', '--include', rel], root)
  if (fmt.status !== 0) {
    process.stderr.write(`dotnet format could not format ${rel}:\n${fmt.stdout}${fmt.stderr}`)
    process.exit(2)
  }
}
