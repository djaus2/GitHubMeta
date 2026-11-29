# Copilot Instructions

## Project Guidelines

- User prefers upgrade documentation artifacts to be mirrored under docs/upgrades/scenarios in addition to the canonical .github/upgrades/scenarios location.
- In markdown documents, always include a blank line after headings (`#` through `######`). This applies to both generated and edited documentation files.

## Chart Configuration

- For traffic dashboard charts, remove date-axis labels for now and use 1/5/10/20/50/100/200/500-style vertical tick scales. If max <= 10, use step 1; if max <= 25, use step 5; if max <= 50, use step 10; continue the same 1/5/10 scaling pattern for larger ranges.
- For chart x-axis ticks, show one fewer tick from the origin (e.g., a 14-day range should show 13 ticks away from 0).