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

`--out` writes `NAME="value"` lines, readable only by you on Linux and macOS. Node.js reads them with
`node --env-file=.env server.js`, or with the [`dotenv`](https://www.npmjs.com/package/dotenv) package.

Add `.env` to `.gitignore`, and run the command again when a secret changes:

```sh
echo .env >> .gitignore
```

::: warning Values with quotes, backslashes or `$`
The values are escaped with backslashes (`\n`, `\"`, `\\`). Node.js and `dotenv` only turn `\n` back into a line
break, so a value with `"` or `\` changes, and Vite (with `dotenv-expand`) also expands `$` in values. Use `run` for
such values: it passes them on as they are.
:::
