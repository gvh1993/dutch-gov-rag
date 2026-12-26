# 11. A chat page that uses the application layer directly

- **Status:** Accepted
- **Date:** 2026-12-23

## Context

The assistant only had an HTTP API. People need a page where they log in, ask a question and open the sources. The page shows text of a language model, which can be wrong and which can contain anything, also text that came from a document.

An answer can take almost a minute on a machine without a GPU, so the page must show that it is working on it.

## Decision

- The page is made with Blazor, rendered on the server. There is no WebSocket and no JavaScript of our own. The page first shows that the assistant is working, and the answer follows in the same response.
- The page calls the handlers of the application layer in its own process, not the HTTP API. So the contract between them is C#, checked by the compiler. The HTTP API is for other systems, such as the evals, and can change without the page.
- `DutchGovRag.Web` and `DutchGovRag.Api` are two hosts on the same layers. They do not know each other, and an architecture test checks that. What both need (telemetry, health probes, and who the user is) is in `DutchGovRag.ServiceDefaults`.
- Rules that protect something are in the inner layers, so both hosts have them: access per document in the search query ([ADR 10](0010-access-per-document-in-the-query.md)), and one answer at a time per user in the answer handler. The limit of 60 requests per minute is only for the API.
- Users log in with OpenID Connect (authorization code flow with PKCE). Their name, id and groups are in an encrypted cookie that scripts cannot read. No access token is kept, because nothing uses it.
- A login is used for one hour, also when the user is active. Then the login server is asked again, which needs no password while the session there lasts.
- Text of the model is shown as text, never as HTML or Markdown. Only a reference to a source of the answer becomes a link. A content security policy blocks other scripts, in case this ever goes wrong.
- The page says that you are talking to an AI, that it can be wrong, and which model wrote the answer.

## Why not something else?

- **A page that calls the HTTP API** was the first version. Every question then goes through an extra HTTP call that can fail and that is hard to debug, the page needs tokens for the API and code to renew them, and the page is tied to the public contract of the API. It is the better choice when another team makes the page, or when it must run on another network than the database.
- **Blazor WebAssembly or a JavaScript framework** runs in the browser, so it always needs an HTTP API, and tokens in the browser or an extra server part for the login.
- **Interactive Blazor on the server** makes it easier to show the answer word by word, but keeps a connection and memory on the server for every user. Answers are only shown after the citation check ([ADR 4](0004-only-answers-with-valid-citations.md)), so there is nothing to show word by word.
- **The page and the API in one process** would need no shared project, and the limit per user would count for both together. But then one application accepts both cookies and tokens, which makes a mistake in the security easier, and the two cannot be deployed or scaled separately.

## Consequences

- There is one more application to run and to deploy. It needs the connection to the database and the models, so it has the same rights there as the API.
- The limit per user is counted in memory. A user can get one answer from the page and one from the API at the same time.
- A user who leaves a group, or whose account is blocked, keeps access on the page for at most one hour. In the API that is five minutes, the lifetime of a token. A shorter time means that a question is lost more often.
- A question that is sent after the login has expired is lost: the user gets a page with a link to log in again.
- The API creates the tables, and importing goes through it. So the local environment starts the API first, although the page does not call it.
- Every question stands on its own. A real conversation needs a place to store it and a way to rewrite follow-up questions, and a choice about how long to keep them.
- The keys that encrypt the cookie are kept on the machine, or in the container. So users log in again when the container is replaced. With more than one instance, we must store them somewhere shared.
- The local accounts have the simple password `demo`. That is acceptable because this Keycloak only listens on the developer's machine; the password is not in the realm file, and the accounts are off unless `DEMO_USERS_ENABLED` is set.
- The automated tests do not run JavaScript. What the browser does with a redirect was checked by hand in Chromium.
