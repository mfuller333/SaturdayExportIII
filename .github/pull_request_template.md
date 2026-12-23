## What decision changes?

Closes #

## Synthetic example and counterexample

Show the affected case, timestamps, known coverage, completion dependency and unexplained time. Name one case that should stay unchanged.

## Review

- [ ] Confirmed that overlap cannot count twice and unknown dependency stays unknown.
- [ ] Preserved the six-read cap, shared deadline, MCP read-only boundary and human review.
- [ ] Replayed protected cases, including Case 10, against the proposed ranking weight.
- [ ] Built in Release and ran `test` and `verify`. Included results or explained skipped checks.
- [ ] Updated recorded cases with `export` after a deliberate change and inspected the diff.
- [ ] Excluded credentials, real incidents, local histories and generated binaries.

## Risks and rollback

Describe any untested dependencies, including optional SQL Server features. Explain how to restore the previous behavior.
