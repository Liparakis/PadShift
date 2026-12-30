# Releasing

Every push to `main` runs all unit tests on GitHub.

To publish: on GitHub, open **Actions > Publish a version > Run workflow**, and pick who gets it.

| Choice | Example | Who gets it |
|---|---|---|
| beta | 0.1.0, then 0.1.1-beta.1, 0.1.1-beta.2 | Everyone with **Updates** on **Beta** |
| release | 0.1.1 | Everyone with **Updates** on **Release** or **Beta** |

- The version number is worked out from the tags (`build/version.ps1`). The step, patch, minor, or major, counts from the last release. A release takes over the number of the betas before it.
- **A release deletes all betas before it**, with their tags, once it is online. Later betas and older releases stay.
- `release.ps1` builds the same files on this computer, in `release/`, without publishing them.

## Updates in the app

- Off until the user picks **Release** or **Beta** in Settings. Off never goes online.
- PadShift looks at the releases on GitHub 20 seconds after it starts and then every 6 hours, but not while a full-screen game is in front. It sends nothing about the user. GitHub sees the IP address, as with every download.
- **Settings > Updates** also has **Check now**, which works during a game too, and **Install and restart**, which fetches the newest version first if needed.
- The new version is put in place after PadShift has closed, never while it is used. The size and hash are checked first.
- It never goes back to an older version. Who changes from Beta to Release stays on the beta until the next release.
- Profiles are in `%APPDATA%\PadShift` and are not touched.
- .NET 10 is not in the package, since that more than halves it. Where it is missing, the installer and every update ask first, and then get it from Microsoft. Installing .NET needs the internet and administrator rights once. Who declines keeps the version they have.
- Apart from that, the installer (`Setup.exe`) needs no administrator rights. [Velopack](https://velopack.io) (MIT) does the installing and updating.

## For Steam

Built on 2026-12-30. Its programs start without .NET on the computer, but the window was not opened and Steam was not involved.

`release.ps1 -Steam` makes `release/steam`, a plain folder for a Steam depot: 212 MB with .NET and the voice program inside, so nothing is installed beside it. That copy never looks for updates, since Steam brings them. The speech model is still a download of its own, only for who wants voice. Nothing has been uploaded to Steam.

- In Steamworks, opt PadShift out of Steam Input. Otherwise Steam puts its own controller in front of the real one while PadShift is open.
- Both editions use the same folder for profiles, so changing from one to the other keeps them. Only one of them runs at a time.

## Limits

- The repository must be public. Otherwise the app cannot see its releases.
- Nothing is signed yet, so Windows warns about an unknown publisher when the installer runs. Whoever can publish on this repository can update every PadShift with updates on.
- The package ID `PadShift` must never change, or installed copies stop updating. It was `StylonEnterprises.PadShift` up to beta 4. Those copies still update, but keep their old folder name until PadShift is installed again.
