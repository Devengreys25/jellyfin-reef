# Releasing a new version

1. Merge the changes into `main`. The **Build** workflow compiles every push; the zip it makes is under
   *Actions → the run → Artifacts*, to try a change before releasing it.
2. Add a section for the new version at the top of `CHANGELOG.md`. The Build run also renders sample emails with
   made-up titles (*Artifacts → email-samples*), to check the layout: open them in a browser at phone width.
3. On GitHub: **Releases → Draft a new release**, create a tag such as `v2.1.0.0` (or `v2.1.0`), paste the changelog
   section as the description and press **Publish release**.
4. The **Release** workflow then:
   - builds the plugin with the version from the tag,
   - attaches `whats-next_<version>.zip` to the release,
   - adds the version to `manifest.json` on `main`.

   Jellyfin servers that added the repository pick up the update at their next daily check or restart (or at once
   with *Dashboard → Scheduled Tasks → Update Plugins*).

Versions have four parts (`2.1.0.0`), as Jellyfin expects. Each release must be higher than the previous one.

`meta.json` holds the plugin's name, description and `targetAbi` (the lowest Jellyfin version it runs on).
Change `targetAbi` and the `Jellyfin.Controller` / `Jellyfin.Model` versions in the `.csproj` together when moving to
a new major Jellyfin version.

If `main` is protected, allow GitHub Actions to push to it, or the manifest update will fail.
