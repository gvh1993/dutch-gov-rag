# 16. Laws refreshed by fingerprint

- **Status:** Accepted
- **Date:** 2026-12-26

## Context

The language model does not know the laws; it reads the texts that search finds. So the answers are as old as the stored texts. A law that changed after its import gave an outdated answer with a valid citation, and nobody noticed.

The public repository has a manifest for each law, with every version, its period and a hash of its file. The Awb alone got a new version on 11 and on 17 December 2026. The repository has no notification, so somebody has to look.

## Decision

- The API compares every imported law with its manifest when it starts, and then every six hours. Only when the version in force has another hash does it download the text, make new embeddings and replace the law.
- That hash is stored with the law as its fingerprint, in the same transaction as the text.
- The old text stays searchable until the new one is complete. When something fails, the old text stays and the next check tries again.
- A law that is no longer in force loses its text, because an answer from a repealed law is wrong. The assistant still knows the law, so it comes back when a version is in force again. This only happens when the manifest clearly says so. When the repository does not know the law, the manifest cannot be understood, or a new version has no articles that we can read, the text stays and the log says so.
- It runs in the API as a background service, only in Development for now, just like importing. `LawRefresh:Enabled` and `LawRefresh:Interval` change it.

## Why not something else?

- **Import everything again every night** needs no fingerprint, but the embeddings of a large law take minutes on a CPU, and almost always for the same text.
- **Compare the date or the name of the version.** The file of a version can be replaced under the same name. That happened to the Auteurswet (copyright act): the file of the version of 1 January 2026 is from 18 April 2026.
- **Only embed the articles that changed** saves more time, but needs a fingerprint per chunk. Laws change a few times a year, so it is not worth it yet.
- **Train the model on the laws.** Then every change needs new training, and the model cannot say which article an answer comes from.
- **A separate scheduled job** fits better when there are several instances of the API. That is a choice for the deployment, and the use case itself does not change.

## Consequences

- A change is used at most six hours after the repository publishes it, plus the time for the embeddings. The repository itself can be days later than the law: the version of the Awb of 17 December was added on 23 December. In that time the assistant still answers with the old text.
- Laws that were imported before this change have no fingerprint, so the first start replaces them all once. On a CPU that takes minutes for a large law. The assistant keeps working, but its answers can be slower.
- A new hash does not always mean another text. Then a law is replaced for nothing, which only costs time.
- The hash cannot be used to check a download. For older files it does not match the file: it seems to be the hash of a compressed copy.
- Only the text is refreshed. After a change of the embedding model or the way of splitting, the laws have to be imported again.
- Every instance of the API checks for itself. The result is right, but the work is done more than once.
- New texts are not measured with the [evals](../../README.md#evals). A new version can change the score, and a changed article can make an expected answer outdated.
