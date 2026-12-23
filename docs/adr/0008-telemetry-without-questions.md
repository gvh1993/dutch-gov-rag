# 8. Telemetry without questions and answers

- **Status:** Accepted
- **Date:** 2026-12-23

## Context

One question passes through two models and a database. When an answer is slow or wrong, we want to see which step took the time, which model was used and how many tokens it read and wrote. Tokens are the unit in which a language model works: they determine the time on your own hardware, and the price with a cloud provider.

A trace could also hold the question, the prompt and the answer. That helps while debugging, but people put personal data in their questions. Telemetry is often kept longer than the application's own data and read by more people.

## Decision

- The API and the chat page record traces, metrics and logs with OpenTelemetry, an open standard that nearly every monitoring product can receive. Nothing is sent until `OTEL_EXPORTER_OTLP_ENDPOINT` is set; the Aspire AppHost sets it to its own dashboard.
- The model clients are recorded with `UseOpenTelemetry` of Microsoft.Extensions.AI. It follows the conventions of OpenTelemetry for generative AI, so the names stay the same with another provider.
- The text of questions, sources and answers is never recorded. This is fixed in code, not a setting, because settings can turn it on unnoticed: Aspire 17 asks for the text of messages with `OTEL_INSTRUMENTATION_GENAI_CAPTURE_MESSAGE_CONTENT`, and for complete query strings, which contain the question of a search. The tests use the same settings.
- Health probes are left out. They run all the time and would hide the real requests.

## Why not record the text during development only?

Then the code that protects the text would only run in production, where a mistake matters most. For the quality of answers there are the [evals](0005-evals-through-the-public-api.md), with questions that contain no personal data.

## Consequences

- The first trace shows where the time goes. On four CPU cores, with the models already loaded, a question took 41 seconds: 0.1 for the embedding, 0.004 for the search in the database, and the rest for the model that writes the answer. It read 1,837 tokens and wrote 92.
- A wrong answer cannot be explained from its trace alone. Ask the question again, or add it to the evals.
- The model clients are now singletons. Each has its own meter, and a new client per request would restart the metrics.
- The conventions for generative AI are still experimental, so names of attributes can change with an update.
- New code can still log a question by accident. The tests cover the answer and search endpoints when everything goes well, not every error.
