# 11. A separate web application for the chat page

- **Status:** Accepted
- **Date:** 2026-12-23

## Context

The assistant only had an HTTP API. People need a page where they log in, ask a question and open the sources. The page shows text of a language model, which can be wrong and which can contain anything, also text that came from a document.

An answer can take almost a minute on a machine without a GPU, so the page must show that it is working on it.

## Decision

- The page is a separate application, `DutchGovRag.Web`. It has no reference to the other projects and only uses the HTTP API, with the access token of the user. So the rules for access and limits stay in one place, and the page cannot go around them.
- It is made with Blazor, rendered on the server. There is no WebSocket and no JavaScript of our own. The page first shows that the assistant is working, and the answer follows in the same response.
- Users log in with OpenID Connect (authorization code flow with PKCE). The tokens are in an encrypted cookie that scripts cannot read. An access token is valid for five minutes; [Duende.AccessTokenManagement](https://github.com/DuendeSoftware/foss) (Apache 2.0) renews it.
- Text of the model is shown as text, never as HTML or Markdown. Only a reference to a source of the API becomes a link. A content security policy blocks other scripts, in case this ever goes wrong.
- The page says that you are talking to an AI, that it can be wrong, and which model wrote the answer.

## Why not something else?

- **React or another JavaScript framework** is a common choice for a chat page, but it adds a second language and build. The login would still need a part on the server, or the tokens would be in the browser, where a script can steal them.
- **Interactive Blazor** makes it easier to show the answer word by word, but keeps a connection and memory on the server for every user. Answers are only shown after the citation check ([ADR 4](0004-only-answers-with-valid-citations.md)), so there is nothing to show word by word.
- **Pages in the API project** would save an application, but then the API needs cookies next to tokens, and the page could skip the API.
- **Our own code to renew tokens** saves a package, but it is security code that is easy to get wrong.

## Consequences

- There is one more application to run and to deploy.
- The user looks at the same message until the whole answer is ready.
- A question that is sent after the session has ended is lost: the user gets a page with a link to log in again.
- The automated tests do not run JavaScript. What the browser does with a redirect was checked by hand in Chromium.
- Every question stands on its own. A real conversation needs a place to store it and a way to rewrite follow-up questions, and a choice about how long to keep them.
- The tokens make the cookie large: it is split into three parts. With many groups per user it can become too large, and then the tokens must be stored on the server.
- The keys that encrypt the cookie are kept on the machine. With more than one instance, or in a container, step 4 of the roadmap must store them somewhere shared.
- The local accounts have the simple password `demo`. That is acceptable because this Keycloak only listens on the developer's machine; the password is not in the realm file.
- The page has no telemetry yet, so a trace starts at the API.
