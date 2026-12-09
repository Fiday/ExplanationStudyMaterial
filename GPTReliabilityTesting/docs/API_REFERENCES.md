# Official API references

Checked on 2026-11-03. External documentation and model availability can change. The code does not automatically switch models or change experimental settings.

- GPT-5 mini model and snapshots: https://developers.openai.com/api/docs/models/gpt-5-mini
- Responses API and strict structured outputs: https://developers.openai.com/api/docs/guides/structured-outputs
- Reasoning models and output-token budgeting: https://developers.openai.com/api/docs/guides/reasoning
- Older GPT-5 parameter compatibility (custom temperature is unsupported for GPT-5 mini): https://developers.openai.com/api/docs/guides/latest-model?model=gpt-5.2
- Model deprecations (GPT-5 mini scheduled shutdown 2026-12-11 as checked): https://developers.openai.com/api/docs/deprecations
- Official Python SDK: https://github.com/openai/openai-python

The project uses `client.responses.create`, `text.format` for structured output, `store=False`, and local JSON validation rather than assuming `response.output_parsed` exists. SDK responses expose output text through `output_text` or nested output content. Incomplete responses/refusals/parsing failures are recorded as failures, not Audio/Text decisions.

No claims about a live deployment, account-level access, future availability or original-study settings are inferred from these references. Use the single-call smoke test to check your actual installation and model permissions.
