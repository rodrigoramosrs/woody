# Releasing Woody (internal)

Release-engineering details intentionally kept out of `README.md` (which is
packed into the NuGet package and shown on nuget.org).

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
