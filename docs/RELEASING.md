# Releasing Woody (internal)

Release-engineering details intentionally kept out of `README.md` (which is
packed into the NuGet package and shown on nuget.org).

## Automated publishing and releases

`.github/workflows/publish-nuget.yml` is the single publishing entry point. After
NuGet.org and GitHub Packages accept the package, it builds all platform artifacts
and creates or updates `v<Version>` through `softprops/action-gh-release@v2`. It skips
the release build when that release already exists. Manual runs can set
`force_release=true` to rebuild and overwrite assets. Existing tags are never moved;
a version must be bumped in all three projects before publishing again.

## Release builds (Docker + signing)

All platform artifacts are built by `scripts/build-release.sh` inside the
`mcr.microsoft.com/dotnet/sdk:10.0` container (see `Dockerfile`): Linux x64
NativeAOT, trimmed self-contained builds for the other RIDs (CLI + MCP,
including the Playwright driver folder), tarballs per RID, Authenticode
signatures on the Windows binaries and on the library DLL, the NuGet
package, and `SHA256SUMS.txt`. The signing certificate is self-signed
(O=AssistIO, CN=AssistIO, valid 2026-2031); only its public half is
committed (`certs/woody-signing.pem` and `certs/woody-signing.cer`) — the
private key lives solely in the repo's GitHub Actions secrets, never in git:

```
docker build -t woody-release .
docker run --rm -v "$PWD/artifacts:/src/artifacts" \
  -v /path/to/signing.pfx:/run/secrets/signing.pfx:ro \
  -e SIGNING_PFX=/run/secrets/signing.pfx -e CSC_KEY_PASSWORD=<password> woody-release
osslsigncode verify -in artifacts/v<version>/win-x64/Woody.Cli.exe -CAfile certs/woody-signing.pem
```
