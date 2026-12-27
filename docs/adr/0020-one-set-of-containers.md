# 20. One set of containers for any host

- **Status:** Accepted
- **Date:** 2026-12-26

## Context

Sovereign also means that you can host the assistant yourself, and move it when you want to. Until now it only ran on the machine of a developer, with Aspire and the .NET SDK. The database was only created, and laws could only be imported, in Development.

## Decision

- **A `compose.yaml` that anyone can read** starts everything on one host with Docker. A `Dockerfile` builds the two applications, so the host does not need .NET.
- **The host only chooses what is in `.env`:** two addresses, a model and the passwords. There are no default passwords; the set does not start without them.
- **Only open standards and open source inside:** PostgreSQL, OpenID Connect, Ollama and containers. No part needs a specific cloud.
- **HTTPS is for the reverse proxy of the host.** The ports are only open on the host itself.
- **Laws can be imported everywhere.** The role `law-importer` protects it. A law is always for everyone and comes from the public source, so two imports at the same time do no harm. Internal documents stay limited to Development, because there an older import can win from a stricter one ([ADR 10](0010-access-per-document-in-the-query.md)).
- **The API updates the database when it starts,** also outside Development. Instances that start together wait for each other ([ADR 14](0014-entity-framework-core-for-storage.md)).
- **A test moves it.** One machine imports the laws and makes a back-up, another one restores it, and search must find the same five articles for every question. It runs on GitHub when the set changes.
- **Keycloak runs in production mode without a volume.** Its whole configuration is the realm file and `.env`, so there is nothing to back up or move.

## Why not something else?

- **Let Aspire write the Compose file.** Then the services are described once. But the result is generated: harder to read, and changing it means knowing Aspire. The set also differs from development on purpose: no development settings, no dashboard, and other rules for the addresses and passwords.
- **Kubernetes** can use many hosts and replace containers without a pause. That is far more to learn and to maintain than one assistant needs.
- **A cloud service for containers** takes away work, but each cloud has its own, so moving becomes harder.
- **A reverse proxy in the set** would give HTTPS without extra work. But most hosts have one already, and two of them cannot use the same port.
- **Migrations as a separate step** let the API run with fewer rights in the database. That is better for a large organisation, and one more step to forget for everyone else.

## Consequences

- Services and settings are in two places, `AppHost.cs` and `compose.yaml`. No test compares them, so a change can be forgotten in one of the two.
- The database user of the applications may also change the tables.
- Users have to log in again when the containers are replaced, because the login server and the keys of the cookie are in there.
- Keycloak stores its data in a file in the container. Keycloak does not recommend that for production; it is fine for the demo users, and an organisation connects its own login service.
- Another processor rounds differently, so the embedding of a question is not exactly the same there. Measured between two kinds: distances change by at most 0.00014, which can only swap articles that are almost as close. So the move test does not compare the order of the articles, nor the text of the answers.
- There is one instance of everything, so an update means a short pause.
