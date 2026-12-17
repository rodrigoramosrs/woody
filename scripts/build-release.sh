#!/usr/bin/env bash
# Build release artifacts for all platforms, sign PE binaries when a
# signing certificate is supplied, pack the NuGet package and write checksums.
# Intended to run inside mcr.microsoft.com/dotnet/sdk:10.0 (local Docker or CI).
# Env: SIGNING_PFX (path inside the container), CSC_KEY_PASSWORD.
set -euo pipefail
cd "$(dirname "$0")/.."
export DOTNET_CLI_TELEMETRY_OPTOUT=1
command -v clang >/dev/null 2>&1 || { apt-get update && apt-get install -y clang zlib1g-dev; }
command -v osslsigncode >/dev/null 2>&1 || { apt-get update && apt-get install -y osslsigncode; }
VERSION=$(grep -oPm1 '(?<=<Version>)[^<]+' src/Woody/Woody.csproj)
OUT="artifacts/v$VERSION"
mkdir -p "$OUT/nuget"
echo "== linux-x64 NativeAOT (CLI + MCP, version $VERSION) =="
dotnet publish src/Woody.Cli/Woody.Cli.csproj -c Release -r linux-x64 --self-contained true -p:PublishAot=true -o "$OUT/linux-x64"
dotnet publish src/Woody.Mcp/Woody.Mcp.csproj -c Release -r linux-x64 --self-contained true -p:PublishAot=true -o "$OUT/linux-x64"
publish_trimmed() {
  local rid="$1"
  echo "== $rid trimmed self-contained (CLI + MCP) =="
  dotnet publish src/Woody.Cli/Woody.Cli.csproj -c Release -r "$rid" --self-contained true -p:PublishAot=false -p:PublishTrimmed=true -o "$OUT/$rid"
  dotnet publish src/Woody.Mcp/Woody.Mcp.csproj -c Release -r "$rid" --self-contained true -p:PublishAot=false -p:PublishTrimmed=true -o "$OUT/$rid"
}
for rid in linux-arm64 win-x64 win-arm64 osx-x64 osx-arm64; do
  publish_trimmed "$rid"
done
sign_file() {
  local target="$1"
  if [ -n "${SIGNING_PFX:-}" ] && [ -f "$target" ]; then
    echo "== Signing $target =="
    osslsigncode sign -pkcs12 "$SIGNING_PFX" -pass "${CSC_KEY_PASSWORD:-}" -n "Woody" -h sha256 -in "$target" -out "$target.signed"
    mv "$target.signed" "$target"
  fi
}
sign_file "$OUT/win-x64/Woody.Cli.exe"
sign_file "$OUT/win-x64/Woody.Mcp.exe"
sign_file "$OUT/win-arm64/Woody.Cli.exe"
sign_file "$OUT/win-arm64/Woody.Mcp.exe"
for rid in win-x64 win-arm64; do
  sign_file "$OUT/$rid/Woody.dll"
  sign_file "$OUT/$rid/Woody.Cli.dll"
  sign_file "$OUT/$rid/Woody.Mcp.dll"
done
echo "== Build + sign library, pack NuGet =="
dotnet build src/Woody/Woody.csproj -c Release
sign_file "src/Woody/bin/Release/net10.0/Woody.dll"
dotnet pack src/Woody/Woody.csproj -c Release --no-build -o "$OUT/nuget"
echo "== Tarballs per RID =="
for rid in linux-x64 linux-arm64 win-x64 win-arm64 osx-x64 osx-arm64; do
  tar -czf "$OUT/woody-v$VERSION-$rid.tar.gz" -C "$OUT/$rid" .
done
echo "== SHA256SUMS =="
(
  cd "$OUT"
  : > SHA256SUMS.txt
  for f in woody-v$VERSION-linux-x64.tar.gz woody-v$VERSION-linux-arm64.tar.gz woody-v$VERSION-win-x64.tar.gz woody-v$VERSION-win-arm64.tar.gz woody-v$VERSION-osx-x64.tar.gz woody-v$VERSION-osx-arm64.tar.gz win-x64/Woody.Cli.exe win-x64/Woody.Mcp.exe win-arm64/Woody.Cli.exe win-arm64/Woody.Mcp.exe linux-x64/Woody.Cli linux-x64/Woody.Mcp nuget/*.nupkg; do
    if [ -f "$f" ]; then sha256sum "$f" >> SHA256SUMS.txt; fi
  done
  cat SHA256SUMS.txt
)
echo "RELEASE_BUILD_OK version=$VERSION"
