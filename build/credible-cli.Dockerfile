# The CLI image loreggia/credible-cli, built by the docker-cli job of .github/workflows/release.yml from the native AOT
# binaries of its cli-binaries job: the build context holds <arch>/credible for each platform (amd64, arm64).
#
#   docker buildx build <context> -f build/credible-cli.Dockerfile --platform linux/amd64,linux/arm64
#
# The Debian-based runtime-deps image has the glibc the binaries are built for, the CA certificates and ICU, and a shell
# for CI systems that run their scripts in the job's image.
FROM mcr.microsoft.com/dotnet/runtime-deps:11.0

ARG TARGETARCH
COPY --chmod=755 ${TARGETARCH}/credible /usr/local/bin/credible

# The CLI doesn't show its update hint in the image, and `credible update` notes that pulling a newer tag is the way
ENV CREDIBLE_CLI_CONTAINER=true

# The non-root user of the .NET images (UID 1654)
USER $APP_UID
WORKDIR /work

ENTRYPOINT ["credible"]
