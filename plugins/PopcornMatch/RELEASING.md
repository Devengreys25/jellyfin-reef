# Releasing a new version

1. Merge the changes into `main`. The **CI** workflow builds every push and checks the web scripts.
2. Add a section for the new version at the top of `CHANGELOG.md`, for example `## 1.1.0`.
3. On GitHub: **Releases → Draft a new release**, create a tag such as `v1.1.0` (or `v1.1.0.0`) on `main`,
   paste the changelog section as the description and press **Publish release**.
4. The **Release** workflow then:
   - builds the plugin with the version from the tag,
   - attaches `popcorn-match_<version>.zip` (plugin, `meta.json`, icon) to the release,
   - adds the version to `manifest.json` on `main`.

   Jellyfin servers that added the repository pick up the update at their next daily check or restart (or at once
   with *Dashboard → Scheduled Tasks → Update Plugins*).

Versions have four parts (`1.1.0.0`), as Jellyfin expects; a three-part tag gets `.0` added. Each release must be
higher than the previous one.

`scripts/package.py` holds the plugin's name, description and `targetAbi` (the lowest Jellyfin version it runs on)
used for `meta.json` and `manifest.json`. Change `targetAbi` and the `Jellyfin.Controller` / `Jellyfin.Model`
versions in the `.csproj` together when moving to a new major Jellyfin version.

If `main` is protected, allow GitHub Actions to push to it, or the manifest update will fail.

## Documentation site

The page at <https://devengreys25.github.io/popcorn-match/> is `docs/index.html`, published by GitHub Pages
(Settings → Pages → Deploy from a branch → `main`, folder `/docs`). Screenshots are in `docs/img`, one per language
(`-en.jpg`, `-it.jpg`).
