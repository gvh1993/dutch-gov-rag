# 19. Requests are deleted a fixed period after the review

- **Status:** Accepted
- **Date:** 2026-12-26

## Context

A Woo request holds personal data: the whole mail, the name of the applicant and the names of employees ([ADR 17](0017-an-employee-decides-on-every-request.md)). Personal data may not be kept longer than needed (GDPR, article 5). A Dutch public body also may not delete records when it likes: a selection list says which records it may destroy, and after how long ([Archiefwet 1995](https://wetten.overheid.nl/BWBR0007376), article 5).

## Decision

**A request is deleted a fixed number of days after the review,** with its mail, its values and its log. The same period holds for approved and rejected requests.

**A request that is not reviewed is never deleted.** The legal period to decide still runs. Deleting it would make a request disappear without anyone knowing.

**The organisation sets the period.** `WooRequestRetention:DaysAfterReview` is 365 by default. That is an example, not legal advice: the selection list of the organisation decides. The application does not start with a period of zero days.

**Code decides, not a model.** What is deleted cannot come back, so it must be possible to predict exactly what happens.

**The web application does it, when it starts and then once a day.** It is the only host that offers the requests. It is one query, and the database deletes the log with the request. The log of the application only gets the number of deleted requests.

**No extra column.** The moment of the review is already in the log of the request.

## Why not something else?

- **Hide a request instead of deleting it.** Then the personal data is still there, which is the problem to solve.
- **Leave out the names and keep the rest.** The text of a mail can say in many ways who wrote it. Code cannot promise that it found them all.
- **A button for the employee.** People forget it, and a mistake deletes a request that is still needed.
- **A shorter period for rejected mails.** That would keep less, but a rejection can be a mistake that someone finds later. One rule is easier to explain, and can be split when an organisation needs it.
- **A separate scheduler,** such as Hangfire or a job of the database. That is a new dependency for one query a day.

## Consequences

- Deleting is the one thing that happens to a request without an employee and without an entry in its log, because the log goes too.
- After the deletion nothing shows that a request existed. A real public body must keep a statement of what it destroyed and why (Archiefbesluit 1995, article 8). That is not built, and is needed before real mail is used.
- The period starts with the review, because the application does not know when the organisation decided on the request. A selection list can count from another moment.
- A request that nobody reviews stays forever. The list shows it at the top, with a deadline that has passed.
- Making the period shorter deletes the requests that are then too old at the next start. Backups of the database are not touched, and need a period of their own.
