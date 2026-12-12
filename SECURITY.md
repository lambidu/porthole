# Security

## Reporting a vulnerability

Please do not open a public issue. Report it privately through
[GitHub's private vulnerability reporting](https://github.com/lambidu/porthole/security/advisories/new),
with the steps to reproduce it and what an attacker could do. You will get an answer within a
week.

## What matters most

Porthole runs commands and calls local services on the PC, and serves pages to a device over
USB. The design keeps the Admin off the forwarded port, refuses other hosts and origins, and
asks the owner to approve any definition that runs a command or a write action. A way around
any of these is a vulnerability; see the Security section of `SPEC.md`.

## Supported versions

Only the latest commit on `main` is supported until the first release.
