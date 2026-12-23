# Project Context

## Product Summary

Last Orders is a command-line tool that works out and records what each member is charged when a subscription plan closes on a fixed date.
It is for whoever runs the plan and has to close it fairly.

## Constraints

- All sample members are invented.
- Code carries no comments; no test checks for them, so check by reading.

## Build and Validate

- .NET 10 SDK and Docker are required; the tests fail, never skip, when SQL Server is down.
- Start SQL Server with `docker compose up -d --wait db`, then run `dotnet test`.
- `docker compose run --rm setup` creates the tables and sample members, and changes nothing if the tables exist.
- `dotnet run --project src/LastOrders -- preview --close 2026-12-31` runs the tool.
- `scripts/repo-validation.sh` runs the same tests as CI.
- `db/schema.sql` and `db/sample-data.sql` must not contain `GO`, `USE` or `CREATE DATABASE`, because the tests run them through the driver.
- The README and `CommandTests.cs` both hold the sample preview, so a change to the output or `db/sample-data.sql` changes both.

## Domain Terms

- `GLOSSARY.md` fixes the project's words; a charge that covers the closing day counts it as a day.

## Maintenance

- Update this file when a rule, a table, a command or what the tests cover changes.
