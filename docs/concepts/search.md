# Search

The admin UI searches from the box in the header (Ctrl+K or `/`), which shows the first results as you type, and on its
search page, whose URL can be bookmarked; for users with the permissions it also finds users, user groups, clients and
roles. The CLI searches the same way with [`search`](../cli/commands#search), e.g.
`credible search "is:expiring env:production"` in a scheduled pipeline.

Only the folders, secrets and transforms you (or the client) can read are found. The words of a query have to be in
the name or path, ignoring case; secrets are never found by their value. Operators narrow it down, a leading `-`
negates one, and values with spaces are quoted:

| Operator                                      | Finds                                                                                    |
| --------------------------------------------- | ---------------------------------------------------------------------------------------- |
| `type:folder\|secret\|value\|file\|transform` | That type (also `user`, `group`, `client` and `role` in the UI); several are any of them |
| `in:Apps/Web`                                 | Items in the folder and its subfolders; several are any of them                          |
| `env:production`                              | Secrets with an override in the environment; the status operators then look at it        |
| `is:active\|expiring\|expired\|revoked`       | Secrets by status; `expiring` is within `ExpiryWarningDays`, expired values included     |
| `expires:<14d`, `expires:>2027-01-01`         | Secrets by expiry: `<` or `>` a date (UTC) or a duration from now (`h`, `d`, `w`)        |
| `updated:<30d`                                | Items changed less (`<`) or more (`>`) than 30 days ago, or before or after a date       |
| `by:jane`                                     | Items created or changed by a user or client whose name contains it                      |

An unknown operator or an invalid value is an error (exit code 2 in the CLI).
