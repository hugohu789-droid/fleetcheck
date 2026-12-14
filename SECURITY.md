# Security

## Report a problem privately

Please do not open a public issue for a security problem.

Write to hugo.hu.789@gmail.com.

Tell us what you found, where, how to repeat it and what it could lead to. Leave out real personal data.

## What we do

We aim to confirm that we have your report as soon as we can, tell you what we found, and tell you when it is fixed. This is a small project without a bug bounty.

## When you test

- Test your own local copy with made-up data. `docker compose up --build` starts everything.
- On the shared public demo, do not run load tests, automated scans or anything that disturbs other visitors, and do not try to reach another person's data.
- The demo accounts' password is public on purpose. That alone is not a vulnerability.

## Supported versions

Only the newest version on `main` gets fixes.
