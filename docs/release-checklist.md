# Release checklist

Work through this list on each release candidate. Treat screenshots, simulated IPC and a real Discord profile as separate checks.

## Source and permissions

- [ ] Review the Git index and the source archive. Exclude binaries, logs, local paths, credentials, Steam profiles, game configurations and recordings.
- [ ] Keep the MIT license with the project code. Document the owners and sources of external artwork separately.
- [ ] Verify the public Discord application ID and any asset changes.
- [ ] Check relative links, screenshots, setup instructions and English and Russian readmes.

## Windows build

- [ ] Build from an exported tree on Windows, including a fresh asset restore and a second offline build.
- [ ] Run the full test suite with synthetic fixtures. Confirm no live Discord session or personal game config is used.
- [ ] Inspect both languages, the system default, long labels, icons, settings and game previews.
- [ ] Check startup disabled, enable, disable, minimize and exit. Check that the loopback listener stops.
- [ ] Confirm the file version and SHA-256 of the single release executable.

## Manual verification and publication

- [ ] When authorized, verify live matches and the card from a second Discord account.
- [ ] Review the staged changes and approve the remote, visibility and release scope before publishing.
- [ ] After publication, check Windows CI and the published artifact hash.
