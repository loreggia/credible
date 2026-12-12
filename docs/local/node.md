# Node.js

See [Local development](./) for signing in and the project's `credible.json`.

## npm scripts

Wrap the scripts that need the secrets with `run`:

```json
{
  "scripts": {
    "dev": "credible run -- vite",
    "start:local": "credible run -- node --watch server.js",
    "test:integration": "credible run -- vitest run --config vitest.integration.config.ts"
  }
}
```

`npm run dev` then starts Vite with the variables of `credible.json`'s `env`, and the app reads them from
`process.env`. The scripts work the same with pnpm, Yarn and Bun, and on Windows, where `run` finds `.cmd` files like
the shell does. Every developer needs the CLI on the `PATH`, see [Installation](../cli/installation).

::: danger Don't send secrets to the browser
Frontend tools put variables with a public prefix into the JavaScript they serve, e.g. `VITE_` for Vite and
`NEXT_PUBLIC_` for Next.js. Never give a secret such a name: read it on the server side (an API route, the dev server's
proxy) instead.
:::

## `.env` files

Tools that read a `.env` file work with `export`:

```sh
credible export --out .env
```

`--out` writes `NAME='value'` lines, readable only by you on Linux and macOS. Node.js reads them with
`node --env-file=.env server.js`, or with the [`dotenv`](https://www.npmjs.com/package/dotenv) package.

Add `.env` to `.gitignore`, and run the command again when a secret changes:

```sh
echo .env >> .gitignore
```

Node.js and `dotenv` read single-quoted values as they are, including `$`, `"` and `\`.

::: warning Values with `$` in Vite
Vite expands `$NAME` and `${NAME}` in `.env` values (with `dotenv-expand`), even in single quotes, so a value that
contains `$` changes. Use `run` for such values.
:::

::: warning Values with single quotes or line breaks
A value with `'` or a line break can't be single-quoted, so it's written as `NAME="value"`, escaped with backslashes
(`\n`, `\"`, `\\`). Node.js and `dotenv` only turn `\n` back into a line break, so such a value changes if it also has
`"` or `\`. Use `run` for such values: it passes them on as they are.
:::
