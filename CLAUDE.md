# CLAUDE.md

RAG assistant for Dutch laws, in .NET 11. The [README](README.md) explains the goal and the roadmap, and links to the details in `docs`. Keep it short: a reader must understand it in two minutes. This file only holds what you cannot see from the code.

## Commands

```bash
# Build. Code style is part of it: a style warning fails the build.
dotnet build DutchGovRag.slnx

# All tests, without the ones that need the real open data repository. Docker must be running.
dotnet test --solution DutchGovRag.slnx --treenode-filter "/*/*/*/*[Category!=Live]"

# One test class
dotnet test --project tests/DutchGovRag.UnitTests --treenode-filter "/*/*/DocumentChunkerTests/*"

# Tests against the real open data. Run them after changing Infrastructure/Bwb or questions.json.
dotnet test --project tests/DutchGovRag.IntegrationTests --treenode-filter "/*/*/*/*[Category=Live]"

# Tests of the hooks. Run them after changing .claude/hooks or .claude/settings.json.
tests/hooks/test-hooks.sh

# After a change of RagDbContext or its entities: make a migration. Run `dotnet tool restore` once first.
dotnet ef migrations add <Name> --project src/DutchGovRag.Infrastructure --output-dir Persistence/Migrations

# The whole assistant: PostgreSQL, Ollama, Keycloak, the API on http://localhost:5080 and the web pages on http://localhost:5090
dotnet run --project src/DutchGovRag.AppHost
```

- The tests run on Microsoft.Testing.Platform with TUnit. Use `--treenode-filter`, not `--filter`.
- The first start of the AppHost downloads about 5.8 GB of models, and every start needs internet. The tests do not need the models: they use fakes.
- The AppHost keeps its database and models in Docker volumes, so imported laws are still there after a restart.

## Architecture

- Dependencies point inwards: Api and Web → Infrastructure → Application → Domain. `LayerDependencyTests` enforces it. If one fails, move the code; do not relax the test. The reason is in [ADR 22](docs/adr/0022-clean-architecture-with-feature-folders.md).
- `Api` and `Web` are two hosts on the same layers. `Web` calls the handlers directly, not the HTTP API, and they do not know each other ([ADR 11](docs/adr/0011-a-chat-page-on-the-application-layer.md)). What both need goes in `ServiceDefaults`, and a rule that must hold in both goes in `Application`.
- Code is grouped per feature. An endpoint has its own folder (`Api/Features/<Feature>/<UseCase>`) with its request and response, and calls one handler in `Application/Features/<Feature>`.
- A use case is a class in `Application` whose name ends with `Handler`; it is registered by that name. Rules for input that every host needs go in a type of `Domain`, such as `Question`.
- Prefer a rich domain model: a rule belongs in the type that it is about, and that type cannot exist when the rule is broken. `WooRequestProposal` is the example. A limit that only exists because of a model or a database is not a domain rule.
- A handler with more than one outcome returns its own closed result type, such as `ReadMailResult`, and the host translates it. No `null` for "not found", no general `Result<T>`. Exceptions are for what should not happen.
- **Simple and clear comes first.** Someone who reads a piece of code for the first time, or again after a year, must understand it at once. A name says exactly what the thing does, and the thing does nothing else. Write the simplest code that works. Prefer steps that you can read from top to bottom over callbacks, retry loops and clever generic code. A comment says why, not what.
- Add a port to `Application` together with its first use case, not before.
- Use models only through `IEmbeddingGenerator` and `IChatClient`. Ollama types stay in `Infrastructure`, and so does Entity Framework Core ([ADR 14](docs/adr/0014-entity-framework-core-for-storage.md)).
- Package versions go in `Directory.Packages.props`, not in a project file.
- `AppHost.cs` is for development, `compose.yaml` for any other host ([ADR 20](docs/adr/0020-one-set-of-containers.md)). A new setting, service or model goes in both.
- The PostgreSQL image is named in `AppHost.cs`, `compose.yaml` and `RagApiFactory.cs`, the Keycloak image in `AppHost.cs`, `compose.yaml`, `KeycloakServer.cs` and `WebFactory.cs`. Change all of them.

## Rules that must not break

- **No answer without a valid citation.** Citations and links come from the database, never from the model. Show text of the model as text, never as HTML or Markdown ([ADR 4](docs/adr/0004-only-answers-with-valid-citations.md)).
- **No value from a mail that is not in that mail.** Take over the text of the mail, never that of the model, and only propose: recording needs an employee ([ADR 15](docs/adr/0015-only-words-of-the-mail-in-a-proposal.md)). Everything that changes a `WooRequest` goes through its methods, with an `Employee`, and ends up in its log ([ADR 17](docs/adr/0017-an-employee-decides-on-every-request.md)). Only deleting old requests is without an employee, and never touches a request that is not reviewed ([ADR 19](docs/adr/0019-requests-deleted-after-a-fixed-period.md)).
- **Text of someone else is checked for a hidden instruction before the model uses it.** A document at import, a mail before it is read. A person can overrule the check, and an instruction can never keep a Woo request out ([ADR 21](docs/adr/0021-a-check-for-hidden-instructions.md)).
- **One chunk, one citation.** Do not combine articles in a chunk ([ADR 2](docs/adr/0002-one-citation-per-chunk.md)).
- **Public sources only.** Use official open data, and do not work around the bot protection of a website. Never commit personal data; use made-up data for examples and tests, such as `samples/mail`.
- **Free and local by default.** Ask before adding a paid service or anything that needs an account.
- **Every endpoint needs a token**, except the health probes and the MCP login metadata ([ADR 9](docs/adr/0009-login-with-openid-connect.md)). Decide in code what a user may see or do, never in a prompt.
- **A handler that calls the language model for a user** takes a lease of `ModelLimiter` first.
- **Search only what the user may read.** The filter is in the database query (every query for text starts with `ReadableBy`), and a document without groups is for nobody ([ADR 10](docs/adr/0010-access-per-document-in-the-query.md)).
- **Only the role `woo-officer` sees Woo requests:** every page about them has `[Authorize(Roles = Roles.WooOfficer)]`, because the mails contain personal data.
- **MCP tools only search and read** ([ADR 13](docs/adr/0013-an-mcp-server-that-only-searches-and-reads.md)). They call the handlers in `Application`, and who is asking comes from the token, never from an argument. Their descriptions are instructions for a model: change them with care.
- **A refresh never removes the text of a law because the source is unclear.** Only when its manifest says that no version is in force ([ADR 16](docs/adr/0016-laws-refreshed-by-fingerprint.md)).
- **Importing needs the role `law-importer` or `document-importer`.** Importing internal documents stays limited to Development until overlapping imports of one document are solved ([ADR 10](docs/adr/0010-access-per-document-in-the-query.md)).

## Hooks

The hooks in `.claude/hooks` block an edit on `main`, a dangerous git command and text that looks like a secret. They format each `.cs` file after an edit, and send you back while the build, the unit tests or the architecture tests fail.

- When a hook blocks you, do what its message says. Do not work around it.
- They do not run the integration and web tests: run those yourself.
- They need bash, so Git Bash on Windows. Without `dotnet` on the `PATH`, nothing is formatted or built.
- On Windows a running AppHost can lock the files that the build writes. Stop it, or start Claude Code with `SKIP_DOTNET_VERIFY=1`.

## Working on an issue

The owner writes the requirements in an issue and sets the label `ready-for-agent`. `/gh-pickup <number> --unattended` then builds it, up to a draft pull request or a question on the issue. `/gh-refine` first makes a plan together, for work with more choices. The result is checked against the [definition of done](docs/definition-of-done.md).

The skills whose name starts with `gh-` and the agent `gh-reviewer` are copies from [Ai-tools](https://github.com/gvh1993/Ai-tools), and therefore in Dutch. Change them there, not here. An issue can be in Dutch, and so can a question on it. The pull request is in English, as described below.

## Evals

After a change to chunking, embeddings, search, a prompt or a model, run the [evals](docs/evals/README.md) and commit the new reports, so the pull request shows the score before and after. Start with an empty database. Do not change questions, expected points, expected articles, attacks, mails or expected values to improve a score. After a change to the judge, measure the judge as well.

## When to write an ADR

Write one in `docs/adr` when a choice is hard to reverse, or when a reader would ask "why not the obvious alternative?": a new dependency or service, a model, how data is stored or split, or a rule about what the assistant may answer. Bug fixes and refactorings do not need one.

Use the next number and the same sections as the others: Context, Decision, Consequences. Name the downsides too. When a decision changes, update the old ADR or link it to the new one.

## Before a pull request is ready

Do this without being asked, before you ask the owner to look at it. Repeat the steps that apply after a later change.

1. **Read the README again from top to bottom** next to the diff, not only the part you changed. Do the same for the pages in `docs` about how it works, how to use it, the limitations and the evals, for the glossary and the ADRs that the change touches.
2. **Look for missing tests.** Is every new rule tested, also when it should refuse something? Do the commands and files that the README mentions still work? Break the important rules on purpose and check that a test fails.
3. **Look at the design again.** Does every piece of data, such as a column, belong where it is now?
4. **Read the code as if you see it for the first time.** Does every name say what it does, and is every method clear without its comment? If not, make the code simpler; do not add a comment to explain it.
5. **Review the whole diff** with `/code-review`. Fix what is real, and check a database or volume from before the change too.
6. **Say in the pull request** what the review found, what you fixed, and what you left and why.

## Pull requests

### The description

Write the title and the first part for a product owner: someone who knows the goal, but not the code.

- **Title:** the effect in plain words. Not "Take over the fixes of the gh skills from Ai-tools", but "The agent no longer stops when a test rightly passes from the start".
- **Start with these three headings**, together about 150 words at most:
  1. **What was the problem?** What went wrong or was missing, and for whom? Give an example.
  2. **What changes?** What do you notice after the merge? Say what happened before, and what happens now.
  3. **What do you need to do or know?** The decision you ask for, the risk, and what is not tested. If there is nothing, say so.
- **That part has no** file names, commands or unexplained technical terms.
- **Below it** comes the heading **Technical details**, with everything a reviewer of the code needs, such as what the review found and the AI concept.
- Read the first part again when it is done. If you need the diff to understand it, rewrite it.
- The skill `gh-pickup` names these headings in Dutch. Use the English ones here.

### Other rules

- One small step per pull request, on its own branch. `main` is protected, and the owner reviews and merges.
- Code, comments, commits and documentation are in plain English. Text for users of the assistant is in Dutch.
- Commit titles say what changes, in the imperative: "Measure search with a fixed set of eval questions".
- Test names follow `Subject_GivenSituation_ShouldResult`. Test new behaviour, not only the happy path.
- Update the README and `docs` when behaviour, commands or the roadmap change. State only results that you measured, and keep known limitations visible.
