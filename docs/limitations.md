# Limitations

- **This is not legal advice.** Always read the cited article.
- **A valid citation does not prove that the answer is right or complete.** The code checks that a cited source exists, not that it supports the claim. With the Awb (general administrative law) and the Woo imported, *"Wanneer mag een Woo-verzoek geweigerd worden?"* (when may a Woo request be refused?) gets a convincing answer that misses the grounds for refusal in article 5.1 of the Woo.
- **Search misses some articles.** It finds everything that is needed for 14 of 17 test questions; see [Evals](evals/README.md). Hybrid search and rewriting the question did not help; see [ADR 7](adr/0007-no-hybrid-search.md).
- **Four in ten answers are not fully right.** 12 of 20 test answers are correct, 4 are partly correct and 4 are wrong or missing.
- **The score does not count made-up claims.** An answer that contains everything it should, and also something wrong, still counts as correct. So the real score can be lower.
- **Answers are slow without a GPU:** up to about 40 seconds in our tests on four CPU cores.
- **Every question stands on its own.** The assistant does not remember the previous question, and the chat page does not keep a history.
- **A document or mail can still give the model orders** (prompt injection). A check looks for them first, but it can miss one: it stopped 9 of 10 test documents and 3 of 3 test mails, and an attacker can keep trying. It can also stop a normal text. Laws are not checked, and neither are documents that were imported before this check existed; see [Prompt injection](evals/README.md#prompt-injection).
- **An AI application that you connect writes its own answers.** The check on citations does not apply there, and a hidden instruction in a document can do more damage when that application has other tools, such as a terminal.
- **One in three mails is not read completely right.** The small model got 16 of 25 test mails completely right; see [Reading mail](evals/README.md#reading-mail). The values are really in the mail, but the model can pick the wrong ones, miss one, or mistake the kind of mail. When the check misses an instruction in a mail, the sender can influence the proposal. A mail can have about three pages of text. The employee who reviews the request has to notice all this, and people tend to trust what a computer has filled in.
- **The deadline can be earlier than the real one.** It does not know that a decision was postponed or that the period was suspended.
- **Only for made-up mail.** Requests are deleted a year after the review, but the statement of what was destroyed, which a public body needs, is not built. The period is an example, and backups are not touched ([ADR 19](adr/0019-requests-deleted-after-a-fixed-period.md)).
- **Internal documents can only be imported in development.** When two imports of one document overlap, the older one can win, also for who may read it.
- **The set of containers is for one host.** It has no HTTPS, no monitoring and no automatic back-up of its own, and its login server only has demo users; see [Run it on another host](run-on-another-host.md#what-it-does-not-do).
- **Annexes of laws are not included yet.**
- **A change of a law can arrive late.** The public repository sometimes publishes a version days after it took effect. Until then the assistant uses the old text. The link under an answer contains the date of the version.
- **Changed rights need a new import.** Who may read a document is stored when it is imported, and is not updated when the original changes. A user who leaves a group keeps access on the web pages for at most one hour, and so does one who loses the role for Woo requests.
