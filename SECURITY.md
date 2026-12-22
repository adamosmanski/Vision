# Security policy

## Supported versions

Only the latest release of Vision gets security fixes. The Windows app and the phone app update themselves, so please make sure you run the newest version before reporting.

## Reporting a vulnerability

Please **do not open a public issue** for security problems.

Report them privately on the [Security advisories](https://github.com/adamosmanski/Vision/security/advisories/new) page of this repository. Describe what you found, how to reproduce it and which versions are affected. You can write in English or Polish.

You will get an answer within a few days. When the problem is confirmed, it is fixed in a new release and the advisory is published after the update is available.

Areas that are especially interesting:

- pairing and the encrypted connection between the phone and the computer,
- the local API (`127.0.0.1`, token protected),
- the update mechanism of the Windows and Android apps,
- importing `.vision` settings files.
