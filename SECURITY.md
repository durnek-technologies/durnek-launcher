# Security policy

## Reporting a vulnerability

Please do **not** open a public issue. Instead use GitHub's private vulnerability reporting
(Security tab → "Report a vulnerability") on this repository, or e-mail billing@mydurnek.com with
"SECURITY" in the subject.

Include what you found, how to reproduce it, and the version or commit. We aim to reply within
a few days and will credit you in the changelog unless you prefer otherwise.

## Scope

Especially interesting:

- Ways to make the launcher install or run files that do not match a (signed) manifest.
- Path traversal: writing, deleting or running anything outside the install folder.
- Extension actions escaping their allowed folders or running shell commands.
- Self-update replacing the launcher with an unverified file.

## How the launcher protects users

- Every file and chunk is checked against its SHA-256 before use; nothing unverified is moved into place.
- Optional ECDSA P-256 manifest signatures (`manifestPublicKey`).
- Manifest paths are validated and confined to the install folder; `.durnek/` and protected paths are never written.
- Older releases from the same source are refused (no downgrade).
- Extensions are re-validated before each run with an allow-list of actions and folders.
- The licence check only sends the contents of `durnek-license.json` and never blocks the launcher.

## Keys

Never commit `private-key.pem`. If a signing key leaks, generate a new one, ship a launcher with the
new public key, and stop signing with the old one.
