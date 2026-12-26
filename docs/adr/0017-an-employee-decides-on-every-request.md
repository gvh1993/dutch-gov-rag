# 17. An employee decides on every request

- **Status:** Accepted
- **Date:** 2026-12-26

(Number 16 is reserved for a decision that is being made in another pull request.)

## Context

Reading a mail gives a proposal that only has words of the mail ([ADR 15](0015-only-words-of-the-mail-in-a-proposal.md)). It can still be wrong, and a wrong record has consequences: the legal period to decide starts when the mail arrives, whether or not anyone noticed it. So a person has to look at every proposal, and later it must be clear who decided what.

## Decision

**The proposal is stored, but it is not a record until an employee approves it.** A `WooRequest` starts with the status "to review". An employee approves it, with corrections where needed, or rejects it with a reason. A request can be reviewed once.

**Every action needs a person.** The methods of `WooRequest` ask for an `Employee`, who comes from the login. A model has no way to approve something.

**Every action goes in a log.** Who, when, and for a correction the field with the old and the new value. `WooRequest` writes the log itself, and offers no way to change a request without it. The log also names the model that made the proposal.

**A model cannot keep a request out.** It can take a request for another kind of mail, fail, or refuse a mail that is too long. Then the employee can still submit the mail and fill in the values.

**The deadline is calculated in code.** Four weeks, counted from the day after the mail was received ([Woo, article 4.4](https://wetten.overheid.nl/BWBR0045754)), and moved to the next working day when it ends on a weekend or holiday ([Algemene termijnenwet](https://wetten.overheid.nl/BWBR0002448)). The model is not asked for a date, not even for the day of receipt: the employee gives that. The deadline is not stored, so it cannot differ from the day of receipt.

**The mail is next to the form.** The page shows the whole mail beside the values, says that they come from an AI and can be wrong, and lists what the code found suspicious. The day of receipt starts empty instead of with today, because the deadline depends on it.

**Only employees with the role `woo-officer` can open these pages.** The mails contain personal data. The API and the MCP server do not offer the requests at all.

**The domain model is stored as it is.** Entity Framework Core maps `WooRequest` directly. Laws and documents have separate storage classes because they are stored in another form, with embeddings. Here a second set of classes would only be a copy.

## Why not something else?

- **Record automatically when nothing seems wrong,** and only show the doubtful mails. The code can see that a value is in the mail, but not that it is the right one. The small model gets 16 of 25 test mails completely right, and followed the instruction of an attacker in all three mails that have one ([report](../evals/mail.md)).
- **Ask the model for the deadline.** It would often be right, and nobody would notice when it is not. A calculation with fixed rules belongs in code.
- **A lock on a request while someone reviews it.** Locks stay behind when someone closes the page. Now the first decision counts, and the second employee is told that it has already been reviewed.
- **Event sourcing,** with the log as the only truth. That is a lot of machinery for a request that changes once.

## Consequences

- An employee can approve without reading the mail well. People tend to trust what a computer has filled in (automation bias). The corrections in the log will show how often the proposal is changed, but not how often a mistake is missed.
- One employee is enough, and it can be the same one who submitted the mail. An organisation that wants a second pair of eyes has to add that rule.
- The deadline does not know that a decision is postponed for two weeks, or that the period is suspended, for example while the applicant explains the request. It also leaves out the extra days that the government can treat as a holiday. In all these cases the real deadline is later, never earlier.
- The database now holds personal data: the whole mail, also of a rejected request, and the names of employees. A request is deleted a fixed period after its review ([ADR 19](0019-requests-deleted-after-a-fixed-period.md)).
- The application only adds to the log, until the whole request is deleted, but someone with access to the database can still change it.
- The use cases do not check who may handle requests. The pages do, with the role `woo-officer`. A second host that offers them needs the same check.
- What an employee fills in does not have to be in the mail. That is on purpose, for "the same reports as last year". The log shows that a person wrote it.
- An approved request cannot be changed any more, also not to correct a mistake.
