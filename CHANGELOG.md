# Changelog

## 5.6.1224 · 24 December 2026

This update adds 15 REST operations, updates JSON WebSocket support and limits sensitive data in diagnostics. It targets .NET Standard 2.0 and 2.1.

Before upgrading from 5.6.1001:

- Some invalid requests now throw locally. Check any returned items even when a call fails. Never replay an uncertain trade or transfer automatically.
- Verify destination settings on position moves and individual allocations on group RFQs. Check batch cancellations, funding and Earn outcomes against exchange records. The login flag alone does not confirm WebSocket readiness.
- Review older logs for sensitive data. Switch custom WebSocket URLs from port 8443 to 443 before 11 January 2027.

[Full release notes and known limitations](https://github.com/burakoner/OKX.Api/blob/master/docs/changelog/2026.md#version-561224) · [Changelog index](https://github.com/burakoner/OKX.Api/blob/master/docs/changelog/index.md) · [2023–2025 archive](https://github.com/burakoner/OKX.Api/blob/master/docs/changelog/archive-2023-2025.md)
