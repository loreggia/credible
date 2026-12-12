# Docker and Kubernetes

The CLI image [`loreggia/credible-cli`](../cli/installation#docker) (amd64 and arm64) reads secrets in any container
platform: as a one-off container, inside your own image, or as a Kubernetes init container. See [Pipelines](./) for
creating the client.

The image's entrypoint is `credible`, its working directory `/work`, and it runs as the user `app` (UID 1654). Pin a
version tag instead of `latest`.

## Docker

Pass the server and the client's credentials as environment variables:

```sh
docker run --rm \
  -e Credible__Server__Url=https://credible.example.com \
  -e Credible__Authentication__ClientId=my-pipeline \
  -e Credible__Authentication__ClientKey="$(cat client-key.pem)" \
  loreggia/credible-cli:latest secret get --secret Apps/Web/DbPassword
```

To write files, e.g. with `pull` and the project's `credible.json`, mount the directory at `/work`; the user `app`
needs to be able to write to it:

```sh
docker run --rm -v "$PWD:/work" \
  -e Credible__Server__Url=https://credible.example.com \
  -e Credible__Authentication__ClientId=my-pipeline \
  -e Credible__Authentication__ClientKey="$(cat client-key.pem)" \
  loreggia/credible-cli:latest pull
```

## In your own image

Copy the CLI into an image based on a glibc distribution (e.g. Debian or Ubuntu, not Alpine) and start the app with
[`run`](../cli/manifest#run), so it reads its secrets when the container starts, without storing them in the image:

```dockerfile
FROM mcr.microsoft.com/dotnet/aspnet:11.0
COPY --from=loreggia/credible-cli:latest /usr/local/bin/credible /usr/local/bin/credible
COPY ./publish /app
COPY credible.json /app/
WORKDIR /app
ENTRYPOINT ["credible", "run", "--", "dotnet", "MyApp.dll"]
```

The container then needs the client's credentials (and `CREDIBLE_ENVIRONMENT`) as environment variables. `run` passes
SIGTERM and SIGINT on to the app, waits for it to stop and exits with its exit code. The app has to run as a user that can read `credible.json`, and the
image needs the CA certificates to reach the server.

## Kubernetes

An init container reads the secrets before the app starts and writes them to a volume that only the pod sees. Keep the
client's credentials in a Kubernetes secret:

```sh
kubectl create secret generic credible-client \
  --from-literal=client-id=my-pipeline \
  --from-file=client-key=client-key.pem
```

```yaml
apiVersion: apps/v1
kind: Deployment
metadata:
  name: web
spec:
  replicas: 1
  selector:
    matchLabels:
      app: web
  template:
    metadata:
      labels:
        app: web
    spec:
      volumes:
        - name: secrets
          emptyDir:
            medium: Memory
      initContainers:
        - name: credible
          image: loreggia/credible-cli:latest
          command:
            - sh
            - -c
            - credible export --format shell --env DB_PASSWORD=Apps/Web/DbPassword > /secrets/env.sh
          env:
            - name: Credible__Server__Url
              value: https://credible.example.com
            - name: CREDIBLE_ENVIRONMENT
              value: production
            - name: Credible__Authentication__ClientId
              valueFrom:
                secretKeyRef: { name: credible-client, key: client-id }
            - name: Credible__Authentication__ClientKey
              valueFrom:
                secretKeyRef: { name: credible-client, key: client-key }
          volumeMounts:
            - name: secrets
              mountPath: /secrets
      containers:
        - name: web
          image: registry.example.com/web:1.0
          command: ["sh", "-c", ". /secrets/env.sh && exec ./web"]
          volumeMounts:
            - name: secrets
              mountPath: /secrets
              readOnly: true
```

- `export --format shell` writes `export NAME='value'` statements, which the app's shell reads before starting it.
  The file is written by the shell's redirection, so it's readable by the app's user too (`--out` would make it
  readable only by the user `app`).
- The `Memory` medium keeps the values in memory instead of on the node's disk, and the volume is deleted with the pod.
- The init container fails the pod's start if a secret can't be read, so the app never starts without its secrets.
- To write file secrets instead, mount a `ConfigMap` with a `credible.json` whose `files` have absolute paths on the
  shared volume (e.g. `/secrets/app.pfx`), and run `credible pull --manifest <its path>`.

The values are read when the pod starts: a changed secret reaches the app with the next rollout, e.g.
`kubectl rollout restart deployment/web`.
