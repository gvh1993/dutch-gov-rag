# 9. Login with OpenID Connect, locally with Keycloak

- **Status:** Accepted
- **Date:** 2026-12-23

## Context

Until now everyone who could reach the API could use it. A model call costs time or money, and importing changes the data. Later, search must only return the documents that the user may see, so the API has to know who is asking.

The language model cannot do this. It does not know who the user is, and text in a question or a document can persuade it. Access belongs in code, before the model gets anything to read.

## Decision

- The API accepts access tokens of any OpenID Connect provider. It only uses the standard JWT bearer handler of ASP.NET Core; the address of the provider and the audience are settings. An organisation can connect the login service that it already has.
- Every endpoint needs a token, unless it explicitly allows anonymous requests. Only the health probes do, and since [ADR 13](0013-an-mcp-server-that-only-searches-and-reads.md) the document that tells an AI application where to log in. So a new endpoint is never open by accident.
- Importing also needs the role `law-importer`, from the claim `roles`. It stays limited to Development for now.
- The local environment uses Keycloak, with the hosting integration of Aspire. It is open source (Apache 2.0), and easy to host yourself. Its configuration is one file, [dutch-gov-rag-realm.json](../../src/DutchGovRag.AppHost/keycloak/dutch-gov-rag-realm.json), which is imported again on every start. A test logs in to a real Keycloak with that file.
- The API itself only has a login for tools, such as the evals. The login for people is part of the chat page; see [ADR 11](0011-a-chat-page-on-the-application-layer.md). People can also log in for an AI application; see [ADR 13](0013-an-mcp-server-that-only-searches-and-reads.md).

## Why not something else?

- **OpenIddict** keeps everything in .NET, but it is a framework: we would have to build and maintain the login pages and the management of users ourselves.
- **API keys** are simple, but they do not say who the user is, and they are not a standard that other login services support.
- **Microsoft Entra ID** needs an account with a cloud provider. The API can still use it, because it supports OpenID Connect.
- **The Keycloak package of Aspire for the API** (`Aspire.Keycloak.Authentication`) needs less configuration, but ties the API to Keycloak.

## Consequences

- The Aspire integration is still a preview, so an update can need changes. It only affects the local environment. By default it turns on HTTPS, with a certificate that curl and the evals would have to trust; we turn that off with an experimental method.
- The local environment has another container, which used about 0.8 GB of memory in our test.
- Calling the API by hand takes an extra step: get a token first. The evals have a command for that.
- The secret of the local tools is in the code. That is acceptable because this Keycloak only listens on the developer's machine; the realm file itself has no secret, so another environment must choose its own.
- Keycloak runs in development mode here, with plain HTTP and without a database. Running it on another host needs a production setup.
- The roles are in the claim `roles`. A provider that uses another name needs a mapping.
