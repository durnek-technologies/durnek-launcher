# Commercial licence

Durnek Launcher is dual-licensed by Durnek Technologies LLC:

1. **GNU AGPL-3.0** — the full text is in [LICENSE](LICENSE). Anyone may use, change and share
   the launcher under those terms. Among other things, the AGPL asks you to offer the source code
   of your modified launcher to the people who use it. Designing and exporting on
   launcher.mydurnek.com is free; free exports come under this licence and show a small
   "Powered by Durnek" badge.
2. **Commercial licence** — for people who bought the **Designer + Launcher Export ($49, one-time)**
   at [launcher.mydurnek.com](https://launcher.mydurnek.com). It removes the badge.

## What the commercial licence covers

In plain words: the purchase lets you use, change and ship the Durnek launcher and patcher with
your own games or software — including closed-source commercial products — **without the AGPL-3.0
obligations** (you don't have to publish your changes to the launcher).

You may not resell or relicense the launcher or patcher on their own (as a standalone launcher
product or toolkit). The licence stays valid unless the payment is refunded or reversed.

The exact wording is in section 4 of the website terms:
<https://launcher.mydurnek.com/terms>. If this file and the terms ever differ, the terms apply.

## How the launcher knows

Your export from the website includes `durnek-license.json` with `"tier": "free"` or
`"tier": "commercial"`. Put it in the launcher's `config` folder. On start the launcher asks
`https://launcher.mydurnek.com/api/license/verify` whether the file is genuine and still valid.
A confirmed commercial licence hides the "Powered by Durnek" badge and is trusted offline for
30 days (configurable). The tier is part of the signed file, so editing it invalidates the file.
After buying, export again to get your commercial file.

The check is informational: the launcher **never stops working** because of it, and it sends only
the contents of `durnek-license.json` (no device or usage data). You can turn it off with
`"license": { "verify": false }` in `config/launcher.json`.

## Questions

billing@mydurnek.com — Durnek Technologies LLC
