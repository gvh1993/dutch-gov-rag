# Definition of done

The skills for GitHub issues check a change against this list. The rules themselves are in [CLAUDE.md](../CLAUDE.md); this page says how to see that they are met.

## Every pull request

- [ ] Every requirement in the issue has a test, also when something should be refused. The tests of new behaviour failed before the change, for the right reason. A test that something stays the same passed before it too.
- [ ] The build and all tests pass, except those in the category `Live`. No existing test was weakened, skipped or removed.
- [ ] The steps under *Before a pull request is ready* in `CLAUDE.md` are done, and the pull request says what the review found.
- [ ] The change holds nothing that the issue does not ask for.
- [ ] The title and the first part of the pull request are clear without knowing the code: what was the problem, what changes, and what the owner needs to do or know. The technical details come below.
- [ ] The pull request explains the AI concept, why this choice and what the alternative was. When there is no AI in it, it says so.
- [ ] It names the assumptions, and what is not tested by hand yet.

## Only when it applies

- [ ] **The database changes:** there is a migration, and it was tried on a database from before the change.
- [ ] **Search, a prompt or a model changes:** the evals ran, and the new reports are in the pull request.
- [ ] **A choice that is hard to reverse:** there is an ADR, and the owner agreed with the choice before it was built.
- [ ] **A bug:** a test shows the bug, and the change solves the cause.
- [ ] **A workflow or a container changes:** actions are pinned to a commit, permissions are as small as possible, and `AppHost.cs` and `compose.yaml` still match.

## Before the merge

- [ ] The owner has read the change, tried it by hand and answered the check question. A review by an AI does not count as this review.
