---
name: application-security
description: "Design or review SmartFashionInventory defensive controls for first-admin setup, identity, scoped authorization, uploads, secrets, and audit."
---

# Application security

Start with [SECURITY](../../../docs/SECURITY.md) and the current identity/authorization implementation. Define the actor, resource, operation and location for the changed path. Verify authorization in the API/service for each command, query and hub subscription, including record-level scope. Separate authentication, role defaults and explicit delegation.

## First main manager

- Reuse the trusted server console/bootstrap path. Keep initial setup outside public employee registration and constrain it to an authorized local operator. If a first-run UI is explicitly authorized, route the authority decision through the same protected server mechanism. A client alone cannot claim the instance.
- Atomically enforce exactly one initial manager and singleton authority with database constraints and transactional state. Reject concurrent duplicates and repeats. Keep transfer/recovery separate from bootstrap, limited and audited. Consume any authorized bootstrap proof once, with bounded validity and without logging it.
- For an authorized change, assert unauthorized, repeated, concurrent and rollback outcomes with synthetic accounts and isolated PostgreSQL. Preserve current authority, role delegation and session invalidation behavior.

## Review changed boundaries

Review password hashing, session revocation and token/log handling, TLS trust, server-only secrets, input and authorization scope, parameterized SQL and bounded pagination/rate limits. Keep audit facts useful without secrets or sensitive payloads. For uploads validate bounded size, file type/content and names, enforce owner/location access, and store outside executable paths. Verify dependency provenance, least privilege and backup encryption and restore permissions. Use [OWASP ASVS](https://asvs.owasp.org/) as a defensive checklist for the affected controls.
