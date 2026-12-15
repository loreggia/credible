# Exit codes

Errors are written to stderr, and the exit code tells a pipeline what went wrong:

| Code | Meaning                                                                              |
| ---- | ------------------------------------------------------------------------------------ |
| 0    | Success                                                                              |
| 1    | Unknown error                                                                        |
| 2    | Invalid arguments                                                                    |
| 10   | Could not connect to the server (unreachable, TLS error, timeout)                    |
| 11   | Authentication failed (wrong client ID or key, expired login, or the token rejected) |
| 12   | Permission denied (no access to the folder, or not for the environment)              |
| 13   | The server rejected or failed the request                                            |
| 20   | File not found (the input file of `transform` or `pull`)                             |
| 21   | The transform failed                                                                 |
| 22   | Transform not found                                                                  |
| 30   | Secret not found (or it has no value for the environment)                            |
| 31   | Folder not found (or not readable)                                                   |
| 32   | The secret's value is revoked                                                        |
| 33   | The secret's value has expired (with `--fail-on-expired`)                            |
| 40   | `update --check`: a newer version of the CLI is available                            |
| 41   | The update failed (no release for the platform, wrong checksum, no write access)     |
| 127  | The command of `run` could not be started (otherwise `run` exits with its exit code) |
