# Python

See [Local development](./) for signing in and the project's `credible.json`.

## `run`

Start the app, or the tool that starts it, with `run`:

```sh
credible run -- python manage.py runserver
credible run -- flask --app app run --debug
credible run -- uvicorn main:app --reload
credible run -- uv run pytest
```

The app reads the values with `os.environ["API_KEY"]`, or through its settings, e.g. Django's `settings.py` or
[pydantic-settings](https://docs.pydantic.dev/latest/concepts/pydantic_settings/), which read environment variables
too.

## `.env` files

For tools that read a `.env` file, e.g. with [python-dotenv](https://pypi.org/project/python-dotenv/) or an IDE's run
configuration, write it with `export`:

```sh
credible export --out .env
```

`--out` writes `NAME='value'` lines, readable only by you on Linux and macOS, which python-dotenv reads as they are. A
value with `'` or a line break is written as `NAME="value"`, escaped with backslashes (`\n`, `\"`, `\\`), which
python-dotenv reads too. Add `.env` to `.gitignore`, and run the command again when a secret changes:

```sh
echo .env >> .gitignore
```

::: warning Values with `${`
python-dotenv expands `${NAME}` in values by default, even in single quotes, so a value that contains `${` changes.
Load the file with `load_dotenv(interpolate=False)` (or `dotenv_values(".env", interpolate=False)`), or use `run`.
:::
