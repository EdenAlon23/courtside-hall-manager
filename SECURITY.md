# Security Policy

## Reporting a vulnerability

Please **do not** open a public issue for security problems.
Report privately through GitHub: **Security → Report a vulnerability** on this repository (private vulnerability reporting).

Please include steps to reproduce and the affected endpoint or component. You will get a response within 7 days.

## Scope

- The API (`/api/v1/*`) and the web frontend of the live demo.
- Demo accounts are public on purpose and hold only fictional seed data. Using them is not a vulnerability; escalating beyond their role is.

## Security practices

Details are in [docs/system-spec/03-design-level-spec.md](docs/system-spec/03-design-level-spec.md#5-אבטחת-מידע), section 5, including the scan schedule
(Dependabot, CodeQL, secret scanning with push protection, dependency review, Trivy, OWASP ZAP baseline).
