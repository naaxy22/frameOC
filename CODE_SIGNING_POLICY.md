# Code signing policy

**Status: releases are not signed yet.** The project intends to apply to the [SignPath Foundation](https://signpath.org). After approval, signed releases will use: free code signing provided by [SignPath.io](https://signpath.io), certificate by [SignPath Foundation](https://signpath.org).

- Release files are built only by GitHub Actions from this repository (`.github/workflows/release.yml`).
- Only `frameOC.exe` is signed. `PresentMon` is an unmodified Intel tool and is checked by its SHA-256.
- Every release is approved by hand.
- Author, reviewer and approver: the repository owner. Multi-factor authentication is required.
- Privacy: see [PRIVACY.md](PRIVACY.md).
