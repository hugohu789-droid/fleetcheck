// PreToolUse hook (Bash): before a command that opens a pull request (`gh pr create`), runs the
// back-end and front-end tests; if either fails, the command is blocked (exit 2) and the end of the
// failing output is sent back (CLAUDE.md, How to work, step 5). Integration tests need Docker running.
import { spawnSync } from 'node:child_process'
import { readFileSync } from 'node:fs'
import path from 'node:path'

const input = JSON.parse(readFileSync(0, 'utf8'))
const command = input.tool_input?.command ?? ''
if (!/\bgh\s+pr\s+create\b/.test(command)) process.exit(0)

const root = process.env.CLAUDE_PROJECT_DIR ?? process.cwd()
// One quoted command line through the shell, so npm and dotnet resolve on Windows too.
const run = (cmd, args, cwd) =>
  spawnSync([cmd, ...args.map((a) => `"${a}"`)].join(' '), {
    cwd,
    encoding: 'utf8',
    shell: true,
    maxBuffer: 64 * 1024 * 1024,
  })
const tail = (r) => `${r.stdout ?? ''}${r.stderr ?? ''}`.split('\n').slice(-40).join('\n')

const back = run('dotnet', ['test', 'backend/FleetCheck.sln'], root)
if (back.status !== 0) {
  process.stderr.write(`Back-end tests failed; the pull request was not opened.\n${tail(back)}`)
  process.exit(2)
}
const front = run('npm', ['run', 'test'], path.join(root, 'frontend'))
if (front.status !== 0) {
  process.stderr.write(`Front-end tests failed; the pull request was not opened.\n${tail(front)}`)
  process.exit(2)
}
