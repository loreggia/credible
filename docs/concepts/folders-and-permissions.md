# Folders and permissions

Credible keeps [secrets](./secrets) and [transforms](./transforms) in a tree of folders, and grants access per folder.
Everything else in the admin UI (users, user groups, clients, environments, the audit log) is granted through roles.

## Folder permissions

A folder's permissions give a user, a user group or a [client](./clients) one of two levels:

- **Read**: list the folder and read its secrets and transforms, and their values.
- **Write**: also create, change and delete them, create subfolders, and change the folder's permissions.

A permission counts for the folder and all its subfolders. Permissions add up: the highest level from the folder's
own permissions, those of its parents and those of the user's groups counts. There's no way to take away in a
subfolder what a parent folder grants.

A permission on a subfolder makes the names of its parent folders visible, not their contents: with Read on
`MyApp/Backend` only, the folder tree (and the CLI's paths) show `MyApp` as its parent, but its secrets, transforms and
other subfolders stay hidden, and the search doesn't find it. In the admin UI such a parent is dimmed and has no
actions.

Creating a root folder needs Write on the Folders area (see [Roles](#roles)); its creator gets Write on it. A subfolder
needs Write on its parent. Moving a folder needs Write on it and where it goes: on the new parent, or on the Folders
area for the top level; moving a secret needs Write on both folders. Administrators have Write on every folder.

### Limited to environments

A folder permission can be limited to [environments](./environments), e.g. so that the client of a staging pipeline
can't read the `production` overrides. Pick the environments next to the permission's level in the folder's
permissions; none selected means all environments.

A limited permission grants its level for the values of its environments, and at most Read for everything else in the
folder: its secrets and transforms, and their default values. So a client limited to `staging` reads the staging
overrides and the default values, and reading with `--environment production` fails with
`This client can't read values for production.` (exit code 12) instead of falling back to the default value. A user
whose Write is limited to `staging` can change the staging overrides, but not the default values, names, or other
environments' overrides, which they don't see.

Limits work for users and groups too; levels from several permissions (parent folders, groups) combine as above, using
the permissions that count for the environment. Deleting an environment deletes the permissions limited to it alone,
after asking.

## Roles

Roles grant Read or Write on the areas of the admin UI: Folders (Write creates root folders), Environments, Clients,
Users, User groups and the audit log. A user has the highest level of their own roles and those of their groups. The
built-in Admin role has Write on everything, including every folder, and can't be changed or deleted; the
**Administrator** switch of a user gives it. A user can only assign roles that grant no more than they have.

The audit log covers every folder: whoever may read it sees the names of all folders, secrets and transforms, also of
those they can't open, but never a secret's value.

::: warning Write on Clients means access to every client's secrets
Whoever can add a key to a client can authenticate as it. See [Clients](./clients#keys).
:::
