# Transforms

A transform injects secrets into a file, e.g. the connection string into an `appsettings.json` when deploying. It's
defined in the admin UI as a list of steps, and run by the CLI with [`transform`](../cli/commands#transform) or as part
of [`pull`](../cli/manifest).

Transforms are stored in folders, next to the secrets, and use the
[folder permissions](./folders-and-permissions): Read to list and run one, Write to change it. Creating, viewing and
editing them is done in the admin UI.

## Steps

Each step is run by one of these handlers:

| Handler    | Changes                                                                                              |
| ---------- | ---------------------------------------------------------------------------------------------------- |
| `JSON`     | The value at a JSONPath, e.g. `$.ConnectionStrings.Db`                                               |
| `XML`      | The elements, attributes or text nodes selected by an XPath, e.g. `//add[@key='Db']/@value`          |
| `KeyValue` | The value of a key in a `key=value` file such as `.env` or `.properties`; can add the key if missing |
| `Text`     | Text matched literally or by a regular expression                                                    |

Except for `JSON`, which re-serializes the document, the handlers keep the rest of the file as it is. The result is
written with the file's encoding (UTF-8 without BOM if the file has no byte order mark), line endings and trailing
newline.

## Secret placeholders

Secret placeholders `${secret:<folder>/<secret>}`, e.g. `${secret:Apps/Web/ConnectionString}`, are replaced with the
secret values, both in the file and in the values of the transform steps; `${secret:<secret>}` is a secret in the
transform's own folder. Values set by a step are escaped by it (e.g. as a JSON string), values in the file are inserted
as they are. The values are those of the CLI's [environment](./environments).

The client needs Read on the secrets' folders; if a secret can't be read the transform fails and the file is left
unchanged. A revoked secret fails the transform too, unless you pass `--skip-revoked`: its placeholders are then left
as they are and a warning names it. Expired and soon-expiring secrets add a warning; `--fail-on-expired` fails the
transform on an expired one. `--keep-variables` leaves all the placeholders as they are.
