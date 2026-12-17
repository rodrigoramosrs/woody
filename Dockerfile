# Release builder image: .NET SDK + NativeAOT toolchain + Authenticode signer.
# The build itself runs at container start (see CMD) so the signing
# certificate can be mounted at runtime and is never baked into the image:
#   docker build -t woody-release .
#   docker run --rm -v "$PWD/artifacts:/src/artifacts" \
#     -v /path/to/signing.pfx:/run/secrets/signing.pfx:ro \
#     -e SIGNING_PFX=/run/secrets/signing.pfx -e CSC_KEY_PASSWORD=... woody-release
FROM mcr.microsoft.com/dotnet/sdk:10.0
RUN apt-get update && apt-get install -y clang zlib1g-dev osslsigncode && rm -rf /var/lib/apt/lists/*
WORKDIR /src
COPY . .
CMD ["bash", "scripts/build-release.sh"]
