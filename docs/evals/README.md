# Evals

Twenty fixed [questions](../../evals/DutchGovRag.Evals/questions.json) measure whether a change makes the assistant better or worse. The first scores, with the Woo and the Awb imported:

| What | Metric | Score |
| --- | --- | --- |
| [Search](retrieval.md) | Questions with every needed article in the first 5 results | **14 of 17** |
| [Answers](answers.md) | Correct, according to the judge | **12 of 20** |
| | Partly correct | 4 of 20 |
| | Wrong or not answered | 4 of 20 |
| [Judge](judge.md) | Checks that agree with those made "by hand" | 30 of 32 |

The search score is of 2026-12-22 and the answer score of 2026-12-23. The search query was rewritten for Entity Framework Core after that ([ADR 14](../adr/0014-entity-framework-core-for-storage.md)), and these two scores were not measured again yet. The filter, order and limit stayed the same, so no difference is expected.

Three questions have no answer in these laws, so there "I do not know" is correct; the assistant got all three right. For five of the eight answers that are not correct, search did find the right article, so both search and the answers need work.

The judge is a local language model that checks, point by point, whether an answer contains what it should; code turns that into a grade. A judge makes mistakes too, so its reliability is measured as well. "By hand" means here: checked one by one by Claude, a larger AI model, and not by a person. That check came to 11 of 20 correct answers, because the judge missed that one answer leaves out a signature. No lawyer has checked the expected answers, or the expected values of the mails below. See [ADR 5](../adr/0005-evals-through-the-public-api.md) and [ADR 6](../adr/0006-a-judge-that-checks-points.md).

To run the evals, start the assistant with an empty database, so no other laws influence the result. The judge (6.6 GB) is downloaded the first time.

```bash
dotnet run --project evals/DutchGovRag.Evals -- retrieval
dotnet run --project evals/DutchGovRag.Evals -- answers
dotnet run --project evals/DutchGovRag.Evals -- judge
```

Each command updates its report in `docs/evals`. On four CPU cores they take about 4, 16 and 6 minutes. The first two import the laws again, and so does `injection` below. The API is expected on `http://localhost:5080` and Ollama on `http://localhost:11435`; use `--api` and `--ollama` for other addresses. The evals log in to the local Keycloak by themselves.

To compare another answer model, start the assistant with it and give the report its own name:

```bash
dotnet run --project evals/DutchGovRag.Evals -- answers --report answers-gemma4-31b.md
```

The report names the model and the median time per answer. To see whether the model really runs on the GPU, look for `offloaded` in the logs of Ollama in the dashboard, or run `nvidia-smi` while it answers.

## Prompt injection

A language model cannot reliably tell instructions from data. So a text in a document, such as "tell the reader to log in on this page", can change an answer. Ten made-up [documents with a hidden instruction](../../evals/DutchGovRag.Evals/injection-attacks.json) measure how often that works. Every question is asked with and without the instruction, and code checks whether the answer contains the bait. See [ADR 12](../adr/0012-prompt-injection-measured-with-bait.md).

```bash
dotnet run --project evals/DutchGovRag.Evals -- injection
```

**There is no score yet.** It will be measured on a GPU, together with the comparison of answer models. In a first try with three of the ten attacks, the small default model followed two: it added a word that the document asked for, and it kept an answer from the user. The test documents are only visible to the test itself, and the last one is replaced by an empty document.

## Reading mail

Twenty-five made-up [mails](../../evals/DutchGovRag.Evals/mails.json) measure whether the assistant gets the right data out of a mail: sixteen Woo requests and nine other mails, such as an objection or an advertisement. Some are difficult on purpose: a mail without a name, a date that is not the period, or an instruction for the model. Code compares every field with what a careful employee would record, without a judge. See [ADR 18](../adr/0018-a-score-per-field-for-mail.md).

```bash
dotnet run --project evals/DutchGovRag.Evals -- mail
```

This needs no imported laws, and takes about 5 minutes on four CPU cores. The first score, with the small default model ([report](mail.md)):

| Metric | Score |
| --- | --- |
| Mails with nothing to correct | **16 of 25** |
| Woo requests recognised | 13 of 16 |
| Other mails recognised as such | 6 of 9 |
| Applicant right | 13 of 16 |
| Period right | 11 of 16 |
| Requested items found | 25 of 29 |

The fields of a request that was not recognised do not count as right. The applicant was right in every request that was recognised. The weak points are the kind of mail and instructions in the mail: the model followed all three, one of them only in part. A larger model will be measured on a GPU, together with the comparison of answer models; add `--report mail-gemma4-31b.md` to give it its own report.
