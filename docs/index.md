---
layout: home

hero:
  name: Credible
  text: Secrets for your pipelines
  tagline: A self-hosted secret manager with an admin UI, and a CLI that hands the secrets to CI/CD jobs and to your local development.
  image:
    src: /icon.svg
    alt: Credible
  actions:
    - theme: brand
      text: Get started
      link: /guide/getting-started
    - theme: alt
      text: GitHub
      link: https://github.com/loreggia/credible

features:
  - title: Folders and permissions
    details: Secret values and files in folders, with read and write permissions per user, user group and pipeline client, limited to environments where needed.
  - title: Built for pipelines
    details: Clients sign in with a key pair, not a shared secret. One CLI call fetches every secret a job needs, as environment variables, a .env file or the CI system's masked variables.
    link: /ci-cd/
    linkText: Pipeline guides
  - title: Local development too
    details: Developers sign in with the browser and run their app with the project's secrets, from a credible.json committed next to the code.
    link: /local/
    linkText: Local development guides
  - title: Encrypted
    details: Secrets are encrypted at rest with a key you configure, and travel encrypted between the CLI or the UI and the server, even behind a proxy that terminates TLS.
---

::: warning
Credible is in early development and not ready for production use yet. Don't use it for secrets that matter: it hasn't
had a security review, and until version 1.0 a new version can change the API, the CLI, the configuration and the
database without a migration path.
:::
