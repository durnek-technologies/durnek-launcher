# Publishing this repository to GitHub

The repository is ready locally on branch `main`. Nothing has been pushed yet.

1. Create the organisation **durnek-technologies** on GitHub, then an **empty** repository named
   **durnek-launcher** in it (no README, licence or .gitignore — they are already here).
2. From this folder, run:

```powershell
git remote add origin https://github.com/durnek-technologies/durnek-launcher.git
```

```powershell
git push -u origin main
```

3. On GitHub, recommended settings:
   - Settings → Code security → enable **Private vulnerability reporting** (SECURITY.md points to it).
   - Settings → Branches → protect `main` and require the **CI** check.
   - About → add the website `https://launcher.mydurnek.com` and topics such as
     `game-launcher`, `patcher`, `wpf`, `dotnet`.

If you choose a different organisation or repository name, also update `RepositoryUrl` in
`Directory.Build.props` and the clone URL in `README.md`.
